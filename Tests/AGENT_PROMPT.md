# Tests — 단위 테스트 (xUnit)

## 실행
`dotnet test Tests/Accio.Tests.csproj`
(Accio가 실행 중이라 exe가 잠기면 `-p:OutDir=다른폴더\` 로 출력 위치를 바꿔 실행)

## 파일
| 파일 | 대상 |
| --- | --- |
| `CoreTests.cs` | 사용자 순서 유지, 숨김 필터 |
| `OsGitTests.cs` | 병합 복사 포맷, 인코딩/한글/UNC 경로 |
| `RepositorySourceTests.cs` | Git 주소 해석, 한글 경로 왕복, IsRemote |
| `CloudLinksTests.cs` | SharePoint/Teams 주소 → 동기화 폴더 변환, 공유 링크 판별, 주소 종류 |

## 규칙
- 네트워크/실제 계정에 의존하는 테스트는 커밋하지 않는다 (확인용은 임시 파일로 돌리고 삭제).
- 내부 멤버는 `InternalsVisibleTo Accio.Tests`로 접근 가능.

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
