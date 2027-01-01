# Copyright (c) 2026 LEHA. Licensed under the MIT License.
# Local Windows release build, optional Authenticode signing, Inno Setup installer, and portable ZIP builder.
param(
    [string]$CertPfxPath = $env:WINDOWS_CERT_PFX_PATH,
    [string]$CertPassword = $env:WINDOWS_CERT_PASSWORD,
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$ver = Get-Content (Join-Path $root "version.json") -Raw | ConvertFrom-Json
$publishDir = Join-Path $root "windows\publish\win-x64"
$distDir = Join-Path $root "dist"

Write-Host "Running Windows unit tests..." -ForegroundColor Cyan
dotnet test (Join-Path $root "windows\LEHA.ClipSheet.sln") -c Release

Write-Host "Publishing self-contained ClipSheet.exe v$($ver.versionName)..." -ForegroundColor Cyan
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish (Join-Path $root "windows\src\LEHA.ClipSheet\LEHA.ClipSheet.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir

$exePath = Join-Path $publishDir "ClipSheet.exe"
$signTool = Get-Command signtool.exe -ErrorAction SilentlyContinue
$isSigned = $false

if ($CertPfxPath -and (Test-Path $CertPfxPath) -and $CertPassword -and $signTool) {
    Write-Host "Signing ClipSheet.exe with supplied Authenticode certificate..." -ForegroundColor Cyan
    & $signTool.Source sign /f $CertPfxPath /p $CertPassword /fd SHA256 /tr $TimestampUrl /td SHA256 $exePath
    & $signTool.Source verify /pa $exePath
    $isSigned = $true
} else {
    Write-Warning "No Authenticode certificate provided. ClipSheet.exe will be built unsigned."
}

New-Item -ItemType Directory -Force -Path $distDir | Out-Null

# Portable ZIP
$portableStage = Join-Path $distDir "portable-stage"
if (Test-Path $portableStage) { Remove-Item $portableStage -Recurse -Force }
Copy-Item $publishDir $portableStage -Recurse
"LEHA ClipSheet Portable Mode enabled." | Set-Content (Join-Path $portableStage "portable.txt") -Encoding UTF8
$portableZip = Join-Path $distDir "ClipSheet-portable.zip"
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
Compress-Archive -Path "$portableStage\*" -DestinationPath $portableZip
Remove-Item $portableStage -Recurse -Force

# Inno Setup Installer
$iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
    $defaultIscc = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
    if (Test-Path $defaultIscc) { $iscc = Get-Item $defaultIscc }
}
if ($iscc) {
    Write-Host "Building ClipSheet-Setup.exe with Inno Setup..." -ForegroundColor Cyan
    & $iscc.FullName (Join-Path $root "windows\installer\ClipSheet.iss")
    $setupSrc = Join-Path $root "windows\installer\Output\ClipSheet-Setup.exe"
    $setupDst = Join-Path $distDir "ClipSheet-Setup.exe"
    Copy-Item $setupSrc $setupDst -Force
    if ($isSigned -and $signTool) {
        & $signTool.Source sign /f $CertPfxPath /p $CertPassword /fd SHA256 /tr $TimestampUrl /td SHA256 $setupDst
        & $signTool.Source verify /pa $setupDst
    }
} else {
    Write-Warning "Inno Setup 6 (ISCC.exe) not found locally. Portable ZIP was created at $portableZip."
}

Write-Host "Windows build output ready in: $distDir (Authenticode signed: $isSigned)" -ForegroundColor Green
