namespace Accio.Models;

public class QueryNode
{
    public string Name { get; set; } = string.Empty;

    public string RelativePath { get; set; } = string.Empty;

    public string FullPath { get; set; } = string.Empty;

    public bool IsDirectory { get; set; }

    public List<QueryNode> Children { get; set; } = new();
}
