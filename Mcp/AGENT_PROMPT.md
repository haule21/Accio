# Worker 4: MCP Server Agent (Accio)

## 참조 문서
- `docs/GOALS_AND_ARCHITECTURE.md`
- `docs/INTERFACE_CONTRACT.md`

## 담당 파일
- `Program.cs`
- `Mcp/McpServerRunner.cs`
- `Mcp/QueryMcpTools.cs`

## 구현 요구사항
1. `Program.cs`에서 `args.Contains("--mcp")`일 때 WinForms GUI를 띄우지 않고 `McpServerRunner`만 실행한다.
2. Worker 1의 `IQueryTreeService`와 Worker 3의 `IQueryActionService`를 그대로 주입받아 GUI와 동일한 커스텀 순서·숨김 상태를 공유한다.
3. `stdio` 기반 MCP 툴 3종 제공:
   - `list_query_tree`: 현재 설정된 루트 폴더의 DB별 쿼리 트리 반환
   - `get_queries(paths[])`: 요청한 상대 경로들의 쿼리를 주석 구분 포맷으로 반환
   - `search_queries(keyword)`: 파일명 및 쿼리 본문 전체 검색 (로컬/UNC 공유폴더 포함)
4. **엄격 제약**: `Console.WriteLine`으로 디버그 로그 출력 금지 (`stdio` 프로토콜 오염 방지). 로그는 반드시 `Console.Error` 사용.
