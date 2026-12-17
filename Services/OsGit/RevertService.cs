using System;
using System.IO;
using System.Threading.Tasks;

namespace Accio.Services.OsGit;

/// <summary>
/// Git 저장소 밖에 있는 파일을 위한 백업/복원 서비스.
/// 최초 수정 직전 상태를 %AppData%\Accio\backups 에 보관해두고, 되돌리기 요청 시 이를 이용해 복원한다.
/// </summary>
public class RevertService
{
    /// <summary>
    /// 아직 백업이 없는 경우, 파일의 현재 상태를 "수정 직전 원본"으로 백업한다.
    /// 파일 변경을 감지하는 쪽(Worker 1/2의 FileSystemWatcher 등)에서 수정 직전에 호출하는 것을 전제로 한다.
    /// </summary>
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

    /// <summary>
    /// 백업 파일로부터 원본 파일을 복원한다. 백업이 없으면 실패를 반환한다.
    /// </summary>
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

    /// <summary>
    /// 전체 경로를 백업 저장소 내 고유 경로로 매핑한다. (예: C:\foo\bar.sql -> backups\C\foo\bar.sql)
    /// </summary>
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
