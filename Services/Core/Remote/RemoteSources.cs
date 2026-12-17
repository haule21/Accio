using System.Collections.Concurrent;

namespace Accio.Services.Core;

public sealed record RemoteEntry(string RelativePath, bool IsDirectory, string FullPath);

public sealed record RemoteTree(string RootName, IReadOnlyList<RemoteEntry> Entries);

public interface IRemoteProvider
{
    string DisplayName { get; }

    bool CanHandle(string url);

    RemoteTree ListTree(string rootUrl);

    byte[] ReadFile(string fullPath);
}

public static class RemoteSources
{
    private static readonly ConcurrentDictionary<string, byte[]> ContentCache = new();
    private static readonly ConcurrentDictionary<string, string> RelativePaths = new();

    public static IReadOnlyList<IRemoteProvider> Providers { get; } = new IRemoteProvider[]
    {
        new GitRepositoryProvider(),
    };

    public static bool AllowInteractive { get; set; }

    public static bool IsRemote(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || CloudLinks.GetKind(path) != CloudLinkKind.None)
        {
            return false;
        }

        return RepositorySource.IsRemote(path.Trim());
    }

    public static IRemoteProvider? FindProvider(string? url)
        => string.IsNullOrWhiteSpace(url) ? null : Providers.FirstOrDefault(p => p.CanHandle(url.Trim()));

    public static RemoteTree ListTree(string rootUrl)
    {
        var provider = FindProvider(rootUrl)
                       ?? throw new InvalidOperationException($"지원하지 않는 주소입니다: {rootUrl}");
        var tree = provider.ListTree(rootUrl.Trim());
        foreach (var e in tree.Entries)
        {
            RelativePaths[e.FullPath] = e.RelativePath;
        }
        return tree;
    }

    public static byte[] ReadFile(string fullPath)
    {
        if (ContentCache.TryGetValue(fullPath, out var cached))
        {
            return cached;
        }

        var provider = FindProvider(fullPath)
                       ?? throw new InvalidOperationException($"지원하지 않는 주소입니다: {fullPath}");
        var bytes = provider.ReadFile(fullPath);
        ContentCache[fullPath] = bytes;
        return bytes;
    }

    public static string? TryGetRelativePath(string fullPath)
        => RelativePaths.TryGetValue(fullPath, out var rel) ? rel : null;

    public static void ClearCache()
    {
        ContentCache.Clear();
        GitRepositoryProvider.ClearBranchCache();
    }
}
