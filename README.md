<div align="center">

<img src="docs/assets/hero-banner.png" alt="LEHA ClipSheet Hero Banner" width="100%" />

<br />

<img src="docs/assets/logo.svg" alt="LEHA ClipSheet Logo" width="72" height="72" />

# LEHA ClipSheet

**Copy anything. Paste as rows. Sync to Sheet.**

A high-precision clipboard-to-spreadsheet engine for **Windows Desktop** and **Android**. Collect links, phone numbers, codes, and notes one by one across devices, paste them in bulk as aligned spreadsheet rows, or stream them straight into your own Google Sheet.

<p>
  <a href="https://github.com/leha-os/LEHA-ClipSheet/releases/latest">
    <img src="https://img.shields.io/badge/Download-Windows%20Setup-09090B?style=for-the-badge&logo=windows&logoColor=white" alt="Download Windows Setup" />
  </a>
  &nbsp;
  <a href="https://github.com/leha-os/LEHA-ClipSheet/releases/latest">
    <img src="https://img.shields.io/badge/Download-Android%20APK-047857?style=for-the-badge&logo=android&logoColor=white" alt="Download Android APK" />
  </a>
</p>

<p>
  <a href="https://github.com/leha-os/LEHA-ClipSheet/releases/latest">Latest Release</a> &nbsp;&bull;&nbsp;
  <a href="CHANGELOG.md">Changelog</a> &nbsp;&bull;&nbsp;
  <a href="https://github.com/leha-os/LEHA-ClipSheet/issues">Report an Issue</a> &nbsp;&bull;&nbsp;
  <a href="LICENSE">Apache License 2.0</a>
</p>

