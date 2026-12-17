# Accio — 작업 시작 안내 (먼저 읽기)

DB 유지보수 쿼리(.sql, .txt 등)를 폴더 트리로 보여주고 클릭 한 번으로 클립보드에 복사하는 Windows 트레이 팝업 앱.
`Accio.exe --mcp`로 실행하면 같은 트리를 AI 툴에 제공하는 MCP(stdio) 서버가 된다.

## 작업 방법
1. 아래 폴더 지도에서 작업할 폴더를 고른다.
2. 그 폴더의 `AGENT_PROMPT.md` 하나만 읽고 진행한다. (다른 폴더와 맞물리는 부분은 각 문서의 "연결" 항목에 적혀 있다)
3. 인터페이스(`IQueryTreeService`, `IQueryActionService`, 모델)를 바꾸면 `docs/INTERFACE_CONTRACT.md`도 갱신한다.

## 폴더 지도
| 폴더 | 내용 |
| --- | --- |
| `Forms/` | 메인 팝업 창, 주소 입력창, 간편 수정 창, 앱 아이콘 로더 |
| `Controls/` | 쿼리 트리 컨트롤 (클릭 복사, 다중 선택, 드래그 순서 변경, 우클릭 메뉴) |
| `Models/` | 트리 노드, 저장 상태(state.json) 모델 |
| `Services/Core/` | 트리 읽기, 상태 저장, 경로 확인 |
| `Services/Core/Remote/` | Git 주소 직접 읽기, 클라우드 주소 → PC 동기화 폴더 변환 |
| `Services/OsGit/` | 클립보드 병합 복사, 되돌리기, git CLI, 자동 시작 레지스트리 |
| `Mcp/` | `--mcp` stdio 서버와 툴 3종 |
| `Assets/` | 앱/트레이 아이콘 |
| `Tests/` | xUnit 단위 테스트 |
| `Samples/` | 테스트용 샘플 쿼리 폴더 |
| `scripts/` | 저장소 초기 설정 스크립트 |
| `.github/` | 릴리스 워크플로 |
| `docs/` | 아키텍처, 인터페이스 계약 |

## 진입점 `Program.cs`
- `--mcp` 인자가 있으면 `McpServerRunner`만 실행 (창 없음, stdout은 프로토콜 전용).
- 창 모드는 `[STAThread]` + 동기 `Main` 이어야 한다. `async Main`으로 바꾸면 드래그 앤 드롭 등록이 STA 오류로 실패한다.
- 창 모드는 하나만 실행된다(`SingleInstance`): 새로 실행하면 이름 있는 이벤트(`Local\Accio.Gui.Shutdown`)로 이전 실행본에 종료를 요청하고 뮤텍스(`Local\Accio.Gui.Instance`)를 넘겨받는다. 그래서 다시 빌드한 최신 exe가 항상 뜬다.
- `RemoteSources.AllowInteractive`: 창 모드에서만 true. 비공개 Git 저장소 로그인 창(Git 자격 증명 관리자) 허용 여부.

## 인증 원칙
Accio는 API 키나 OAuth를 직접 받지 않는다. 이미 PC에 로그인된 것을 쓴다.
- 비공개 Git: `git credential fill` (Git 자격 증명 관리자)
- Teams·SharePoint·OneDrive: OneDrive 동기화 앱이 만든 로컬 폴더
- Google Drive: PC용 Google Drive 드라이브

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
