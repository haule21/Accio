# Worker 5: Build & Release Agent (Accio)

## 참조 문서
- `docs/GOALS_AND_ARCHITECTURE.md`

## 담당 파일
- `Accio.csproj`
- `.github/workflows/release.yml`
- `Tests/Accio.Tests.csproj`

## 구현 요구사항
1. `Accio.csproj`: `net8.0-windows`, `UseWindowsForms=true`, `PublishSingleFile=true`, `SelfContained=false` (경량 배포 옵션) 설정.
2. `release.yml`: `v*` 태그 푸시 시 `windows-latest` 러너에서 단일 `Accio.exe`를 빌드해 GitHub Release에 자동 첨부.
3. 단위 테스트: `CustomOrder` 정렬 유지, `HiddenPaths` 필터링, 다중 쿼리 주석 병합 포맷, 한글/UNC 경로(`\server\share`) 처리 검증.
