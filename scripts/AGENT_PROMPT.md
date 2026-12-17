# scripts — 보조 스크립트

- `setup-repo.ps1` : 처음 한 번 Git 저장소 초기화 → 첫 커밋 → `gh repo create`로 GitHub 저장소 생성/푸시.
  - 필요: `git`, `gh` (로그인 상태)
  - 실행: `powershell -ExecutionPolicy Bypass -File .\scripts\setup-repo.ps1 [-RepoName Accio] [-Branch main]`
- 스크립트에도 주석을 쓰지 않는다. 설명은 이 파일에.

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
