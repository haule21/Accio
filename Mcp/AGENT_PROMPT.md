# Mcp — AI 툴용 stdio 서버

`Accio.exe --mcp`로 실행. 창 없음. JSON-RPC 한 줄 = 한 메시지, 프로토콜 버전 `2024-11-05`.

## 파일
| 파일 | 역할 |
| --- | --- |
| `McpServerRunner.cs` | stdin 읽기 → `initialize`, `tools/list`, `tools/call`, `ping` 처리 → stdout 응답 |
| `QueryMcpTools.cs` | 툴 구현 |

## 툴
- `list_query_tree` : 마지막으로 연 루트(`AppState.LastRootPath`)의 트리
- `get_queries(paths[])` : 상대경로들의 내용을 주석 구분 포맷으로 병합 (원격 루트면 트리에서 주소를 찾아 읽음)
- `search_queries(keyword)` : 파일명 + 본문 검색

## 반드시 지킬 것
- stdout에는 프로토콜 응답만. 로그는 `Console.Error`.
- 창 모드와 같은 `IQueryTreeService`/`IQueryActionService`를 써서 순서·숨김 상태를 공유한다.
- 로그인 창을 띄우지 않는다 (`RemoteSources.AllowInteractive = false`). 비공개 Git은 PC에 저장된 로그인만 사용.

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
