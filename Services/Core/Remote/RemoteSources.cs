using System.Collections.Concurrent;

namespace Accio.Services.Core;

/// <summary>원격 트리의 항목 하나. RelativePath는 루트 기준 '/' 구분 경로.</summary>
public sealed record RemoteEntry(string RelativePath, bool IsDirectory, string FullPath);

/// <summary>원격 루트를 읽은 결과.</summary>
public sealed record RemoteTree(string RootName, IReadOnlyList<RemoteEntry> Entries);

/// <summary>
/// 원격 소스(Git 저장소) 하나를 담당하는 공급자.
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

    // 클라우드 드라이브(Teams/SharePoint/OneDrive/Google Drive) 주소는 원격으로 읽지 않고
    // CloudLinks가 이 PC에 동기화된 로컬 폴더로 바꿔서 연다.
    public static IReadOnlyList<IRemoteProvider> Providers { get; } = new IRemoteProvider[]
    {
        new GitRepositoryProvider(),
    };

    /// <summary>
    /// 로그인 창(Git 자격 증명 관리자)을 띄워도 되는지. GUI 모드에서만 true, MCP 모드는 저장된 로그인만 사용.
    /// </summary>
    public static bool AllowInteractive { get; set; }

    /// <summary>API로 직접 읽는 원격 주소(Git 저장소)인지. 로컬/UNC 경로와 클라우드 드라이브 주소는 false.</summary>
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

    /// <summary>트리를 읽을 때 기록해 둔 상대 경로 (복사 시 주석 헤더용).</summary>
    public static string? TryGetRelativePath(string fullPath)
        => RelativePaths.TryGetValue(fullPath, out var rel) ? rel : null;

    public static void ClearCache()
    {
        ContentCache.Clear();
        GitRepositoryProvider.ClearBranchCache();
    }
}
