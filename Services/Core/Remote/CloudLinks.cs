using Microsoft.Win32;

namespace Accio.Services.Core;

public enum CloudLinkKind
{
    None,
    Microsoft,
    GoogleDrive,
}

public sealed record SyncedFolder(string DisplayName, string LocalPath, string? UrlNamespace);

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

    public static bool IsOpaqueShareLink(string url)
        => Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
           && (uri.Host.Equals("1drv.ms", StringComparison.OrdinalIgnoreCase)
               || System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath, @"^/:[a-z]:/", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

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

    public static string? ResolveMicrosoftUrl(string url, IEnumerable<SyncedFolder> folders)
    {
        var target = Canonical(NormalizeMicrosoftUrl(url));
        if (target is null)
        {
            return null;
        }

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

    private static string? Canonical(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        var path = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
        return $"https://{uri.Host.ToLowerInvariant()}{path}";
    }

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

    public static string? FindGoogleDriveRoot()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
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
