using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Accio.Services.OsGit;

/// <summary>
/// System.Diagnostics.Process를 통해 OS에 설치된 git CLI를 비동기로 호출하는 서비스.
/// LibGit2Sharp 등 외부 Git 라이브러리는 사용하지 않는다.
/// </summary>
public class GitCliService
{
    /// <summary>
    /// 지정된 경로가 Git 작업 트리 내부인지 확인한다.
    /// </summary>
    public async Task<bool> IsInsideWorkTreeAsync(string path)
    {
        var workingDir = GetWorkingDirectory(path);
        if (workingDir is null)
        {
            return false;
        }

        var result = await RunGitAsync(workingDir, "rev-parse --is-inside-work-tree");
        return result.Success && result.StdOut.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// `git checkout -- <path>`를 실행하여 파일을 마지막 커밋 상태로 되돌린다.
    /// </summary>
    public async Task<(bool Success, string Message)> CheckoutFileAsync(string fullPath)
    {
        var workingDir = GetWorkingDirectory(fullPath);
        if (workingDir is null)
        {
            return (false, "유효하지 않은 경로입니다.");
        }

        var fileName = Path.GetFileName(fullPath);
        var dir = Path.GetDirectoryName(fullPath) ?? workingDir;

        var result = await RunGitAsync(dir, $"checkout -- \"{fileName}\"");
        if (!result.Success)
        {
            return (false, $"git checkout 실패: {result.StdErr}");
        }

        return (true, "Git 저장소의 최신 커밋 상태로 되돌렸습니다.");
    }

    /// <summary>
    /// 저장소를 pull하고, push가 true면 이어서 push한다.
    /// </summary>
    public async Task<(bool Success, string Message)> SyncAsync(string rootPath, bool push)
    {
        if (!Directory.Exists(rootPath))
        {
            return (false, "루트 경로가 존재하지 않습니다.");
        }

        var pullResult = await RunGitAsync(rootPath, "pull");
        if (!pullResult.Success)
        {
            return (false, $"git pull 실패: {pullResult.StdErr}");
        }

        if (!push)
        {
            return (true, $"git pull 완료.\n{pullResult.StdOut}");
        }

        var pushResult = await RunGitAsync(rootPath, "push");
        if (!pushResult.Success)
        {
            return (false, $"git pull은 성공했지만 push 실패: {pushResult.StdErr}");
        }

        return (true, $"git pull/push 완료.\n{pullResult.StdOut}\n{pushResult.StdOut}");
    }

    private static string? GetWorkingDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return Directory.Exists(path) ? path : Path.GetDirectoryName(path);
    }

    private static async Task<(bool Success, string StdOut, string StdErr)> RunGitAsync(string workingDirectory, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            using var process = new Process { StartInfo = psi };
            process.Start();

            var stdOutTask = process.StandardOutput.ReadToEndAsync();
            var stdErrTask = process.StandardError.ReadToEndAsync();

            await process.WaitForExitAsync();

            var stdOut = await stdOutTask;
            var stdErr = await stdErrTask;

            return (process.ExitCode == 0, stdOut, stdErr);
        }
        catch (Exception ex)
        {
            return (false, string.Empty, ex.Message);
        }
    }
}
