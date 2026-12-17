using Microsoft.Win32;

namespace Accio.Services.Core;

public enum CloudLinkKind
{
    None,
    Microsoft,   // Teams / SharePoint / OneDrive
    GoogleDrive,
}

/// <summary>이 PC에 동기화된 클라우드 폴더 하나 (OneDrive 동기화 앱 / PC용 Google Drive).</summary>
public sealed record SyncedFolder(string DisplayName, string LocalPath, string? UrlNamespace);

/// <summary>
/// 클라우드 드라이브 주소를 <b>이 PC에 이미 동기화된 로컬 폴더</b>로 바꾼다.
/// 로그인은 PC에 설치된 OneDrive 동기화 앱 / PC용 Google Drive가 이미 처리하고 있으므로
/// Accio는 별도 인증(API 키, OAuth)이 필요 없다.
/// </summary>
public static class CloudLinks
{
    public static CloudLinkKind GetKind(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return CloudLinkKind.None;
        }

        var host = uri.Host.ToLowerInvariant();
        if (host.EndsWith(".sharepoint.com") || host == "onedrive.live.com" || host == "1drv.ms"
            || host.EndsWith(".onedrive.com") || host == "teams.microsoft.com" || host == "teams.cloud.microsoft")
        {
            return CloudLinkKind.Microsoft;
        }

        if (host is "drive.google.com" or "docs.google.com")
        {
            return CloudLinkKind.GoogleDrive;
        }

