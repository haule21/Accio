# Models — 데이터 모델

## 파일
| 파일 | 내용 |
| --- | --- |
| `QueryNode.cs` | `Name`, `RelativePath`('/' 구분, 루트 기준), `FullPath`(로컬 경로 또는 원격 파일 주소), `IsDirectory`, `Children` |
| `AppState.cs` | `%AppData%\Accio\state.json`에 저장되는 상태 |

## AppState 필드
- `LastRootPath` : 마지막으로 연 루트 (로컬 경로 또는 Git 주소)
- `LastSourceAddress` : "주소로 연결"로 입력한 원래 주소. 📂로 고르면 null
- `IsPinned`, `WindowBounds`
- `CustomOrder` : 부모 상대경로 → 자식 이름 순서
- `HiddenPaths` : 숨긴 항목 상대경로 (실제 파일은 그대로)
- `Settings` (`CopySettings`) : ⚙ 설정. `UseSeparatorComments`=true, `CopyOnDoubleClick`=false, `MultiSelect`=true 가 기본. 예전 state.json에 없으면 기본값으로 채워짐

## 주의
- 필드를 추가해도 기존 state.json과 호환되게 기본값을 둔다 (System.Text.Json 역직렬화).
- `CustomOrder`/`HiddenPaths`는 상대경로 기준이라 루트가 바뀌어도 같은 키를 공유한다 (현재 동작).
- 모델을 바꾸면 `docs/INTERFACE_CONTRACT.md` 갱신.

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
