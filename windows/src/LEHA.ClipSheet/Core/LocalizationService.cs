// Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
// See LICENSE in the project root for full license information.

using System.Globalization;

namespace LEHA.ClipSheet.Core;

public static class I18n
{
    private static string _currentLang = DetectDefaultLanguage();

    public static event Action? LanguageChanged;

    public static string CurrentLanguage => _currentLang;
    public static bool IsVietnamese => string.Equals(_currentLang, "vi", StringComparison.OrdinalIgnoreCase);

    public static string DetectDefaultLanguage()
    {
        try
        {
            var ui = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName;
            if (string.Equals(ui, "vi", StringComparison.OrdinalIgnoreCase)) return "vi";
            var cur = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (string.Equals(cur, "vi", StringComparison.OrdinalIgnoreCase)) return "vi";
        }
        catch
        {
            // Fallback cleanly to English
        }
        return "en";
    }

    public static void SetLanguage(string? langCode)
    {
        var normalized = string.IsNullOrWhiteSpace(langCode)
            ? DetectDefaultLanguage()
            : (langCode.Trim().StartsWith("vi", StringComparison.OrdinalIgnoreCase) ? "vi" : "en");

        if (string.Equals(_currentLang, normalized, StringComparison.OrdinalIgnoreCase))
            return;

        _currentLang = normalized;
        LanguageChanged?.Invoke();
    }

    public static void ToggleLanguage() => SetLanguage(IsVietnamese ? "en" : "vi");

    public static string T(string key)
    {
        var dict = IsVietnamese ? Vi : En;
        if (dict.TryGetValue(key, out var val)) return val;
        if (En.TryGetValue(key, out var fallback)) return fallback;
        return key;
    }

    public static string F(string key, params object[] args)
        => string.Format(CultureInfo.InvariantCulture, T(key), args);

