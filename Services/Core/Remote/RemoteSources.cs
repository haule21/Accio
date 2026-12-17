using System.Collections.Concurrent;

namespace Accio.Services.Core;

/// <summary>원격 트리의 항목 하나. RelativePath는 루트 기준 '/' 구분 경로.</summary>
public sealed record RemoteEntry(string RelativePath, bool IsDirectory, string FullPath);

/// <summary>원격 루트를 읽은 결과.</summary>
public sealed record RemoteTree(string RootName, IReadOnlyList<RemoteEntry> Entries);

/// <summary>
/// 원격 소스(Git 저장소, Google Drive, OneDrive/SharePoint/Teams 등) 하나를 담당하는 공급자.
/// 폴더를 내려받지 않고 API로 구조/내용을 직접 읽는다.
/// </summary>
public interface IRemoteProvider
{
    /// <summary>사용자에게 보여줄 이름 (예: "Google Drive").</summary>
    string DisplayName { get; }

    /// <summary>이 공급자가 처리하는 주소(루트 주소 또는 트리 노드의 FullPath)인지.</summary>
    bool CanHandle(string url);

    RemoteTree ListTree(string rootUrl);

    byte[] ReadFile(string fullPath);
}

/// <summary>
/// 원격 공급자 레지스트리. 주소를 보고 알맞은 공급자를 고르고, 파일 내용 캐시와
/// (FullPath → 상대 경로) 매핑을 관리한다.
/// </summary>
public static class RemoteSources
{
    private static readonly ConcurrentDictionary<string, byte[]> ContentCache = new();
    private static readonly ConcurrentDictionary<string, string> RelativePaths = new();

    // 순서 중요: 구체적인 호스트를 가진 공급자 먼저, Git(임의 호스트)은 마지막.
    public static IReadOnlyList<IRemoteProvider> Providers { get; } = new IRemoteProvider[]
    {
        new GoogleDriveProvider(),
        new MicrosoftDriveProvider(),
        new GitRepositoryProvider(),
    };

    /// <summary>로컬/UNC 경로가 아니라 원격 주소 형태인지.</summary>
    public static bool IsRemote(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var text = path.Trim();
        return text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
               || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
               || RepositorySource.IsRemote(text);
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

    /// <summary>트리를 읽을 때 기록해 둔 상대 경로 (복사 시 주석 헤더용).</summary>
    public static string? TryGetRelativePath(string fullPath)
        => RelativePaths.TryGetValue(fullPath, out var rel) ? rel : null;

    public static void ClearCache()
    {
        ContentCache.Clear();
        GitRepositoryProvider.ClearBranchCache();
    }
}
