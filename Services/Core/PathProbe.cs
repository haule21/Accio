namespace Accio.Services.Core;

public static class PathProbe
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(3);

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
