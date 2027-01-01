# Changelog

All notable changes to **LEHA ClipSheet** are documented in this file.

## [1.0.1] - 01/01/2027

### Changed
- Vietnamese UI with diacritics across Windows and Android.
- Collapsible Obsidian-style inspector block with line numbers, wrap toggle, font zoom, copy, and image preview.
- Hide default GitHub repository label in Android Settings and bring existing Windows tray instance to front on re-launch.

## [1.0.0] - 31/12/2026

### Added
- Initial production release of **LEHA ClipSheet v1.0.0 (versionCode 100)** for **Windows Desktop** and **Android APK**.
- **Windows Desktop Engine**: background Win32 clipboard listener, system tray icon and menu, Start with Windows toggle, global hotkey `Ctrl+Shift+V`, `Alt+1` through `Alt+9` quick-paste slots, always-on-top mode, window geometry persistence, and zero-config Portable Mode (`portable.txt`).
- **Android 10+ Honest Capture Suite**: Share Sheet (`Share to LEHA ClipSheet`), draggable Floating Bubble (tap to save clipboard, long-press to sync unsynced items), Quick Settings Tile, large in-app `Paste from Clipboard` trigger, toggleable persistent notification actions, optional Accessibility auto-capture (OFF by default with explicit disclosure), and first-run onboarding guide.
- **Row-Aligned TSV Export**: multi-select export formatted as RFC-safe TSV so each clipboard item pastes as an individual row in Google Sheets and Excel, with toggleable metadata columns (`Content`, `Timestamp`, `Source App`, `Device`, `Category`), single-cell newline export, numbered list mode, and exported item badges.
- **Direct Google Sheets Sync**: turnkey `Code.gs` Apps Script receiver, manual batch send, 2-second debounced auto-sync, offline retry queue, `Test Connection` diagnostics, and bidirectional QR configuration transfer.
- **Productivity & Privacy Toolset**: instant search, multi-criteria filters, drag and button reordering, text transforms (Trim, Remove Line Breaks, UPPER, lower, Capitalize, Deduplicate Lines, Extract URLs, Phones, and Emails), merge and split by line, color-coded categories, reusable snippets with `{{date}}` and `{{time}}` macros, configurable unpinned auto-expiration, privacy app blacklist, password and OTP heuristic filter, and usage statistics.
- **Backup & Verified Auto-Update**: scheduled Windows JSON auto-backup, JSON and CSV export and import on both platforms, and dual-source update checker (GitHub Releases primary, self-hosted `update.json` fallback) with strict SHA-256 verification prior to installation.
