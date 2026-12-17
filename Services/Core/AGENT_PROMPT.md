# Services/Core — 트리 읽기 · 상태 저장

WinForms를 참조하지 않는다 (MCP 모드에서도 쓰임).

## 파일
| 파일 | 역할 |
| --- | --- |
| `IQueryTreeService.cs` | 트리/상태 서비스 계약 |
| `FileTreeService.cs` | 구현. 로컬 폴더 스캔 + 원격(Git) 트리 구성 + 파일 감시 |
| `StateManager.cs` | state.json 읽기/쓰기. 임시 파일에 쓰고 `File.Replace`로 교체(깨짐 방지) |
| `TextEncodings.cs` | 인코딩 판별/해석: BOM(UTF-8/UTF-16) → 엄격 UTF-8 → CP949. 정적 생성자에서 `CodePagesEncodingProvider`를 등록한다 (.NET 기본에는 CP949가 없어 등록 없이 `GetEncoding(949)`를 부르면 NotSupportedException으로 앱이 죽음). 복사(ClipboardService)와 간편 수정(QuickEditForm)이 같이 쓴다. UTF-8 BOM 유무를 그대로 돌려줘서 저장 시 원본 형식 유지 |
| `PathProbe.cs` | 시간 제한(기본 3초) 경로 확인. 응답 없으면 null |
| `Remote/` | 원격 소스 (별도 AGENT_PROMPT.md) |

## FileTreeService 규칙
- 표시 확장자: `.sql .txt .md .csv .json .xml .yml .yaml .ini .cfg .conf .log .ps1 .bat .cmd .sh .py`
- 이름이 `.`으로 시작하는 폴더(.git 등) 제외. `HiddenPaths` 제외. 빈 폴더는 표시.
- 정렬: `CustomOrder`에 있는 순서 → 나머지는 이름순으로 뒤에.
- 로컬: `FileSystemWatcher`로 변경 감지 → 300ms 디바운스 후 `TreeChanged` 1회.
- 원격(`RemoteSources.IsRemote`): 감시 없음. `RemoteSources.ListTree` 결과로 같은 규칙의 트리를 만든다.
- `LoadTree`는 백그라운드 스레드에서 호출될 수 있다.

## 연결
- 소비자: `Forms/MainPopupForm`, `Controls/QueryTreeView`, `Mcp/QueryMcpTools`
- 테스트: `Tests/CoreTests.cs`

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
