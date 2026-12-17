# Accio 목표와 아키텍처

## 목표
DB 유지보수 쿼리를 폴더 트리로 보여주고 클릭 한 번으로 복사하는 초경량 Windows 트레이 팝업 + MCP 서버.

## 설계 원칙
1. 단일 exe 두 모드: 기본 = 창(트레이 상주, 하나만 실행), `--mcp` = stdio MCP 서버.
2. OS 기능 우선: WinForms, `NotifyIcon`, `FileSystemWatcher`, 클립보드, `git` CLI. 무거운 외부 라이브러리 배제.
3. 원본은 그대로: 쿼리 파일은 로컬/공유폴더/동기화 폴더/Git 저장소 원본을 그대로 읽는다. 순서·숨김·창 상태만 `%AppData%\Accio\state.json`.
4. 원본 포맷 무손실 복사: 다중 선택 시 들여쓰기·줄바꿈·인코딩 유지, 주석 구분선으로만 병합.
5. 인증을 직접 하지 않는다: PC에 로그인된 Git / OneDrive / Google Drive를 그대로 쓴다. API 키·OAuth 없음.
6. 응답 없는 경로에서 멈추지 않는다: 트리 읽기는 백그라운드, UI 스레드 경로 확인은 시간 제한.

## 소스 종류
| 소스 | 읽는 방법 | 쓰기 |
| --- | --- | --- |
| 로컬 / UNC 폴더 | 파일 시스템 + 변경 감시 | 간편 수정 가능 |
| Teams·SharePoint·OneDrive·Google Drive | PC 동기화 폴더로 변환 → 로컬과 동일 | 간편 수정 가능 |
| Git 주소 | GitHub/GitLab API 직접 읽기 | 읽기 전용, 🔄로 새로 읽기 |
