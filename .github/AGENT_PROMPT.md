# .github — 빌드 · 릴리스

- `workflows/release.yml` : `v*` 태그 push 시 windows-latest에서 단일 파일 `Accio.exe` 게시 후 GitHub Release에 `Accio.exe`, `Accio.zip` 첨부.
- 릴리스 만들기: `git tag v0.1.0 && git push origin v0.1.0` (저장소가 공개라 누구나 다운로드 가능해짐)
- 현재 GitHub에는 태그/릴리스가 없다.
- `Accio.csproj` 배포 설정: `net8.0-windows`, `PublishSingleFile`, `SelfContained=false`(사용자 PC에 .NET 8 데스크톱 런타임 필요), `win-x64`.

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
