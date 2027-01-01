<div align="center">

<img src="docs/assets/hero-banner.png" alt="LEHA ClipSheet Hero Banner" width="100%" />

<br />

<img src="docs/assets/logo.svg" alt="LEHA ClipSheet Logo" width="72" height="72" />

# LEHA ClipSheet

**Copy anything. Paste as rows. Sync to Sheet.**

A high-precision cross-platform clipboard-to-spreadsheet engine for **Windows Desktop** and **Android**. Collect links, phone numbers, codes, and notes one by one across devices, paste them in bulk as aligned spreadsheet rows, or stream them straight into a shared Google Sheet.

<p>
  <a href="https://github.com/leha-os/LEHA-ClipSheet/releases/latest">
    <img src="https://img.shields.io/badge/Download-Android%20APK-10B981?style=for-the-badge&logo=android&logoColor=white" alt="Download Android APK" />
  </a>
  &nbsp;
  <a href="https://github.com/leha-os/LEHA-ClipSheet/releases/latest">
    <img src="https://img.shields.io/badge/Download-Windows%20Setup-09090B?style=for-the-badge&logo=windows&logoColor=white" alt="Download Windows Setup" />
  </a>
</p>

<p>
  <a href="https://github.com/leha-os/LEHA-ClipSheet/releases/latest">Latest Release</a> &nbsp;&bull;&nbsp;
  <a href="CHANGELOG.md">Changelog</a> &nbsp;&bull;&nbsp;
  <a href="https://github.com/leha-os/LEHA-ClipSheet/issues">Report an Issue</a> &nbsp;&bull;&nbsp;
  <a href="LICENSE">MIT License</a>
</p>

<p>
  <img src="https://img.shields.io/badge/version-v1.0.0-10B981?style=flat-square" alt="Version v1.0.0" />
  <img src="https://img.shields.io/badge/platforms-Windows%20%7C%20Android-27272C?style=flat-square" alt="Platforms Windows and Android" />
  <img src="https://img.shields.io/badge/license-MIT-27272C?style=flat-square" alt="MIT License" />
  <img src="https://github.com/leha-os/LEHA-ClipSheet/actions/workflows/release.yml/badge.svg" alt="Build Status" />
</p>

</div>

---

## Table of Contents

