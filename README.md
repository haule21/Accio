<p align="center">
  <img src="https://raw.githubusercontent.com/haule21/Accio/77d64c17fbbb1696fb8af29b2569c5a2671d3dd9/Assets/Accio-256.png" alt="Accio" width="128" height="128">
</p>

<h1 align="center">Accio</h1>

<p align="center">
  <b>자주 쓰는 쿼리를 폴더째 불러와 클릭 한 번으로 소환(복사)하는 Windows 트레이 도구</b><br>
  설치 없는 exe 하나 · 로컬/공유 폴더 · Git 주소 · Teams/OneDrive · AI용 MCP 서버
</p>

<p align="center">
  <img alt="Windows" src="https://img.shields.io/badge/Windows-10%20%7C%2011-5b2a86">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-512bd4">
  <img alt="MCP" src="https://img.shields.io/badge/MCP-stdio-f5a623">
</p>

---

## ✨ 이런 분께

DB 유지보수 쿼리(MSSQL, Oracle, PostgreSQL, Vertica …)를 메모장·위키·폴더 여기저기에 흩어 두고, 필요할 때마다 찾아서 복사하고 계셨다면.

* **폴더 그대로 트리로** — 정리해 둔 쿼리 폴더를 그대로 보여줍니다. 별도 DB나 가져오기 과정이 없습니다.
* **클릭 = 복사** — 항목을 누르면 바로 클립보드로. 여러 개를 고르면 `-- [경로]` 주석으로 구분해 한 번에 복사합니다. 들여쓰기·줄바꿈·인코딩(UTF-8/CP949) 그대로.
* **어디에 있든 연결** — 내 PC, 공유 폴더, GitHub/GitLab 주소(clone 없이 바로 읽기), Teams·SharePoint·OneDrive·Google Drive 동기화 폴더.
* **API 키 없음** — 이미 PC에 로그인된 Git · OneDrive · Google Drive를 그대로 씁니다.
* **AI 에이전트와 공유** — `Accio.exe --mcp`로 같은 쿼리 트리를 Claude·Cursor 등에 MCP 도구로 제공합니다.
* **가볍게 상주** — 트레이에 숨어 있다가 필요할 때 띄우고, 📌로 다른 창 위에 고정.

---

## 📥 설치하기 (새 PC 기준)

