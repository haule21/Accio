using System.Text.RegularExpressions;

namespace Accio.Services.Core;

public enum RepositoryHostKind
{
    GitHub,
    GitLab,
}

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

    private static readonly Regex TreeRegex = new(
        @"^(?<project>.+?)(?:/-)?/(?:tree|blob)/(?<branch>[^/]+)(?:/(?<path>.*))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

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
        var at = host.LastIndexOf('@');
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
            return null;
        }

        var kind = host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                   || host.Equals("www.github.com", StringComparison.OrdinalIgnoreCase)
            ? RepositoryHostKind.GitHub
            : RepositoryHostKind.GitLab;

        if (kind == RepositoryHostKind.GitHub)
        {
            host = "github.com";
        }

        return new RepositorySource(kind, host, project, branch, subPath);
    }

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

    public string RepositoryName => ProjectPath.Split('/').Last();
}
