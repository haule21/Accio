# Worker 1: Core & FileSystem Agent (Accio)

## 참조 문서
- `docs/GOALS_AND_ARCHITECTURE.md`
- `docs/INTERFACE_CONTRACT.md`

## 담당 파일
- `Models/QueryNode.cs`, `Models/AppState.cs`
- `Services/Core/StateManager.cs`
- `Services/Core/FileTreeService.cs`

## 구현 요구사항
1. `System.Windows.Forms`를 절대 참조하지 않는다 (순수 .NET 8).
2. `StateManager`: `%AppData%\Accio\state.json` 읽기/쓰기. 임시 파일 작성 후 교체(Atomic Write)로 파일 깨짐 방지.
3. `FileTreeService`:
   - 지정 폴더 및 하위 폴더의 `.sql`, `.txt` 파일만 스캔 (`.git` 등 숨김 폴더 제외).
   - `AppState.HiddenPaths`에 포함된 경로는 트리에서 제외 (실제 파일 삭제 금지).
   - `AppState.CustomOrder` 기준으로 정렬하고, 신규 파일은 맨 뒤에 알파벳 순 배치.
   - `FileSystemWatcher`로 변경 감지 시 300ms 디바운싱 후 `TreeChanged` 이벤트 1회 발행.
