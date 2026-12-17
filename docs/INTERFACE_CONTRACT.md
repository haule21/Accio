# 인터페이스 계약

폴더 간에 공유하는 시그니처. 바꾸면 이 문서와 사용하는 쪽을 함께 수정한다.

## 모델 (`Models/`)
- `QueryNode`: `Name`, `RelativePath`, `FullPath`, `IsDirectory`, `Children`
- `AppState`: `LastRootPath`, `LastSourceAddress`, `IsPinned`, `WindowBounds`, `CustomOrder`, `HiddenPaths`, `Settings`
- `CopySettings`: `UseSeparatorComments`(true), `CopyOnDoubleClick`(false), `MultiSelect`(true)

## IQueryTreeService (`Services/Core`)
- `QueryNode LoadTree(string rootPath)` — rootPath는 로컬/UNC 경로 또는 Git 주소
- `void SaveCustomOrder(string parentRelPath, List<string> orderedNames)`
- `void HidePath(string relPath)`
- `AppState LoadState()` / `void SaveState(AppState state)`
- `event Action TreeChanged`

## IQueryActionService (`Services/OsGit`)
- `string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath, bool withSeparators = true)` — MCP는 항상 구분 주석 사용
- `void CopyToClipboard(string text)`
- `Task<(bool Success, string Message)> RevertFileAsync(string fullPath)`
- `Task<(bool Success, string Message)> SyncGitAsync(string rootPath, bool push = false)`

## 원격 (`Services/Core/Remote`)
- `RemoteSources.IsRemote(path)`, `RemoteSources.ListTree(url)`, `RemoteSources.ReadFile(fullPath)`, `RemoteSources.ClearCache()`
- `CloudLinks.GetKind(url)`, `CloudLinks.ResolveMicrosoftUrl(url, folders)`, `CloudLinks.DetectSyncedFolders()`, `CloudLinks.FindGoogleDriveRoot()`
- `QueryContent.ReadAllBytes(fullPath)`
