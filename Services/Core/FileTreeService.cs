using Accio.Models;

namespace Accio.Services.Core;

public class FileTreeService : IQueryTreeService, IDisposable
{
    public static readonly IReadOnlyList<string> AllowedExtensions = new[]
    {
        ".sql", ".txt", ".md", ".csv", ".json", ".xml", ".yml", ".yaml",
        ".ini", ".cfg", ".conf", ".log", ".ps1", ".bat", ".cmd", ".sh", ".py",
    };
    private const int DebounceMilliseconds = 300;

    private readonly StateManager _stateManager;
    private FileSystemWatcher? _watcher;
    private System.Threading.Timer? _debounceTimer;
    private string? _watchedRootPath;

    public event Action? TreeChanged;

    public FileTreeService()
        : this(new StateManager())
    {
    }

    public FileTreeService(StateManager stateManager)
    {
        _stateManager = stateManager;
    }

    public QueryNode LoadTree(string rootPath)
    {
        if (RemoteSources.IsRemote(rootPath))
        {
            return LoadRemoteTree(rootPath);
        }

        rootPath = Path.GetFullPath(rootPath);
        EnsureWatcher(rootPath);

        var state = _stateManager.LoadState();
        var rootNode = new QueryNode
        {
            Name = Path.GetFileName(rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            RelativePath = string.Empty,
            FullPath = rootPath,
            IsDirectory = true,
        };

        BuildChildren(rootNode, rootPath, rootPath, state);
        return rootNode;
    }

    public void SaveCustomOrder(string parentRelPath, List<string> orderedNames)
    {
        var state = _stateManager.LoadState();
        state.CustomOrder[parentRelPath] = orderedNames;
        _stateManager.SaveState(state);
    }

    public void HidePath(string relPath)
    {
        var state = _stateManager.LoadState();
        state.HiddenPaths.Add(relPath);
        _stateManager.SaveState(state);
    }

    public AppState LoadState() => _stateManager.LoadState();

    public void SaveState(AppState state) => _stateManager.SaveState(state);

    private void BuildChildren(QueryNode parent, string directoryPath, string rootPath, AppState state)
    {
        var entries = new List<QueryNode>();

        IEnumerable<string> subDirectories;
        IEnumerable<string> files;
        try
        {
            subDirectories = Directory.EnumerateDirectories(directoryPath);
            files = Directory.EnumerateFiles(directoryPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var dirPath in subDirectories)
        {
            var dirName = Path.GetFileName(dirPath);
            if (IsHiddenFolderName(dirName))
            {
                continue;
            }

            var relPath = ToRelativePath(rootPath, dirPath);
            if (state.HiddenPaths.Contains(relPath))
            {
                continue;
            }

            var childNode = new QueryNode
            {
                Name = dirName,
                RelativePath = relPath,
                FullPath = dirPath,
                IsDirectory = true,
            };
            BuildChildren(childNode, dirPath, rootPath, state);

            entries.Add(childNode);
        }

        foreach (var filePath in files)
        {
            var extension = Path.GetExtension(filePath);
            if (!AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var relPath = ToRelativePath(rootPath, filePath);
            if (state.HiddenPaths.Contains(relPath))
            {
                continue;
            }

            entries.Add(new QueryNode
            {
                Name = Path.GetFileName(filePath),
                RelativePath = relPath,
                FullPath = filePath,
                IsDirectory = false,
            });
        }

        var parentRelPath = parent.RelativePath;
        parent.Children = SortByCustomOrder(entries, parentRelPath, state);
    }

    private QueryNode LoadRemoteTree(string rootUrl)
    {
        _watcher?.Dispose();
        _watcher = null;
        _watchedRootPath = null;

        var tree = RemoteSources.ListTree(rootUrl);
        var state = _stateManager.LoadState();
        var rootNode = new QueryNode
        {
            Name = tree.RootName,
            RelativePath = string.Empty,
            FullPath = rootUrl,
            IsDirectory = true,
        };

        var nodes = new Dictionary<string, QueryNode>(StringComparer.Ordinal) { [string.Empty] = rootNode };
        var urls = tree.Entries.ToDictionary(e => e.RelativePath, e => e.FullPath, StringComparer.Ordinal);

        QueryNode? EnsureNode(string relPath, bool isDirectory)
        {
            if (nodes.TryGetValue(relPath, out var existing))
            {
                return existing;
            }

            var slash = relPath.LastIndexOf('/');
            var parentRel = slash < 0 ? string.Empty : relPath[..slash];
            var name = slash < 0 ? relPath : relPath[(slash + 1)..];

            if ((isDirectory && IsHiddenFolderName(name)) || state.HiddenPaths.Contains(relPath))
            {
                return null;
            }

            var parent = EnsureNode(parentRel, isDirectory: true);
            if (parent is null)
            {
                return null;
            }

            var node = new QueryNode
            {
                Name = name,
                RelativePath = relPath,
                FullPath = urls.TryGetValue(relPath, out var url) ? url : rootUrl,
                IsDirectory = isDirectory,
            };
            parent.Children.Add(node);
            nodes[relPath] = node;
            return node;
        }

        foreach (var entry in tree.Entries)
        {
            if (!entry.IsDirectory
                && !AllowedExtensions.Contains(Path.GetExtension(entry.RelativePath), StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            EnsureNode(entry.RelativePath, entry.IsDirectory);
        }

        SortRecursively(rootNode, state);
        return rootNode;
    }

    private static void SortRecursively(QueryNode node, AppState state)
    {
        node.Children = SortByCustomOrder(node.Children, node.RelativePath, state);
        foreach (var child in node.Children.Where(c => c.IsDirectory))
        {
            SortRecursively(child, state);
        }
    }

    private static List<QueryNode> SortByCustomOrder(List<QueryNode> entries, string parentRelPath, AppState state)
    {
        var alphabetical = entries
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!state.CustomOrder.TryGetValue(parentRelPath, out var order) || order.Count == 0)
        {
            return alphabetical;
        }

        var byName = alphabetical.ToDictionary(e => e.Name, e => e, StringComparer.OrdinalIgnoreCase);
        var result = new List<QueryNode>();

        foreach (var name in order)
        {
            if (byName.Remove(name, out var node))
            {
                result.Add(node);
            }
        }

        result.AddRange(alphabetical.Where(e => byName.ContainsKey(e.Name)));

        return result;
    }

    private static bool IsHiddenFolderName(string name)
    {
        return name.StartsWith('.');
    }

    private static string ToRelativePath(string rootPath, string fullPath)
    {
        var relative = Path.GetRelativePath(rootPath, fullPath);
        return relative.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');
    }

    private void EnsureWatcher(string rootPath)
    {
        if (string.Equals(_watchedRootPath, rootPath, StringComparison.OrdinalIgnoreCase) && _watcher is not null)
        {
            return;
        }

        _watcher?.Dispose();
        _watchedRootPath = rootPath;

        if (!Directory.Exists(rootPath))
        {
            _watcher = null;
            return;
        }

        var watcher = new FileSystemWatcher(rootPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName
                           | NotifyFilters.DirectoryName
                           | NotifyFilters.LastWrite
                           | NotifyFilters.Size,
        };

        watcher.Created += OnFileSystemEvent;
        watcher.Deleted += OnFileSystemEvent;
        watcher.Changed += OnFileSystemEvent;
        watcher.Renamed += OnFileSystemEvent;
        watcher.Error += OnWatcherError;

        watcher.EnableRaisingEvents = true;
        _watcher = watcher;
    }

    private void OnFileSystemEvent(object sender, FileSystemEventArgs e)
    {
        ScheduleTreeChanged();
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        ScheduleTreeChanged();
    }

    private void ScheduleTreeChanged()
    {
        _debounceTimer ??= new System.Threading.Timer(_ => TreeChanged?.Invoke(), null, Timeout.Infinite, Timeout.Infinite);
        _debounceTimer.Change(DebounceMilliseconds, Timeout.Infinite);
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _debounceTimer?.Dispose();
    }
}