<p>
  <img src="https://img.shields.io/badge/version-v1.0.2-047857?style=flat-square" alt="Version v1.0.2" />
  <img src="https://img.shields.io/badge/platforms-Windows%20%7C%20Android-27272C?style=flat-square" alt="Platforms Windows and Android" />
  <img src="https://img.shields.io/badge/license-Apache%202.0-27272C?style=flat-square" alt="Apache License 2.0" />
  <img src="https://github.com/leha-os/LEHA-ClipSheet/actions/workflows/build-release.yml/badge.svg" alt="Build Status" />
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
8. [Settings, Portable Mode & Data Backup](#settings-portable-mode--data-backup)
9. [Project Structure](#project-structure)
10. [One-Command Release & Local Build](#one-command-release--local-build)
11. [Code Signing Status](#code-signing-status)
12. [Privacy & Security](#privacy--security)
13. [Support & License](#support--license)

---

## Overview & Core Workflow

<p align="center">
  <img src="docs/assets/feature-showcase.png" alt="LEHA ClipSheet Core Workflow" width="100%" />
</p>

Spreadsheet data entry often requires copying dozens of individual values across browsers, messaging apps, PDFs, and mobile phones. **LEHA ClipSheet** eliminates window-switching friction by storing every capture locally in SQLite (`clipsheet.db`), formatting multi-selection exports as RFC-safe TSV so each item pastes into its own row, and optionally appending rows directly into your personal Google Sheet from both Windows and Android.

---

## Feature Matrix

- **Row-Aligned TSV Export (Primary Action)**: Select multiple clips and click **Copy as Rows (TSV)** to paste directly into Google Sheets or Microsoft Excel where each clip occupies one row. Tabs, line breaks, and quotes are properly escaped. Toggle optional columns (`Content`, `Timestamp`, `Source App`, `Device`, `Category`), or export as a Single Cell or Numbered List.
- **Direct Google Sheets Sync**: Configure one Google Apps Script Web App URL and Secret Token across Windows and Android. Includes manual batch send, 2-second debounced auto-sync, per-item `Pending`, `Synced`, and `Failed` status badges, offline retry queue, `Test Connection`, and QR configuration pairing.
- **Windows Desktop Engine**: Native Win32 background clipboard listener, custom Fluent-styled system tray popup (`Open`, `Pause`/`Resume`, `Sync unsynced items`, `Settings`, `Check for updates`, `About`, `Exit`), toggleable System Tray icon visibility, default-enabled Start Menu shortcut option, Start with Windows toggle, `Ctrl+Shift+V` global summon hotkey, `Alt+1` through `Alt+9` quick-paste slots, always-on-top mode, and zero-config Portable Mode (`portable.txt`).
- **Instant Switchable Bilingual Localization (`EN/VI`)**: Auto-detects Windows system locale on first launch (`Tiếng Việt` on Vietnamese Windows, `English` otherwise) with instant runtime switching in Settings, the top bar `EN/VI` toggle, and the system tray popup—strictly pure single-language labels per mode.
- **High-Contrast Fluent Dark & Light Themes**: Explicitly styled custom templates for every input, dropdown, checkbox, list item, button, and tooltip ensuring at least 4.5:1 contrast across normal, hover, selected, and disabled states.
- **Android 10+ Capture Suite**: Share Sheet (`Share to LEHA ClipSheet`), draggable Floating Capture Bubble, Quick Settings Tile, dedicated in-app `Paste from Clipboard` trigger, optional persistent notification actions, and opt-in Accessibility auto-capture.
- **Productivity & Text Transforms**: Instant search, multi-criteria filtering, drag-and-drop and button reordering, collapsible line-numbered inspector with image preview, Merge, Split Lines, Trim, Single Line, `UPPERCASE`, `lowercase`, `Title Case`, Deduplicate, Extract URLs, Phones, and Emails, plus reusable Snippets with `{{date}}` and `{{time}}` macros.

---

## System Architecture

<p align="center">
  <img src="docs/assets/architecture.png" alt="LEHA ClipSheet Architecture Diagram" width="100%" />
</p>

---

## Screenshots

> **Screenshots Pending Real Capture** — This release package was built in a headless Linux container without a live Windows desktop session or physical Android device. Per strict authenticity standards, synthetic mockups are never labeled as real application screenshots.

After installing `LEHA ClipSheet v1.0.2` on Windows and Android with clean generic sample data, save captures into `docs/screenshots/` following [`docs/screenshots/CAPTURE_CHECKLIST.md`](docs/screenshots/CAPTURE_CHECKLIST.md):

| Platform | Target Filename | Screen |
| :--- | :--- | :--- |
| Windows | `docs/screenshots/01-windows-main-dark.png` | Main history workspace (Dark theme) |
| Windows | `docs/screenshots/02-windows-main-light.png` | Main history workspace (Light theme) |
| Windows | `docs/screenshots/03-windows-paste-as-rows.png` | Multi-select TSV row export confirmation |
| Windows | `docs/screenshots/04-windows-settings-sync.png` | Language, tray, Google Sheets sync & QR settings |
| Windows | `docs/screenshots/05-windows-about.png` | About panel with version & Apache License 2.0 |
| Windows | `docs/screenshots/06-windows-update-popup.png` | Localized update popup & SHA-256 verification |
| Android | `docs/screenshots/07-android-history-dark.png` | History screen & Paste from Clipboard (Dark) |
| Android | `docs/screenshots/08-android-history-light.png` | History screen & multi-select (Light) |
| Android | `docs/screenshots/09-android-paste-rows-sheet.png` | Copy as Rows & Send to Sheet action bar |
| Android | `docs/screenshots/10-android-floating-bubble.png` | Floating bubble & Android 10+ guide |
| Android | `docs/screenshots/11-android-settings.png` | Sync, backup, privacy & updater settings |
| Android | `docs/screenshots/12-android-update-popup.png` | Android update verification popup |

---

## Installation & First-Use Guide

### Windows Desktop
1. Download `ClipSheet-Setup.exe` (standard installer with Start Menu shortcut enabled by default) or `ClipSheet-portable.zip` (portable archive) from the [Latest Release](https://github.com/leha-os/LEHA-ClipSheet/releases/latest).
2. Run the installer or extract the portable archive and launch `ClipSheet.exe`.
3. Copy text, links, files, or images anywhere in Windows — they appear automatically in **History** (`Lịch sử`).
4. Press `Ctrl+Shift+V` anytime to summon or hide LEHA ClipSheet, or click `EN/VI` in the top bar to switch between English and Vietnamese instantaneously.
5. Select items, click **Copy as Rows (TSV)**, and press `Ctrl+V` inside Google Sheets or Microsoft Excel.

### Portable Use
Place an empty `portable.txt` file beside `ClipSheet.exe` (already pre-created inside `ClipSheet-portable.zip`). All settings, database records, and captured images remain self-contained inside `data\` beside the executable.

---

## Google Sheets Direct Sync

1. Open your Google Sheet -> **Extensions** -> **Apps Script**.
2. Paste [`google-apps-script/Code.gs`](google-apps-script/Code.gs), set a strong Secret Token, and deploy as a **Web App** (`Execute as: Me`, `Who has access: Anyone`).
3. Paste the Web App URL and Secret Token into **Settings** on Windows, click **Test Connection**, then click **Show QR Code** and scan it from Android.

Full guide: [`google-apps-script/GOOGLE_SHEETS_SETUP.md`](google-apps-script/GOOGLE_SHEETS_SETUP.md).

---

## Auto-Update & SHA-256 Verification

LEHA ClipSheet checks for updates automatically 5 seconds after startup (throttled to at most once every 24 hours) and on demand via **Check for updates** in Settings or the System Tray popup:
1. **Primary Source**: GitHub Releases API (`leha-os/LEHA-ClipSheet`) reading `update.json` and `ClipSheet-Setup.exe`.
2. **Fallback Source**: Self-hosted `update.json` URL configured in Settings.
3. **Actions**: Localized update dialog offering `Update now`, `Later`, and `Skip this version` (`Cập nhật ngay`, `Để sau`, `Bỏ qua phiên bản này`), with strict SHA-256 checksum verification before launching the installer while preserving all user clips and settings.

---

## Settings, Portable Mode & Data Backup

- **User Data Location**: Installed mode stores `clipsheet.db` and `settings.json` in `%APPDATA%\LEHA ClipSheet`, outside the installation folder so updates and reinstallations preserve all history. Uninstall prompts explicitly before removing AppData.
- **JSON Backup & CSV Export**: Configure an automatic JSON backup folder in Settings, or run manual JSON backup, JSON restore, and CSV export at any time.

---

## Project Structure

```text
LEHA-ClipSheet/
├── .github/workflows/build-release.yml # CI/CD workflow for Windows EXE/Setup & Android APK/AAB
├── assets/                             # Multi-size logo.ico, logo.svg & logo-512.png
├── docs/assets/                        # Hero banner, feature showcase, architecture & social preview
├── docs/screenshots/                   # Real screenshot capture checklist
├── windows/                            # Native Windows .NET 8 WPF app, xUnit tests & Inno Setup
├── android/                            # Native Android Kotlin + Jetpack Compose companion app
├── google-apps-script/                 # Code.gs Web App receiver & setup guide
├── shared/                             # Canonical SQLite schema & update.sample.json
├── scripts/                            # bump_version.ps1 & generate_update_json.py
├── BUILD_AND_SIGN.ps1                  # Local Windows release build & optional signing
├── RELEASE_ONE_CLICK.ps1               # End-to-end GitHub repo, tag, CI watch & EXE download
├── version.json                        # Single source of truth for versionName & versionCode
├── CHANGELOG.md
├── NOTICE
└── LICENSE                             # Apache License 2.0 (Copyright © 2026 Le Ha)
```

---

## One-Command Release & Local Build

### One-Command GitHub Release (CMD)
```cmd
cmd /c powershell -NoProfile -ExecutionPolicy Bypass -File .\RELEASE_ONE_CLICK.ps1 -Public
```

### Local Build from Source
- **Windows**: `powershell -NoProfile -ExecutionPolicy Bypass -File .\BUILD_AND_SIGN.ps1`
- **Android**: `cd android && gradle assembleRelease`

---

## Code Signing Status

- Unless a trusted Authenticode `.pfx` certificate is supplied via `WINDOWS_CERT_BASE64` and `WINDOWS_CERT_PASSWORD` in GitHub Actions secrets (or passed externally to `BUILD_AND_SIGN.ps1`), `ClipSheet.exe` and `ClipSheet-Setup.exe` are built **unsigned** (Windows SmartScreen may display a standard publisher prompt on first launch). No certificates, private keys, or secrets are ever committed to this repository.

---

## Privacy & Security

- **Local-First Storage**: All clipboard history resides locally in SQLite (`clipsheet.db`) with zero telemetry, zero analytics, and zero ads.
- **Sensitive Data Protection**: Built-in password and OTP heuristic filter plus configurable private-application process blacklist.
- **Direct User-Owned Sync**: Google Sheets sync communicates strictly over HTTPS with your own Apps Script deployment.

---

## Support & License

- Support and bug reports: [GitHub Issues](https://github.com/leha-os/LEHA-ClipSheet/issues)
- Licensed under the **Apache License 2.0** — Copyright &copy; 2026 **Le Ha**.

#LEHAClipSheet #ClipSheet #ClipboardManager #GoogleSheets #Windows #Android #Productivity
