# 클라우드 드라이브 로그인 설정 (Google Drive / OneDrive · SharePoint · Teams)

Accio는 인증이 필요한 클라우드 드라이브 폴더 링크를 **내려받지 않고 API로 폴더 구조를 바로 읽습니다.**
로그인은 표준 OAuth 2.0(Authorization Code + PKCE, 데스크톱 루프백 리디렉트) 방식으로,
기본 브라우저에서 로그인하면 Accio가 토큰을 받아 **Windows DPAPI로 암호화**해
`%AppData%\Accio\tokens.dat`에 저장하고, 만료되면 자동으로 갱신합니다. 비밀번호는 Accio가 보지 않습니다.

로그인을 하려면 OAuth 앱 등록 정보(Client ID)가 한 번 필요합니다.
**팀에서 한 사람(관리자/개발자)이 등록**하고, 팀원들은 받은 ID를 **📁 > 🔑 계정 연결**에 붙여넣기만 하면 됩니다.
(환경변수 `ACCIO_GOOGLE_CLIENT_ID`, `ACCIO_GOOGLE_CLIENT_SECRET`, `ACCIO_MS_CLIENT_ID`, `ACCIO_MS_TENANT`로 배포해도 됩니다.)

---

## Google Drive

1. [Google Cloud Console](https://console.cloud.google.com/) → 프로젝트 생성(또는 선택)
2. **API 및 서비스 > 라이브러리**에서 **Google Drive API** 사용 설정
3. **OAuth 동의 화면** 구성
   - 회사 Google Workspace 안에서만 쓸 경우 사용자 유형 **내부**
   - 범위(Scope): `.../auth/drive.readonly`, `openid`, `email`
   - 외부 + 테스트 상태라면 **테스트 사용자**에 팀원 계정을 추가
4. **사용자 인증 정보 > 사용자 인증 정보 만들기 > OAuth 클라이언트 ID**
   - 애플리케이션 유형: **데스크톱 앱**
5. 만들어진 **클라이언트 ID**와 **클라이언트 보안 비밀번호**를 Accio의 🔑 계정 연결 > Google Drive 칸에 입력 → **로그인**

> 데스크톱 앱의 "보안 비밀번호"는 Google 정책상 비밀로 취급되지 않는 값이라 팀원에게 공유해도 됩니다.

사용 가능한 링크 예:
- `https://drive.google.com/drive/folders/<폴더ID>` (공유 드라이브 포함)
- `https://drive.google.com/file/d/<파일ID>/view` (파일 하나)

Google 문서/스프레드시트 같은 Google 전용 형식은 제외되고, `.sql`, `.txt` 등 일반 파일만 표시됩니다.

---

## Microsoft (OneDrive · SharePoint · Teams)

Teams 채널의 파일은 실제로 SharePoint에 저장되므로, 같은 Microsoft 로그인으로 읽습니다.

1. [Azure Portal](https://portal.azure.com/) → **Microsoft Entra ID > 앱 등록 > 새 등록**
   - 지원되는 계정 유형: 회사 계정만이면 "이 조직 디렉터리만", 개인 OneDrive도 쓰려면
     "모든 조직 디렉터리의 계정 및 개인 Microsoft 계정"
   - 리디렉션 URI: 플랫폼 **공용 클라이언트/네이티브(모바일 및 데스크톱)**, 값 `http://localhost`
2. **인증** 메뉴에서 **공용 클라이언트 흐름 허용 = 예**
3. **API 권한 > 권한 추가 > Microsoft Graph > 위임된 권한**:
   `Files.Read.All`, `User.Read`, `offline_access`
   - 회사 정책상 사용자 동의가 막혀 있으면 관리자가 **관리자 동의 허용**을 눌러 주세요.
4. **개요**의 **애플리케이션(클라이언트) ID**를 Accio의 🔑 계정 연결 > Microsoft 칸에 입력
   - 테넌트: 비워두면 `common`. "이 조직 디렉터리만"으로 등록했다면 **디렉터리(테넌트) ID** 또는 회사 도메인 입력
5. **로그인**

사용 가능한 링크 예:
- SharePoint/Teams 폴더의 **링크 복사** 주소: `https://회사.sharepoint.com/:f:/s/팀/Exxxx...`
- SharePoint 문서 라이브러리 화면 주소: `https://회사.sharepoint.com/sites/팀/Shared Documents/Forms/AllItems.aspx?id=...`
- 폴더 주소: `https://회사.sharepoint.com/sites/팀/Shared Documents/Queries`
- Teams 파일 링크: `https://teams.microsoft.com/l/file/...?objectUrl=...`
- OneDrive: `https://1drv.ms/f/...`, `https://회사-my.sharepoint.com/...`

> Teams **채널 링크**(`/l/channel/...`)에는 파일 위치가 없어서 읽을 수 없습니다.
> Teams [파일] 탭에서 폴더의 **… > 링크 복사** 또는 **SharePoint에서 열기**로 연 주소를 사용하세요.

---

## MCP 모드(`--mcp`)

MCP 모드는 브라우저 로그인을 띄우지 않고, Accio 앱에서 로그인해 저장된 토큰만 사용합니다.
"로그인이 필요합니다" 오류가 나면 Accio 앱을 실행해 🔑 계정 연결에서 먼저 로그인하세요.

## 로그아웃 / 초기화

- 🔑 계정 연결 화면의 **로그아웃** 버튼
- 또는 `%AppData%\Accio\tokens.dat` 삭제 (설정은 `auth.json`)
