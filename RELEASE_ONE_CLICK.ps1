# Copyright (c) 2026 LEHA. Licensed under the MIT License.
# One-Click Release Automation for LEHA ClipSheet (Windows PowerShell 5.1+)
param(
    [string]$Repo = "",
    [ValidateSet("private", "public")][string]$Visibility = "private"
)

$ErrorActionPreference = "Continue"
$ProjectRoot = $PSScriptRoot
Set-Location $ProjectRoot

# Auto-refresh PATH and auto-discover JDK 17 so sub-shells never miss java/keytool
$machinePath = [System.Environment]::GetEnvironmentVariable("Path", "Machine")
$userPath = [System.Environment]::GetEnvironmentVariable("Path", "User")
$env:Path = "$machinePath;$userPath"
if (-not (Get-Command "java" -ErrorAction SilentlyContinue) -or -not (Get-Command "keytool" -ErrorAction SilentlyContinue)) {
    $jdkBin = Get-ChildItem "C:\Program Files\Eclipse Adoptium\jdk-*\bin", "C:\Program Files\Java\jdk-*\bin", "C:\Program Files\Microsoft\jdk-*\bin" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($jdkBin) {
        $env:Path = "$($jdkBin.FullName);$env:Path"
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
Require-Command "java" "winget install --id EclipseAdoptium.Temurin.17.JDK -e"
Require-Command "keytool" "winget install --id EclipseAdoptium.Temurin.17.JDK -e"

# Verify GitHub CLI login
$null = gh auth status 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] GitHub CLI is not authenticated. Run: gh auth login" -ForegroundColor Red
    exit 1
}

# Read single-source version metadata
$verFile = Join-Path $ProjectRoot "version.json"
if (-not (Test-Path $verFile)) {
    Write-Host "[ERROR] version.json not found in $ProjectRoot" -ForegroundColor Red
    exit 1
}
$meta = Get-Content $verFile -Raw | ConvertFrom-Json
$AppName = $meta.appName
$VersionName = $meta.versionName
$VersionCode = $meta.versionCode
$Tag = "v$VersionName"

Write-Host "Project: $AppName v$VersionName (versionCode $VersionCode)" -ForegroundColor Green

# Detect or default GitHub repository
if ([string]::IsNullOrWhiteSpace($Repo)) {
    if (Test-Path ".git") {
        $originUrl = (git remote get-url origin 2>$null)
        if ($LASTEXITCODE -eq 0 -and $originUrl -match 'github\.com[:/]([^/]+/[^/.]+?)(?:\.git)?$') {
            $Repo = $Matches[1]
        }
    }
}
if ([string]::IsNullOrWhiteSpace($Repo)) {
    $Repo = if ($meta.defaultRepo) { $meta.defaultRepo } else { "leha-os/LEHA-ClipSheet" }
}
Write-Host "Target GitHub Repository: $Repo" -ForegroundColor Cyan

# Initialize Git repository cleanly if needed
if (-not (Test-Path ".git")) {
    git init | Out-Null
    git branch -M main | Out-Null
}

# Ensure GitHub repository exists
$null = gh repo view $Repo 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host "Creating GitHub repository $Repo ($Visibility)..." -ForegroundColor Cyan
    if ($Visibility -eq "public") {
        gh repo create $Repo --public --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Google Sheets. Windows Desktop and Android APK."
    } else {
        gh repo create $Repo --private --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Google Sheets. Windows Desktop and Android APK."
    }
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] Failed to create repository $Repo" -ForegroundColor Red
        exit 1
    }
}

$remoteUrl = "https://github.com/$Repo.git"
$null = git remote get-url origin 2>&1
if ($LASTEXITCODE -ne 0) {
    git remote add origin $remoteUrl
} else {
    git remote set-url origin $remoteUrl
}

# Configure repository metadata & topics via gh CLI
Write-Host "Configuring repository description and topics..." -ForegroundColor Cyan
$null = gh repo edit $Repo `
    --description "LEHA ClipSheet - Copy anything. Paste as rows. Sync to Sheet. Windows Desktop and Android APK." `
    --add-topic "leha-clipsheet" `
    --add-topic "clipsheet" `
    --add-topic "clipboard-manager" `
    --add-topic "google-sheets" `
    --add-topic "android" `
    --add-topic "windows" `
    --add-topic "productivity" 2>&1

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
    $StorePass = ([Convert]::ToBase64String($bytes) -replace '[^a-zA-Z0-9]', '')
    $KeyPass = $StorePass

    & keytool -genkeypair -v `
        -keystore $KeystorePath `
        -storetype PKCS12 `
        -alias $KeyAlias `
        -keyalg RSA -keysize 2048 -validity 10000 `
        -storepass $StorePass -keypass $KeyPass `
        -dname "CN=LEHA ClipSheet, OU=Engineering, O=LEHA, L=Ho Chi Minh City, C=VN"

    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] Failed to generate Android keystore." -ForegroundColor Red
        exit 1
    }

    @{ alias = $KeyAlias; storePassword = $StorePass; keyPassword = $KeyPass } | ConvertTo-Json | Set-Content $CredsPath -Encoding UTF8
    Write-Host "[IMPORTANT] Private Android signing backup saved at: $SigningDir" -ForegroundColor Yellow
    Write-Host "Keep this folder backed up securely and NEVER share or commit it." -ForegroundColor Yellow
} else {
    Write-Host "Reusing existing Android release keystore from: $SigningDir" -ForegroundColor Green
    $creds = Get-Content $CredsPath -Raw | ConvertFrom-Json
    $KeyAlias = $creds.alias
    $StorePass = $creds.storePassword
    $KeyPass = $StorePass
    if ($creds.keyPassword -ne $StorePass) {
        $creds.keyPassword = $StorePass
        $creds | ConvertTo-Json | Set-Content $CredsPath -Encoding UTF8
    }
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
git branch -M main
git push -u origin main --force
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Failed to push main branch to GitHub." -ForegroundColor Red
    exit 1
}

