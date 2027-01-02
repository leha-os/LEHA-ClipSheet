# Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
# Bumps versionName and versionCode safely across Windows, Installer, Android, README, and CHANGELOG.
param(
    [Parameter(Mandatory=$true)][string]$VersionName,
    [Parameter(Mandatory=$true)][int]$VersionCode,
    [string]$Highlight = "Reliability, localization, and performance improvements."
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$isoDate = (Get-Date).ToString("yyyy-MM-dd")
$vnDate = (Get-Date).ToString("dd/MM/yyyy")
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

# 1. version.json
$verPath = Join-Path $root "version.json"
$verObj = Get-Content $verPath -Raw | ConvertFrom-Json
$verObj.versionName = $VersionName
$verObj.versionCode = $VersionCode
$verObj.releaseDate = $isoDate
[IO.File]::WriteAllText($verPath, ($verObj | ConvertTo-Json -Depth 4) + "`n", $utf8NoBom)

# 2. android/app/build.gradle.kts
$gradlePath = Join-Path $root "android\app\build.gradle.kts"
if (Test-Path $gradlePath) {
    $gradle = [IO.File]::ReadAllText($gradlePath)
    $gradle = [regex]::Replace($gradle, 'versionCode\s*=\s*\d+', "versionCode = $VersionCode")
    $gradle = [regex]::Replace($gradle, 'versionName\s*=\s*"[^"]+"', "versionName = `"$VersionName`"")
    [IO.File]::WriteAllText($gradlePath, $gradle, $utf8NoBom)
}

# 3. windows/src/LEHA.ClipSheet/LEHA.ClipSheet.csproj (XML DOM safe update — never regex capture corruption)
$csprojPath = Join-Path $root "windows\src\LEHA.ClipSheet\LEHA.ClipSheet.csproj"
[xml]$csprojXml = [IO.File]::ReadAllText($csprojPath)
$pg = $csprojXml.Project.PropertyGroup | Select-Object -First 1
$pg.Version = $VersionName
$pg.AssemblyVersion = "$VersionName.$VersionCode"
$pg.FileVersion = "$VersionName.$VersionCode"
$pg.InformationalVersion = $VersionName
$csprojXml.Save($csprojPath)

# 4. windows/src/LEHA.ClipSheet/Core/UpdateService.cs
$updPath = Join-Path $root "windows\src\LEHA.ClipSheet\Core\UpdateService.cs"
$upd = [IO.File]::ReadAllText($updPath)
$upd = [regex]::Replace($upd, 'CurrentVersionCode\s*=\s*\d+;', "CurrentVersionCode = $VersionCode;")
$upd = [regex]::Replace($upd, 'CurrentVersionName\s*=\s*"[^"]+";', "CurrentVersionName = `"$VersionName`";")
[IO.File]::WriteAllText($updPath, $upd, $utf8NoBom)

# 5. windows/src/LEHA.ClipSheet/Models/ClipModels.cs
$modPath = Join-Path $root "windows\src\LEHA.ClipSheet\Models\ClipModels.cs"
if (Test-Path $modPath) {
    $mod = [IO.File]::ReadAllText($modPath)
    $mod = [regex]::Replace($mod, 'public string Version \{ get; set; \} = "[^"]+";', "public string Version { get; set; } = `"$VersionName`";")
    [IO.File]::WriteAllText($modPath, $mod, $utf8NoBom)
}

# 6. windows/installer/ClipSheet.iss
$issPath = Join-Path $root "windows\installer\ClipSheet.iss"
$iss = [IO.File]::ReadAllText($issPath)
$iss = [regex]::Replace($iss, '#define MyAppVersion "[^"]+"', "#define MyAppVersion `"$VersionName`"")
$iss = [regex]::Replace($iss, '#define MyAppBuildVersion "[^"]+"', "#define MyAppBuildVersion `"$VersionName.$VersionCode`"")
[IO.File]::WriteAllText($issPath, $iss, $utf8NoBom)

# 7. README.md version badge
$readmePath = Join-Path $root "README.md"
$readme = [IO.File]::ReadAllText($readmePath)
$readme = [regex]::Replace($readme, 'version-v[0-9]+\.[0-9]+\.[0-9]+-', "version-v$VersionName-")
[IO.File]::WriteAllText($readmePath, $readme, $utf8NoBom)

# 8. CHANGELOG.md prepend entry
$chgPath = Join-Path $root "CHANGELOG.md"
$chg = [IO.File]::ReadAllText($chgPath)
$entry = "## [$VersionName] - $vnDate`n`n### Changed`n- $Highlight`n`n"
if ($chg -notmatch [regex]::Escape("## [$VersionName]")) {
    $idx = $chg.IndexOf("## [")
    if ($idx -ge 0) {
        $chg = $chg.Substring(0, $idx) + $entry + $chg.Substring($idx)
        [IO.File]::WriteAllText($chgPath, $chg, $utf8NoBom)
    }
}

Write-Host "Successfully bumped LEHA ClipSheet to v$VersionName (build $VersionCode)." -ForegroundColor Green