    private static readonly Dictionary<string, string> En = new(StringComparer.Ordinal)
    {
        // Window & Top Bar
        ["WindowTitle"] = "LEHA ClipSheet — Copy anything. Paste as rows. Sync to Sheet.",
        ["StatusCapturing"] = "CAPTURING",
        ["StatusPaused"] = "PAUSED",
        ["NavHistory"] = "History",
        ["NavSnippets"] = "Snippets",
        ["NavStats"] = "Statistics",
        ["NavSettings"] = "Settings",
        ["NavAbout"] = "About",
        ["BtnPause"] = "Pause",
        ["BtnResume"] = "Resume",
        ["BtnPinWindow"] = "Pin Window",
        ["BtnPinned"] = "Pinned",
        ["BtnLightMode"] = "Light Mode",
        ["BtnDarkMode"] = "Dark Mode",
        ["TooltipLangToggle"] = "Switch interface language (EN/VI)",

        // Filters & Toolbar
        ["SearchPlaceholder"] = "Search clips, source app, or category (Ctrl+F)...",
        ["SearchTooltip"] = "Instant filter by text, source app, or category (Ctrl+F)",
        ["FilterAll"] = "All Types",
        ["FilterText"] = "Text",
        ["FilterLink"] = "Links",
        ["FilterImage"] = "Images",
        ["FilterPinned"] = "Pinned",
        ["FilterToday"] = "Today",
        ["FilterUnsynced"] = "Unsynced",
        ["CategoryAll"] = "All Categories",
        ["CategoryNone"] = "Uncategorized",
        ["DeviceAll"] = "All Devices",
        ["BtnSelectAll"] = "Select All",
        ["BtnSelectToday"] = "Select Today",
        ["BtnSelectUnsynced"] = "Unsynced",
        ["BtnClearUnpinned"] = "Clear Unpinned",

        // Export Bar
        ["ExportColsHeader"] = "EXPORT COLUMNS:",
        ["ColContent"] = "Content",
        ["ColTimestamp"] = "Timestamp",
        ["ColSourceApp"] = "Source App",
        ["ColDevice"] = "Device",
        ["ColCategory"] = "Category",
        ["BtnCopyRows"] = "Copy as Rows (TSV)",
        ["BtnSingleCell"] = "Single Cell",
        ["BtnNumberedList"] = "Numbered List",
        ["BtnSendToSheet"] = "Send to Sheet",

        // List & Badges
        ["EmptyHistoryTitle"] = "No clipboard items yet",
        ["EmptyHistorySub"] = "Copy any text, link, file, or screenshot in Windows to capture it automatically.",
        ["BadgeSynced"] = "SYNCED",
        ["BadgeFailed"] = "FAILED",
        ["BadgePending"] = "PENDING",
        ["BadgePinned"] = "PINNED",
        ["BadgeExported"] = "EXPORTED",
        ["CharsCount"] = "{0} chars",

        // Inspector & Transforms
        ["BtnPin"] = "Pin",
        ["BtnSaveEdit"] = "Save Edit",
        ["BtnQuickPaste"] = "Quick Paste",
        ["BtnDelete"] = "Delete",
        ["BtnMoveUp"] = "Move Up",
        ["BtnMoveDown"] = "Move Down",
        ["BtnMerge"] = "Merge",
        ["BtnSplitLines"] = "Split Lines",
        ["LblCategory"] = "Category:",
        ["BtnTrim"] = "Trim",
        ["BtnRemoveLineBreaks"] = "Single Line",
        ["BtnUpper"] = "UPPERCASE",
        ["BtnLower"] = "lowercase",
        ["BtnCapitalize"] = "Title Case",
        ["BtnDedup"] = "Deduplicate",
        ["BtnExtractUrls"] = "URLs",
        ["BtnExtractPhones"] = "Phones",
        ["BtnExtractEmails"] = "Emails",
        ["LinesCount"] = "{0} lines",
        ["BtnWrap"] = "Wrap",
        ["BtnNoWrap"] = "No Wrap",
        ["BtnCopy"] = "Copy",

        // Footer & Bottom Actions
        ["ToastReady"] = "Ready. Copy anywhere in Windows to capture automatically.",
        ["BtnRetryFailed"] = "Retry Unsynced",
        ["BtnExportCsv"] = "Export CSV",
        ["FooterItemsCount"] = "{0} item(s) displayed",
        ["FooterShortcuts"] = "Ctrl+Shift+V Open/Hide  |  Alt+1..9 Quick Paste  |  LEHA ClipSheet v{0}",

        // Snippets
        ["SnippetsListHeader"] = "SAVED SNIPPETS & REUSABLE TEMPLATES",
        ["SnippetsEditorHeader"] = "CREATE OR EDIT SNIPPET",
        ["LblSnippetTitle"] = "Snippet Title",
        ["LblSnippetContent"] = "Template Content (supports {{date}} and {{time}})",
        ["BtnSaveSnippet"] = "Save Snippet",
        ["BtnCopyExpanded"] = "Copy Expanded",
        ["BtnNewSnippet"] = "New",

        // Statistics
        ["StatsHeader"] = "CLIPBOARD & GOOGLE SHEETS SYNC METRICS",
        ["StatTodayLabel"] = "CAPTURED TODAY",
        ["StatTotalLabel"] = "TOTAL STORED",
        ["StatSyncedLabel"] = "SYNCED TO SHEET",
        ["StatDevicesLabel"] = "PC | ANDROID",

        // Settings
        ["SettingsAppearanceHeader"] = "INTERFACE, LANGUAGE & SYSTEM INTEGRATION",
        ["LblLanguage"] = "Display Language",
        ["ChkStartWithWindows"] = "Launch automatically when Windows starts",
        ["ChkShowTrayIcon"] = "Show LEHA ClipSheet icon in System Tray",
        ["ChkStartMenuShortcut"] = "Keep shortcut in Windows Start Menu",
        ["SettingsSheetHeader"] = "DIRECT GOOGLE SHEETS SYNC",
        ["LblSheetUrl"] = "Apps Script Web App URL",
        ["LblSheetToken"] = "Secret Token",
        ["LblSheetTab"] = "Worksheet Tab Name",
        ["LblSheetStartCol"] = "Start Column",
        ["ChkAutoSync"] = "Automatically sync new captures to Google Sheets (2-second batch)",
        ["BtnSaveConfig"] = "Save Configuration",
        ["BtnTestConnection"] = "Test Connection",
        ["BtnShowQr"] = "Show QR Code",
        ["BtnImportQrJson"] = "Import QR JSON",
        ["QrTitle"] = "Scan with LEHA ClipSheet on Android",
        ["QrDesc"] = "Open Settings -> Scan Config QR on your Android phone to pair Web App URL, Secret Token, tab name, and export columns.",
        ["SettingsPrivacyHeader"] = "PRIVACY, RETENTION & JSON BACKUP",
        ["ChkIgnorePasswords"] = "Skip strings resembling passwords or one-time passcodes (OTP)",
        ["LblBlacklist"] = "Excluded private apps (comma-separated process names)",
        ["LblExpireDays"] = "Auto-expire unpinned items (days)",
        ["LblBackupFolder"] = "Automatic JSON backup folder (e.g. Google Drive Desktop)",
        ["BtnBrowseFolder"] = "Browse...",
        ["BtnBackupNow"] = "Backup JSON Now",
        ["BtnRestoreJson"] = "Restore JSON",
        ["BtnSaveSettings"] = "Save Settings",
        ["SettingsUpdateHeader"] = "SOFTWARE UPDATES",
        ["ChkAutoCheckUpdates"] = "Automatically check for updates after launch (once every 24 hours)",
        ["LblPrimaryUpdateRepo"] = "Primary GitHub Repository",
        ["LblFallbackUpdateUrl"] = "Fallback Self-Hosted update.json URL",
        ["BtnCheckUpdates"] = "Check for updates",
        ["LblCurrentVersion"] = "Current version: v{0}  |  Last checked: {1}",
        ["LblNeverChecked"] = "Never",

        // About
        ["AboutTagline"] = "Copy anything. Paste as rows. Sync directly to Google Sheets.",
        ["AboutMeta"] = "Version {0} (build {1})  |  Apache License 2.0  |  Copyright © 2026 Le Ha",
        ["AboutStoragePortable"] = "Storage (Portable Mode): {0}",
        ["AboutStorageAppData"] = "Storage (AppData): {0}",
        ["AboutShortcuts"] = "Global Shortcuts: Ctrl+Shift+V (Summon/Hide)  |  Alt+1..9 (Quick Paste Slots)",
        ["AboutPrivacyNote"] = "Local-first SQLite storage (clipsheet.db). Zero telemetry, zero ads, and direct encrypted HTTPS sync to your own Google Sheet.",

        // Update Popup
        ["UpdateBadge"] = "NEW VERSION AVAILABLE",
        ["UpdateReleaseMeta"] = "Released: {0}  |  Source: {1}",
        ["UpdateDefaultHighlight"] = "Performance, stability, and user experience improvements.",
        ["BtnUpdateSkip"] = "Skip this version",
        ["BtnUpdateLater"] = "Later",
        ["BtnUpdateNow"] = "Update now",
        ["UpdateChecking"] = "Checking for updates...",
        ["UpdateFailed"] = "Update check failed: {0}",
        ["UpdateAvailableStatus"] = "Update available: v{0}",
        ["UpdateUpToDate"] = "Up to date: v{0} (checked {1})",
        ["UpdateUpToDateDialog"] = "You are running the latest version (v{0}).",
        ["UpdateDownloading"] = "Downloading verified installer... {0}%",
        ["UpdateVerifiedReady"] = "SHA-256 verified. Ready to install.",
        ["UpdateInstallPrompt"] = "Installer SHA-256 checksum verified. Close LEHA ClipSheet and launch the update installer now? Your clips and settings will be preserved.",
        ["UpdateInstallTitle"] = "Install Update",
        ["UpdateErrorTitle"] = "Update Check",
        ["UpdateVerifyErrorTitle"] = "Checksum Verification Failed",

        // Tray Menu
        ["TrayTooltip"] = "LEHA ClipSheet — Copy anything. Paste as rows.",
        ["TrayStatusActive"] = "Capturing Active",
        ["TrayStatusPaused"] = "Capture Paused",
        ["TrayOpen"] = "Open",
        ["TrayPause"] = "Pause",
        ["TrayResume"] = "Resume",
        ["TraySyncNow"] = "Sync unsynced items",
        ["TraySettings"] = "Settings",
        ["TrayCheckUpdates"] = "Check for updates",
        ["TrayAbout"] = "About",
        ["TrayExit"] = "Exit",

        // Toasts & Dialogs
        ["ToastSkippedSensitive"] = "Skipped sensitive password or OTP string.",
        ["ToastSelectFirst"] = "Select one or more items first.",
        ["ToastCopiedRows"] = "Copied {0} row(s) — press Ctrl+V in Google Sheets or Excel.",
        ["ToastCopiedSingleCell"] = "Copied {0} item(s) as a single spreadsheet cell.",
        ["ToastCopiedNumbered"] = "Copied {0} item(s) as a numbered list.",
        ["ToastSelectToSync"] = "Select items to send to Google Sheets.",
        ["ToastAllSynced"] = "All clipboard items are already synced.",
        ["ToastSyncing"] = "Syncing {0} item(s) to Google Sheets...",
        ["ToastSyncFailed"] = "Sync failed: {0}",
        ["ConfirmClearUnpinned"] = "Remove all unpinned clipboard items?",
        ["ConfirmClearTitle"] = "Clear Unpinned Items",
        ["ToastClearedUnpinned"] = "Removed {0} unpinned item(s).",
        ["ToastClipUpdated"] = "Clipboard item saved.",
        ["ToastDeletedItems"] = "Deleted {0} item(s).",
        ["ToastMergeNeedTwo"] = "Select at least two items to merge.",
        ["ToastMerged"] = "Merged {0} items into a new clip.",
        ["ToastSplitSingleLine"] = "Selected clip contains only one line.",
        ["ToastSplitDone"] = "Split into {0} individual row items.",
        ["ToastTransformApplied"] = "Applied transform: {0}",
        ["ToastCopiedClip"] = "Copied selected clip to clipboard.",
        ["ToastCopiedInspector"] = "Copied inspector text to clipboard.",
        ["ToastSnippetSaved"] = "Snippet saved.",
        ["ToastSnippetCopied"] = "Expanded snippet copied to clipboard.",
        ["ToastSettingsSaved"] = "Settings saved and applied.",
        ["DialogConnVerified"] = "Connection Verified",
        ["DialogConnFailed"] = "Connection Failed",
        ["DialogQrImported"] = "Google Sheets configuration imported from clipboard JSON.",
        ["DialogQrImportedTitle"] = "Configuration Imported",
        ["DialogQrImportFailed"] = "Copy a valid LEHA ClipSheet QR configuration JSON payload to your clipboard first.",
        ["DialogQrImportFailedTitle"] = "Import Failed",
        ["ToastBackupSaved"] = "Backup saved to {0}",
        ["ToastBackupRestored"] = "Restored {0} clip(s) from JSON backup.",
        ["ToastCsvExported"] = "Exported {0} row(s) to CSV."
    };

