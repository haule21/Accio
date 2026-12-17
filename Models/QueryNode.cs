namespace Accio.Models;

/// <summary>
/// 파일 시스템 트리의 노드(파일 또는 폴더)를 표현한다.
/// </summary>
public class QueryNode
{
    public string Name { get; set; } = string.Empty;

    /// <summary>루트 경로를 기준으로 한 상대 경로. 경로 구분자는 '/'로 통일한다.</summary>
    public string RelativePath { get; set; } = string.Empty;

    public string FullPath { get; set; } = string.Empty;

    public bool IsDirectory { get; set; }

    public List<QueryNode> Children { get; set; } = new();
}
