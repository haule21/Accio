<#
.SYNOPSIS
    Accio 저장소를 초기화하고 GitHub Private Repository에 첫 커밋을 푸시합니다.
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\setup-repo.ps1
    powershell -ExecutionPolicy Bypass -File .\scripts\setup-repo.ps1 -RepoName Accio
#>
[CmdletBinding()]
param(
    [string]$RepoName = 'Accio',
    [string]$Branch   = 'main'
)

$ErrorActionPreference = 'Stop'

# 스크립트 위치 기준으로 프로젝트 루트(= scripts의 상위)로 이동
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
Write-Host "[Accio] 프로젝트 루트: $root"

# 1. 필수 CLI 확인
foreach ($exe in @('git', 'gh')) {
    if (-not (Get-Command $exe -ErrorAction SilentlyContinue)) {
        throw "'$exe' 명령을 찾을 수 없습니다. 설치 후 다시 실행해 주세요. (winget install Git.Git / GitHub.cli)"
    }
}

# 2. gh 로그인 확인
gh auth status
if (-not $?) { throw "GitHub CLI 로그인이 필요합니다. 'gh auth login'을 먼저 실행해 주세요." }

# 3. Git 초기화
if (Test-Path (Join-Path $root '.git')) {
    Write-Host "[Accio] 이미 Git 저장소입니다. 초기화를 건너뜁니다."
} else {
    git init -b $Branch
    if (-not $?) { throw 'git init 실패' }
}

# 4. 첫 커밋 (변경 사항이 있을 때만)
git add -A
if (-not $?) { throw 'git add 실패' }

git diff --cached --quiet
if ($LASTEXITCODE -eq 0) {
    Write-Host "[Accio] 커밋할 변경 사항이 없습니다."
} else {
    git commit -m 'chore: Accio 저장소 초기 구조 및 Worker 지시서 추가'
    if (-not $?) { throw 'git commit 실패' }
}

# 5. 원격 저장소 생성 및 푸시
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
