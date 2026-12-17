using System.Net;
using System.Text;
using System.Text.Json;
using Accio.Services.Core.Auth;

namespace Accio.Services.Core;

/// <summary>
/// OneDrive / SharePoint / Teams(채널 파일은 SharePoint에 저장됨) 폴더 링크를 Microsoft Graph로 직접 읽는다.
/// 공유 링크·폴더 주소를 /shares API로 해석한 뒤 하위 항목을 재귀로 읽는다.
/// 로그인은 <see cref="CloudAuth"/>(Microsoft OAuth)를 사용한다.
/// </summary>
public sealed class MicrosoftDriveProvider : IRemoteProvider
{
    private const string Graph = "https://graph.microsoft.com/v1.0";

    public string DisplayName => "Microsoft (OneDrive·SharePoint·Teams)";

    public bool CanHandle(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        return host.EndsWith(".sharepoint.com") || host == "sharepoint.com"
               || host == "onedrive.live.com" || host == "1drv.ms" || host.EndsWith(".onedrive.com")
               || host == "teams.microsoft.com" || host == "teams.cloud.microsoft"
               || host == "graph.microsoft.com";
    }

    /// <summary>
    /// 사용자가 붙여넣은 주소를 Graph /shares 에 넘길 수 있는 SharePoint/OneDrive 주소로 정리한다.
    /// - Teams 파일 링크(teams.microsoft.com/l/file/...?objectUrl=...) → objectUrl
    /// - SharePoint 문서 라이브러리 화면(…/AllItems.aspx?id=/sites/x/Shared Documents/폴더) → 폴더의 실제 주소
    /// </summary>
    public static string NormalizeShareUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return url;
        }

        var query = ParseQuery(uri.Query);
        var host = uri.Host.ToLowerInvariant();

        if (host is "teams.microsoft.com" or "teams.cloud.microsoft")
        {
            if (query.TryGetValue("objectUrl", out var objectUrl) && !string.IsNullOrWhiteSpace(objectUrl))
            {
                return objectUrl;
            }

            throw new InvalidOperationException(
                "이 Teams 링크에서는 파일 위치를 알 수 없습니다. Teams의 [파일] 탭에서 폴더의 '…' > '링크 복사' 또는 " +
                "'SharePoint에서 열기'로 연 주소를 붙여넣어 주세요.");
        }

        if (host.EndsWith(".sharepoint.com")
            && uri.AbsolutePath.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase)
            && query.TryGetValue("id", out var serverRelative) && serverRelative.StartsWith('/'))
        {
            return $"https://{uri.Host}{serverRelative}";
        }

        return url.Trim();
    }

    /// <summary>Graph /shares 용 공유 ID ("u!" + base64url(URL)).</summary>
    public static string EncodeShareId(string url)
        => "u!" + Convert.ToBase64String(Encoding.UTF8.GetBytes(url)).TrimEnd('=').Replace('/', '_').Replace('+', '-');

    public RemoteTree ListTree(string rootUrl)
    {
        string driveId;
        string rootItemId;
        string rootName;
        bool isFolder;

        if (Uri.TryCreate(rootUrl, UriKind.Absolute, out var u) && u.Host.Equals("graph.microsoft.com", StringComparison.OrdinalIgnoreCase))
        {
            using var item = GetJson(rootUrl + "?$select=id,name,folder,parentReference");
            (driveId, rootItemId, rootName, isFolder) = ReadItem(item.RootElement);
        }
        else
        {
            var shareUrl = NormalizeShareUrl(rootUrl);
            using var item = GetJson($"{Graph}/shares/{EncodeShareId(shareUrl)}/driveItem?$select=id,name,folder,file,parentReference");
            (driveId, rootItemId, rootName, isFolder) = ReadItem(item.RootElement);
        }

        var entries = new List<RemoteEntry>();
        if (!isFolder)
        {
            entries.Add(new RemoteEntry(rootName, false, ItemUrl(driveId, rootItemId)));
            return new RemoteTree(rootName, entries);
        }

        var queue = new Queue<(string Id, string RelPath)>();
        queue.Enqueue((rootItemId, string.Empty));
        while (queue.Count > 0)
        {
            var (folderId, folderRel) = queue.Dequeue();
            string? next = $"{ItemUrl(driveId, folderId)}/children?$select=id,name,folder,file&$top=200";
            while (next is not null)
            {
                using var page = GetJson(next);
                foreach (var child in page.RootElement.GetProperty("value").EnumerateArray())
                {
                    var id = child.GetProperty("id").GetString()!;
                    var name = child.GetProperty("name").GetString() ?? id;
                    var rel = folderRel.Length == 0 ? name : folderRel + "/" + name;

                    if (child.TryGetProperty("folder", out _))
                    {
                        entries.Add(new RemoteEntry(rel, true, ItemUrl(driveId, id)));
                        queue.Enqueue((id, rel));
                    }
                    else if (child.TryGetProperty("file", out _))
                    {
                        entries.Add(new RemoteEntry(rel, false, ItemUrl(driveId, id)));
                    }
                }

                next = page.RootElement.TryGetProperty("@odata.nextLink", out var link) ? link.GetString() : null;
            }
        }

        return new RemoteTree(rootName, entries);
    }

    public byte[] ReadFile(string fullPath)
        => RemoteHttp.GetBytes(fullPath + "/content", DisplayName, Token, describeError: Describe);

    private static (string DriveId, string ItemId, string Name, bool IsFolder) ReadItem(JsonElement item)
    {
        var id = item.GetProperty("id").GetString()!;
        var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? id : id;
        var driveId = item.GetProperty("parentReference").GetProperty("driveId").GetString()!;
        return (driveId, id, name, item.TryGetProperty("folder", out _));
    }

    private static string ItemUrl(string driveId, string itemId)
        => $"{Graph}/drives/{Uri.EscapeDataString(driveId)}/items/{Uri.EscapeDataString(itemId)}";

    private JsonDocument GetJson(string url) => RemoteHttp.GetJson(url, DisplayName, Token, describeError: Describe);

    private static string Token(bool forceRefresh) => CloudAuth.GetAccessToken(CloudAuth.MicrosoftKey, forceRefresh);

    private static string? Describe(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound or HttpStatusCode.Forbidden =>
            "OneDrive/SharePoint 항목을 찾을 수 없거나 로그인한 계정에 권한이 없습니다. " +
            "(회사 계정이면 관리자 동의가 필요할 수 있습니다. 📁 > 🔑 계정 연결에서 다른 계정으로 로그인할 수 있습니다)",
        _ => null,
    };

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            var key = Uri.UnescapeDataString(eq < 0 ? pair : pair[..eq]);
            var value = eq < 0 ? string.Empty : Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
            result[key] = value;
        }
        return result;
    }
}
