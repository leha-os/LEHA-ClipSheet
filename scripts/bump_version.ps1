# Copyright (c) 2026 LEHA. Licensed under the MIT License.
# Bumps versionName and versionCode consistently across Android, Windows, Installer, README, and CHANGELOG.
param(
    [Parameter(Mandatory=$true)][string]$VersionName,
    [Parameter(Mandatory=$true)][int]$VersionCode,
    [string]$Highlight = "Maintenance update and performance improvements."
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$isoDate = (Get-Date).ToString("yyyy-MM-dd")
$vnDate = (Get-Date).ToString("dd/MM/yyyy")

# 1. version.json
$verPath = Join-Path $root "version.json"
$verObj = Get-Content $verPath -Raw | ConvertFrom-Json
$verObj.versionName = $VersionName
$verObj.versionCode = $VersionCode
$verObj.releaseDate = $isoDate
$verObj | ConvertTo-Json -Depth 4 | Set-Content $verPath -Encoding UTF8

# 2. android/app/build.gradle.kts
$gradlePath = Join-Path $root "android\app\build.gradle.kts"
$gradle = Get-Content $gradlePath -Raw
$gradle = $gradle -replace 'versionCode = \d+', "versionCode = $VersionCode"
$gradle = $gradle -replace 'versionName = "[^"]+"', "versionName = `"$VersionName`""
Set-Content $gradlePath $gradle -Encoding UTF8 -NoNewline

# 3. windows/src/LEHA.ClipSheet/LEHA.ClipSheet.csproj
$csprojPath = Join-Path $root "windows\src\LEHA.ClipSheet\LEHA.ClipSheet.csproj"
$csproj = Get-Content $csprojPath -Raw
$csproj = $csproj -replace '<Version>[^<]+</Version>', "<Version>$VersionName</Version>"
$csproj = $csproj -replace '<AssemblyVersion>[^<]+</AssemblyVersion>', "<AssemblyVersion>$VersionName.$VersionCode</AssemblyVersion>"
$csproj = $csproj -replace '<FileVersion>[^<]+</FileVersion>', "<FileVersion>$VersionName.$VersionCode</FileVersion>"
$csproj = $csproj -replace '<InformationalVersion>[^<]+</InformationalVersion>', "<InformationalVersion>$VersionName</InformationalVersion>"
Set-Content $csprojPath $csproj -Encoding UTF8 -NoNewline

# 4. windows/src/LEHA.ClipSheet/Core/UpdateService.cs
$updPath = Join-Path $root "windows\src\LEHA.ClipSheet\Core\UpdateService.cs"
$upd = Get-Content $updPath -Raw
$upd = $upd -replace 'CurrentVersionCode = \d+;', "CurrentVersionCode = $VersionCode;"
$upd = $upd -replace 'CurrentVersionName = "[^"]+";', "CurrentVersionName = `"$VersionName`";"
Set-Content $updPath $upd -Encoding UTF8 -NoNewline

# 5. windows/installer/ClipSheet.iss
$issPath = Join-Path $root "windows\installer\ClipSheet.iss"
$iss = Get-Content $issPath -Raw
$iss = $iss -replace '#define MyAppVersion "[^"]+"', "#define MyAppVersion `"$VersionName`""
Set-Content $issPath $iss -Encoding UTF8 -NoNewline

# 6. README.md version badge
$readmePath = Join-Path $root "README.md"
$readme = Get-Content $readmePath -Raw
$readme = $readme -replace 'version-v[0-9]+\.[0-9]+\.[0-9]+-', "version-v$VersionName-"
Set-Content $readmePath $readme -Encoding UTF8 -NoNewline

# 7. CHANGELOG.md prepend entry
$chgPath = Join-Path $root "CHANGELOG.md"
$chg = Get-Content $chgPath -Raw
$entry = "## [$VersionName] - $vnDate`r`n`r`n### Changed`r`n- $Highlight`r`n`r`n"
if ($chg -notmatch [regex]::Escape("## [$VersionName]")) {
    $chg = $chg -replace '(?m)^## \[', ($entry + "## [")
    Set-Content $chgPath $chg -Encoding UTF8 -NoNewline
}

Write-Host "Successfully bumped LEHA ClipSheet to v$VersionName (versionCode $VersionCode)." -ForegroundColor Green
