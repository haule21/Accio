namespace Accio.Services.Core;

/// <summary>
/// 트리 노드의 FullPath로 파일 내용을 읽는다. 로컬/UNC 경로는 디스크에서, 원격 주소는 해당 공급자 API로 읽는다.
/// </summary>
public static class QueryContent
{
    public static bool IsRemote(string? path) => RemoteSources.IsRemote(path);

    public static byte[] ReadAllBytes(string fullPath)
        => IsRemote(fullPath) ? RemoteSources.ReadFile(fullPath) : File.ReadAllBytes(fullPath);
}
