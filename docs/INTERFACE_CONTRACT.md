# Worker 간 공통 인터페이스 계약 (Interface Contract)

모든 Worker는 아래 계약을 기준으로 병렬 개발하며, 임의로 시그니처를 변경하지 않는다.

## 1. 공통 모델 (`Models/`)
- `QueryNode`: `Name`, `RelativePath`, `FullPath`, `IsDirectory`, `Children`
- `AppState`: `LastRootPath`, `IsPinned`, `WindowBounds`, `CustomOrder (Dictionary<string, List<string>>)`, `HiddenPaths (HashSet<string>)`

## 2. Core 서비스 (`IQueryTreeService` - Worker 1 구현 / Worker 2, 4 소비)
- `QueryNode LoadTree(string rootPath);`
- `void SaveCustomOrder(string parentRelPath, List<string> orderedNames);`
- `void HidePath(string relPath);`
- `AppState LoadState();`
- `void SaveState(AppState state);`
- `event Action TreeChanged;`

## 3. OS & Git 서비스 (`IQueryActionService` - Worker 3 구현 / Worker 2, 4 소비)
- `string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath);`
- `void CopyToClipboard(string text);`
- `Task<(bool Success, string Message)> RevertFileAsync(string fullPath);`
- `Task<(bool Success, string Message)> SyncGitAsync(string rootPath, bool push = false);`
