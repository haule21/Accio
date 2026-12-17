# Samples — 테스트용 샘플 쿼리

- `QueryRoot/` : MSSQL / Oracle / PostgreSQL / Notes 예시 파일. 실제 DB와 무관한 예시.
- 주소로 바로 테스트: `https://github.com/haule21/Accio/tree/main/Samples/QueryRoot`
- `QueryRoot` 안에는 문서(.md)를 두지 않는다 (트리에 그대로 표시됨). 이 안내 파일은 그래서 상위 폴더에 있다.
- 한글 폴더/파일 이름을 일부러 포함한다 (경로·인코딩 검증용).

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.
