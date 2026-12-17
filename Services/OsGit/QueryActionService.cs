using System.Collections.Generic;
using System.Threading.Tasks;

namespace Accio.Services.OsGit;

/// <summary>
/// IQueryActionService의 구현체. 내부적으로 ClipboardService/GitCliService/RevertService를 조합하여
/// Worker 2/4가 소비할 통합 액션 API를 제공한다.
/// </summary>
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

    public string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath)
        => _clipboardService.BuildCombinedQuery(fullPaths, rootPath);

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