### 필요한 것
| 항목 | 내용 |
| --- | --- |
| OS | Windows 10 / 11 (64비트) |
| 런타임 | **.NET 8 데스크톱 런타임** (x64) — Accio exe에 포함되어 있지 않아 한 번 설치가 필요합니다 |
| 선택 | Git 저장소 주소로 연결할 때 비공개 저장소라면 [Git for Windows](https://git-scm.com/download/win) (공개 저장소는 필요 없음) |

### 1단계. .NET 8 데스크톱 런타임 설치
이미 설치되어 있는지 먼저 확인하려면 **PowerShell**에서:
```powershell
dotnet --list-runtimes
```
결과에 `Microsoft.WindowsDesktop.App 8.x.x` 줄이 있으면 2단계로 넘어가세요. (`dotnet`을 찾을 수 없다고 나오면 설치되지 않은 것입니다)

설치 방법은 둘 중 하나:
* **명령어로:** PowerShell에서
  ```powershell
  winget install Microsoft.DotNet.DesktopRuntime.8
  ```
* **직접 받기:** [.NET 8 다운로드 페이지](https://dotnet.microsoft.com/download/dotnet/8.0) → 오른쪽 **".NET Desktop Runtime 8.0.x"** → **Windows x64 설치 관리자**를 받아 실행

> 설치하지 않고 Accio를 실행하면 "이 애플리케이션을 실행하려면 .NET을 설치해야 합니다" 창이 뜹니다. 창의 **예**를 누르면 같은 다운로드 페이지가 열립니다.

### 2단계. Accio.exe 받기
**방법 A — 만들어진 exe 받기 (간단)**
1. [Releases 페이지](https://github.com/haule21/Accio/releases/latest)에서 **`Accio.exe`**(또는 `Accio.zip`)를 받습니다.
2. `C:\Tools\Accio\` 처럼 **고정된 폴더**를 만들어 그 안에 둡니다.
   * 다운로드 폴더나 바탕화면에 두고 쓰면 나중에 정리하다 지우기 쉽습니다.
   * zip으로 받았다면 압축을 풀어 `Accio.exe`만 옮기면 됩니다.

> Releases 페이지에 파일이 아직 없다면 아래 방법 B로 직접 만들 수 있습니다.

**방법 B — 소스에서 직접 만들기**
1. 필요한 도구 설치 (PowerShell):
   ```powershell
   winget install Git.Git
   winget install Microsoft.DotNet.SDK.8
   ```
   설치 후 **PowerShell 창을 닫고 새로 엽니다.** (새 명령어 경로가 적용되도록)
2. 소스를 받아 exe를 만듭니다:
   ```powershell
   cd $HOME
   git clone https://github.com/haule21/Accio.git
   cd Accio
   dotnet publish Accio.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
   ```
   * Git 없이 하려면 저장소 페이지의 **Code → Download ZIP**으로 받아 압축을 풀고, 그 폴더에서 `dotnet publish ...` 줄만 실행하면 됩니다.
3. 만들어진 `publish\Accio.exe`를 `C:\Tools\Accio\` 같은 고정 폴더로 옮깁니다. `Accio.exe` 파일 하나(약 1 MB)만 있으면 되고, 같이 생기는 `Accio.pdb`는 필요 없습니다.

### 3단계. 처음 실행
1. `Accio.exe`를 **더블클릭**합니다. 설치 과정은 없습니다.
2. 처음 실행할 때 나올 수 있는 창:
   * **"Windows의 PC 보호" (파란 창):** 서명되지 않은 exe라서 뜹니다. **추가 정보 → 실행**을 누르세요.
   * 인터넷에서 받은 파일이 실행되지 않으면: `Accio.exe` 우클릭 → **속성** → 아래쪽 **차단 해제** 체크 → 확인.
3. 화면 가운데에 Accio 창이 뜹니다. 작업 표시줄에는 나오지 않고 **오른쪽 아래 트레이(시계 옆)**에 아이콘이 생깁니다. 트레이 아이콘이 안 보이면 `^`(숨겨진 아이콘 표시)를 눌러 보세요.
4. 상단 **📁 버튼 → 📂 폴더 선택**으로 쿼리 폴더를 고르거나, **🔗 주소로 연결**로 Git · Teams 주소를 붙여넣으면 끝입니다.
   * 쿼리 폴더가 아직 없다면 아래 [🧪 테스트해보기](#-테스트해보기-내-쿼리-폴더-없이-바로-써보기)의 샘플 주소로 바로 써볼 수 있습니다.

### Windows 시작할 때 자동 실행 (선택)
1. `Win + R` → `shell:startup` 입력 → 확인 (시작 프로그램 폴더가 열림)
2. `Accio.exe`를 **마우스 오른쪽 버튼으로 끌어다 놓고** → **여기에 바로 가기 만들기**

### 업데이트 / 삭제
* **업데이트:** 새 `Accio.exe`로 파일을 덮어쓰고 실행하면 됩니다. 실행 중이라 덮어쓸 수 없다면 트레이 아이콘 우클릭 → **종료** 후 다시 시도하세요. (새 exe를 실행하면 떠 있던 이전 Accio는 자동으로 닫힙니다)
* **삭제:** 트레이에서 종료 → `Accio.exe` 삭제. 설정까지 지우려면 `%AppData%\Accio` 폴더도 삭제하세요. (순서·숨김·창 위치·설정이 저장된 곳이며, 쿼리 파일 자체는 건드리지 않습니다)

---

## 🚀 기본 사용법

### 1. 쿼리 폴더 연결하기
상단 **[📁]** 버튼에서 고릅니다.

* **📂 폴더 선택** — 내 PC, 공유 폴더(`\\서버\쿼리`)에서 폴더를 고릅니다.
* **🔗 주소로 연결** — 경로나 주소를 붙여넣습니다.

| 붙여넣는 것 | 예 | 로그인 |
| --- | --- | --- |
| 드라이브 · 네트워크 경로 | `D:\쿼리`, `\\서버\공유폴더` | 필요 없음 |
| Git 저장소 | `https://github.com/이름/저장소`<br>`https://github.com/이름/저장소/tree/main/쿼리` | 공개: 필요 없음 · 비공개: **이 PC의 Git 로그인**을 그대로 사용 |
| Teams · SharePoint · OneDrive 폴더 | 폴더를 열었을 때 브라우저 주소창의 주소 | **PC의 OneDrive 앱**이 동기화한 폴더를 찾아 엽니다 |
| Google Drive 폴더 | `https://drive.google.com/drive/folders/...` | **PC용 Google Drive**(G:)에서 같은 폴더를 고릅니다 |

* Accio는 API 키나 별도 로그인을 받지 않습니다. 이미 PC에 로그인된 Git · OneDrive · Google Drive를 그대로 씁니다.
* Teams/SharePoint 폴더가 PC에 없다면 브라우저에서 그 폴더의 **[동기화]** 또는 **[내 파일에 바로 가기 추가]**를 한 번 눌러 주세요.
  주소 입력창 아래 **"이 PC의 클라우드 폴더"** 목록에서 바로 고를 수도 있습니다.
* Git 주소는 내려받지(clone) 않고 폴더 구조를 바로 읽습니다. 읽기 전용이며 🔄로 새로 불러옵니다.
* 주소로 연결하면 빈 공간 우클릭 메뉴의 **"탐색기에서 열기"가 "🔗 주소로 이동"**으로 바뀝니다.

### 버튼 색 안내
맨 위 보라색 바는 창을 옮기는 곳이고, 오른쪽 **✕는 닫기**(트레이에서 계속 실행)입니다.

| 버튼 | 색 | 의미 |
| --- | --- | --- |
| 📌 | 흰색 / **노랑** | 고정 꺼짐 / **항상 위에 고정** |
| 📁 | 파랑 | 폴더 열기 · 주소로 연결 |
| 📋 / 🔒 | **초록** / 빨강 | 클릭하면 복사 / 복사 꺼짐 |
| 🔄 | **청록** / 회색 | 새로고침 가능 / 꺼짐 (Git 주소로 연결했을 때만 켜짐) |
| ⚙ | 흰색 | 설정 |

### 2. 클릭 한 번으로 복사하기
* **단일 복사:** 원하는 쿼리 항목을 **클릭**하면 즉시 클립보드에 복사됩니다. 바로 `Ctrl + V`로 붙여넣으세요.
* **여러 개 한 번에 복사:** `Ctrl` 또는 `Shift` 키를 누른 채 여러 항목을 선택하면, **기존 포맷이 깨지지 않고 주석 구분선과 함께** 한 번에 복사됩니다.
* **폴더 펼치기:** 폴더는 처음에 모두 닫혀 있어요. 폴더를 클릭하면 열리고 닫힙니다. 빈 곳을 우클릭하면 **모두 펼치기 / 모두 닫기**.
* **⚙ 설정:** 헤더 오른쪽 ⚙ 버튼에서 바꿀 수 있어요.

  | 설정 | 기본 |
  | --- | --- |
  | 여러 파일 붙여넣기 시 구분 주석 | 켜짐 |
  | 더블클릭해야 복사 | 꺼짐 (한 번 클릭으로 복사) |
  | 파일 여러 개 선택 | 켜짐 |

### 3. 내 입맛대로 정리하기
* **순서 변경:** 같은 폴더 안에서 항목이나 폴더를 **드래그 앤 드롭**하여 원하는 순서로 바꿀 수 있습니다. 앱을 다시 켜도 순서가 유지됩니다. (실제 파일 위치는 바뀌지 않습니다)
* **간편 수정 / 되돌리기:** 항목에서 **우클릭 > 간편 수정**으로 쿼리를 바로 고칠 수 있고, Git으로 관리되는 폴더라면 **기본으로 되돌리기**로 원복할 수 있습니다.
* **목록에서 숨기기:** **우클릭 > 목록에서 숨기기**를 누르면 화면 목록에서만 사라지며, 실제 파일은 삭제되지 않습니다.
* **큰 파일 확인:** 1 MB 또는 5,000줄이 넘는 파일은 복사 전에 한 번 더 물어봅니다.
* **IDE 연동:** VS Code, DBeaver 등 평소 쓰는 툴에서 쿼리 파일을 수정하고 저장하면 Accio에도 **자동으로 즉시 반영**됩니다.

### 4. 화면 고정 및 백그라운드 실행
* **📌 핀 고정:** 상단 핀 버튼을 켜면 다른 프로그램 위에 항상 떠 있습니다.
* **닫기 = 트레이로:** 맨 위 바의 `✕`를 누르면 종료되지 않고 Windows 우측 하단 트레이로 숨어듭니다. 필요할 때 **트레이 아이콘을 더블클릭**하면 즉시 다시 열립니다. 완전히 끄려면 트레이 아이콘 우클릭 > **종료**.
* **하나만 실행:** Accio를 다시 실행하면 이전에 떠 있던 Accio는 자동으로 닫히고 새로 실행한 것만 남습니다.

---

## 🧪 테스트해보기 (내 쿼리 폴더 없이 바로 써보기)

본인의 DB 쿼리 폴더가 당장 없어도, 이 저장소에 포함된 **[`Samples/QueryRoot`](./Samples/QueryRoot)** 폴더로 바로 모든 기능을 써볼 수 있습니다.

clone이나 ZIP 다운로드 없이 `Accio.exe` 하나로 바로 됩니다. (저장소의 폴더 구조를 주소로 바로 읽어옵니다)

1. `Accio.exe` 실행 → **📁 버튼 > 🔗 주소로 연결**을 누릅니다.
2. 아래 주소를 붙여넣고 **연결**을 누릅니다.
   ```
   https://github.com/haule21/Accio/tree/main/Samples/QueryRoot
   ```
3. MSSQL / PostgreSQL / Oracle 폴더별 예시 쿼리가 트리로 뜹니다. 폴더를 클릭해 펼치고, 파일을 클릭하면 복사됩니다. 드래그로 순서 변경, 숨기기도 이 샘플로 안전하게 테스트할 수 있습니다.
4. 🔄 버튼을 누르면 원격 저장소에서 최신 내용을 다시 읽어옵니다. (간편 수정/되돌리기까지 시험하려면 이 저장소를 받아 `Samples/QueryRoot`를 📂 폴더 선택으로 고르세요.)

실제 업무에 쓰실 때는 📁 버튼(또는 빈 공간 우클릭 메뉴)에서 본인의 쿼리 폴더를 고르거나, 팀 저장소 · Teams 폴더 주소로 연결하시면 됩니다.

---

## 🤖 AI 에이전트(MCP) 연결하기

Claude Desktop, Cursor 등 MCP를 지원하는 AI 툴에 Accio를 등록하면, AI가 내가 정리한 쿼리 트리를 직접 검색하고 불러옵니다.
AI 툴은 **Accio 창에서 마지막으로 연결한 폴더**를 그대로 씁니다. (먼저 Accio를 한 번 실행해 폴더를 연결해 두세요)

설정 파일 위치:
| AI 툴 | 설정 파일 |
| --- | --- |
| Claude Desktop | `%APPDATA%\Claude\claude_desktop_config.json` (설정 → 개발자 → 설정 편집) |
| Cursor | `%USERPROFILE%\.cursor\mcp.json` |

아래 내용을 넣고 AI 툴을 다시 시작합니다. 경로는 실제 `Accio.exe` 위치로 바꾸고, JSON에서는 `\`를 `\\`로 두 번 씁니다.
```json
{
  "mcpServers": {
    "accio": {
      "command": "C:\\Tools\\Accio\\Accio.exe",
      "args": ["--mcp"]
    }
  }
}
```

제공되는 도구: `list_query_tree`(트리 보기), `get_queries`(쿼리 내용 가져오기), `search_queries`(이름·내용 검색)

---

## 💻 개발자용 문서

작업을 시작할 때는 루트의 [`AGENT_PROMPT.md`](./AGENT_PROMPT.md)를 먼저 읽고, 작업할 폴더의 `AGENT_PROMPT.md` 하나만 보고 진행하면 됩니다.

| 문서 | 내용 |
| --- | --- |
| `AGENT_PROMPT.md` | 전체 안내 · 폴더 지도 · 공통 규칙 |
| `Forms/`, `Controls/`, `Models/`, `Mcp/`, `Assets/`, `Tests/` … 각 폴더의 `AGENT_PROMPT.md` | 그 폴더의 역할, 동작 규칙, 남은 일 |
| `docs/GOALS_AND_ARCHITECTURE.md` | 목표와 설계 원칙 |
| `docs/INTERFACE_CONTRACT.md` | 폴더 간 인터페이스 |

---

## 📄 라이선스

이 프로젝트는 **MIT 라이선스가 아닙니다.** 개인적으로/회사 내부 업무용으로 빌드해서
쓰거나, 포크해서 자기 것만 수정해 쓰는 건 자유롭게 허용합니다. 다만 이 코드(또는
수정본)를 **판매하거나 유료 서비스로 제3자에게 제공하는 것**, **공개적으로
재배포하는 것**, **"Accio" 이름/로고를 자기 제품 홍보에 쓰는 것**은 저작권자의
사전 서면 허락 없이는 금지됩니다. 자세한 조건은 [`LICENSE`](./LICENSE) 파일을
확인해 주세요. 상업적 이용이나 재배포 관련 문의는 이 저장소에 Issue를 남겨주세요.
