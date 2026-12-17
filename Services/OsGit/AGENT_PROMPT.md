# Services/OsGit — 클립보드 · 되돌리기 · Git · OS

## 파일
| 파일 | 역할 |
| --- | --- |
| `IQueryActionService.cs` | 액션 서비스 계약 |
| `QueryActionService.cs` | 아래 서비스 조합 |
| `ClipboardService.cs` | 여러 파일을 `-- [상대경로]` 주석 구분선으로 병합 (1개면 원문 그대로). 인코딩 자동 판별(BOM → UTF-8 엄격 → CP949). 클립보드 쓰기는 STA 스레드 보장. 원격 파일은 `QueryContent`로 읽고 상대경로는 `RemoteSources.TryGetRelativePath` |
| `RevertService.cs` | Git 밖 파일의 백업/복원 (`%AppData%\Accio\backups\드라이브\경로`) |
| `GitCliService.cs` | `git` CLI 호출: 작업 트리 확인, `checkout -- 파일`, pull/push |
| `StartupRegistryService.cs` | `HKCU\...\Run` 자동 시작 등록/해제 |

## 되돌리기 규칙
- 파일이 Git 작업 트리 안이면 `git checkout -- 파일`, 아니면 백업에서 복원.

## 현재 상태 / 남은 일
- `RevertService.EnsureBackupAsync`를 호출하는 곳이 없다 → Git 밖 파일은 백업이 없어 되돌리기가 실패한다. 간편 수정 저장 전에 호출하도록 연결 필요.
- `SyncGitAsync`(pull)는 현재 UI에서 쓰지 않는다 (🔄는 원격 Git 주소 다시 읽기 전용).
- `StartupRegistryService`는 UI 미연결.
- 테스트: `Tests/OsGitTests.cs`

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
