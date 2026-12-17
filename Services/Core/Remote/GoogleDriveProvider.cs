using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Accio.Services.Core.Auth;

namespace Accio.Services.Core;

/// <summary>
/// Google Drive 폴더 링크(https://drive.google.com/drive/folders/ID)를 Drive API v3로 직접 읽는다.
/// 공유 드라이브 포함. 로그인은 <see cref="CloudAuth"/>(Google OAuth)를 사용한다.
/// </summary>
public sealed class GoogleDriveProvider : IRemoteProvider
{
    private const string Api = "https://www.googleapis.com/drive/v3/files";
    private const string FolderMime = "application/vnd.google-apps.folder";

    private static readonly Regex[] IdPatterns =
    {
        new(@"/folders/(?<id>[\w-]{10,})", RegexOptions.Compiled),
        new(@"/file/d/(?<id>[\w-]{10,})", RegexOptions.Compiled),
        new(@"[?&]id=(?<id>[\w-]{10,})", RegexOptions.Compiled),
    };

    public string DisplayName => "Google Drive";

    public bool CanHandle(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
           && (uri.Host.Equals("drive.google.com", StringComparison.OrdinalIgnoreCase)
               || uri.Host.Equals("docs.google.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>링크에서 파일/폴더 ID를 꺼낸다.</summary>
    public static string? TryGetId(string url)
    {
        foreach (var p in IdPatterns)
        {
            var m = p.Match(url);
            if (m.Success)
            {
                return m.Groups["id"].Value;
            }
        }
        return null;
    }

    public static string FileUrl(string id) => $"https://drive.google.com/file/d/{id}/view";

    public RemoteTree ListTree(string rootUrl)
    {
        var rootId = TryGetId(rootUrl)
                     ?? throw new InvalidOperationException("Google Drive 링크에서 폴더 ID를 찾을 수 없습니다. 폴더의 '링크 복사' 주소를 붙여넣어 주세요.");

        using var meta = GetJson($"{Api}/{rootId}?fields=id,name,mimeType&supportsAllDrives=true");
        var name = meta.RootElement.GetProperty("name").GetString() ?? rootId;
        var mime = meta.RootElement.GetProperty("mimeType").GetString();

        var entries = new List<RemoteEntry>();
        if (mime != FolderMime)
        {
            // 파일 하나의 링크면 그 파일만 보여준다.
            entries.Add(new RemoteEntry(name, false, FileUrl(rootId)));
            return new RemoteTree(name, entries);
        }

        var queue = new Queue<(string Id, string RelPath)>();
        queue.Enqueue((rootId, string.Empty));
        while (queue.Count > 0)
        {
            var (folderId, folderRel) = queue.Dequeue();
            string? pageToken = null;
            do
            {
                var url = $"{Api}?q={Uri.EscapeDataString($"'{folderId}' in parents and trashed = false")}" +
                          "&fields=nextPageToken,files(id,name,mimeType)&pageSize=1000" +
                          "&supportsAllDrives=true&includeItemsFromAllDrives=true" +
                          (pageToken is null ? string.Empty : "&pageToken=" + Uri.EscapeDataString(pageToken));
                using var doc = GetJson(url);
                foreach (var f in doc.RootElement.GetProperty("files").EnumerateArray())
                {
                    var id = f.GetProperty("id").GetString()!;
                    var childName = f.GetProperty("name").GetString() ?? id;
                    var childMime = f.GetProperty("mimeType").GetString() ?? string.Empty;
                    var rel = folderRel.Length == 0 ? childName : folderRel + "/" + childName;

                    if (childMime == FolderMime)
                    {
                        entries.Add(new RemoteEntry(rel, true, $"https://drive.google.com/drive/folders/{id}"));
                        queue.Enqueue((id, rel));
                    }
                    else if (!childMime.StartsWith("application/vnd.google-apps.", StringComparison.Ordinal))
                    {
                        // 일반 파일만 (Google 문서/시트/바로가기 등 제외)
                        entries.Add(new RemoteEntry(rel, false, FileUrl(id)));
                    }
                }

                pageToken = doc.RootElement.TryGetProperty("nextPageToken", out var t) ? t.GetString() : null;
            }
            while (!string.IsNullOrEmpty(pageToken));
        }

        return new RemoteTree(name, entries);
    }

    public byte[] ReadFile(string fullPath)
    {
        var id = TryGetId(fullPath) ?? throw new InvalidOperationException($"Google Drive 파일 주소를 해석할 수 없습니다: {fullPath}");
        return RemoteHttp.GetBytes($"{Api}/{id}?alt=media&supportsAllDrives=true", DisplayName, Token, describeError: Describe);
    }

    private JsonDocument GetJson(string url) => RemoteHttp.GetJson(url, DisplayName, Token, describeError: Describe);

    private static string Token(bool forceRefresh) => CloudAuth.GetAccessToken(CloudAuth.GoogleKey, forceRefresh);

    private static string? Describe(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound or HttpStatusCode.Forbidden =>
            "Google Drive 항목을 찾을 수 없거나 로그인한 계정에 권한이 없습니다. (📁 > 🔑 계정 연결에서 다른 계정으로 로그인할 수 있습니다)",
        _ => null,
    };
}
