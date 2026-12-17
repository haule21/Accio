using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace Accio.Services.Core;

internal static class GitCredentialHelper
{
    private static readonly ConcurrentDictionary<string, string> Tokens = new(StringComparer.OrdinalIgnoreCase);

    public static string? GetCached(string host) => Tokens.TryGetValue(host, out var t) ? t : null;

    public static bool TryLoad(string host, bool interactive)
    {
        if (Tokens.ContainsKey(host))
        {
            return false;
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
            return false;
        }
    }
}
