using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace Accio.Services.Core;

/// <summary>
/// 이 PC의 Git에 저장된 로그인 정보(Git 자격 증명 관리자)를 가져온다.
/// 비공개 저장소를 읽을 때 별도 토큰/API 키 없이, 평소 git이 쓰는 로그인을 그대로 사용한다.
/// 저장된 로그인이 없으면 (GUI 모드에서) Git 자격 증명 관리자가 자체 로그인 창을 띄운다.
/// </summary>
internal static class GitCredentialHelper
{
    private static readonly ConcurrentDictionary<string, string> Tokens = new(StringComparer.OrdinalIgnoreCase);

    public static string? GetCached(string host) => Tokens.TryGetValue(host, out var t) ? t : null;

    /// <summary>git credential fill 로 host의 비밀번호/토큰을 얻는다. 성공하면 true.</summary>
    public static bool TryLoad(string host, bool interactive)
    {
        if (Tokens.ContainsKey(host))
        {
            return false; // 이미 시도한 토큰으로도 실패한 경우
        }

        try
        {
            var psi = new ProcessStartInfo("git", "credential fill")
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
            if (!interactive)
            {
                psi.Environment["GCM_INTERACTIVE"] = "never";
            }

            using var process = Process.Start(psi);
            if (process is null)
            {
                return false;
            }

            process.StandardInput.Write($"protocol=https\nhost={host}\n\n");
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(180_000) || process.ExitCode != 0)
            {
                return false;
            }

            var password = output.Split('\n')
                .Select(l => l.TrimEnd('\r'))
                .FirstOrDefault(l => l.StartsWith("password=", StringComparison.Ordinal))?["password=".Length..];
            if (string.IsNullOrEmpty(password))
            {
                return false;
            }

            Tokens[host] = password;
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return false; // git 미설치 등
        }
    }
}
