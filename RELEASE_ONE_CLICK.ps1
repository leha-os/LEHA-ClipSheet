# Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
# One-Click Release Automation for LEHA ClipSheet (Windows PowerShell 5.1+)
param(
    [string]$Repo = "",
    [switch]$Public,
    [ValidateSet("private", "public")][string]$Visibility = "private"
)

$ErrorActionPreference = "Stop"
$ProjectRoot = $PSScriptRoot
Set-Location $ProjectRoot

if ($Public.IsPresent) {
    $Visibility = "public"
}

# Refresh PATH so newly installed CLI tools are always visible in current session
$machinePath = [System.Environment]::GetEnvironmentVariable("Path", "Machine")
$userPath = [System.Environment]::GetEnvironmentVariable("Path", "User")
if ($machinePath -or $userPath) {
    $env:Path = "$machinePath;$userPath"
}
if (-not (Get-Command "keytool" -ErrorAction SilentlyContinue)) {
    $jdkBin = Get-ChildItem "C:\Program Files\Eclipse Adoptium\jdk-*\bin", "C:\Program Files\Java\jdk-*\bin", "C:\Program Files\Microsoft\jdk-*\bin" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($jdkBin) {
        $env:Path = "$($jdkBin.FullName);$env:Path"
    }
}

function Invoke-Checked {
    param([scriptblock]$Command, [string]$ErrorMessage)
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        & $Command
        $code = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $prevPref
    }
    if ($code -ne 0) {
        Write-Host "[ERROR] $ErrorMessage (exit code $code)" -ForegroundColor Red
        exit 1
    }
}

function Require-Command {
    param([string]$Name, [string]$InstallHint)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        Write-Host "[ERROR] Required tool '$Name' is not installed or not in PATH." -ForegroundColor Red
        Write-Host "Install hint: $InstallHint" -ForegroundColor Yellow
        exit 1
    }
}

Write-Host "=== LEHA ClipSheet One-Click Release ===" -ForegroundColor Cyan
Require-Command "git" "winget install --id Git.Git -e"
Require-Command "gh" "winget install --id GitHub.cli -e"

