using System.Collections.Generic;
using System.Threading.Tasks;

namespace Accio.Services.OsGit;

public class QueryActionService : IQueryActionService
{
    private readonly ClipboardService _clipboardService;
    private readonly GitCliService _gitCliService;
    private readonly RevertService _revertService;

    public QueryActionService()
        : this(new ClipboardService(), new GitCliService(), new RevertService())
    {
    }

    public QueryActionService(ClipboardService clipboardService, GitCliService gitCliService, RevertService revertService)
    {
        _clipboardService = clipboardService;
        _gitCliService = gitCliService;
        _revertService = revertService;
    }

    public string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath, bool withSeparators = true)
        => _clipboardService.BuildCombinedQuery(fullPaths, rootPath, withSeparators);

    public void CopyToClipboard(string text)
        => _clipboardService.CopyToClipboard(text);

    public async Task<(bool Success, string Message)> RevertFileAsync(string fullPath)
    {
        var insideGit = await _gitCliService.IsInsideWorkTreeAsync(fullPath);
        if (insideGit)
        {
            return await _gitCliService.CheckoutFileAsync(fullPath);
        }

        return await _revertService.RestoreFromBackupAsync(fullPath);
    }

    public async Task<(bool Success, string Message)> SyncGitAsync(string rootPath, bool push = false)
        => await _gitCliService.SyncAsync(rootPath, push);
}
