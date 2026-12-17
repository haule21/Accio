using System.Collections.Generic;
using System.Threading.Tasks;

namespace Accio.Services.OsGit;

public interface IQueryActionService
{
    string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath, bool withSeparators = true);

    void CopyToClipboard(string text);

    Task<(bool Success, string Message)> RevertFileAsync(string fullPath);

    Task<(bool Success, string Message)> SyncGitAsync(string rootPath, bool push = false);
}