# 1. Verify project files and XML integrity before touching GitHub
$requiredPaths = @(
    "version.json",
    "windows\src\LEHA.ClipSheet\LEHA.ClipSheet.csproj",
    "windows\installer\ClipSheet.iss",
    ".github\workflows\build-release.yml",
    "windows\src\LEHA.ClipSheet\Resources\ClipSheet.ico"
)
foreach ($rel in $requiredPaths) {
    $full = Join-Path $ProjectRoot $rel
    if (-not (Test-Path $full)) {
        Write-Host "[ERROR] Missing required project file: $rel" -ForegroundColor Red
        exit 1
    }
}
try {
    [xml]$csprojXml = Get-Content (Join-Path $ProjectRoot "windows\src\LEHA.ClipSheet\LEHA.ClipSheet.csproj") -Raw
    if (-not $csprojXml.Project) { throw "Invalid root element" }
} catch {
    Write-Host "[ERROR] LEHA.ClipSheet.csproj is malformed XML: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

# 2. Verify GitHub CLI authentication
$prevEap = $ErrorActionPreference
$ErrorActionPreference = "Continue"
$null = gh auth status 2>&1
$authCode = $LASTEXITCODE
$ErrorActionPreference = $prevEap
if ($authCode -ne 0) {
    Write-Host "[ERROR] GitHub CLI is not authenticated. Run: gh auth login" -ForegroundColor Red
    exit 1
}

# 3. Read version metadata dynamically
$meta = Get-Content (Join-Path $ProjectRoot "version.json") -Raw | ConvertFrom-Json
$AppName = $meta.appName
$VersionName = $meta.versionName
$VersionCode = $meta.versionCode
$Tag = "v$VersionName"

Write-Host "Project: $AppName v$VersionName (build $VersionCode)" -ForegroundColor Green

# 4. Resolve or create GitHub repository (default owner: leha-os)
if ([string]::IsNullOrWhiteSpace($Repo)) {
    if (Test-Path ".git") {
        $ErrorActionPreference = "Continue"
        $originUrl = (git remote get-url origin 2>$null)
        $originCode = $LASTEXITCODE
        $ErrorActionPreference = "Stop"
        if ($originCode -eq 0 -and $originUrl -match 'github\.com[:/]([^/]+/[^/.]+?)(?:\.git)?$') {
            $Repo = $Matches[1]
        }
    }
}
if ([string]::IsNullOrWhiteSpace($Repo)) {
    $Repo = if ($meta.defaultRepo) { $meta.defaultRepo } else { "leha-os/LEHA-ClipSheet" }
}
Write-Host "Target GitHub Repository: $Repo ($Visibility)" -ForegroundColor Cyan

if (-not (Test-Path ".git")) {
    Invoke-Checked { git init | Out-Null } "Failed to initialize Git repository."
    Invoke-Checked { git branch -M main | Out-Null } "Failed to set branch main."
}

$ErrorActionPreference = "Continue"
$null = gh repo view $Repo 2>&1
$repoExists = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = "Stop"

if (-not $repoExists) {
    Write-Host "Creating GitHub repository $Repo ($Visibility)..." -ForegroundColor Cyan
    $visFlag = if ($Visibility -eq "public") { "--public" } else { "--private" }
    Invoke-Checked {
        gh repo create $Repo $visFlag --source=. --remote=origin --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Sheet. Windows Desktop and Android."
    } "Failed to create repository $Repo."
}

$remoteUrl = "https://github.com/$Repo.git"
$ErrorActionPreference = "Continue"
$null = git remote get-url origin 2>&1
$hasOrigin = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = "Stop"
if (-not $hasOrigin) {
    Invoke-Checked { git remote add origin $remoteUrl } "Failed to add remote origin."
} else {
    Invoke-Checked { git remote set-url origin $remoteUrl } "Failed to update remote origin."
}

# Update repository metadata & topics when permissions allow
$ErrorActionPreference = "Continue"
$null = gh repo edit $Repo `
    --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Sheet. Windows Desktop and Android." `
    --add-topic "leha-clipsheet" `
    --add-topic "clipsheet" `
    --add-topic "clipboard-manager" `
    --add-topic "google-sheets" `
    --add-topic "windows" `
    --add-topic "android" `
    --add-topic "productivity" 2>&1
$ErrorActionPreference = "Stop"

# Optional Android signing keystore sync (never fails if local JDK is absent and GitHub secrets already exist)
$SigningDir = Join-Path $env:USERPROFILE "LEHA-Signing-Backup\LEHA-ClipSheet"
$KeystorePath = Join-Path $SigningDir "clipsheet-release.jks"
$CredsPath = Join-Path $SigningDir "signing-credentials.json"
$KeyAlias = "leha-clipsheet"

$ErrorActionPreference = "Continue"
$secretListText = (gh secret list --repo $Repo 2>$null | Out-String)
$hasRemoteAndroidSecret = ($secretListText -match "ANDROID_KEYSTORE_BASE64")
$ErrorActionPreference = "Stop"

if ((Test-Path $KeystorePath) -and (Test-Path $CredsPath)) {
    Write-Host "Uploading local Android release keystore secrets to GitHub Actions..." -ForegroundColor Cyan
    $creds = Get-Content $CredsPath -Raw | ConvertFrom-Json
    $ksB64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($KeystorePath))
    $ksB64 | gh secret set ANDROID_KEYSTORE_BASE64 --repo $Repo
    $creds.storePassword | gh secret set ANDROID_STORE_PASSWORD --repo $Repo
    $creds.alias | gh secret set ANDROID_KEY_ALIAS --repo $Repo
    $creds.keyPassword | gh secret set ANDROID_KEY_PASSWORD --repo $Repo
} elseif (-not $hasRemoteAndroidSecret -and (Get-Command "keytool" -ErrorAction SilentlyContinue)) {
    Write-Host "Generating private Android release keystore outside repository..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $SigningDir | Out-Null
    $rng = New-Object System.Security.Cryptography.RNGCryptoServiceProvider
    $bytes = New-Object byte[] 24
    $rng.GetBytes($bytes)
    $StorePass = ([Convert]::ToBase64String($bytes) -replace '[^a-zA-Z0-9]', '')
    & keytool -genkeypair -v -keystore $KeystorePath -storetype PKCS12 -alias $KeyAlias -keyalg RSA -keysize 2048 -validity 10000 -storepass $StorePass -keypass $StorePass -dname "CN=LEHA ClipSheet, OU=Engineering, O=Le Ha, L=Ho Chi Minh City, C=VN"
    if ($LASTEXITCODE -eq 0 -and (Test-Path $KeystorePath)) {
        @{ alias = $KeyAlias; storePassword = $StorePass; keyPassword = $StorePass } | ConvertTo-Json | Set-Content $CredsPath -Encoding UTF8
        $ksB64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($KeystorePath))
        $ksB64 | gh secret set ANDROID_KEYSTORE_BASE64 --repo $Repo
        $StorePass | gh secret set ANDROID_STORE_PASSWORD --repo $Repo
        $KeyAlias | gh secret set ANDROID_KEY_ALIAS --repo $Repo
        $StorePass | gh secret set ANDROID_KEY_PASSWORD --repo $Repo
    }
} elseif ($hasRemoteAndroidSecret) {
    Write-Host "Using existing Android signing secrets configured on $Repo." -ForegroundColor Green
}

