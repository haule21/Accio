using Accio.Models;

namespace Accio.Services.Core;

/// <summary>
/// 지정 폴더 아래의 .sql / .txt 파일을 트리로 구성하고,
/// 사용자 지정 순서 / 숨김 상태를 AppState와 연동하며,
/// FileSystemWatcher로 변경을 감지해 디바운싱된 TreeChanged 이벤트를 발행한다.
/// </summary>
public class FileTreeService : IQueryTreeService, IDisposable
{
    private static readonly string[] AllowedExtensions =
    {
        // 사람이 읽을 수 있는 텍스트/스크립트 계열 확장자만 트리에 노출한다 (바이너리 파일 제외).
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
        if (RepositorySource.IsRemote(rootPath))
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

            // 숨김/제외로 인해 내용이 없는 디렉터리도 트리에는 표시한다 (빈 폴더 허용).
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

    /// <summary>
    /// 원격 Git 저장소(GitHub/GitLab) 주소의 폴더 구조를 clone 없이 API로 읽어 트리를 만든다.
    /// 노드의 FullPath는 해당 파일/폴더의 웹 주소이며, 내용은 <see cref="QueryContent"/>가 필요할 때 받아온다.
    /// </summary>
    private QueryNode LoadRemoteTree(string rootUrl)
    {
        var source = RepositorySource.TryParse(rootUrl)
                     ?? throw new InvalidOperationException($"저장소 주소를 해석할 수 없습니다: {rootUrl}");

        // 원격 주소에는 파일 감시가 없다 (🔄 버튼으로 다시 읽음).
        _watcher?.Dispose();
        _watcher = null;
        _watchedRootPath = null;

        var (branch, entries) = RemoteRepositoryClient.ListTree(source);
        var prefix = string.IsNullOrEmpty(source.SubPath) ? string.Empty : source.SubPath + "/";
        if (prefix.Length > 0 && !entries.Any(e => e.IsDirectory && e.Path == source.SubPath))
        {
            throw new InvalidOperationException($"저장소({branch} 브랜치)에 '{source.SubPath}' 폴더가 없습니다.");
        }

        var state = _stateManager.LoadState();
        var rootNode = new QueryNode
        {
            Name = source.SubPath?.Split('/').Last() ?? source.RepositoryName,
            RelativePath = string.Empty,
            FullPath = rootUrl,
            IsDirectory = true,
        };

        var nodes = new Dictionary<string, QueryNode>(StringComparer.Ordinal) { [string.Empty] = rootNode };

        QueryNode? EnsureNode(string relPath, bool isDirectory)
        {
            if (nodes.TryGetValue(relPath, out var existing))
            {
                return existing;
            }

            var slash = relPath.LastIndexOf('/');
            var parentRel = slash < 0 ? string.Empty : relPath[..slash];
            var name = slash < 0 ? relPath : relPath[(slash + 1)..];

            if (isDirectory && IsHiddenFolderName(name))
            {
                return null;
            }
            if (state.HiddenPaths.Contains(relPath))
            {
                return null;
            }

            var parent = EnsureNode(parentRel, isDirectory: true);
            if (parent is null)
            {
                return null; // 숨긴 폴더 아래 항목
            }

            var node = new QueryNode
            {
                Name = name,
                RelativePath = relPath,
                FullPath = source.BuildWebUrl(branch, prefix + relPath),
                IsDirectory = isDirectory,
            };
            parent.Children.Add(node);
            nodes[relPath] = node;
            return node;
        }

        foreach (var entry in entries)
        {
            if (prefix.Length > 0 && !entry.Path.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var relPath = entry.Path[prefix.Length..];
            if (relPath.Length == 0)
            {
                continue;
            }

            if (!entry.IsDirectory
                && !AllowedExtensions.Contains(Path.GetExtension(relPath), StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            EnsureNode(relPath, entry.IsDirectory);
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

        // 신규 파일(CustomOrder에 없던 항목)은 맨 뒤에 알파벳 순으로 배치한다.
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
