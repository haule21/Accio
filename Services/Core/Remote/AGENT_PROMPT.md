# Services/Core/Remote — 원격 주소 처리

## 원칙
- Git 주소: 내려받지(clone) 않고 GitHub/GitLab REST API로 폴더 구조를 바로 읽는다. 파일 내용은 처음 읽을 때 받아 메모리 캐시.
- 클라우드 드라이브(Teams/SharePoint/OneDrive/Google Drive): 원격으로 읽지 않는다. PC에 동기화된 로컬 폴더로 바꿔서 연다.
- API 키·OAuth를 받지 않는다. 인증은 PC에 이미 있는 것(Git 자격 증명 관리자, OneDrive 앱, PC용 Google Drive)을 쓴다.

## 파일
| 파일 | 역할 |
| --- | --- |
| `RemoteSources.cs` | `IRemoteProvider` 등록소(현재 Git만). `IsRemote`(Git 주소만 true, 클라우드 주소는 false), 내용 캐시, FullPath→상대경로 기록, `AllowInteractive` |
| `GitRepositoryProvider.cs` | GitHub: `api.github.com/.../git/trees/{branch}?recursive=1`, 내용은 `raw.githubusercontent.com`. GitLab: `/api/v4/projects/{id}/repository/tree` (페이지 `X-Next-Page`), 내용은 `/files/{path}/raw`. 기본 브랜치 조회 캐시 |
| `RepositorySource.cs` | 주소 해석: `owner/repo`, `/tree/{branch}/{path}`, GitLab `/-/tree/`, SSH `git@host:owner/repo.git`. github.com 외 호스트는 GitLab API로 취급. 트리 노드 FullPath = `BuildWebUrl(branch, path)` |
| `GitCredentialHelper.cs` | 401/403/404일 때 `git credential fill`로 PC의 Git 로그인 토큰을 얻어 Bearer로 재시도. MCP 모드는 `GCM_INTERACTIVE=never` |
| `RemoteHttp.cs` | 동기 HttpClient(User-Agent: Accio), 실패 시 `RemoteHttpException(Status)` |
| `QueryContent.cs` | FullPath로 내용 읽기 (원격이면 RemoteSources, 아니면 File) |
| `CloudLinks.cs` | 클라우드 주소 종류 판별, Teams `objectUrl`/SharePoint `AllItems.aspx?id=` 정리, 공유 링크(`/:f:/`, `1drv.ms`) 판별, 동기화 폴더 탐지와 주소→로컬 경로 변환 |

## 동기화 폴더 탐지 (CloudLinks.DetectSyncedFolders)
- OneDrive: `HKCU\Software\SyncEngines\Providers\OneDrive\*` 의 `MountPoint`(로컬) / `UrlNamespace`(SharePoint 주소), `HKCU\Software\Microsoft\OneDrive\Accounts\*\UserFolder`
- Google Drive: 로컬 드라이브(Fixed/Removable/Ram)에서 `내 드라이브` / `My Drive` 폴더 또는 볼륨 이름 "Google Drive"
- **네트워크 드라이브는 검사하지 않는다** (끊긴 드라이브는 `IsReady`에서 20초 이상 멈춤).
- 주소 → 로컬: 가장 긴 `UrlNamespace` 접두사 일치 → `MountPoint` + 나머지 경로.

## 현재 상태 / 남은 일
- OneDrive/Google Drive 실제 동기화 환경에서 수동 검증 필요 (개발 PC에 미설치, 단위 테스트로만 검증).
- 브랜치 이름에 `/`가 있으면 주소에서 브랜치를 구분하지 못함.
- Google Drive 폴더 ID → 로컬 경로 자동 변환은 없음 (사용자가 폴더 선택).
- 테스트: `Tests/RepositorySourceTests.cs`, `Tests/CloudLinksTests.cs`

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
