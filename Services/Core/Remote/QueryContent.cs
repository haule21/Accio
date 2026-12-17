namespace Accio.Services.Core;

public static class QueryContent
{
    public static bool IsRemote(string? path) => RemoteSources.IsRemote(path);

    public static byte[] ReadAllBytes(string fullPath)
        => IsRemote(fullPath) ? RemoteSources.ReadFile(fullPath) : File.ReadAllBytes(fullPath);
}
