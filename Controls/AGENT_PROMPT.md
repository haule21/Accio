# Controls — 쿼리 트리 컨트롤

## 파일
- `QueryTreeView.cs` : `TreeView` 상속. 노드 Tag에 `QueryNode`를 담는다.
- `TreeIcons.cs` : 트리 아이콘 목록.
  - 폴더/열린 폴더: Windows 기본 아이콘(`SHGetStockIconInfo`), 못 얻으면 직접 그림.
  - 파일: 허용 확장자(`FileTreeService.AllowedExtensions`)마다 Windows에 연결된 아이콘(`SHGetFileInfo`, 탐색기와 같은 아이콘. 예: .py → Python, .csv → Excel). 키는 `ext.sql` 형태(`ForFile`).
  - Windows가 빈 문서 아이콘을 주는 확장자(연결 프로그램 없음, 예: .sql/.cfg/.yaml)는 Windows 텍스트 파일(.txt) 아이콘으로 대체. 빈 아이콘 판별은 알 수 없는 확장자 아이콘·`SIID_DOCNOASSOC`과 픽셀 비교.
  - 아이콘을 하나도 얻지 못하면 직접 그린 배지(`DrawBadge`)로 대체.
  - 아이콘은 PC의 연결 프로그램에 따라 다르게 보인다.

## 동작
- 폴더/파일 구분: 아이콘 + 기본 [+]/[−] 표시(`ShowPlusMinus`, `ShowRootLines`, 선은 끔). [+]는 내용이 있는 폴더에만 보인다(빈 폴더는 없음). 탐색기 테마를 쓰면 +가 화살표로 바뀌므로 테마를 끈다(`SetWindowTheme(Handle, "", "")`). [+] 클릭은 기본 동작으로 펼치고, 클릭 처리기는 `PlusMinus` 영역이면 아무것도 하지 않는다(두 번 토글 방지). 폴더 아이콘은 펼치면 열린 폴더, 접으면 닫힌 폴더(`AfterExpand`/`AfterCollapse`).
- 검색: `ApplyFilter(text)` — 이름에 글자가 들어간 파일/폴더와 그 상위 폴더만 남겨 모두 펼침(`FilterNode`, 대소문자 무시). 원본 트리는 `_root`에 보관, 검색 시작 전 펼침 상태를 기억했다가 검색을 지우면 복원. 검색 중에는 드래그 순서 변경 막음. `SelectFirstMatch()`는 첫 파일 선택(복사는 안 함). 파일 변경으로 다시 읽어도 검색어 유지.
- 폴더 클릭 = 펼치기/접기 토글. 더블클릭은 단일 클릭 메시지로 바꾸고 시각(`_lastDoubleClickTick`)만 기록 → 두 번째 클릭은 토글하지 않음.
- 폴더는 기본으로 모두 접힘. 사용자가 펼친 폴더만 기억(`_expandedPaths`, 상대경로)해서 트리를 다시 읽어도 유지. 루트가 바뀌면 초기화. 앱을 다시 켜면 모두 접힘.
- "📂 모두 펼치기 / 📁 모두 닫기": 빈 공간 메뉴와 항목 메뉴 둘 다 (`ExpandAllFolders`/`CollapseAllFolders`, 끝나면 아이콘 일괄 갱신).
- 설정(⚙, MainPopupForm이 `AppState.Settings`로 지정):
  | 속성 | 기본 | 동작 |
  | --- | --- | --- |
  | `UseSeparatorComments` | 켜짐 | 여러 파일 복사 시 `-- [경로]` 구분 주석. 끄면 빈 줄 하나로만 구분 |
  | `CopyOnDoubleClick` | 꺼짐 | 켜면 한 번 클릭은 선택만, 더블클릭해야 복사. 여러 개 선택된 항목을 클릭해도 선택 유지 → 더블클릭으로 전체 복사 |
  | `MultiSelect` | 켜짐 | 끄면 Ctrl/Shift 무시, 한 개만 선택 |
- 항상 쓸 수 있는 복사: 항목 메뉴 "📋 복사", Enter, Ctrl+C.
- 큰 파일 확인: 복사 전 로컬 파일 크기 합이 1 MB(`LargeCopyBytes`) 초과, 또는 읽은 내용이 5,000줄(`LargeCopyLines`)/1 MB 초과면 `ConfirmLargeCopy`로 한 번 더 묻는다. 대화상자는 MainPopupForm이 `ShowOnTop`으로 띄움(고정 상태에서도 앞에 뜨게). 기본 버튼은 "아니요". 취소 시 상태바 "복사 취소됨".
- 클릭 = 즉시 복사 (`CopyDisabled`가 true면 복사 안 함). Ctrl/Shift 다중 선택 → `IQueryActionService.BuildCombinedQuery`로 주석 구분선과 함께 병합 복사.
- 선택 표시는 직접 그린다(`DrawMode.OwnerDrawText`, `_selectedNodes`).
- 드래그 앤 드롭: 같은 부모 안에서만 순서 변경 → `SaveCustomOrder(부모 상대경로, 이름 목록)`. 다른 폴더로 이동은 지원하지 않음.
- 노드 우클릭: 간편 수정 / 기본으로 되돌리기 / 목록에서 숨기기(`HidePath`, 실제 파일 삭제 안 함).
  원격(Git 주소) 트리에서는 간편 수정·되돌리기 비활성 (읽기 전용).
- 빈 공간 우클릭: `SourceAddress`가 있으면 "🔗 주소로 이동"(웹 주소 → 브라우저, 경로 → 탐색기), 없으면 "📂 탐색기에서 열기". 그 아래 "📂 폴더 선택", "🔗 주소로 연결".
- 탐색기 테마(`SetWindowTheme "explorer"`)로 화살표 아이콘 사용.

## 이벤트 (MainPopupForm이 구독)
`StatusMessage`, `QuickEditRequested`, `ChangeFolderRequested`, `ConnectRepositoryRequested`

## 주의
- UI 스레드에서 경로 확인은 `PathProbe.DirectoryExists` 사용.
- 파일 내용 읽기는 직접 하지 말고 서비스(`BuildCombinedQuery`)를 거친다 (원격 파일도 같은 경로로 처리됨).

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
