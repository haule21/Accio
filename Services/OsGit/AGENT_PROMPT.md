# Worker 3: OS & Git Integration Agent (Accio)

## 참조 문서
- `docs/GOALS_AND_ARCHITECTURE.md`
- `docs/INTERFACE_CONTRACT.md`

## 담당 파일
- `Services/OsGit/ClipboardService.cs`
- `Services/OsGit/GitCliService.cs`
- `Services/OsGit/RevertService.cs`
- `Services/OsGit/StartupRegistryService.cs`

## 구현 요구사항
1. 외부 Git 라이브러리(`LibGit2Sharp` 등) 사용 금지. OS의 `git` CLI를 `Process.Start`로 비동기 호출한다.
2. **클립보드 조합 (`BuildCombinedQuery`)**:
   - 파일 원본 인코딩(UTF-8/EUC-KR)과 줄바꿈을 그대로 유지.
   - 여러 파일 선택 시 각 쿼리 상단에 `-- ==========================================\n-- [상대경로]\n-- ==========================================` 주석 헤더를 붙여 병합.
3. **되돌리기 (`RevertFileAsync`)**:
   - Git 저장소 내부 파일이면 `git checkout -- <path>` 실행.
   - Git 미연동 폴더면 최초 수정 직전 `%AppData%\Accio\backups`에 저장해둔 원본 파일로 복원.
4. **시작프로그램**: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 레지스트리에 `Accio` 등록/해제 기능 제공.
