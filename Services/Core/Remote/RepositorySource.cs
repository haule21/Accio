using System.Text.RegularExpressions;

namespace Accio.Services.Core;

public enum RepositoryHostKind
{
    GitHub,
    GitLab,
}

/// <summary>
/// 원격 Git 저장소 주소를 해석한 결과. clone 없이 호스트 API로 폴더 구조/파일을 직접 읽을 때 쓴다.
/// 지원 형식:
///   https://github.com/owner/repo
///   https://github.com/owner/repo/tree/main/Samples/QueryRoot      (브라우저 주소창 주소 그대로)
///   https://gitlab.com/group/sub/repo/-/tree/dev/queries
///   git@github.com:owner/repo.git
/// </summary>
public sealed record RepositorySource(
    RepositoryHostKind Kind,
    string Host,
    string ProjectPath,
    string? Branch,
    string? SubPath)
{
    private static readonly Regex HttpRegex = new(
        @"^https?://(?<host>[^/]+)/(?<rest>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SshRegex = new(
        @"^(?:ssh://)?[\w.-]+@(?<host>[\w.-]+)[:/](?<rest>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // .../tree/<branch>/<path>  또는 GitLab의 .../-/tree/<branch>/<path>  (blob = 파일 주소)
    private static readonly Regex TreeRegex = new(
        @"^(?<project>.+?)(?:/-)?/(?:tree|blob)/(?<branch>[^/]+)(?:/(?<path>.*))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>로컬/UNC 경로가 아니라 원격 저장소 주소 형태인지.</summary>
    public static bool IsRemote(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var text = path.Trim();
        return HttpRegex.IsMatch(text) || SshRegex.IsMatch(text);
    }

    public static RepositorySource? TryParse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var text = input.Trim().Trim('"').TrimEnd('/');
        var m = HttpRegex.Match(text);
        if (!m.Success)
        {
            m = SshRegex.Match(text);
        }
        if (!m.Success)
        {
            return null;
        }

        var host = m.Groups["host"].Value;
        var at = host.LastIndexOf('@'); // https://user:token@host 형태의 사용자 정보 제거
        if (at >= 0)
        {
            host = host[(at + 1)..];
        }

        var rest = m.Groups["rest"].Value.Split('?', '#')[0].TrimEnd('/');
        string project = rest;
        string? branch = null;
        string? subPath = null;

        var tree = TreeRegex.Match(rest);
        if (tree.Success)
        {
            project = tree.Groups["project"].Value;
            branch = Uri.UnescapeDataString(tree.Groups["branch"].Value);
            var p = Uri.UnescapeDataString(tree.Groups["path"].Value).Trim('/');
            subPath = p.Length == 0 ? null : p;
        }

        if (project.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            project = project[..^4];
        }

        project = Uri.UnescapeDataString(project).Trim('/');
        if (project.Split('/').Length < 2)
        {
            return null; // 최소 owner/repo 필요
        }

        var kind = host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                   || host.Equals("www.github.com", StringComparison.OrdinalIgnoreCase)
            ? RepositoryHostKind.GitHub
            : RepositoryHostKind.GitLab; // github.com 이외는 GitLab(사내 GitLab 포함) API로 읽는다.

        if (kind == RepositoryHostKind.GitHub)
        {
            host = "github.com";
        }

        return new RepositorySource(kind, host, project, branch, subPath);
    }

    /// <summary>브랜치와 저장소 내 경로를 붙인 웹 주소 (트리 노드의 FullPath로 쓰인다).</summary>
    public string BuildWebUrl(string branch, string repoPath)
    {
        var sep = Kind == RepositoryHostKind.GitLab ? "/-/tree/" : "/tree/";
        var url = $"https://{Host}/{ProjectPath}{sep}{Uri.EscapeDataString(branch)}";
        if (!string.IsNullOrEmpty(repoPath))
        {
            url += "/" + string.Join('/', repoPath.Split('/').Select(Uri.EscapeDataString));
        }
        return url;
    }

    /// <summary>저장소 이름 (owner/repo 의 repo).</summary>
    public string RepositoryName => ProjectPath.Split('/').Last();
}
