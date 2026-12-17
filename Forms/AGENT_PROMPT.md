# Forms — 창(UI)

## 파일
| 파일 | 역할 |
| --- | --- |
| `MainPopupForm.cs` | 테두리 없는 메인 팝업. 헤더 버튼, 상태바, 트레이 아이콘, 주소 연결 흐름 |
| `SourceInputForm.cs` | 🔗 주소로 연결 입력창 (+ "이 PC의 클라우드 폴더" 목록) |
| `QuickEditForm.cs` | 우클릭 > 간편 수정. 원본 인코딩(BOM/UTF-8/CP949) 유지 저장 |
| `SettingsForm.cs` | ⚙ 설정 창 (구분 주석 / 더블클릭 복사 / 여러 개 선택). 저장 시 `AppState.Settings`에 기록 후 트리에 즉시 적용(`ApplySettings`) |
| `AppIcon.cs` | 임베디드 리소스 `Accio.ico`에서 원하는 크기의 아이콘을 꺼낸다 |

## MainPopupForm 핵심 동작
- `FormBorderStyle.None`, `MaximizeBox=false`. 가장자리 4px = 크기 조절(`WM_NCHITTEST`).
- 맨 위 타이틀 바(`CreateTitleBar`, 보라 `TitleBack`): 왼쪽 앱 아이콘(20px) + "Accio", 오른쪽 ✕ 닫기(마우스 올리면 빨강). 닫기 = `HideToTray`(트레이에서 계속 실행, 세션당 첫 번째만 풍선 안내). 그 외에는 **창 이동만** 한다(드래그 → `WM_NCLBUTTONDOWN`/`HTCAPTION`). 다른 버튼·메뉴·더블클릭 동작을 넣지 않는다.
- 그 아래 버튼 헤더: 빈 곳 드래그도 창 이동.
- 그 아래 검색창(`CreateSearchBar`): 입력 후 200ms 뒤 `QueryTreeView.ApplyFilter`. Esc = 지우기, Enter/↓ = 첫 결과로 이동, Ctrl+F = 검색창으로(`ProcessCmdKey`). 결과 수는 상태바. 폴더/주소를 바꾸면(`SetSource`) 검색어 초기화.
- 타이틀 바 ✕ = 닫기(트레이로 숨김). 트레이 더블클릭 = 복원, 트레이 우클릭 > 종료 = 실제 종료.
- 헤더 버튼(`CreateHeaderButton`, 색은 `UpdateHeaderButtons`에서 상태에 따라 지정):
  | 버튼 | 꺼짐 | 켜짐 |
  | --- | --- | --- |
  | 📌 고정 | 흰색 | 노랑 (TopMost) |
  | 📁 폴더 | — | 파랑 (메뉴: 📂 폴더 선택 / 🔗 주소로 연결) |
  | 📋/🔒 복사 | 빨강 🔒 (복사 안 함) | 초록 📋 |
  | 🔄 새로고침 | 회색 + 반투명 덮개 | 청록 (Git 주소로 연결했을 때만) |
  | ⚙ 설정 (버튼 줄 오른쪽 끝) | — | 흰색, 설정 창 열기 |
- 꺼진 버튼에는 WinForms 툴팁이 안 뜨므로 헤더 `MouseMove`에서 직접 안내 툴팁을 띄운다.
- 툴팁 문구는 짧게 (예: "항상 위에 고정", "폴더 열기 · 주소로 연결", "트레이로 숨기기").
- **대화상자는 반드시 `ShowOnTop(...)`으로 띄운다.** 📌 고정(TopMost) 상태에서 대화상자가 메인 창 뒤로 숨는 문제를 막기 위해, 대화상자가 떠 있는 동안 메인 창 TopMost를 잠시 끄고 닫히면 되돌린다. 직접 만든 Form은 `dialog.TopMost = TopMost`로 띄운다.
- 트리 읽기는 `ReloadTreeAsync`에서 `Task.Run`으로 백그라운드 실행 (원격/네트워크 경로에서도 창이 멈추지 않게).
- UI 스레드에서 경로 존재 확인은 `Directory.Exists` 대신 `PathProbe.DirectoryExists`(3초 제한)를 쓴다. 끊긴 네트워크 드라이브(Z: 등)에서 수십 초 멈추기 때문.
- `RequestExit()`: 새로 실행된 Accio가 종료를 요청할 때 호출(다른 스레드 → BeginInvoke).

## 주소 연결 흐름 (`ConnectSource` → `ResolveAddress`)
| 입력 | 처리 |
| --- | --- |
| 드라이브/UNC 경로 | 그대로 로컬 폴더로 연결 |
| Git 주소 (GitHub/GitLab) | 원격 트리 (읽기 전용, 🔄 켜짐) |
| Teams/SharePoint/OneDrive 주소 | `CloudLinks.ResolveMicrosoftUrl`로 PC 동기화 폴더를 찾아 로컬로 연결. 없으면 "[동기화] 누르세요" 안내 + 브라우저 열기 제안. 공유 링크(`/:f:/`)는 위치를 알 수 없어 안내만 |
| Google Drive 주소 | PC용 Google Drive 루트에서 폴더 선택 창. 없으면 설치 페이지 안내 |
- 입력한 원래 주소는 `_sourceAddress` / `AppState.LastSourceAddress`에 저장 → 트리 빈 공간 메뉴가 "탐색기에서 열기" 대신 "🔗 주소로 이동"이 된다. 📂 폴더 선택 시 null.

## 연결
- 서비스: `IQueryTreeService`, `IQueryActionService` (`Services/`), 트리: `Controls/QueryTreeView`
- 아이콘 파일: `Assets/Accio.ico` (임베디드 리소스 이름 `Accio.ico`)

## 현재 상태 / 남은 일
- `StartupRegistryService`(윈도우 시작 시 자동 실행)는 구현만 있고 UI 연결이 없다. 필요하면 트레이 메뉴에 토글 추가.

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