$headSha = (git rev-parse HEAD).Trim()

# Ensure tag points cleanly to HEAD and trigger workflow
$null = gh release view $Tag --repo $Repo 2>&1
$releaseExists = ($LASTEXITCODE -eq 0)

$existingTagSha = (git rev-list -n 1 $Tag 2>$null)
if ($LASTEXITCODE -eq 0 -and $existingTagSha) {
    if ($existingTagSha.Trim() -ne $headSha) {
        if ($releaseExists) {
            Write-Host "[ERROR] Published Release $Tag already exists on commit $($existingTagSha.Trim())." -ForegroundColor Red
            Write-Host "Bump versionName and versionCode first: powershell -File .\scripts\bump_version.ps1 -VersionName X.Y.Z -VersionCode NNN" -ForegroundColor Yellow
            exit 1
        }
        Write-Host "Replacing unreleased tag $Tag from failed run with clean commit $($headSha.Substring(0,7))..." -ForegroundColor Yellow
        git tag -d $Tag 2>$null | Out-Null
        git push origin ":refs/tags/$Tag" 2>$null | Out-Null
        git tag -a $Tag -m "Release $AppName $Tag"
    }
} else {
    if (-not $releaseExists) {
        git push origin ":refs/tags/$Tag" 2>$null | Out-Null
    }
    git tag -a $Tag -m "Release $AppName $Tag"
}

git push origin "refs/tags/$Tag" --force
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Failed to push tag $Tag to GitHub." -ForegroundColor Red
    exit 1
}

$ActionsUrl = "https://github.com/$Repo/actions"
$ReleaseUrl = "https://github.com/$Repo/releases/tag/$Tag"
Write-Host "Waiting for GitHub Actions workflow run for commit $($headSha.Substring(0,7))..." -ForegroundColor Cyan

$runId = $null
for ($attempt = 1; $attempt -le 18; $attempt++) {
    Start-Sleep -Seconds 5
    $foundId = gh run list --repo $Repo --workflow "release.yml" --limit 5 --json databaseId,headSha --jq ".[] | select(.headSha == `"$headSha`") | .databaseId" 2>$null | Select-Object -First 1
    if ($foundId) {
        $runId = $foundId.Trim()
        break
    }
}

if (-not $runId) {
    Write-Host "Triggering workflow_dispatch fallback for tag $Tag..." -ForegroundColor Yellow
    gh workflow run release.yml --repo $Repo -f tag=$Tag
    for ($attempt = 1; $attempt -le 18; $attempt++) {
        Start-Sleep -Seconds 5
        $foundId = gh run list --repo $Repo --workflow "release.yml" --limit 1 --json databaseId --jq ".[0].databaseId" 2>$null
        if ($foundId) {
            $runId = $foundId.Trim()
            break
        }
    }
}

if (-not $runId) {
    Write-Host "[ERROR] Could not locate GitHub Actions run. Check: $ActionsUrl" -ForegroundColor Red
    exit 1
}

Write-Host "Watching workflow run #$runId ($ActionsUrl/runs/$runId)..." -ForegroundColor Cyan
gh run watch $runId --repo $Repo --exit-status
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Build workflow failed. Inspect logs at: $ActionsUrl/runs/$runId" -ForegroundColor Red
    exit 1
}

# Download finished APK & Windows binaries beside project & verify SHA-256
$OutDir = Join-Path (Split-Path -Parent $ProjectRoot) "release-downloads\$Tag"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Write-Host "Downloading release assets to $OutDir..." -ForegroundColor Cyan
gh release download $Tag --repo $Repo --dir $OutDir --pattern "ClipSheet.apk" --pattern "ClipSheet-Setup.exe" --pattern "ClipSheet-portable.zip" --pattern "SHA256SUMS.txt" --clobber
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Failed to download release assets from $ReleaseUrl" -ForegroundColor Red
    exit 1
}

$sumsFile = Join-Path $OutDir "SHA256SUMS.txt"
if (Test-Path $sumsFile) {
    Write-Host "Verifying SHA-256 checksums..." -ForegroundColor Cyan
    foreach ($line in Get-Content $sumsFile) {
        if ($line -match '^([a-fA-F0-9]{64})\s+\*?(.+)$') {
            $expected = $Matches[1].ToLower()
            $fname = $Matches[2].Trim()
            $fpath = Join-Path $OutDir $fname
            if (Test-Path $fpath) {
                $actual = (Get-FileHash -Path $fpath -Algorithm SHA256).Hash.ToLower()
                if ($actual -ne $expected) {
                    Write-Host "[ERROR] SHA-256 mismatch for $fname! Expected $expected, got $actual" -ForegroundColor Red
                    exit 1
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
Write-Host "Portable ZIP: $(Join-Path $OutDir 'ClipSheet-portable.zip')"
Write-Host ""
Write-Host "[MANUAL GITHUB STEP] Upload docs\assets\social-preview.png (1280x640) in GitHub Repository Settings -> General -> Social preview." -ForegroundColor Yellow
