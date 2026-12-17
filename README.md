# Accio 🪄

자주 쓰는 DB 유지보수 쿼리(MSSQL, Oracle, Postgres, Vertica 등)를 **폴더 그대로 불러와 클릭 한 번으로 소환(복사)**하는 초경량 Windows 트레이 팝업 도구입니다.
설치 없이 `.exe` 파일 하나만 실행하면 바로 사용할 수 있으며, AI 에이전트용 **MCP 서버** 기능도 내장되어 있습니다.

---

## 📥 다운로드 및 설치 (10초 완료)

1. 오른쪽 **[Releases]** 메뉴에서 최신 버전의 **`Accio.exe`** 파일을 다운로드합니다.
2. 원하는 폴더(예: `C:\Tools\Accio.exe`)에 두고 **더블클릭**하여 실행합니다.
   - 별도 설치 과정이 없는 단일 실행 파일(Portable)입니다.
   - 실행 시 `.NET 8 데스크톱 런타임` 안내가 뜨면 팝업의 링크를 눌러 설치해 주세요.

---

## 🚀 기본 사용법

### 1. 쿼리 폴더 연결하기
프로그램 상단 **[📁]** 버튼을 누르면 아래 방법 중 하나를 고를 수 있습니다.

* **📂 로컬 폴더 선택:** 쿼리 파일(`.sql`, `.txt`)이 정리된 폴더를 선택합니다.
  로컬 폴더, 사내 공유 폴더(`\\server\queries`), 클라우드 동기화 폴더 모두 지원합니다.
  (로컬/드라이브 폴더로 연결하면 🔄 버튼은 회색으로 비활성화됩니다.)
* **🌐 경로 / Git / 클라우드 드라이브 주소 입력:** 드라이브/네트워크 경로, **Git 저장소 주소**, **클라우드 드라이브 폴더 링크**를 직접 입력합니다.
  - `D:\Queries`, `Z:\팀쿼리`, `\\server\share\queries` — 드라이브/UNC 경로
  - `https://github.com/owner/repo` — 저장소 전체
  - `https://github.com/owner/repo/tree/main/queries/MSSQL` — 특정 브랜치의 하위 폴더만 (브라우저 주소창 주소 그대로)
  - GitLab(`https://gitlab.회사.com/그룹/저장소/-/tree/브랜치/경로`)도 지원합니다.
  - Git 주소는 **내려받거나(clone) 폴더를 만들지 않고**, GitHub/GitLab API로 폴더 구조를 바로 읽어와 트리로 보여줍니다. 파일 내용은 클릭(복사)할 때 받아옵니다. Git 설치도 필요 없습니다.
  - Git 주소로 연결한 트리는 **읽기 전용**(간편 수정/되돌리기 비활성)이며, 🔄 버튼은 "원격에서 다시 읽기"로 동작합니다. 순서 변경/숨기기는 그대로 됩니다.
  - 비공개 저장소는 환경변수 `GITHUB_TOKEN`(GitHub) 또는 `GITLAB_TOKEN`(GitLab)에 액세스 토큰을 넣어 주세요.
  - **Google Drive** 폴더 링크(`https://drive.google.com/drive/folders/...`), **OneDrive · SharePoint · Teams** 폴더 링크
    (`https://회사.sharepoint.com/:f:/s/팀/...`, Teams 파일의 "링크 복사" 주소)도 같은 방식으로 내려받지 않고 바로 읽습니다.
    처음 한 번 브라우저 로그인 창이 뜨며, 로그인 정보는 이 PC의 Windows 계정으로 암호화해 저장됩니다.
* **🔑 계정 연결:** Google / Microsoft 계정 로그인·로그아웃과 앱 등록 정보(Client ID)를 설정합니다.
  처음 쓰는 팀은 관리자가 [`docs/CLOUD_AUTH_SETUP.md`](./docs/CLOUD_AUTH_SETUP.md)대로 Client ID를 한 번 발급해 공유하면 됩니다.

연결하면 폴더 구조가 그대로 트리로 나타납니다. (예: `MSSQL > 조회 > 테이블.sql`)

### 2. 클릭 한 번으로 복사하기
* **단일 복사:** 원하는 쿼리 항목을 **클릭**하면 즉시 클립보드에 복사됩니다. 바로 `Ctrl + V`로 붙여넣으세요.
* **여러 개 한 번에 복사:** `Ctrl` 또는 `Shift` 키를 누른 채 여러 항목을 선택하면, **기존 포맷이 깨지지 않고 주석 구분선과 함께** 한 번에 복사됩니다.

