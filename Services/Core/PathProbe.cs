namespace Accio.Services.Core;

/// <summary>
/// 응답 없는 네트워크 드라이브(끊긴 Z: 등)에서 경로 검사가 수십 초씩 멈추는 것을 막기 위해
/// 시간 제한을 두고 확인한다. 화면(UI) 스레드에서 경로를 검사할 때 사용한다.
/// </summary>
public static class PathProbe
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(3);

    /// <summary>폴더가 있으면 true, 없으면 false, 제한 시간 안에 답이 없으면 null.</summary>
    public static bool? DirectoryExists(string? path, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var task = Task.Run(() => Directory.Exists(path));
        return task.Wait(timeout ?? DefaultTimeout) ? task.Result : null;
    }
}
