using Microsoft.Win32;

namespace Accio.Services.OsGit;

/// <summary>
/// Windows 시작프로그램(HKCU Run 키) 등록/해제를 담당하는 서비스.
/// </summary>
public class StartupRegistryService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Accio";

    /// <summary>
    /// 현재 실행 파일을 Windows 시작프로그램으로 등록한다.
    /// </summary>
    public void Enable(string executablePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        key?.SetValue(ValueName, $"\"{executablePath}\"", RegistryValueKind.String);
    }

    /// <summary>
    /// Windows 시작프로그램 등록을 해제한다.
    /// </summary>
    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        if (key?.GetValue(ValueName) is not null)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    /// <summary>
    /// 현재 시작프로그램 등록 여부를 반환한다.
    /// </summary>
    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is not null;
    }
}
