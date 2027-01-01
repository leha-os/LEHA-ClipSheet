# Copyright (c) 2026 LEHA. Licensed under the MIT License.
# One-Click Release Automation for LEHA ClipSheet (Windows PowerShell 5.1+)
param(
    [string]$Repo = "",
    [ValidateSet("private", "public")][string]$Visibility = "private"
)

$ErrorActionPreference = "Continue"
$ProjectRoot = $PSScriptRoot
Set-Location $ProjectRoot

function Require-Command {
    param([string]$Name, [string]$InstallHint)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        Write-Host "[ERROR] Required tool '$Name' is not installed or not in PATH." -ForegroundColor Red
        Write-Host "Install hint: $InstallHint" -ForegroundColor Yellow
        exit 1
    }
}

Write-Host "=== LEHA ClipSheet One-Click Release ===" -ForegroundColor Cyan
Require-Command "git" "https://git-scm.com/download/win"
Require-Command "gh" "winget install --id GitHub.cli"
Require-Command "java" "winget install --id EclipseAdoptium.Temurin.17.JDK"
Require-Command "keytool" "Included with JDK 17 (add JDK bin folder to PATH)"

# Verify GitHub CLI login
$authCheck = gh auth status 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] GitHub CLI is not authenticated. Run:" -ForegroundColor Red
    Write-Host "  gh auth login" -ForegroundColor Yellow
    exit 1
}

# Read single-source version metadata
$verFile = Join-Path $ProjectRoot "version.json"
if (-not (Test-Path $verFile)) { throw "version.json not found in $ProjectRoot" }
$meta = Get-Content $verFile -Raw | ConvertFrom-Json
$AppName = $meta.appName
$VersionName = $meta.versionName
$VersionCode = $meta.versionCode
$Tag = "v$VersionName"

Write-Host "Project: $AppName v$VersionName (versionCode $VersionCode)" -ForegroundColor Green

# Detect or resolve GitHub repository
if ([string]::IsNullOrWhiteSpace($Repo)) {
    if (Test-Path ".git") {
        $originUrl = git remote get-url origin 2>$null
        if ($originUrl -match 'github\.com[:/]([^/]+/[^/.]+?)(?:\.git)?$') {
            $Repo = $Matches[1]
        }
    }
}
if ([string]::IsNullOrWhiteSpace($Repo)) {
    $defaultRepo = if ($meta.defaultRepo) { $meta.defaultRepo } else { "leha-os/LEHA-ClipSheet" }
    $inputRepo = Read-Host "GitHub repository (owner/name) [default: $defaultRepo]"
    $Repo = if ([string]::IsNullOrWhiteSpace($inputRepo)) { $defaultRepo } else { $inputRepo.Trim() }
}

# Initialize Git repository cleanly if needed
if (-not (Test-Path ".git")) {
    git init
    git branch -M main
}

# Ensure GitHub repository exists
$null = gh repo view $Repo 2>$null
if ($LASTEXITCODE -ne 0) {
    Write-Host "Creating GitHub repository $Repo ($Visibility)..." -ForegroundColor Cyan
    if ($Visibility -eq "public") {
        gh repo create $Repo --public --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Google Sheets. Windows Desktop & Android APK."
    } else {
        gh repo create $Repo --private --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Google Sheets. Windows Desktop & Android APK."
    }
}

$remoteUrl = "https://github.com/$Repo.git"
$existingOrigin = git remote get-url origin 2>$null
if ($LASTEXITCODE -ne 0) {
    git remote add origin $remoteUrl
} else {
    git remote set-url origin $remoteUrl
}

# Update repository metadata & topics via gh CLI when permissions allow
Write-Host "Configuring repository description and topics..." -ForegroundColor Cyan
try {
    gh repo edit $Repo `
        --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Sheet. Windows Desktop and Android APK." `
        --add-topic "leha-clipsheet" `
        --add-topic "clipsheet" `
        --add-topic "clipboard-manager" `
        --add-topic "google-sheets" `
        --add-topic "android" `
        --add-topic "windows" `
        --add-topic "productivity" 2>$null
} catch {
    Write-Warning "Could not update repository topics automatically (check token permissions)."
}

# Create or reuse private Android release keystore OUTSIDE the Git repository
$SigningDir = Join-Path $env:USERPROFILE "LEHA-Signing-Backup\LEHA-ClipSheet"
$KeystorePath = Join-Path $SigningDir "clipsheet-release.jks"
$CredsPath = Join-Path $SigningDir "signing-credentials.json"
$KeyAlias = "leha-clipsheet"

if (-not (Test-Path $SigningDir)) { New-Item -ItemType Directory -Force -Path $SigningDir | Out-Null }

