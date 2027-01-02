# Changelog

All notable changes to **LEHA ClipSheet** are documented in this file.

## [1.0.2] - 02/01/2027

### Fixed
- Resolved malformed `<AssemblyVersion>` XML in `LEHA.ClipSheet.csproj` and hardened `scripts/bump_version.ps1` with XML DOM updates so version bumps never corrupt MSBuild project files.
- Fixed `App.xaml.cs` `ShowMainWindow` compilation error (`CS0103`) when restoring `AlwaysOnTop` window state.
- Fixed Windows filter and device dropdown normalization so selecting localized filter options (`Tất cả`, `Đã ghim`, `Hôm nay`, `Chưa đồng bộ`) never hides captured `PC` or `Android` clipboard items.
- Recompiled `ClipSheet.ico` with standards-compliant 32-bit BGRA BMP/DIB frames (`16` to `128` px) plus PNG-compressed `256` px frame and resilient embedded resource loading for single-file executables.

### Added
- Instant switchable bilingual localization (`EN/VI`) with automatic Windows locale detection on first launch, top-bar `EN/VI` toggle, and Settings selector.
- Custom Windows 11 Fluent-styled System Tray right-click popup (`TrayPopupWindow`) with Dark and Light theme sync, vector icons, and toggleable System Tray icon visibility in Settings.
- Default-enabled Start Menu shortcut task in Inno Setup (`ClipSheet.iss`), branded `WizardImageFile` and `WizardSmallImageFile` installer graphics, and runtime Start Menu shortcut toggle in Settings.
- High-contrast custom WPF control templates (`>= 4.5:1`) for `ComboBox`, `ComboBoxItem`, `CheckBox`, `ListBoxItem`, `TextBox`, `ToolTip`, and action buttons across Dark and Light themes.
- Automated CI verification in `.github/workflows/build-release.yml` checking version metadata and embedded PE icon resources on both `ClipSheet.exe` and `ClipSheet-Setup.exe`.

## [1.0.1] - 01/01/2027

### Changed
- Vietnamese UI localization across Windows and Android.
- Collapsible Obsidian-style inspector block with line numbers, wrap toggle, font zoom, copy, and image preview.
- Single-instance activation bringing existing Windows instance to front on re-launch.

## [1.0.0] - 31/12/2026

### Added
- Initial release of **LEHA ClipSheet v1.0.0** for **Windows Desktop** and **Android**.
- **Windows Desktop Engine**: background Win32 clipboard listener, system tray integration, Start with Windows toggle, global hotkey `Ctrl+Shift+V`, `Alt+1` through `Alt+9` quick-paste slots, always-on-top mode, window geometry persistence, and Portable Mode (`portable.txt`).
- **Android 10+ Capture Suite**: Share Sheet (`Share to LEHA ClipSheet`), draggable Floating Bubble, Quick Settings Tile, in-app `Paste from Clipboard` trigger, persistent notification actions, and opt-in Accessibility auto-capture.
- **Row-Aligned TSV Export & Direct Google Sheets Sync**: RFC-safe multi-row TSV export, turnkey `Code.gs` Apps Script receiver, 2-second debounced auto-sync, offline retry queue, `Test Connection`, and QR configuration transfer.
- **Backup & Verified Auto-Update**: JSON backup and restore, CSV export, and dual-source update checker with SHA-256 verification before installation.
