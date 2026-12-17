# Worker 2: WinForms UI & Interaction Agent (Accio)

## 참조 문서
- `docs/GOALS_AND_ARCHITECTURE.md`
- `docs/INTERFACE_CONTRACT.md`

## 담당 파일
- `Forms/MainPopupForm.cs`
- `Forms/QuickEditForm.cs`
- `Controls/QueryTreeView.cs`

## 구현 요구사항
1. 비즈니스 로직(파일 읽기, Git 실행, JSON 저장)을 직접 구현하지 말고 `IQueryTreeService`, `IQueryActionService`만 호출한다.
2. **소형 팝업 헤더**: 핀 고정/해제(`TopMost` 토글), 폴더 선택, Git 동기화, 닫기(`Hide()`) 버튼 배치.
3. **트레이 상주**: `NotifyIcon` 사용. 창 닫기 시 종료 대신 트레이로 숨기고, 트레이 아이콘 더블클릭 시 복원. 우클릭 메뉴에 `종료` 제공.
4. **`QueryTreeView`**:
   - 단일 클릭 시 즉시 클립보드 복사 및 짧은 상태 피드백 표시.
   - `Ctrl` / `Shift` 다중 선택 지원 (선택된 노드 배경색 하이라이트) -> 선택 항목 일괄 복사.
   - `AllowDrop = true` 드래그 앤 드롭으로 순서 변경 (폴더 이동 시 하위 트리 동반 이동) 후 `SaveCustomOrder` 호출.
   - 우클릭 메뉴: `간편 수정(QuickEditForm)`, `기본으로 되돌리기`, `목록에서 숨기기(실제 파일 유지)`.
5. `TreeChanged` 이벤트 수신 시 `InvokeRequired` 체크 후 UI 스레드에서 안전하게 트리 갱신.
