using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    /// <summary>
    /// 원격 저장소를 <paramref name="targetDir"/>에 clone한다. 이미 clone되어 있으면 (브랜치 전환 후) pull만 한다.
    /// </summary>
    public async Task<(bool Success, string Message)> CloneOrUpdateAsync(string cloneUrl, string? branch, string targetDir)
    {
        if (Directory.Exists(Path.Combine(targetDir, ".git")))
        {
            if (!string.IsNullOrEmpty(branch))
            {
                await RunGitArgsAsync(targetDir, "fetch", "origin");
                var checkout = await RunGitArgsAsync(targetDir, "checkout", branch);
                if (!checkout.Success)
                {
                    return (false, $"브랜치 전환 실패({branch}): {checkout.StdErr.Trim()}");
                }
            }

            var pull = await RunGitArgsAsync(targetDir, "pull", "--ff-only");
            return pull.Success
                ? (true, "저장소를 최신 상태로 갱신했습니다.")
                : (true, $"이미 받아둔 저장소를 사용합니다. (pull 실패: {pull.StdErr.Trim()})");
        }

        if (Directory.Exists(targetDir) && Directory.EnumerateFileSystemEntries(targetDir).Any())
        {
            return (false, $"대상 폴더가 비어있지 않습니다: {targetDir}");
        }

        var parent = Path.GetDirectoryName(targetDir)!;
        Directory.CreateDirectory(parent);

        var args = new List<string> { "clone" };
        if (!string.IsNullOrEmpty(branch))
        {
            args.Add("--branch");
            args.Add(branch);
        }
        args.Add(cloneUrl);
        args.Add(targetDir);

        var clone = await RunGitArgsAsync(parent, args.ToArray());
        if (!clone.Success)
        {
            var err = clone.StdErr.Trim();
            if (string.IsNullOrEmpty(err))
            {
                err = "git 실행에 실패했습니다. Git이 설치되어 있는지 확인해 주세요.";
            }
            return (false, $"git clone 실패: {err}");
        }

        return (true, "저장소를 받아왔습니다.");
    }

    private static string? GetWorkingDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return Directory.Exists(path) ? path : Path.GetDirectoryName(path);
    }

    private static Task<(bool Success, string StdOut, string StdErr)> RunGitAsync(string workingDirectory, string arguments)
    {
        var psi = new ProcessStartInfo { FileName = "git", Arguments = arguments };
        return RunGitAsync(workingDirectory, psi);
    }

    /// <summary>인자를 개별 전달(공백/따옴표가 섞인 URL·경로도 안전)하는 버전.</summary>
    private static Task<(bool Success, string StdOut, string StdErr)> RunGitArgsAsync(string workingDirectory, params string[] arguments)
    {
        var psi = new ProcessStartInfo { FileName = "git" };
        foreach (var a in arguments)
        {
            psi.ArgumentList.Add(a);
        }
        // 창 없는 프로세스에서 터미널 로그인 프롬프트를 기다리며 멈추지 않도록 한다.
        // (Git Credential Manager가 설치돼 있으면 비공개 저장소는 로그인 창이 따로 뜬다.)
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
        return RunGitAsync(workingDirectory, psi);
    }

    private static async Task<(bool Success, string StdOut, string StdErr)> RunGitAsync(string workingDirectory, ProcessStartInfo psi)
    {
        try
        {
            psi.WorkingDirectory = workingDirectory;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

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
