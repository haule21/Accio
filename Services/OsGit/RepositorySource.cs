using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Accio.Services.OsGit;

/// <summary>
/// 사용자가 입력한 "Git 저장소 주소"를 해석한 결과.
/// 예) https://github.com/owner/repo
///     https://github.com/owner/repo.git
///     https://github.com/owner/repo/tree/main/Samples/QueryRoot   (브랜치 + 하위 폴더까지 지정)
///     https://gitlab.com/group/repo/-/tree/dev/queries
///     git@github.com:owner/repo.git
/// </summary>
public sealed record RepositorySource(string CloneUrl, string? Branch, string? SubPath, string LocalName)
{
    // GitHub: /owner/repo/tree/<branch>/<path...>  GitLab: /group/repo/-/tree/<branch>/<path...>
    private static readonly Regex TreeUrlRegex = new(
        @"^(?<base>https?://[^/]+/.+?)(?:\.git)?/(?:-/)?(?:tree|blob)/(?<branch>[^/]+)(?:/(?<path>.*))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// 입력 문자열을 해석한다. 해석할 수 없으면 null.
    /// </summary>
    public static RepositorySource? TryParse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var text = input.Trim().Trim('"').TrimEnd('/');

        string cloneUrl;
        string? branch = null;
        string? subPath = null;

        var tree = TreeUrlRegex.Match(text);
        if (tree.Success)
        {
            cloneUrl = tree.Groups["base"].Value;
            branch = Uri.UnescapeDataString(tree.Groups["branch"].Value);
            var path = tree.Groups["path"].Value;
            subPath = string.IsNullOrWhiteSpace(path) ? null : Uri.UnescapeDataString(path).Trim('/');
        }
        else if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                 || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                 || text.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase)
                 || Regex.IsMatch(text, @"^[\w.-]+@[\w.-]+:.+"))
        {
            cloneUrl = text;
        }
        else
        {
            return null;
        }

        if (!cloneUrl.EndsWith(".git", StringComparison.OrdinalIgnoreCase)
            && (cloneUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)))
        {
            // https 주소는 .git 없이도 clone 되지만, 통일해 둔다.
            cloneUrl += ".git";
        }

        var localName = BuildLocalName(cloneUrl);
        if (string.IsNullOrEmpty(localName))
        {
            return null;
        }

        return new RepositorySource(cloneUrl, branch, subPath, localName);
    }

    /// <summary>
    /// clone 대상 로컬 폴더 이름: "호스트_경로" 형태 (예: github.com_owner_repo).
    /// </summary>
    private static string BuildLocalName(string cloneUrl)
    {
        var s = Regex.Replace(cloneUrl, @"^(https?|ssh)://", string.Empty, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"^[^@/]+@", string.Empty); // 사용자 정보 제거 (git@, user:token@)
        s = Regex.Replace(s, @"\.git$", string.Empty, RegexOptions.IgnoreCase);

        var invalid = Path.GetInvalidFileNameChars().Concat(new[] { '/', ':', '\\' }).ToHashSet();
        var chars = s.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        return new string(chars).Trim('_', '.');
    }
}