### 3. 내 입맛대로 정리하기
* **순서 변경:** 항목이나 폴더를 **드래그 앤 드롭**하여 원하는 순서로 바꿀 수 있습니다. (하위 폴더도 함께 이동하며, 컴퓨터를 재부팅해도 순서가 유지됩니다.)
* **간편 수정 / 되돌리기:** 항목에서 **우클릭 > 수정**으로 쿼리를 바로 고칠 수 있고, **기본으로 되돌리기**로 언제든 원복할 수 있습니다.
* **목록에서 숨기기:** **우클릭 > 숨기기**를 누르면 화면 목록에서만 사라지며, 실제 파일은 삭제되지 않습니다.
* **IDE 연동:** VS Code, DBeaver 등 평소 쓰는 툴에서 쿼리 파일을 수정하고 저장하면 Accio에도 **자동으로 즉시 반영**됩니다.

### 4. 화면 고정 및 백그라운드 실행
* **📌 핀 고정:** 상단 핀 버튼을 켜면 다른 프로그램 위에 항상 떠 있습니다.
* **트레이 숨기기:** `X` 버튼을 누르면 종료되지 않고 Windows 우측 하단 트레이로 숨어듭니다. 필요할 때 **트레이 아이콘을 더블클릭**하면 즉시 다시 열립니다.

---

## 🧪 테스트해보기 (내 쿼리 폴더 없이 바로 써보기)

본인의 DB 쿼리 폴더가 당장 없어도, 이 저장소에 포함된 **[`Samples/QueryRoot`](./Samples/QueryRoot)** 폴더로 바로 모든 기능을 써볼 수 있습니다.

clone이나 ZIP 다운로드 없이 `Accio.exe` 하나로 바로 됩니다. (저장소의 폴더 구조를 주소로 바로 읽어옵니다)

1. `Accio.exe` 실행 → **📁 버튼 > 🌐 경로 / Git / 클라우드 드라이브 주소 입력**을 누릅니다.
2. 아래 주소를 붙여넣고 **연결**을 누릅니다.
   ```
   https://github.com/haule21/Accio/tree/main/Samples/QueryRoot
   ```
3. MSSQL / PostgreSQL / Oracle 폴더별 예시 쿼리가 트리로 뜹니다. 클릭하면 복사, 드래그로 순서 변경, 우클릭 메뉴(간편 수정/되돌리기/숨기기)도 전부 이 샘플로 안전하게 테스트할 수 있습니다.
4. 🔄 버튼을 누르면 원격 저장소에서 최신 내용을 다시 읽어옵니다. (간편 수정/되돌리기까지 시험하려면 이 저장소를 받아 `Samples/QueryRoot`를 📂 로컬 폴더로 선택하세요.)

실제 업무에 쓰실 때는 📁 버튼(또는 빈 공간 우클릭 메뉴)에서 본인의 쿼리 폴더(로컬/네트워크 드라이브/UNC 공유 경로)를 고르거나, 팀 쿼리 저장소 주소를 입력하시면 됩니다.

---

## 🤖 AI 에이전트(MCP) 연결하기

Claude Desktop, Cursor 등 MCP를 지원하는 AI 툴 설정 파일에 아래처럼 경로만 등록하면, AI가 내가 정리한 쿼리 트리를 직접 검색하고 불러올 수 있습니다.

```json
{
  "mcpServers": {
    "accio": {
      "command": "C:\Tools\Accio.exe",
      "args": ["--mcp"]
    }
  }
}
```

---

## 🧑‍💻 개발자용 문서

| 문서 | 내용 |
| --- | --- |
| `docs/GOALS_AND_ARCHITECTURE.md` | 공통 목표 및 아키텍처 기준서 |
| `docs/CLOUD_AUTH_SETUP.md` | Google Drive / OneDrive·SharePoint·Teams 로그인(Client ID) 설정 |
| `docs/INTERFACE_CONTRACT.md` | Worker 간 공통 인터페이스 계약 |
| `Services/Core/AGENT_PROMPT.md` | [Worker 1] Core & FileSystem |
| `Forms/AGENT_PROMPT.md` | [Worker 2] WinForms UI |
| `Services/OsGit/AGENT_PROMPT.md` | [Worker 3] OS & Git |
| `Mcp/AGENT_PROMPT.md` | [Worker 4] MCP Server |
| `.github/AGENT_PROMPT.md` | [Worker 5] Build & Release |

---

## 📄 라이선스

이 프로젝트는 **MIT 라이선스가 아닙니다.** 개인적으로/회사 내부 업무용으로 빌드해서
쓰거나, 포크해서 자기 것만 수정해 쓰는 건 자유롭게 허용합니다. 다만 이 코드(또는
수정본)를 **판매하거나 유료 서비스로 제3자에게 제공하는 것**, **공개적으로
재배포하는 것**, **"Accio" 이름/로고를 자기 제품 홍보에 쓰는 것**은 저작권자의
사전 서면 허락 없이는 금지됩니다. 자세한 조건은 [`LICENSE`](./LICENSE) 파일을
확인해 주세요. 상업적 이용이나 재배포 관련 문의는 이 저장소에 Issue를 남겨주세요.
