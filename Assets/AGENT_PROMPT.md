# Assets — 아이콘

## 파일
| 파일 | 용도 |
| --- | --- |
| `Accio-source.png` | 사용자가 준 원본 아이콘 이미지 (299×284, 보라 배경 + 마법사 모자) |
| `Accio-256.png` | 원본의 불투명 영역만 잘라 비율 유지로 256×256 정사각형 가운데 배치한 것 |
| `Accio.ico` | 위 256 이미지를 16·20·24·32·40·48·64·128·256px로 줄여 담은 아이콘. exe 아이콘(`ApplicationIcon`) + 임베디드 리소스(`Accio.ico`) → 트레이, 창, 타이틀 바 |

## 아이콘을 바꾸는 법
1. 하나의 `.ico` 파일에 아래 크기를 모두 넣는다 (32비트 RGBA, 투명 배경).
   | 크기(px) | 쓰이는 곳 |
   | --- | --- |
   | 16 | 트레이(100%), 창 제목줄, 탐색기 목록 |
   | 20 | 트레이(125%) |
   | 24 | 트레이(150%), 작업 표시줄 작은 아이콘 |
   | 32 | 트레이(200%), 탐색기 보통 아이콘, Alt+Tab |
   | 40 | 트레이(250%) |
   | 48 | 탐색기 큰 아이콘 |
   | 64 | 고해상도 탐색기 |
   | 128 | 큰 미리보기 |
   | 256 | 탐색기 아주 큰 아이콘 (PNG 압축으로 넣어도 됨) |
2. 파일 이름을 `Assets/Accio.ico`로 덮어쓰고 다시 빌드한다. 코드 수정은 필요 없다. (PNG 하나만 있으면: 불투명 영역 잘라내기 → 정사각형 가운데 배치 → 각 크기로 고품질 축소 → ICO로 묶기. 256은 PNG, 나머지는 32비트 BMP 항목)
3. 트레이 아이콘은 16px에서도 알아볼 수 있게 단순한 모양을 권장.

## 연결
- `Accio.csproj`: `<ApplicationIcon>Assets\Accio.ico</ApplicationIcon>`, `<EmbeddedResource Include="Assets\Accio.ico" LogicalName="Accio.ico" />`
- `Forms/AppIcon.cs`: `AppIcon.Load(크기)`

## 공통 규칙 (모든 폴더)
- 코드에 주석을 쓰지 않는다. 설명이 필요한 내용은 이 폴더의 `AGENT_PROMPT.md`에 적는다.
- UI 문구는 한국어, 짧고 쉬운 말투("~해요")로 쓴다.
- 빌드: `dotnet build Accio.csproj` / 테스트: `dotnet test Tests/Accio.Tests.csproj`
- 배포 exe: `dotnet publish Accio.csproj -c Release -o publish` → `publish/Accio.exe` (단일 파일)
- 실행 중인 Accio가 있으면 `bin/Debug` exe가 잠겨 빌드가 실패한다. 트레이 아이콘 우클릭 → 종료 후 빌드한다.
- 작업이 끝나면 이 파일의 "현재 상태 / 남은 일"을 갱신한다.

## README 아이콘
- README 맨 위 아이콘은 커밋 고정 주소(`raw.githubusercontent.com/haule21/Accio/<커밋>/Assets/Accio-256.png`)를 쓴다. 상대 경로(`Assets/...`)는 PR 화면·외부 사이트에서 깨진다.
- 아이콘을 바꾸면 새 커밋을 push한 뒤 README의 주소를 그 커밋으로 바꾼다.
