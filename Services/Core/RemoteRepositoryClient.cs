using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Accio.Services.Core;

/// <summary>
/// clone 없이 GitHub / GitLab REST API로 원격 저장소의 폴더 구조와 파일 내용을 직접 읽는다.
/// (git 설치 불필요). 비공개 저장소는 환경변수 GITHUB_TOKEN(또는 GH_TOKEN) / GITLAB_TOKEN 을 사용한다.
/// 파일 내용은 처음 읽을 때 받아 메모리에 캐시하며, <see cref="ClearCache"/>로 비운다(🔄 다시 읽기).
/// </summary>
public static class RemoteRepositoryClient
{
    private static readonly HttpClient Http = CreateHttpClient();
    private static readonly ConcurrentDictionary<string, byte[]> ContentCache = new();
    private static readonly ConcurrentDictionary<string, string> DefaultBranchCache = new();

    public sealed record Entry(string Path, bool IsDirectory);

    public static void ClearCache()
    {
        ContentCache.Clear();
        DefaultBranchCache.Clear();
    }

    /// <summary>
    /// 저장소 전체 트리(저장소 루트 기준 경로)를 읽는다. 브랜치를 지정하지 않았으면 기본 브랜치를 쓴다.
    /// </summary>
    public static (string Branch, List<Entry> Entries) ListTree(RepositorySource source)
    {
        var branch = source.Branch ?? GetDefaultBranch(source);
        var entries = source.Kind == RepositoryHostKind.GitHub
            ? ListGitHubTree(source, branch)
            : ListGitLabTree(source, branch);
        return (branch, entries);
    }

    /// <summary>
    /// 트리 노드의 FullPath(= <see cref="RepositorySource.BuildWebUrl"/> 주소)로 파일 내용을 읽는다.
    /// </summary>
    public static byte[] ReadFile(string fileUrl)
    {
        if (ContentCache.TryGetValue(fileUrl, out var cached))
        {
            return cached;
        }

        var source = RepositorySource.TryParse(fileUrl)
                     ?? throw new InvalidOperationException($"원격 파일 주소를 해석할 수 없습니다: {fileUrl}");
        if (source.Branch is null || source.SubPath is null)
        {
            throw new InvalidOperationException($"원격 파일 주소에 브랜치/경로가 없습니다: {fileUrl}");
        }

        var escapedPath = string.Join('/', source.SubPath.Split('/').Select(Uri.EscapeDataString));
        string url = source.Kind == RepositoryHostKind.GitHub
            ? $"https://raw.githubusercontent.com/{source.ProjectPath}/{Uri.EscapeDataString(source.Branch)}/{escapedPath}"
            : $"{GitLabApi(source)}/repository/files/{Uri.EscapeDataString(source.SubPath)}/raw?ref={Uri.EscapeDataString(source.Branch)}";

        using var response = Send(source, url);
        var bytes = ReadBytes(response);
        ContentCache[fileUrl] = bytes;
        return bytes;
    }

    // ---------------- GitHub ----------------

    private static List<Entry> ListGitHubTree(RepositorySource source, string branch)
    {
        var url = $"https://api.github.com/repos/{source.ProjectPath}/git/trees/{Uri.EscapeDataString(branch)}?recursive=1";
        using var doc = GetJson(source, url);

        var result = new List<Entry>();
        foreach (var item in doc.RootElement.GetProperty("tree").EnumerateArray())
        {
            var path = item.GetProperty("path").GetString();
            var type = item.GetProperty("type").GetString();
            if (path is null || (type != "tree" && type != "blob"))
            {
                continue; // submodule(commit) 등은 제외
            }
            result.Add(new Entry(path, type == "tree"));
        }
        return result;
    }

    // ---------------- GitLab ----------------

    private static string GitLabApi(RepositorySource source)
        => $"https://{source.Host}/api/v4/projects/{Uri.EscapeDataString(source.ProjectPath)}";

    private static List<Entry> ListGitLabTree(RepositorySource source, string branch)
    {
        var result = new List<Entry>();
        var pathQuery = string.IsNullOrEmpty(source.SubPath) ? string.Empty : "&path=" + Uri.EscapeDataString(source.SubPath);
        var page = "1";
        while (!string.IsNullOrEmpty(page))
        {
            var url = $"{GitLabApi(source)}/repository/tree?recursive=true&per_page=100&ref={Uri.EscapeDataString(branch)}{pathQuery}&page={page}";
            using var response = Send(source, url);
            page = response.Headers.TryGetValues("X-Next-Page", out var next) ? next.FirstOrDefault() : null;

            using var doc = JsonDocument.Parse(ReadBytes(response));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var path = item.GetProperty("path").GetString();
                var type = item.GetProperty("type").GetString();
                if (path is null || (type != "tree" && type != "blob"))
                {
                    continue;
                }
                result.Add(new Entry(path, type == "tree"));
            }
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

    private static JsonDocument GetJson(RepositorySource source, string url)
    {
        using var response = Send(source, url);
        return JsonDocument.Parse(ReadBytes(response));
    }

    private static HttpResponseMessage Send(RepositorySource source, string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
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

        HttpResponseMessage response;
        try
        {
            response = Http.Send(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new InvalidOperationException($"{source.Host}에 연결할 수 없습니다: {ex.Message}", ex);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var status = response.StatusCode;
        response.Dispose();
        var tokenVar = source.Kind == RepositoryHostKind.GitHub ? "GITHUB_TOKEN" : "GITLAB_TOKEN";
        throw new InvalidOperationException(status switch
        {
            HttpStatusCode.NotFound =>
                $"저장소/브랜치/경로를 찾을 수 없습니다. 주소를 확인해 주세요. (비공개 저장소라면 환경변수 {tokenVar} 필요)",
            HttpStatusCode.Unauthorized => $"인증이 필요합니다. 환경변수 {tokenVar}를 설정해 주세요.",
            HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests =>
                $"{source.Host} 요청이 거부되었습니다(요청 한도 초과 가능). 잠시 후 다시 시도하거나 환경변수 {tokenVar}를 설정해 주세요.",
            _ => $"{source.Host} 요청 실패: HTTP {(int)status}",
        });
    }

    private static byte[] ReadBytes(HttpResponseMessage response)
    {
        using var stream = response.Content.ReadAsStream();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Accio");
        return client;
    }
}