# 5. Commit clean source files and push main
Invoke-Checked { git add -A } "Failed to stage source files."
$ErrorActionPreference = "Continue"
$status = git status --porcelain
if ($status) {
    git commit -m "Release $AppName $Tag"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] git commit failed." -ForegroundColor Red
        exit 1
    }
}
git branch -M main
git push -u origin main --force
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Failed to push main branch to GitHub." -ForegroundColor Red
    exit 1
}
$ErrorActionPreference = "Stop"

$headSha = (git rev-parse HEAD).Trim()

# 6. Check remote/local tag state before creating v<version>
$ErrorActionPreference = "Continue"
$remoteTagLine = (git ls-remote --tags origin "refs/tags/$Tag" 2>$null | Out-String).Trim()
$null = gh release view $Tag --repo $Repo 2>&1
$releaseExists = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = "Stop"

if ($remoteTagLine) {
    $remoteTagSha = ($remoteTagLine -split '\s+')[0].Trim()
    if ($remoteTagSha -ne $headSha) {
        if ($releaseExists) {
            Write-Host "[ERROR] Tag $Tag already exists on commit $remoteTagSha with a published Release." -ForegroundColor Red
            Write-Host "Increase the version first via: powershell -File .\scripts\bump_version.ps1 -VersionName X.Y.Z -VersionCode NNN" -ForegroundColor Yellow
            exit 1
        }
        Write-Host "Updating unreleased tag $Tag to current commit $($headSha.Substring(0,7))..." -ForegroundColor Yellow
        $ErrorActionPreference = "Continue"
        git tag -d $Tag 2>$null | Out-Null
        git push origin ":refs/tags/$Tag" 2>$null | Out-Null
        $ErrorActionPreference = "Stop"
    }
}

$ErrorActionPreference = "Continue"
$localTagSha = (git rev-list -n 1 $Tag 2>$null | Out-String).Trim()
if (-not $localTagSha) {
    git tag -a $Tag -m "Release $AppName $Tag"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] Failed to create tag $Tag." -ForegroundColor Red
        exit 1
    }
} elseif ($localTagSha -ne $headSha) {
    git tag -d $Tag 2>$null | Out-Null
    git tag -a $Tag -m "Release $AppName $Tag"
}

# 7. Push tag to trigger GitHub Actions
git push origin "refs/tags/$Tag" --force
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Failed to push tag $Tag to GitHub." -ForegroundColor Red
    exit 1
}
$ErrorActionPreference = "Stop"

$ActionsUrl = "https://github.com/$Repo/actions"
$ReleaseUrl = "https://github.com/$Repo/releases/tag/$Tag"
Write-Host "Waiting for GitHub Actions workflow (build-release.yml) for commit $($headSha.Substring(0,7))..." -ForegroundColor Cyan

$runId = $null
$ErrorActionPreference = "Continue"
for ($attempt = 1; $attempt -le 20; $attempt++) {
    Start-Sleep -Seconds 5
    $runsJson = gh run list --repo $Repo --workflow "build-release.yml" --limit 6 --json databaseId,headSha 2>$null
    if ($LASTEXITCODE -eq 0 -and $runsJson) {
        $runs = $runsJson | ConvertFrom-Json
        foreach ($r in $runs) {
            if ($r.headSha -eq $headSha) {
                $runId = [string]$r.databaseId
                break
            }
        }
    }
    if ($runId) { break }
}

if (-not $runId) {
    Write-Host "Triggering workflow_dispatch fallback for tag $Tag..." -ForegroundColor Yellow
    gh workflow run build-release.yml --repo $Repo -f tag=$Tag
    for ($attempt = 1; $attempt -le 18; $attempt++) {
        Start-Sleep -Seconds 5
        $runsJson = gh run list --repo $Repo --workflow "build-release.yml" --limit 2 --json databaseId 2>$null
        if ($LASTEXITCODE -eq 0 -and $runsJson) {
            $runs = $runsJson | ConvertFrom-Json
            if ($runs.Count -gt 0) {
                $runId = [string]$runs[0].databaseId
                break
            }
        }
    }
}
$ErrorActionPreference = "Stop"

if (-not $runId) {
    Write-Host "[ERROR] Could not locate GitHub Actions run. Check: $ActionsUrl" -ForegroundColor Red
    exit 1
}

