# Accio 공통 목표 및 아키텍처

## 1. 프로젝트 목표
DB 유지보수 쿼리(.sql, .txt)를 트리 구조로 관리하고, 클릭 한 번으로 클립보드에 복사해 바로 붙여넣을 수 있는 초경량 Windows 트레이 팝업 앱 + MCP 서버(**Accio**)를 개발한다.

## 2. 핵심 설계 원칙
1. **단일 EXE 듀얼 모드**: C# (.NET 8) WinForms 기반 단일 실행 파일(`Accio.exe`).
   - 기본 실행: 소형 팝업 GUI + 트레이 상주
   - `--mcp` 인자 실행: GUI 없이 `stdio` 기반 MCP 서버로 동작
2. **OS 내장 기능 우선**: 외부 무거운 라이브러리(Electron, LibGit2Sharp 등) 배제. Windows API(`TopMost`, `NotifyIcon`, `FileSystemWatcher`, `Clipboard`, `git` CLI) 적극 활용.
3. **데이터와 파일시스템 분리**:
   - 실제 쿼리 파일은 로컬/공유폴더/Git 저장소 원본 유지 (IDE 수정 시 즉시 반영).
   - 커스텀 순서, 숨김(논리 삭제) 목록, 창 위치/핀 상태는 `%AppData%\Accio\state.json`에 별도 저장.
4. **원본 포맷 무손실**: 다중 선택(Ctrl/Shift) 복사 시 들여쓰기·줄바꿈·인코딩을 유지하며 주석 구분선으로만 병합.
