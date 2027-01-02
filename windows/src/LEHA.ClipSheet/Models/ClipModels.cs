// Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
// See LICENSE in the project root for full license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using LEHA.ClipSheet.Core;

namespace LEHA.ClipSheet.Models;

public sealed class ClipItem : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _pinned;
    private string _syncStatus = "pending";
    private bool _exported;
    private string _category = string.Empty;
    private string _content = string.Empty;

    public long Id { get; set; }

    public string Content
    {
        get => _content;
        set { _content = value; OnPropertyChanged(); OnPropertyChanged(nameof(Preview)); OnPropertyChanged(nameof(CharCountLabel)); }
    }

    public string ContentType { get; set; } = "text"; // text | url | image | file
    public string SourceApp { get; set; } = string.Empty;
    public string Device { get; set; } = "PC";
    public long CreatedAt { get; set; }

    public bool Pinned
    {
        get => _pinned;
        set { _pinned = value; OnPropertyChanged(); OnPropertyChanged(nameof(PinnedBadgeLabel)); }
    }

    public string Category
    {
        get => _category;
        set { _category = value; OnPropertyChanged(); }
    }

    public string SyncStatus
    {
        get => _syncStatus;
        set { _syncStatus = value; OnPropertyChanged(); OnPropertyChanged(nameof(SyncStatusDisplay)); }
    }

    public bool Exported
    {
        get => _exported;
        set { _exported = value; OnPropertyChanged(); OnPropertyChanged(nameof(ExportedBadgeLabel)); }
    }

    public int SortOrder { get; set; }
    public string ImagePath { get; set; } = string.Empty;
    public string LastSyncError { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsSelected
    {
        get => _isSelected;
        set { _isSelected = value; OnPropertyChanged(); }
    }

    [JsonIgnore]
    public string TimestampDisplay => DateTimeOffset.FromUnixTimeMilliseconds(CreatedAt).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

    [JsonIgnore]
    public string Preview
    {
        get
        {
            var single = Content.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
            return single.Length > 140 ? single[..140] + "..." : single;
        }
    }

    [JsonIgnore]
    public string CharCountLabel => I18n.F("CharsCount", Content.Length);

    [JsonIgnore]
    public string SyncStatusDisplay => SyncStatus switch
    {
        "synced" => I18n.T("BadgeSynced"),
        "failed" => I18n.T("BadgeFailed"),
        _ => I18n.T("BadgePending")
    };

    [JsonIgnore]
    public string PinnedBadgeLabel => I18n.T("BadgePinned");

    [JsonIgnore]
    public string ExportedBadgeLabel => I18n.T("BadgeExported");

    public void NotifyLocalizationChanged()
    {
        OnPropertyChanged(nameof(CharCountLabel));
        OnPropertyChanged(nameof(SyncStatusDisplay));
        OnPropertyChanged(nameof(PinnedBadgeLabel));
        OnPropertyChanged(nameof(ExportedBadgeLabel));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class SnippetItem
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public long CreatedAt { get; set; }
}

public sealed class CategoryItem
{
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#10B981";
}

public sealed class FilterOptionItem
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public override string ToString() => Label;
}

public sealed class ExportColumnOptions
{
    public bool IncludeContent { get; set; } = true;
    public bool IncludeTimestamp { get; set; } = false;
    public bool IncludeSourceApp { get; set; } = false;
    public bool IncludeDevice { get; set; } = false;
    public bool IncludeCategory { get; set; } = false;

    public List<string> ToColumnKeys()
    {
        var cols = new List<string>();
        if (IncludeContent) cols.Add("content");
        if (IncludeTimestamp) cols.Add("timestamp");
        if (IncludeSourceApp) cols.Add("source");
        if (IncludeDevice) cols.Add("device");
        if (IncludeCategory) cols.Add("category");
        if (cols.Count == 0) cols.Add("content");
        return cols;
    }
}

public sealed class AppSettings
{
    public string Language { get; set; } = string.Empty; // "" auto-detects Windows locale -> "en" or "vi"
    public bool DarkMode { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool ShowTrayIcon { get; set; } = true;
    public bool StartMenuShortcut { get; set; } = true;
    public bool CapturePaused { get; set; } = false;
    public bool IgnorePasswordsAndOtp { get; set; } = true;
    public int AutoExpireDays { get; set; } = 30;
    public string PrivacyBlacklistCsv { get; set; } = "keepass,1password,bitwarden,lastpass,dashlane,nordpass";

    // Window geometry
    public double WindowWidth { get; set; } = 1160;
    public double WindowHeight { get; set; } = 760;
    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;

    // Export options
    public ExportColumnOptions ExportColumns { get; set; } = new();

    // Google Sheets sync
    public string SheetWebAppUrl { get; set; } = string.Empty;
    public string SheetSecretToken { get; set; } = string.Empty;
    public string SheetTabName { get; set; } = "ClipSheet";
    public string SheetStartColumn { get; set; } = "A";
    public bool AutoSendToSheet { get; set; } = false;

    // Backup
    public string AutoBackupFolder { get; set; } = string.Empty;
    public long LastBackupUtcMs { get; set; } = 0;

    // Auto-update
    public string GitHubRepo { get; set; } = "leha-os/LEHA-ClipSheet";
    public string CustomUpdateUrl { get; set; } = string.Empty;
    public bool AutoCheckUpdates { get; set; } = true;
    public string SkippedVersion { get; set; } = string.Empty;
    public long LastUpdateCheckUtcMs { get; set; } = 0;
}

public sealed class SheetQrConfig
{
    [JsonPropertyName("url")] public string Url { get; set; } = string.Empty;
    [JsonPropertyName("token")] public string Token { get; set; } = string.Empty;
    [JsonPropertyName("tab")] public string TabName { get; set; } = "ClipSheet";
    [JsonPropertyName("col")] public string StartColumn { get; set; } = "A";
    [JsonPropertyName("columns")] public List<string> Columns { get; set; } = ["content", "timestamp", "source", "device", "category"];
}

public sealed class UpdateManifest
{
    [JsonPropertyName("versionCode")] public int VersionCode { get; set; }
    [JsonPropertyName("versionName")] public string VersionName { get; set; } = string.Empty;
    [JsonPropertyName("releaseDate")] public string ReleaseDate { get; set; } = string.Empty;
    [JsonPropertyName("highlights")] public List<string> Highlights { get; set; } = [];
    [JsonPropertyName("apkUrl")] public string ApkUrl { get; set; } = string.Empty;
    [JsonPropertyName("exeUrl")] public string ExeUrl { get; set; } = string.Empty;
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = string.Empty;
    [JsonPropertyName("exeSha256")] public string ExeSha256 { get; set; } = string.Empty;
    [JsonPropertyName("forceUpdate")] public bool ForceUpdate { get; set; }
    [JsonIgnore] public string Source { get; set; } = "GitHub Releases";
}

public sealed class StatisticsSnapshot
{
    public int TotalClips { get; set; }
    public int TodayClips { get; set; }
    public int SyncedClips { get; set; }
    public int PendingClips { get; set; }
    public int FailedClips { get; set; }
    public int PcClips { get; set; }
    public int AndroidClips { get; set; }
    public int PinnedClips { get; set; }
}

public sealed class BackupPayload
{
    public string App { get; set; } = "LEHA ClipSheet";
    public string Version { get; set; } = "1.0.2";
    public string ExportedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public List<ClipItem> Clips { get; set; } = [];
    public List<SnippetItem> Snippets { get; set; } = [];
    public List<CategoryItem> Categories { get; set; } = [];
}