# 8. Watch workflow until completion
$RunUrl = "$ActionsUrl/runs/$runId"
Write-Host "Watching workflow run #$runId ($RunUrl)..." -ForegroundColor Cyan
$ErrorActionPreference = "Continue"
gh run watch $runId --repo $Repo --exit-status
$watchCode = $LASTEXITCODE
if ($watchCode -ne 0) {
    Write-Host ""
    Write-Host "[ERROR] Build workflow failed at: $RunUrl" -ForegroundColor Red
    $jobDetail = gh run view $runId --repo $Repo --json jobs 2>$null | ConvertFrom-Json
    if ($jobDetail -and $jobDetail.jobs) {
        foreach ($job in $jobDetail.jobs) {
            if ($job.conclusion -eq "failure") {
                Write-Host "Failing Job : $($job.name)" -ForegroundColor Red
                foreach ($st in $job.steps) {
                    if ($st.conclusion -eq "failure") {
                        Write-Host "Failing Step: $($st.name)" -ForegroundColor Yellow
                    }
                }
            }
        }
    }
    exit 1
}
$ErrorActionPreference = "Stop"

# 10. Download ONLY finished Setup EXE beside the project folder, verify SHA-256, and clean matching Downloads archives
$ParentDir = Split-Path -Parent $ProjectRoot
if ([string]::IsNullOrWhiteSpace($ParentDir)) { $ParentDir = $ProjectRoot }

$TempVerifyDir = Join-Path ([IO.Path]::GetTempPath()) "leha-clipsheet-verify-$Tag"
if (Test-Path $TempVerifyDir) { Remove-Item $TempVerifyDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $TempVerifyDir | Out-Null

Write-Host "Downloading finished Setup EXE from $ReleaseUrl..." -ForegroundColor Cyan
Invoke-Checked {
    gh release download $Tag --repo $Repo --dir $TempVerifyDir --pattern "ClipSheet-Setup.exe" --pattern "SHA256SUMS.txt" --clobber
} "Failed to download Setup EXE from GitHub Release."

$DownloadedExe = Join-Path $TempVerifyDir "ClipSheet-Setup.exe"
$SumsFile = Join-Path $TempVerifyDir "SHA256SUMS.txt"

if (-not (Test-Path $DownloadedExe)) {
    Write-Host "[ERROR] ClipSheet-Setup.exe was not found in Release assets." -ForegroundColor Red
    exit 1
}

$actualHash = (Get-FileHash -Path $DownloadedExe -Algorithm SHA256).Hash.ToLower()
if (Test-Path $SumsFile) {
    $expectedHash = $null
    foreach ($line in Get-Content $SumsFile) {
        if ($line -match '^([a-fA-F0-9]{64})\s+\*?ClipSheet-Setup\.exe$') {
            $expectedHash = $Matches[1].ToLower()
            break
        }
    }
    if (-not $expectedHash) {
        Write-Host "[ERROR] Could not find ClipSheet-Setup.exe entry in SHA256SUMS.txt." -ForegroundColor Red
        exit 1
    }
    if ($actualHash -ne $expectedHash) {
        Remove-Item $TempVerifyDir -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "[ERROR] SHA-256 verification failed! Expected $expectedHash, got $actualHash" -ForegroundColor Red
        exit 1
    }
    Write-Host "[OK] SHA-256 verified: $actualHash" -ForegroundColor Green
}

$FinalSetupExe = Join-Path $ParentDir "LEHA-ClipSheet-Setup-$VersionName.exe"
Copy-Item $DownloadedExe $FinalSetupExe -Force
Remove-Item $TempVerifyDir -Recurse -Force -ErrorAction SilentlyContinue

# Clean up leftover matching LEHA-ClipSheet archive/release files in Downloads (strictly scoped)
$DownloadsDir = Join-Path $env:USERPROFILE "Downloads"
if (Test-Path $DownloadsDir) {
    $CurrentRootFull = [IO.Path]::GetFullPath($ProjectRoot).TrimEnd('\')
    $FinalExeFull = [IO.Path]::GetFullPath($FinalSetupExe)
    Get-ChildItem -Path $DownloadsDir -Filter "LEHA-ClipSheet*" -ErrorAction SilentlyContinue | ForEach-Object {
        $candFull = [IO.Path]::GetFullPath($_.FullName).TrimEnd('\')
        if ($candFull -ne $CurrentRootFull -and $candFull -ne $FinalExeFull -and -not $CurrentRootFull.StartsWith("$candFull\", [System.StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Host ""
Write-Host "=== RELEASE COMPLETE ===" -ForegroundColor Green
Write-Host "Setup EXE   : $FinalSetupExe"
Write-Host "SHA-256     : $actualHash"
Write-Host "Release URL : $ReleaseUrl"
Write-Host "Note        : If GitHub social preview is not yet set, upload docs\assets\social-preview.png in Repository Settings -> General -> Social preview." -ForegroundColor Yellow
