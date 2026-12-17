using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Accio.Services.Core;

/// <summary>
/// clone 없이 GitHub / GitLab REST API로 원격 저장소의 폴더 구조와 파일 내용을 직접 읽는다 (git 설치 불필요).
/// 비공개 저장소는 이 PC의 Git 로그인(Git 자격 증명 관리자)을 그대로 쓴다. 별도 API 키가 필요 없다.
/// (환경변수 GITHUB_TOKEN / GH_TOKEN / GITLAB_TOKEN 이 있으면 그것을 우선 사용)
/// </summary>
public sealed class GitRepositoryProvider : IRemoteProvider
{
    private static readonly ConcurrentDictionary<string, string> DefaultBranchCache = new();

    public string DisplayName => "Git 저장소";

    public static void ClearBranchCache() => DefaultBranchCache.Clear();

    public bool CanHandle(string url) => RepositorySource.TryParse(url) is not null;

    public RemoteTree ListTree(string rootUrl)
    {
        var source = RepositorySource.TryParse(rootUrl)
                     ?? throw new InvalidOperationException($"저장소 주소를 해석할 수 없습니다: {rootUrl}");

        var branch = source.Branch ?? GetDefaultBranch(source);
        var all = source.Kind == RepositoryHostKind.GitHub
            ? ListGitHubTree(source, branch)
            : ListGitLabTree(source, branch);

        var prefix = string.IsNullOrEmpty(source.SubPath) ? string.Empty : source.SubPath + "/";
        if (prefix.Length > 0 && !all.Any(e => e.IsDirectory && e.Path == source.SubPath))
        {
            throw new InvalidOperationException($"저장소({branch} 브랜치)에 '{source.SubPath}' 폴더가 없습니다.");
        }

        var entries = all
            .Where(e => e.Path.Length > prefix.Length && e.Path.StartsWith(prefix, StringComparison.Ordinal))
            .Select(e => new RemoteEntry(e.Path[prefix.Length..], e.IsDirectory, source.BuildWebUrl(branch, e.Path)))
            .ToList();

        var rootName = source.SubPath?.Split('/').Last() ?? source.RepositoryName;
        return new RemoteTree(rootName, entries);
    }

    public byte[] ReadFile(string fullPath)
    {
        var source = RepositorySource.TryParse(fullPath)
                     ?? throw new InvalidOperationException($"원격 파일 주소를 해석할 수 없습니다: {fullPath}");
        if (source.Branch is null || source.SubPath is null)
        {
            throw new InvalidOperationException($"원격 파일 주소에 브랜치/경로가 없습니다: {fullPath}");
        }

        var escapedPath = string.Join('/', source.SubPath.Split('/').Select(Uri.EscapeDataString));
        string url = source.Kind == RepositoryHostKind.GitHub
            ? $"https://raw.githubusercontent.com/{source.ProjectPath}/{Uri.EscapeDataString(source.Branch)}/{escapedPath}"
            : $"{GitLabApi(source)}/repository/files/{Uri.EscapeDataString(source.SubPath)}/raw?ref={Uri.EscapeDataString(source.Branch)}";

        using var response = Send(source, url);
        return RemoteHttp.ReadBytes(response);
    }

    private sealed record GitEntry(string Path, bool IsDirectory);

    // ---------------- GitHub ----------------

    private static List<GitEntry> ListGitHubTree(RepositorySource source, string branch)
    {
        var url = $"https://api.github.com/repos/{source.ProjectPath}/git/trees/{Uri.EscapeDataString(branch)}?recursive=1";
        using var doc = GetJson(source, url);

        var result = new List<GitEntry>();
        foreach (var item in doc.RootElement.GetProperty("tree").EnumerateArray())
        {
            var path = item.GetProperty("path").GetString();
            var type = item.GetProperty("type").GetString();
            if (path is null || (type != "tree" && type != "blob"))
            {
                continue; // submodule(commit) 등은 제외
            }
            result.Add(new GitEntry(path, type == "tree"));
        }
        return result;
    }

    // ---------------- GitLab ----------------

    private static string GitLabApi(RepositorySource source)
        => $"https://{source.Host}/api/v4/projects/{Uri.EscapeDataString(source.ProjectPath)}";