if (-not (Test-Path $KeystorePath) -or -not (Test-Path $CredsPath)) {
    Write-Host "Generating new private Android release keystore outside repository..." -ForegroundColor Cyan
    $rng = New-Object System.Security.Cryptography.RNGCryptoServiceProvider
    $bytes = New-Object byte[] 24
    $rng.GetBytes($bytes)
    $StorePass = [Convert]::ToBase64String($bytes) -replace '[^a-zA-Z0-9]', ''
    $rng.GetBytes($bytes)
    $KeyPass = [Convert]::ToBase64String($bytes) -replace '[^a-zA-Z0-9]', ''

    & keytool -genkeypair -v `
        -keystore $KeystorePath `
        -alias $KeyAlias `
        -keyalg RSA -keysize 2048 -validity 10000 `
        -storepass $StorePass -keypass $KeyPass `
        -dname "CN=LEHA ClipSheet, OU=Engineering, O=LEHA, L=Ho Chi Minh City, C=VN"

    @{ alias = $KeyAlias; storePassword = $StorePass; keyPassword = $KeyPass } | ConvertTo-Json | Set-Content $CredsPath -Encoding UTF8
    Write-Host "[IMPORTANT] Private Android signing backup saved at: $SigningDir" -ForegroundColor Yellow
    Write-Host "Keep this folder backed up securely and NEVER share or commit it." -ForegroundColor Yellow
} else {
    Write-Host "Reusing existing Android release keystore from: $SigningDir" -ForegroundColor Green
    $creds = Get-Content $CredsPath -Raw | ConvertFrom-Json
    $KeyAlias = $creds.alias
    $StorePass = $creds.storePassword
    $KeyPass = $creds.keyPassword
}

# Upload Android signing secrets to GitHub Actions (never print secret values)
Write-Host "Uploading Android signing secrets to GitHub Actions..." -ForegroundColor Cyan
$ksB64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($KeystorePath))
$ksB64 | gh secret set ANDROID_KEYSTORE_BASE64 --repo $Repo
$StorePass | gh secret set ANDROID_STORE_PASSWORD --repo $Repo
$KeyAlias | gh secret set ANDROID_KEY_ALIAS --repo $Repo
$KeyPass | gh secret set ANDROID_KEY_PASSWORD --repo $Repo

# Commit clean source files & push main
git add -A
$status = git status --porcelain
if ($status) {
    git commit -m "Release $AppName $Tag"
}
git push -u origin main

# Create and push version tag safely
$headSha = (git rev-parse HEAD).Trim()
$existingTagSha = (git rev-list -n 1 $Tag 2>$null)
if ($LASTEXITCODE -eq 0 -and $existingTagSha) {
    if ($existingTagSha.Trim() -ne $headSha) {
        Write-Host "[ERROR] Tag $Tag already exists on a different commit ($existingTagSha)." -ForegroundColor Red
        Write-Host "Bump versionName and versionCode first: powershell -File .\scripts\bump_version.ps1 -VersionName X.Y.Z -VersionCode NNN" -ForegroundColor Yellow
        exit 1
    }
} else {
    git tag -a $Tag -m "Release $AppName $Tag"
}

git push origin $Tag

$ActionsUrl = "https://github.com/$Repo/actions"
$ReleaseUrl = "https://github.com/$Repo/releases/tag/$Tag"
Write-Host "Workflow triggered. Actions URL: $ActionsUrl" -ForegroundColor Cyan
Start-Sleep -Seconds 10

# Watch workflow run until completion
$runId = gh run list --repo $Repo --workflow "release.yml" --limit 1 --json databaseId --jq ".[0].databaseId"
if ($runId) {
    gh run watch $runId --repo $Repo --exit-status
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] Build workflow failed. Inspect logs at: https://github.com/$Repo/actions/runs/$runId" -ForegroundColor Red
        exit 1
    }
} else {
    Write-Warning "Could not locate workflow run ID automatically. Check $ActionsUrl"
}

# Download finished binaries beside project & verify SHA-256
$OutDir = Join-Path (Split-Path -Parent $ProjectRoot) "release-downloads\$Tag"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Write-Host "Downloading release assets to $OutDir..." -ForegroundColor Cyan
gh release download $Tag --repo $Repo --dir $OutDir --pattern "ClipSheet.apk" --pattern "ClipSheet-Setup.exe" --pattern "ClipSheet-portable.zip" --pattern "SHA256SUMS.txt" --clobber

$sumsFile = Join-Path $OutDir "SHA256SUMS.txt"
if (Test-Path $sumsFile) {
    Write-Host "Verifying SHA-256 checksums..." -ForegroundColor Cyan
    foreach ($line in Get-Content $sumsFile) {
        if ($line -match '^([a-fA-F0-9]{64})\s+(.+)$') {
            $expected = $Matches[1].ToLower()
            $fname = $Matches[2].Trim()
            $fpath = Join-Path $OutDir $fname
            if (Test-Path $fpath) {
                $actual = (Get-FileHash -Path $fpath -Algorithm SHA256).Hash.ToLower()
                if ($actual -ne $expected) {
                    throw "SHA-256 mismatch for $fname! Expected $expected, got $actual"
                }
                Write-Host "  [OK] $fname ($($actual.Substring(0,12))...)" -ForegroundColor Green
            }
        }
    }
}

Write-Host ""
Write-Host "=== RELEASE COMPLETE ===" -ForegroundColor Green
Write-Host "Release URL : $ReleaseUrl"
Write-Host "Actions URL : $ActionsUrl"
Write-Host "Android APK : $(Join-Path $OutDir 'ClipSheet.apk')"
Write-Host "Windows EXE : $(Join-Path $OutDir 'ClipSheet-Setup.exe')"
Write-Host ""
Write-Host "[MANUAL GITHUB STEP] Upload docs\assets\social-preview.png (1280x640) in GitHub Repository Settings -> General -> Social preview." -ForegroundColor Yellow

