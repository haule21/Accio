using System;
using System.IO;
using System.Threading.Tasks;

namespace Accio.Services.OsGit;

public class RevertService
{
    public async Task EnsureBackupAsync(string fullPath)
    {
        if (!File.Exists(fullPath))
        {
            return;
        }

        var backupPath = GetBackupPath(fullPath);
        if (File.Exists(backupPath))
        {
            return;
        }

        var backupDir = Path.GetDirectoryName(backupPath);
        if (!string.IsNullOrEmpty(backupDir))
        {
            Directory.CreateDirectory(backupDir);
        }

        using var source = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var destination = new FileStream(backupPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await source.CopyToAsync(destination);
    }

    public async Task<(bool Success, string Message)> RestoreFromBackupAsync(string fullPath)
    {
        var backupPath = GetBackupPath(fullPath);
        if (!File.Exists(backupPath))
        {
            return (false, "백업된 원본 파일이 없어 되돌릴 수 없습니다.");
        }

        try
        {
            var targetDir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            using (var source = new FileStream(backupPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var destination = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await source.CopyToAsync(destination);
            }

            return (true, "백업 파일로부터 복원했습니다.");
        }
        catch (Exception ex)
        {
            return (false, $"백업 복원 실패: {ex.Message}");
        }
    }

    public static string GetBackupsRoot()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "Accio", "backups");
    }

    private static string GetBackupPath(string fullPath)
    {
        var full = Path.GetFullPath(fullPath);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var withoutRoot = full.Substring(root.Length);
        var driveLetter = root.TrimEnd('\\', '/').TrimEnd(':');

        if (string.IsNullOrEmpty(driveLetter))
        {
            driveLetter = "_";
        }

        return Path.Combine(GetBackupsRoot(), driveLetter, withoutRoot);
    }
}