    private static readonly Dictionary<string, string> Vi = new(StringComparer.Ordinal)
    {
        // Window & Top Bar
        ["WindowTitle"] = "LEHA ClipSheet — Sao chép mọi thứ. Dán thành hàng. Đồng bộ Google Sheet.",
        ["StatusCapturing"] = "ĐANG LƯU",
        ["StatusPaused"] = "TẠM DỪNG",
        ["NavHistory"] = "Lịch sử",
        ["NavSnippets"] = "Mẫu nhanh",
        ["NavStats"] = "Thống kê",
        ["NavSettings"] = "Cài đặt",
        ["NavAbout"] = "Giới thiệu",
        ["BtnPause"] = "Tạm dừng",
        ["BtnResume"] = "Tiếp tục",
        ["BtnPinWindow"] = "Ghim cửa sổ",
        ["BtnPinned"] = "Đã ghim",
        ["BtnLightMode"] = "Giao diện sáng",
        ["BtnDarkMode"] = "Giao diện tối",
        ["TooltipLangToggle"] = "Chuyển đổi ngôn ngữ hiển thị (EN/VI)",

        // Filters & Toolbar
        ["SearchPlaceholder"] = "Tìm nhanh nội dung, ứng dụng nguồn hoặc danh mục (Ctrl+F)...",
        ["SearchTooltip"] = "Tìm tức thì theo nội dung, ứng dụng nguồn hoặc danh mục (Ctrl+F)",
        ["FilterAll"] = "Tất cả loại",
        ["FilterText"] = "Văn bản",
        ["FilterLink"] = "Liên kết",
        ["FilterImage"] = "Hình ảnh",
        ["FilterPinned"] = "Đã ghim",
        ["FilterToday"] = "Hôm nay",
        ["FilterUnsynced"] = "Chưa đồng bộ",
        ["CategoryAll"] = "Tất cả danh mục",
        ["CategoryNone"] = "Chưa phân loại",
        ["DeviceAll"] = "Mọi thiết bị",
        ["BtnSelectAll"] = "Chọn tất cả",
        ["BtnSelectToday"] = "Hôm nay",
        ["BtnSelectUnsynced"] = "Chưa đồng bộ",
        ["BtnClearUnpinned"] = "Xóa chưa ghim",

        // Export Bar
        ["ExportColsHeader"] = "CỘT XUẤT:",
        ["ColContent"] = "Nội dung",
        ["ColTimestamp"] = "Thời gian",
        ["ColSourceApp"] = "Ứng dụng",
        ["ColDevice"] = "Thiết bị",
        ["ColCategory"] = "Danh mục",
        ["BtnCopyRows"] = "Sao chép thành hàng (TSV)",
        ["BtnSingleCell"] = "Gộp 1 ô",
        ["BtnNumberedList"] = "Danh sách số",
        ["BtnSendToSheet"] = "Gửi lên Sheet",

        // List & Badges
        ["EmptyHistoryTitle"] = "Chưa có dữ liệu clipboard",
        ["EmptyHistorySub"] = "Hãy sao chép văn bản, liên kết, tệp tin hoặc ảnh chụp màn hình bất kỳ trên Windows để tự động lưu lại.",
        ["BadgeSynced"] = "ĐÃ ĐỒNG BỘ",
        ["BadgeFailed"] = "LỖI GỬI",
        ["BadgePending"] = "CHỜ GỬI",
        ["BadgePinned"] = "ĐÃ GHIM",
        ["BadgeExported"] = "ĐÃ XUẤT",
        ["CharsCount"] = "{0} ký tự",

        // Inspector & Transforms
        ["BtnPin"] = "Ghim",
        ["BtnSaveEdit"] = "Lưu sửa",
        ["BtnQuickPaste"] = "Dán nhanh",
        ["BtnDelete"] = "Xóa",
        ["BtnMoveUp"] = "Lên",
        ["BtnMoveDown"] = "Xuống",
        ["BtnMerge"] = "Gộp mục",
        ["BtnSplitLines"] = "Tách dòng",
        ["LblCategory"] = "Danh mục:",
        ["BtnTrim"] = "Cắt khoảng trắng",
        ["BtnRemoveLineBreaks"] = "Gộp 1 dòng",
        ["BtnUpper"] = "IN HOA",
        ["BtnLower"] = "chữ thường",
        ["BtnCapitalize"] = "Viết Hoa Đầu Từ",
        ["BtnDedup"] = "Lọc dòng trùng",
        ["BtnExtractUrls"] = "Lọc URL",
        ["BtnExtractPhones"] = "Lọc SĐT",
        ["BtnExtractEmails"] = "Lọc Email",
        ["LinesCount"] = "{0} dòng",
        ["BtnWrap"] = "Tự xuống dòng",
        ["BtnNoWrap"] = "Không xuống dòng",
        ["BtnCopy"] = "Sao chép",

        // Footer & Bottom Actions
        ["ToastReady"] = "Sẵn sàng. Sao chép ở bất kỳ đâu trên Windows để tự động lưu.",
        ["BtnRetryFailed"] = "Đồng bộ lại mục lỗi",
        ["BtnExportCsv"] = "Xuất CSV",
        ["FooterItemsCount"] = "Đang hiển thị {0} mục",
        ["FooterShortcuts"] = "Ctrl+Shift+V Mở/Ẩn  |  Alt+1..9 Dán nhanh  |  LEHA ClipSheet v{0}",

        // Snippets
        ["SnippetsListHeader"] = "KHO MẪU VĂN BẢN NHANH",
        ["SnippetsEditorHeader"] = "TẠO HOẶC CHỈNH SỬA MẪU",
        ["LblSnippetTitle"] = "Tiêu đề mẫu",
        ["LblSnippetContent"] = "Nội dung mẫu (hỗ trợ biến {{date}} và {{time}})",
        ["BtnSaveSnippet"] = "Lưu mẫu",
        ["BtnCopyExpanded"] = "Sao chép kèm biến",
        ["BtnNewSnippet"] = "Tạo mới",

        // Statistics
        ["StatsHeader"] = "THỐNG KÊ CLIPBOARD & ĐỒNG BỘ GOOGLE SHEET",
        ["StatTodayLabel"] = "LƯU HÔM NAY",
        ["StatTotalLabel"] = "TỔNG ĐÃ LƯU",
        ["StatSyncedLabel"] = "ĐÃ LÊN SHEET",
        ["StatDevicesLabel"] = "PC | ANDROID",

        // Settings
        ["SettingsAppearanceHeader"] = "GIAO DIỆN, NGÔN NGỮ & HỆ THỐNG",
        ["LblLanguage"] = "Ngôn ngữ hiển thị",
        ["ChkStartWithWindows"] = "Tự khởi động cùng Windows",
        ["ChkShowTrayIcon"] = "Hiển thị biểu tượng LEHA ClipSheet ở khay hệ thống (System Tray)",
        ["ChkStartMenuShortcut"] = "Tạo lối tắt trong Start Menu của Windows",
        ["SettingsSheetHeader"] = "ĐỒNG BỘ TRỰC TIẾP GOOGLE SHEET",
        ["LblSheetUrl"] = "Đường dẫn Apps Script Web App URL",
        ["LblSheetToken"] = "Mã bảo mật (Secret Token)",
        ["LblSheetTab"] = "Tên trang tính (Tab)",
        ["LblSheetStartCol"] = "Cột bắt đầu",
        ["ChkAutoSync"] = "Tự động gửi mục mới lên Google Sheet (gom nhóm 2 giây)",
        ["BtnSaveConfig"] = "Lưu cấu hình",
        ["BtnTestConnection"] = "Kiểm tra kết nối",
        ["BtnShowQr"] = "Hiện mã QR",
        ["BtnImportQrJson"] = "Nhập JSON QR",
        ["QrTitle"] = "Quét bằng LEHA ClipSheet trên Android",
        ["QrDesc"] = "Mở Cài đặt -> Quét mã QR cấu hình trên điện thoại Android để đồng bộ nhanh URL, Secret Token, tên tab và cột xuất.",
        ["SettingsPrivacyHeader"] = "BẢO MẬT, TỰ DỌN DẸP & SAO LƯU JSON",
        ["ChkIgnorePasswords"] = "Tự động bỏ qua chuỗi giống mật khẩu hoặc mã xác thực OTP",
        ["LblBlacklist"] = "Danh sách ứng dụng riêng tư cần bỏ qua (phân cách bằng dấu phẩy)",
        ["LblExpireDays"] = "Tự xóa mục chưa ghim sau (ngày)",
        ["LblBackupFolder"] = "Thư mục tự sao lưu JSON (ví dụ: Google Drive Desktop)",
        ["BtnBrowseFolder"] = "Chọn thư mục...",
        ["BtnBackupNow"] = "Sao lưu JSON ngay",
        ["BtnRestoreJson"] = "Khôi phục JSON",
        ["BtnSaveSettings"] = "Lưu cài đặt",
        ["SettingsUpdateHeader"] = "CẬP NHẬT PHẦN MỀM",
        ["ChkAutoCheckUpdates"] = "Tự động kiểm tra bản mới sau khi mở (tối đa 24 giờ một lần)",
        ["LblPrimaryUpdateRepo"] = "Kho phát hành GitHub chính",
        ["LblFallbackUpdateUrl"] = "Đường dẫn update.json dự phòng",
        ["BtnCheckUpdates"] = "Kiểm tra cập nhật",
        ["LblCurrentVersion"] = "Phiên bản hiện tại: v{0}  |  Kiểm tra gần nhất: {1}",
        ["LblNeverChecked"] = "Chưa kiểm tra",

        // About
        ["AboutTagline"] = "Sao chép mọi thứ. Dán thành hàng. Đồng bộ thẳng Google Sheet.",
        ["AboutMeta"] = "Phiên bản {0} (mã bản dựng {1})  |  Giấy phép Apache 2.0  |  Bản quyền © 2026 Le Ha",
        ["AboutStoragePortable"] = "Lưu trữ (Chế độ Portable): {0}",
        ["AboutStorageAppData"] = "Lưu trữ (AppData): {0}",
        ["AboutShortcuts"] = "Phím tắt toàn cục: Ctrl+Shift+V (Mở/Ẩn cửa sổ)  |  Alt+1..9 (Dán nhanh 9 mục đầu)",
        ["AboutPrivacyNote"] = "Lưu trữ cục bộ bằng SQLite (clipsheet.db). Không quảng cáo, không theo dõi người dùng, đồng bộ trực tiếp qua HTTPS về Google Sheet riêng của bạn.",

        // Update Popup
        ["UpdateBadge"] = "CÓ PHIÊN BẢN MỚI",
        ["UpdateReleaseMeta"] = "Ngày phát hành: {0}  |  Nguồn: {1}",
        ["UpdateDefaultHighlight"] = "Cải thiện hiệu năng, độ ổn định và trải nghiệm sử dụng.",
        ["BtnUpdateSkip"] = "Bỏ qua phiên bản này",
        ["BtnUpdateLater"] = "Để sau",
        ["BtnUpdateNow"] = "Cập nhật ngay",
        ["UpdateChecking"] = "Đang kiểm tra bản cập nhật...",
        ["UpdateFailed"] = "Không thể kiểm tra cập nhật: {0}",
        ["UpdateAvailableStatus"] = "Có phiên bản mới: v{0}",
        ["UpdateUpToDate"] = "Đang dùng bản mới nhất: v{0} (kiểm tra lúc {1})",
        ["UpdateUpToDateDialog"] = "Bạn đang sử dụng phiên bản mới nhất (v{0}).",
        ["UpdateDownloading"] = "Đang tải bộ cài đặt đã xác thực... {0}%",
        ["UpdateVerifiedReady"] = "Đã xác thực SHA-256. Sẵn sàng cài đặt.",
        ["UpdateInstallPrompt"] = "Bộ cài đặt đã vượt qua kiểm tra toàn vẹn SHA-256. Đóng LEHA ClipSheet và tiến hành cập nhật ngay? Toàn bộ lịch sử và cài đặt sẽ được giữ nguyên.",
        ["UpdateInstallTitle"] = "Cập nhật phần mềm",
        ["UpdateErrorTitle"] = "Kiểm tra cập nhật",
        ["UpdateVerifyErrorTitle"] = "Lỗi xác thực toàn vẹn SHA-256",

        // Tray Menu
        ["TrayTooltip"] = "LEHA ClipSheet — Sao chép mọi thứ, dán thành hàng.",
        ["TrayStatusActive"] = "Đang tự động lưu",
        ["TrayStatusPaused"] = "Đã tạm dừng lưu",
        ["TrayOpen"] = "Mở",
        ["TrayPause"] = "Tạm dừng",
        ["TrayResume"] = "Tiếp tục",
        ["TraySyncNow"] = "Đồng bộ mục chờ lên Sheet",
        ["TraySettings"] = "Cài đặt",
        ["TrayCheckUpdates"] = "Kiểm tra cập nhật",
        ["TrayAbout"] = "Giới thiệu",
        ["TrayExit"] = "Thoát",

        // Toasts & Dialogs
        ["ToastSkippedSensitive"] = "Đã bỏ qua chuỗi nhạy cảm giống mật khẩu hoặc mã OTP.",
        ["ToastSelectFirst"] = "Vui lòng chọn ít nhất một mục trước.",
        ["ToastCopiedRows"] = "Đã sao chép {0} hàng — nhấn Ctrl+V vào Google Sheet hoặc Excel.",
        ["ToastCopiedSingleCell"] = "Đã sao chép {0} mục gộp chung vào một ô bảng tính.",
        ["ToastCopiedNumbered"] = "Đã sao chép {0} mục dưới dạng danh sách đánh số.",
        ["ToastSelectToSync"] = "Vui lòng chọn mục cần gửi lên Google Sheet.",
        ["ToastAllSynced"] = "Tất cả các mục đều đã được đồng bộ.",
        ["ToastSyncing"] = "Đang đồng bộ {0} mục lên Google Sheet...",
        ["ToastSyncFailed"] = "Đồng bộ thất bại: {0}",
        ["ConfirmClearUnpinned"] = "Bạn có chắc muốn xóa toàn bộ các mục chưa ghim?",
        ["ConfirmClearTitle"] = "Xóa mục chưa ghim",
        ["ToastClearedUnpinned"] = "Đã xóa {0} mục chưa ghim.",
        ["ToastClipUpdated"] = "Đã lưu nội dung chỉnh sửa.",
        ["ToastDeletedItems"] = "Đã xóa {0} mục.",
        ["ToastMergeNeedTwo"] = "Chọn ít nhất hai mục để gộp.",
        ["ToastMerged"] = "Đã gộp {0} mục thành một bản ghi mới.",
        ["ToastSplitSingleLine"] = "Mục đang chọn chỉ có một dòng duy nhất.",
        ["ToastSplitDone"] = "Đã tách thành {0} mục riêng biệt.",
        ["ToastTransformApplied"] = "Đã áp dụng xử lý: {0}",
        ["ToastCopiedClip"] = "Đã sao chép mục đang chọn vào clipboard.",
        ["ToastCopiedInspector"] = "Đã sao chép nội dung khung xem trước.",
        ["ToastSnippetSaved"] = "Đã lưu mẫu văn bản.",
        ["ToastSnippetCopied"] = "Đã sao chép mẫu kèm giá trị ngày giờ hiện tại.",
        ["ToastSettingsSaved"] = "Đã lưu và áp dụng cài đặt.",
        ["DialogConnVerified"] = "Kết nối thành công",
        ["DialogConnFailed"] = "Kết nối thất bại",
        ["DialogQrImported"] = "Đã nhập cấu hình Google Sheet từ dữ liệu JSON trong clipboard.",
        ["DialogQrImportedTitle"] = "Nhập cấu hình thành công",
        ["DialogQrImportFailed"] = "Hãy sao chép chuỗi JSON cấu hình QR hợp lệ của LEHA ClipSheet vào clipboard trước.",
        ["DialogQrImportFailedTitle"] = "Không thể nhập cấu hình",
        ["ToastBackupSaved"] = "Đã lưu bản sao lưu tại {0}",
        ["ToastBackupRestored"] = "Đã khôi phục {0} mục từ bản sao lưu JSON.",
        ["ToastCsvExported"] = "Đã xuất {0} hàng ra tệp CSV."
    };
}
