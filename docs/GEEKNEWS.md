# GeekNews (Show GN) 게시용 초안

- 게시 위치: https://news.hada.io → 글 등록 → "Show GN"
- 링크: https://github.com/haule21/Accio
- 올리기 전에 확인: GitHub Releases에 `Accio.exe`가 올라가 있어야 바로 받아 써볼 수 있음 (`git tag v0.1.0 && git push origin v0.1.0` → 릴리스 워크플로가 exe 첨부)

---

## 제목

Show GN: Accio – 쿼리 폴더를 트리로 띄워 클릭 한 번에 복사하는 Windows 트레이 도구 (MCP 지원)

## 본문

DB 유지보수를 하다 보면 자주 쓰는 쿼리가 메모장, 위키, 폴더 여기저기에 흩어져 있고, 매번 찾아서 열고 복사하는 게 은근히 번거로워서 만들었습니다.

- 쿼리를 모아 둔 폴더를 그대로 트리로 보여주고, 항목을 클릭하면 바로 클립보드에 복사
- 여러 파일을 고르면 `-- [경로]` 주석으로 구분해서 한 번에 복사 (설정에서 끌 수 있음). 들여쓰기·줄바꿈·인코딩(UTF-8/CP949) 유지
- 폴더 위치는 자유롭게
  - 내 PC / 사내 공유 폴더
  - GitHub·GitLab 저장소 주소 – clone 없이 API로 폴더 구조를 바로 읽음 (비공개 저장소는 PC의 Git 자격 증명을 그대로 사용)
  - Teams·SharePoint·OneDrive·Google Drive 주소 – PC에 동기화된 폴더를 찾아서 연결
- API 키나 OAuth 설정 없음. 이미 PC에 로그인된 Git / OneDrive / Google Drive를 그대로 씀
- `Accio.exe --mcp`로 실행하면 같은 쿼리 트리를 MCP(stdio) 서버로 제공 → Claude, Cursor 같은 AI 툴이 팀 쿼리를 검색·조회
- 트레이 상주, 항상 위 고정, 드래그로 순서 정리, 목록에서 숨기기, 간편 수정(Git 폴더는 되돌리기), 파일 변경 자동 반영
- 설치 없는 단일 exe (.NET 8 데스크톱 런타임 필요), C# WinForms

저장소 주소만 붙여넣으면 바로 체험해볼 수 있도록 샘플 폴더를 넣어 두었습니다.
`📁 → 🔗 주소로 연결` → `https://github.com/haule21/Accio/tree/main/Samples/QueryRoot`

소스는 공개되어 있고 개인·사내 업무용으로는 자유롭게 빌드/수정해서 쓰셔도 됩니다. (판매·재배포는 별도 문의, LICENSE 참고)
피드백 환영합니다.
