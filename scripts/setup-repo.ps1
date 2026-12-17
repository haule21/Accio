[CmdletBinding()]
param(
    [string]$RepoName = 'Accio',
    [string]$Branch   = 'main'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
Write-Host "[Accio] 프로젝트 루트: $root"

foreach ($exe in @('git', 'gh')) {
    if (-not (Get-Command $exe -ErrorAction SilentlyContinue)) {
        throw "'$exe' 명령을 찾을 수 없습니다. 설치 후 다시 실행해 주세요. (winget install Git.Git / GitHub.cli)"
    }
}

gh auth status
if (-not $?) { throw "GitHub CLI 로그인이 필요합니다. 'gh auth login'을 먼저 실행해 주세요." }

if (Test-Path (Join-Path $root '.git')) {
    Write-Host "[Accio] 이미 Git 저장소입니다. 초기화를 건너뜁니다."
} else {
    git init -b $Branch
    if (-not $?) { throw 'git init 실패' }
}

git add -A
if (-not $?) { throw 'git add 실패' }

git diff --cached --quiet
if ($LASTEXITCODE -eq 0) {
    Write-Host "[Accio] 커밋할 변경 사항이 없습니다."
} else {
    git commit -m 'chore: Accio 저장소 초기 구조 및 Worker 지시서 추가'
    if (-not $?) { throw 'git commit 실패' }
}

$hasOrigin = (git remote) -contains 'origin'
if ($hasOrigin) {
    Write-Host "[Accio] origin 원격이 이미 존재합니다. 푸시만 진행합니다."
    git push -u origin $Branch
    if (-not $?) { throw 'git push 실패' }
} else {
    gh repo create $RepoName --private --source=. --remote=origin --push
    if (-not $?) { throw 'gh repo create 실패' }
}

Write-Host ''
Write-Host "[Accio] 완료! 저장소 주소:"
gh repo view --json url --jq .url