    private static List<GitEntry> ListGitLabTree(RepositorySource source, string branch)
    {
        var result = new List<GitEntry>();
        var pathQuery = string.IsNullOrEmpty(source.SubPath) ? string.Empty : "&path=" + Uri.EscapeDataString(source.SubPath);
        var page = "1";
        while (!string.IsNullOrEmpty(page))
        {
            var url = $"{GitLabApi(source)}/repository/tree?recursive=true&per_page=100&ref={Uri.EscapeDataString(branch)}{pathQuery}&page={page}";
            using var response = Send(source, url);
            page = response.Headers.TryGetValues("X-Next-Page", out var next) ? next.FirstOrDefault() : null;

            using var doc = System.Text.Json.JsonDocument.Parse(RemoteHttp.ReadBytes(response));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var path = item.GetProperty("path").GetString();
                var type = item.GetProperty("type").GetString();
                if (path is null || (type != "tree" && type != "blob"))
                {
                    continue;
                }
                result.Add(new GitEntry(path, type == "tree"));
            }
        }

        // GitLab의 path 필터 결과에는 하위 폴더 자신이 없으므로 존재 확인용으로 추가한다.
        if (!string.IsNullOrEmpty(source.SubPath) && result.Count > 0)
        {
            result.Add(new GitEntry(source.SubPath, true));
        }
        return result;
    }

    // ---------------- 공통 ----------------

    private static string GetDefaultBranch(RepositorySource source)
    {
        var key = source.Host + "/" + source.ProjectPath;
        if (DefaultBranchCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var url = source.Kind == RepositoryHostKind.GitHub
            ? $"https://api.github.com/repos/{source.ProjectPath}"
            : GitLabApi(source);
        using var doc = GetJson(source, url);
        var branch = doc.RootElement.GetProperty("default_branch").GetString()
                     ?? throw new InvalidOperationException("저장소의 기본 브랜치를 알 수 없습니다.");
        DefaultBranchCache[key] = branch;
        return branch;
    }

    private static System.Text.Json.JsonDocument GetJson(RepositorySource source, string url)
    {
        using var response = Send(source, url);
        return System.Text.Json.JsonDocument.Parse(RemoteHttp.ReadBytes(response));
    }

    /// <summary>
    /// 먼저 (공개 저장소처럼) 그대로 요청하고, 401/403/404면 이 PC의 Git 로그인 정보를 가져와 한 번 더 시도한다.
    /// (GitHub는 권한 없는 비공개 저장소에 404를 돌려준다)
    /// </summary>
    private static HttpResponseMessage Send(RepositorySource source, string url)
    {
        try
        {
            return RemoteHttp.Send(url, source.Host, r => AddToken(source, r), s => Describe(source, s));
        }
        catch (RemoteHttpException ex) when (
            ex.Status is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            && EnvToken(source) is null
            && GitCredentialHelper.TryLoad(source.Host, RemoteSources.AllowInteractive))
        {
            return RemoteHttp.Send(url, source.Host, r => AddToken(source, r), s => Describe(source, s));
        }
    }

    private static string? EnvToken(RepositorySource source)
    {
        var token = source.Kind == RepositoryHostKind.GitHub
            ? Environment.GetEnvironmentVariable("GITHUB_TOKEN") ?? Environment.GetEnvironmentVariable("GH_TOKEN")
            : Environment.GetEnvironmentVariable("GITLAB_TOKEN");
        return string.IsNullOrWhiteSpace(token) ? null : token;
    }

    private static void AddToken(RepositorySource source, HttpRequestMessage request)
    {
        var token = EnvToken(source) ?? GitCredentialHelper.GetCached(source.Host);
        if (token is not null)
        {
            // GitHub / GitLab 모두 Bearer 토큰(OAuth·개인 액세스 토큰)을 받는다.
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    private static string? Describe(RepositorySource source, HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound or HttpStatusCode.Unauthorized =>
            "저장소를 찾을 수 없거나 접근 권한이 없습니다. 주소를 확인해 주세요.\n" +
            "비공개 저장소라면 이 PC의 Git에 로그인되어 있어야 합니다 (Git for Windows 설치 후 다시 시도하면 로그인 창이 뜹니다).",
        HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests =>
            $"{source.Host} 요청이 잠시 제한되었습니다. 잠시 후 다시 시도해 주세요.",
        _ => null,
    };
}