1. [Overview & Core Workflow](#overview--core-workflow)
2. [Feature Matrix](#feature-matrix)
3. [System Architecture](#system-architecture)
4. [Screenshots](#screenshots)
5. [Installation & First-Use Guide](#installation--first-use-guide)
6. [Google Sheets Direct Sync](#google-sheets-direct-sync)
7. [Auto-Update & SHA-256 Verification](#auto-update--sha-256-verification)
8. [Settings, Portable Mode & Backup](#settings-portable-mode--backup)
9. [Technology Stack Decision](#technology-stack-decision)
10. [Project Structure](#project-structure)
11. [One-Click Release & Build from Source](#one-click-release--build-from-source)
12. [Privacy & Security](#privacy--security)
13. [Support & License](#support--license)

---

## Overview & Core Workflow

<p align="center">
  <img src="docs/assets/feature-showcase.png" alt="LEHA ClipSheet Core Workflow" width="100%" />
</p>

Spreadsheet data entry often requires copying dozens of individual values across browsers, messaging apps, PDFs, and mobile phones. **LEHA ClipSheet** eliminates window-switching friction by storing every capture locally in SQLite (`clipsheet.db`), formatting multi-selection exports as RFC-safe TSV so each item pastes into its own row, and optionally appending rows directly into your personal Google Sheet from both PC and Android.

---

## Feature Matrix

- **Row-Aligned TSV Export (Main Action)**: Select multiple clips and click **Copy as Rows (TSV)** to paste directly into Google Sheets or Microsoft Excel where each clip occupies one row. Tabs, line breaks, and quotes are properly escaped. Toggle optional columns (`Content`, `Timestamp`, `Source App`, `Device`, `Category`), or switch to Single Cell or Numbered List formats.
- **Direct Google Sheets Sync**: Configure one Google Apps Script Web App URL and Secret Token across Windows and Android. Supports manual batch sends, 2-second debounced auto-sync, per-item `Pending`, `Synced`, and `Failed` badges, automatic offline retry queue, `Test Connection`, and bidirectional QR code pairing.
- **Windows Desktop Engine**: Native Win32 background clipboard listener, system tray icon (`Open`, `Pause Capture`, `Send Unsynced`, `Quit`), Start with Windows toggle, `Ctrl+Shift+V` global summon hotkey, `Alt+1` through `Alt+9` quick-paste slots, always-on-top pin mode, resizable window geometry memory, and zero-login Portable Mode (`portable.txt`).
- **Android 10+ Honest Capture Suite**: Because Android 10+ blocks silent background clipboard access, LEHA ClipSheet ships every practical native capture surface:
  - **Share Sheet**: `Share to LEHA ClipSheet` from any app (text and images)
  - **Floating Capture Bubble**: Draggable overlay button (tap to save clipboard, long-press to sync unsynced items)
  - **Quick Settings Tile**: Save clipboard directly from the Android notification shade
  - **In-App Primary CTA**: Dedicated `Paste from Clipboard` button
  - **Persistent Notification Actions**: Optional ongoing notification with `Save Clipboard` and `Send to Sheet` buttons
  - **Optional Accessibility Auto-Capture**: Disabled by default with explicit in-app disclosure
- **Productivity & Text Transforms**: Instant search, multi-criteria filtering (`All`, `Text`, `Link`, `Image`, `Pinned`, `Today`, `Unsynced`, `Category`, `Device`), drag and button reordering, pin, edit, preview with character count, Merge Selected, Split by Line, Trim, Remove Line Breaks, `UPPER`, `lower`, `Capitalize`, Deduplicate Lines, Extract URLs, Extract Phones, Extract Emails, reusable Snippets with `{{date}}` and `{{time}}` macros, and usage statistics.
- **Executive Minimal Interface**: Consistent Obsidian Dark and Crisp Light themes across Windows and Android, vector iconography, zero cheesy gradients, zero emoji icons, zero ads, and zero telemetry.

---

## System Architecture

<p align="center">
  <img src="docs/assets/architecture.png" alt="LEHA ClipSheet Architecture Diagram" width="100%" />
</p>

---

## Screenshots

> **Screenshots Pending Real Capture** — This release package was assembled in a headless environment without live Windows desktop or physical Android hardware. Per strict authenticity policy, synthetic mockups are never presented as real screenshots.

After installing `LEHA ClipSheet v1.0.0` on real devices, capture clean generic screens following the exact checklist in [`docs/screenshots/CAPTURE_CHECKLIST.md`](docs/screenshots/CAPTURE_CHECKLIST.md):

| Platform | Target Filename | Screen |
| :--- | :--- | :--- |
| Windows | `docs/screenshots/01-windows-main-dark.png` | Main history workspace (Dark theme) |
| Windows | `docs/screenshots/02-windows-main-light.png` | Main history workspace (Light theme) |
| Windows | `docs/screenshots/03-windows-paste-as-rows.png` | Multi-select TSV row export confirmation |
| Windows | `docs/screenshots/04-windows-settings-sync.png` | Google Sheets sync settings & QR transfer |
| Windows | `docs/screenshots/05-windows-about.png` | About panel with version & MIT license |
| Windows | `docs/screenshots/06-windows-update-popup.png` | In-app update dialog & download progress |
| Android | `docs/screenshots/07-android-history-dark.png` | History screen & Paste from Clipboard (Dark) |
| Android | `docs/screenshots/08-android-history-light.png` | History screen & multi-select (Light) |
| Android | `docs/screenshots/09-android-paste-rows-sheet.png` | Copy as Rows & Send to Sheet action bar |
| Android | `docs/screenshots/10-android-floating-bubble.png` | Floating bubble & Android 10+ guide |
| Android | `docs/screenshots/11-android-settings.png` | Sync, backup, privacy & updater settings |
| Android | `docs/screenshots/12-android-update-popup.png` | Android update verification popup |

---

## Installation & First-Use Guide

### Windows Desktop
1. Download `ClipSheet-Setup.exe` (standard installer) or `ClipSheet-portable.zip` (portable archive) from the [Latest Release](https://github.com/leha-os/LEHA-ClipSheet/releases/latest).
2. Run the installer or extract the portable archive and launch `ClipSheet.exe`.
3. Copy items anywhere in Windows — they appear automatically in **History**.
4. Press `Ctrl+Shift+V` anytime to open or hide LEHA ClipSheet. Select items and click **Copy as Rows (TSV)**, then press `Ctrl+V` inside Google Sheets or Excel.

### Android APK
1. Download `ClipSheet.apk` from the [Latest Release](https://github.com/leha-os/LEHA-ClipSheet/releases/latest) and install it (allow installing from your browser or file manager when prompted).
2. Complete the brief first-run guide explaining Android 10+ capture methods:
   - **Share Sheet**: Highlight text or links in any app -> **Share** -> **Share to LEHA ClipSheet**.
   - **Floating Bubble**: Enable in **Settings** -> grant overlay permission -> tap bubble after copying to save, long-press to sync unsynced items.
   - **Quick Settings Tile**: Edit Android Quick Settings and drag **Save ClipSheet** into your active tiles.
   - **Persistent Notification**: Toggle on in **Settings** for instant `[Save Clipboard]` and `[Send to Sheet]` controls.

---

## Google Sheets Direct Sync

1. Open your Google Sheet -> **Extensions** -> **Apps Script**.
2. Paste [`google-apps-script/Code.gs`](google-apps-script/Code.gs), set a strong Secret Token, and deploy as a **Web App** (`Execute as: Me`, `Who has access: Anyone`).
3. Paste the Web App URL and Secret Token into **Settings** on Windows, click **Test Connection**, then click **Show Config QR** and scan it with Android.

Full step-by-step guide: [`google-apps-script/GOOGLE_SHEETS_SETUP.md`](google-apps-script/GOOGLE_SHEETS_SETUP.md).

---

## Auto-Update & SHA-256 Verification

Both Windows and Android include a dual-source update engine:
1. **Primary**: GitHub Releases API (`leha-os/LEHA-ClipSheet`) checking `versionCode`, `versionName`, and release assets (`ClipSheet.apk`, `ClipSheet-Setup.exe`, `update.json`).
2. **Fallback**: Self-hosted `update.json` configured via **Custom Update JSON URL** in Settings (sample schema in [`shared/update.sample.json`](shared/update.sample.json); auto-generated via [`scripts/generate_update_json.py`](scripts/generate_update_json.py)).

Updates check automatically after startup (throttled to once every 24 hours) or manually via **Check for Updates**. Downloads verify the **SHA-256** checksum before invoking the installer and abort immediately on any mismatch.

---

## Settings, Portable Mode & Backup

- **Windows Portable Mode**: Place an empty file named `portable.txt` next to `ClipSheet.exe`. All data (`clipsheet.db`, `settings.json`, captured images) is stored inside `data\` beside the executable so copying the folder migrates everything with zero re-login. Without `portable.txt`, data resides safely in `%APPDATA%\LEHA ClipSheet`.
- **Auto-Backup & Export**: Configure a Windows auto-backup folder (such as Google Drive Desktop) for automatic JSON snapshots, or manually export and import JSON and CSV on both Windows and Android.

---

## Technology Stack Decision

LEHA ClipSheet uses native shells (**Windows .NET 8 WPF** and **Android Kotlin Jetpack Compose**) united by a shared SQLite schema (`clipsheet.db`) and identical TSV, sync, and update contracts rather than forcing a single cross-platform UI runtime. Native Win32 hooks (`AddClipboardFormatListener`, `RegisterHotKey`, `SendInput`, system tray) and native Android system surfaces (`TileService`, `SYSTEM_ALERT_WINDOW` overlay, `ShareReceiverActivity`, `AccessibilityService`) deliver far superior reliability, faster startup, and lower memory usage than cross-platform wrappers. Reliability takes strict priority over single-shell abstraction.

---

## Project Structure

```text
LEHA-ClipSheet/
├── .github/workflows/release.yml       # Automated CI/CD release for Android APK/AAB & Windows EXE/Setup
├── android/                            # Native Android app (Kotlin + Jetpack Compose, minSdk 26)
├── windows/                            # Native Windows app (.NET 8 WPF, xUnit tests, Inno Setup)
├── google-apps-script/                 # Code.gs Web App receiver + step-by-step setup guide
├── shared/                             # Canonical SQLite schema & update.sample.json
├── scripts/                            # bump_version.ps1 & generate_update_json.py
├── docs/assets/                        # Brand logo, banners, architecture & social-preview.png
├── docs/screenshots/                   # Real screenshot capture checklist
├── BUILD_AND_SIGN.ps1                  # Local Windows build & optional Authenticode signing
├── RELEASE_ONE_CLICK.ps1               # End-to-end GitHub repo, secrets, tag & release automation
├── version.json                        # Single source of truth for versionName & versionCode
├── CHANGELOG.md
└── LICENSE                             # MIT License (Copyright 2026 LEHA)
```

---

## One-Click Release & Build from Source

### One-Command GitHub Release (Windows PowerShell)
```powershell
powershell -ExecutionPolicy Bypass -File .\RELEASE_ONE_CLICK.ps1
```

### Required GitHub Actions Secrets
| Secret Name | Purpose | Required |
| :--- | :--- | :--- |
| `ANDROID_KEYSTORE_BASE64` | Base64-encoded Android release `.jks` keystore | Recommended (auto-uploaded by `RELEASE_ONE_CLICK.ps1`; debug fallback with warning if absent) |
| `ANDROID_STORE_PASSWORD` | Android keystore password | With keystore |
| `ANDROID_KEY_ALIAS` | Android signing key alias | With keystore |
| `ANDROID_KEY_PASSWORD` | Android signing key password | With keystore |
| `WINDOWS_CERT_BASE64` | Base64-encoded Authenticode `.pfx` certificate | Optional (unsigned build if absent) |
| `WINDOWS_CERT_PASSWORD` | Authenticode `.pfx` password | With Windows cert |

### Version Bump Helper
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\bump_version.ps1 -VersionName "1.0.1" -VersionCode 101 -Highlight "Release highlights here."
```

### Local Builds
- **Windows**: `powershell -ExecutionPolicy Bypass -File .\BUILD_AND_SIGN.ps1`
- **Android**: `cd android && gradle assembleRelease`

---

## Privacy & Security

- **Local-First Architecture**: All clips live locally in SQLite (`clipsheet.db`). No third-party servers, no analytics SDKs, and no advertising networks.
- **Sensitive Content Guards**: Configurable password and OTP heuristic filter plus process-name privacy blacklist (pre-seeded with common password managers).
- **Direct User-Owned Sync**: Google Sheets sync transmits strictly over HTTPS directly to your own Apps Script deployment authenticated with your Secret Token.

---

## Support & License

- Issues and feature requests: [GitHub Issues](https://github.com/leha-os/LEHA-ClipSheet/issues)
- Licensed under the **MIT License** — Copyright &copy; 2026 **LEHA**.

#LEHAClipSheet #ClipSheet #ClipboardManager #GoogleSheets #Android #Windows #Productivity
