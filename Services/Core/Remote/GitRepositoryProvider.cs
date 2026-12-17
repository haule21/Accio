using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Accio.Services.Core;

/// <summary>
/// clone 없이 GitHub / GitLab REST API로 원격 저장소의 폴더 구조와 파일 내용을 직접 읽는다 (git 설치 불필요).
/// 비공개 저장소는 환경변수 GITHUB_TOKEN(또는 GH_TOKEN) / GITLAB_TOKEN 을 사용한다.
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

        return RemoteHttp.GetBytes(url, source.Host, configure: r => AddToken(source, r), describeError: s => Describe(source, s));
    }

    private sealed record GitEntry(string Path, bool IsDirectory);

    // ---------------- GitHub ----------------

    private static List<GitEntry> ListGitHubTree(RepositorySource source, string branch)
    {
        var url = $"https://api.github.com/repos/{source.ProjectPath}/git/trees/{Uri.EscapeDataString(branch)}?recursive=1";
        using var doc = RemoteHttp.GetJson(url, source.Host, configure: r => AddToken(source, r), describeError: s => Describe(source, s));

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
            using var response = RemoteHttp.Send(url, source.Host, configure: r => AddToken(source, r), describeError: s => Describe(source, s));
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
        using var doc = RemoteHttp.GetJson(url, source.Host, configure: r => AddToken(source, r), describeError: s => Describe(source, s));
        var branch = doc.RootElement.GetProperty("default_branch").GetString()
                     ?? throw new InvalidOperationException("저장소의 기본 브랜치를 알 수 없습니다.");
        DefaultBranchCache[key] = branch;
        return branch;
    }

    private static void AddToken(RepositorySource source, HttpRequestMessage request)
    {
        if (source.Kind == RepositoryHostKind.GitHub)
        {
            var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN") ?? Environment.GetEnvironmentVariable("GH_TOKEN");
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }
        else
        {
            var token = Environment.GetEnvironmentVariable("GITLAB_TOKEN");
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Add("PRIVATE-TOKEN", token);
            }
        }
    }

    private static string? Describe(RepositorySource source, HttpStatusCode status)
    {
        var tokenVar = source.Kind == RepositoryHostKind.GitHub ? "GITHUB_TOKEN" : "GITLAB_TOKEN";
        return status switch
        {
            HttpStatusCode.NotFound =>
                $"저장소/브랜치/경로를 찾을 수 없습니다. 주소를 확인해 주세요. (비공개 저장소라면 환경변수 {tokenVar} 필요)",
            HttpStatusCode.Unauthorized => $"인증이 필요합니다. 환경변수 {tokenVar}를 설정해 주세요.",
            HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests =>
                $"{source.Host} 요청이 거부되었습니다(요청 한도 초과 가능). 잠시 후 다시 시도하거나 환경변수 {tokenVar}를 설정해 주세요.",
            _ => null,
        };
    }
}