        return CloudLinkKind.None;
    }

    /// <summary>
    /// SharePoint 공유 링크(https://x.sharepoint.com/:f:/s/팀/Exxxx)처럼 실제 폴더 위치가 숨겨진 링크인지.
    /// 이런 링크는 로그인 없이는 위치를 알 수 없어 PC 폴더와 연결할 수 없다.
    /// </summary>
    public static bool IsOpaqueShareLink(string url)
        => Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
           && (uri.Host.Equals("1drv.ms", StringComparison.OrdinalIgnoreCase)
               || System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath, @"^/:[a-z]:/", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

    /// <summary>
    /// 붙여넣은 주소를 실제 폴더 주소로 정리한다.
    /// - Teams 파일 링크(teams.microsoft.com/l/file/...?objectUrl=...) → objectUrl
    /// - SharePoint 문서 라이브러리 화면(…/AllItems.aspx?id=/sites/x/Shared Documents/폴더) → 폴더 주소
    /// </summary>
    public static string NormalizeMicrosoftUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return url;
        }

        var query = ParseQuery(uri.Query);
        var host = uri.Host.ToLowerInvariant();

        if (host is "teams.microsoft.com" or "teams.cloud.microsoft")
        {
            return query.TryGetValue("objectUrl", out var objectUrl) && !string.IsNullOrWhiteSpace(objectUrl)
                ? objectUrl
                : url.Trim();
        }

        if (host.EndsWith(".sharepoint.com")
            && uri.AbsolutePath.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase)
            && query.TryGetValue("id", out var serverRelative) && serverRelative.StartsWith('/'))
        {
            return $"https://{uri.Host}{serverRelative}";
        }

        return url.Trim();
    }

    /// <summary>
    /// Teams/SharePoint/OneDrive 주소에 해당하는 로컬 동기화 폴더를 찾는다. 없으면 null.
    /// </summary>
    public static string? ResolveMicrosoftUrl(string url, IEnumerable<SyncedFolder> folders)
    {
        var target = Canonical(NormalizeMicrosoftUrl(url));
        if (target is null)
        {
            return null;
        }

        // 가장 구체적인(긴) 동기화 루트부터 비교
        foreach (var folder in folders.Where(f => f.UrlNamespace is not null)
                                      .OrderByDescending(f => f.UrlNamespace!.Length))
        {
            var root = Canonical(folder.UrlNamespace!);
            if (root is null)
            {
                continue;
            }

            if (target.Equals(root, StringComparison.OrdinalIgnoreCase))
            {
                return folder.LocalPath;
            }

            if (target.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                var rest = target[(root.Length + 1)..].Replace('/', Path.DirectorySeparatorChar);
                return Path.Combine(folder.LocalPath, rest);
            }
        }

        return null;
    }

    /// <summary>"https://host/경로" 형태로 디코딩·정리 (쿼리 제거, 끝 '/' 제거).</summary>
    private static string? Canonical(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        var path = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
        return $"https://{uri.Host.ToLowerInvariant()}{path}";
    }

    // ---------------- 이 PC의 동기화 폴더 찾기 ----------------

    /// <summary>OneDrive 동기화 앱과 PC용 Google Drive가 이 PC에 만들어 둔 폴더들.</summary>
    public static List<SyncedFolder> DetectSyncedFolders()
    {
        var result = new List<SyncedFolder>();
        try
        {
            result.AddRange(DetectOneDriveLibraries());
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
        }

        var google = FindGoogleDriveRoot();
        if (google is not null)
        {
            result.Add(new SyncedFolder("Google Drive", google, null));
        }

        return result
            .Where(f => Directory.Exists(f.LocalPath))
            .GroupBy(f => f.LocalPath, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    /// <summary>
    /// OneDrive 동기화 앱 레지스트리:
    /// HKCU\Software\SyncEngines\Providers\OneDrive\&lt;id&gt; 의 MountPoint(로컬 폴더) / UrlNamespace(SharePoint 주소),
    /// HKCU\Software\Microsoft\OneDrive\Accounts\* 의 UserFolder(내 OneDrive).
    /// </summary>
    private static IEnumerable<SyncedFolder> DetectOneDriveLibraries()
    {
        using (var providers = Registry.CurrentUser.OpenSubKey(@"Software\SyncEngines\Providers\OneDrive"))
        {
            if (providers is not null)
            {
                foreach (var name in providers.GetSubKeyNames())
                {
                    using var key = providers.OpenSubKey(name);
                    var mount = key?.GetValue("MountPoint") as string;
                    var url = key?.GetValue("UrlNamespace") as string;
                    if (!string.IsNullOrWhiteSpace(mount))
                    {
                        yield return new SyncedFolder("OneDrive · " + Path.GetFileName(mount.TrimEnd('\\')), mount, url);
                    }
                }
            }
        }

        using var accounts = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts");
        if (accounts is null)
        {
            yield break;
        }

        foreach (var name in accounts.GetSubKeyNames())
        {
            using var account = accounts.OpenSubKey(name);
            var folder = account?.GetValue("UserFolder") as string;
            if (!string.IsNullOrWhiteSpace(folder))
            {
                yield return new SyncedFolder("OneDrive · " + Path.GetFileName(folder.TrimEnd('\\')), folder, null);
            }
        }
    }

    /// <summary>PC용 Google Drive가 연결한 드라이브(보통 G:) 안의 "내 드라이브" 폴더.</summary>
    public static string? FindGoogleDriveRoot()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                // 네트워크/CD 드라이브는 검사하지 않는다: 끊긴 네트워크 드라이브는 IsReady 확인만으로 수십 초 멈춘다.
                // (DriveType은 드라이브에 접근하지 않고 바로 알 수 있다. PC용 Google Drive는 로컬 드라이브로 붙는다.)
                if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
                {
                    continue;
                }

                if (!drive.IsReady)
                {
                    continue;
                }

                foreach (var myDrive in new[] { "내 드라이브", "My Drive" })
                {
                    var path = Path.Combine(drive.RootDirectory.FullName, myDrive);
                    if (Directory.Exists(path))
                    {
                        return path;
                    }
                }

                if (drive.VolumeLabel.Contains("Google Drive", StringComparison.OrdinalIgnoreCase))
                {
                    return drive.RootDirectory.FullName;
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return null;
    }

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
