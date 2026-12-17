namespace Accio.Models;

public class AppState
{
    public string? LastRootPath { get; set; }

    public string? LastSourceAddress { get; set; }

    public bool IsPinned { get; set; }

    public WindowBounds? WindowBounds { get; set; }

    public Dictionary<string, List<string>> CustomOrder { get; set; } = new();

    public HashSet<string> HiddenPaths { get; set; } = new();
}

public class WindowBounds
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
