# docs — 공통 문서

- `GOALS_AND_ARCHITECTURE.md` : 목표와 설계 원칙
- `GEEKNEWS.md` : GeekNews(Show GN) 게시용 제목·본문 초안. 기능이 바뀌면 같이 갱신
- `INTERFACE_CONTRACT.md` : 폴더 간 인터페이스(모델, 서비스 시그니처). 바꾸면 반드시 갱신.

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
