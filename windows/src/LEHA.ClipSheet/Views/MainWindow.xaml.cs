// Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
// See LICENSE in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using LEHA.ClipSheet.Core;
using LEHA.ClipSheet.Data;
using LEHA.ClipSheet.Models;
using LEHA.ClipSheet.Native;
using WinForms = System.Windows.Forms;
using WpfButton = System.Windows.Controls.Button;
using WpfClipboard = System.Windows.Clipboard;
using WpfDragDrop = System.Windows.DragDrop;
using WpfDragEventArgs = System.Windows.DragEventArgs;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPoint = System.Windows.Point;

namespace LEHA.ClipSheet.Views;

public partial class MainWindow : Window
{
    private readonly App _app;
    private readonly ObservableCollection<ClipItem> _clips = [];
    private readonly ObservableCollection<SnippetItem> _snippets = [];
    private readonly CancellationTokenSource _lifecycleCts = new();
    private CancellationTokenSource? _autoSyncDebounceCts;
    private HwndSource? _hwndSource;
    private bool _allowClose;
    private bool _ignoreNextClipboardEvent;
    private bool _isLoadingUi;
    private UpdateManifest? _pendingUpdate;
    private WpfPoint _dragStartPoint;
    private bool _codeBlockCollapsed;
    private bool _wrapEnabled = true;

    public MainWindow(App app)
    {
        _app = app;
        InitializeComponent();

        ClipsListBox.ItemsSource = _clips;
        SnippetsListBox.ItemsSource = _snippets;

        RestoreWindowGeometry();
        PopulateLanguageCombo();
        PopulateStaticFilterCombos();
        LoadSettingsIntoControls();
        RefreshCategories();
        ApplyLocalization();
        RefreshClips();
        RefreshSnippets();

        Loaded += MainWindow_Loaded;
        SourceInitialized += MainWindow_SourceInitialized;
    }

    public void EnsureHandleForBackgroundCapture()
    {
        _ = new WindowInteropHelper(this).EnsureHandle();
        AttachWin32Hooks();
    }

    public void AllowClose() => _allowClose = true;

    public void NavigateToWorkspace(string workspace) => SwitchWorkspace(workspace);

    public void FocusSearchBox()
    {
        SwitchWorkspace("History");
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void PopulateLanguageCombo()
    {
        _isLoadingUi = true;
        LanguageCombo.Items.Clear();
        LanguageCombo.Items.Add(new FilterOptionItem { Key = "en", Label = "English" });
        LanguageCombo.Items.Add(new FilterOptionItem { Key = "vi", Label = "Tiếng Việt" });
        LanguageCombo.SelectedIndex = I18n.IsVietnamese ? 1 : 0;
        _isLoadingUi = false;
    }

    private void PopulateStaticFilterCombos()
    {
        _isLoadingUi = true;

        var selectedFilterKey = (FilterCombo.SelectedItem as FilterOptionItem)?.Key ?? "All";
        FilterCombo.Items.Clear();
        var filterDefs = new (string Key, string LabelKey)[]
        {
            ("All", "FilterAll"),
            ("Text", "FilterText"),
            ("Link", "FilterLink"),
            ("Image", "FilterImage"),
            ("Pinned", "FilterPinned"),
            ("Today", "FilterToday"),
            ("Unsynced", "FilterUnsynced")
        };
        int filterIdx = 0;
        for (int i = 0; i < filterDefs.Length; i++)
        {
            FilterCombo.Items.Add(new FilterOptionItem { Key = filterDefs[i].Key, Label = I18n.T(filterDefs[i].LabelKey) });
            if (filterDefs[i].Key == selectedFilterKey) filterIdx = i;
        }
        FilterCombo.SelectedIndex = filterIdx;

        var selectedDeviceKey = (DeviceFilterCombo.SelectedItem as FilterOptionItem)?.Key ?? "All";
        DeviceFilterCombo.Items.Clear();
        var deviceDefs = new (string Key, string Label)[]
        {
            ("All", I18n.T("DeviceAll")),
            ("PC", "PC"),
            ("Android", "Android")
        };
        int devIdx = 0;
        for (int i = 0; i < deviceDefs.Length; i++)
        {
            DeviceFilterCombo.Items.Add(new FilterOptionItem { Key = deviceDefs[i].Key, Label = deviceDefs[i].Label });
            if (deviceDefs[i].Key == selectedDeviceKey) devIdx = i;
        }
        DeviceFilterCombo.SelectedIndex = devIdx;

        _isLoadingUi = false;
    }

    public void ApplyLocalization()
    {
        _isLoadingUi = true;

        Title = I18n.T("WindowTitle");
        NavHistoryBtn.Content = I18n.T("NavHistory");
        NavSnippetsBtn.Content = I18n.T("NavSnippets");
        NavStatsBtn.Content = I18n.T("NavStats");
        NavSettingsBtn.Content = I18n.T("NavSettings");
        NavAboutBtn.Content = I18n.T("NavAbout");
        LangToggleBtn.ToolTip = I18n.T("TooltipLangToggle");

        var s = _app.SettingsService.Current;
        AlwaysOnTopBtn.Content = s.AlwaysOnTop ? I18n.T("BtnPinned") : I18n.T("BtnPinWindow");
        ThemeToggleBtn.Content = s.DarkMode ? I18n.T("BtnLightMode") : I18n.T("BtnDarkMode");
        LanguageCombo.SelectedIndex = I18n.IsVietnamese ? 1 : 0;

        SearchPlaceholderText.Text = I18n.T("SearchPlaceholder");
        SearchBox.ToolTip = I18n.T("SearchTooltip");

        SelectAllBtn.Content = I18n.T("BtnSelectAll");
        SelectTodayBtn.Content = I18n.T("BtnSelectToday");
        SelectUnsyncedBtn.Content = I18n.T("BtnSelectUnsynced");
        ClearUnpinnedBtn.Content = I18n.T("BtnClearUnpinned");

        ExportColsHeaderText.Text = I18n.T("ExportColsHeader");
        ColContentChk.Content = I18n.T("ColContent");
        ColTimeChk.Content = I18n.T("ColTimestamp");
        ColSourceChk.Content = I18n.T("ColSourceApp");
        ColDeviceChk.Content = I18n.T("ColDevice");
        ColCategoryChk.Content = I18n.T("ColCategory");

        CopyRowsBtn.Content = I18n.T("BtnCopyRows");
        SingleCellBtn.Content = I18n.T("BtnSingleCell");
        NumberedListBtn.Content = I18n.T("BtnNumberedList");
        SendToSheetBtn.Content = I18n.T("BtnSendToSheet");

        EmptyHistoryTitleText.Text = I18n.T("EmptyHistoryTitle");
        EmptyHistorySubText.Text = I18n.T("EmptyHistorySub");

        PinBtn.Content = I18n.T("BtnPin");
        SaveEditBtn.Content = I18n.T("BtnSaveEdit");
        QuickPasteBtn.Content = I18n.T("BtnQuickPaste");
        DeleteBtn.Content = I18n.T("BtnDelete");
        MoveUpBtn.Content = I18n.T("BtnMoveUp");
        MoveDownBtn.Content = I18n.T("BtnMoveDown");
        MergeBtn.Content = I18n.T("BtnMerge");
        SplitLinesBtn.Content = I18n.T("BtnSplitLines");
        AssignCategoryLabel.Text = I18n.T("LblCategory");

        TransformTrimBtn.Content = I18n.T("BtnTrim");
        TransformSingleLineBtn.Content = I18n.T("BtnRemoveLineBreaks");
        TransformUpperBtn.Content = I18n.T("BtnUpper");
        TransformLowerBtn.Content = I18n.T("BtnLower");
        TransformCapBtn.Content = I18n.T("BtnCapitalize");
        TransformDedupBtn.Content = I18n.T("BtnDedup");
        TransformUrlsBtn.Content = I18n.T("BtnExtractUrls");
        TransformPhonesBtn.Content = I18n.T("BtnExtractPhones");
        TransformEmailsBtn.Content = I18n.T("BtnExtractEmails");

        WrapToggleBtn.Content = _wrapEnabled ? I18n.T("BtnWrap") : I18n.T("BtnNoWrap");
        InspectorCopyBtn.Content = I18n.T("BtnCopy");
        ToastBanner.Text = I18n.T("ToastReady");
        RetryFailedBtn.Content = I18n.T("BtnRetryFailed");
        ExportCsvBtn.Content = I18n.T("BtnExportCsv");

        // Snippets
        SnippetsListHeaderText.Text = I18n.T("SnippetsListHeader");
        SnippetsEditorHeaderText.Text = I18n.T("SnippetsEditorHeader");
        SnippetTitleLabel.Text = I18n.T("LblSnippetTitle");
        SnippetContentLabel.Text = I18n.T("LblSnippetContent");
        SaveSnippetBtn.Content = I18n.T("BtnSaveSnippet");
        CopySnippetBtn.Content = I18n.T("BtnCopyExpanded");
        DeleteSnippetBtn.Content = I18n.T("BtnDelete");
        NewSnippetBtn.Content = I18n.T("BtnNewSnippet");

        // Statistics
        StatsHeaderText.Text = I18n.T("StatsHeader");
        StatTodayLabel.Text = I18n.T("StatTodayLabel");
        StatTotalLabel.Text = I18n.T("StatTotalLabel");
        StatSyncedLabel.Text = I18n.T("StatSyncedLabel");
        StatDevicesLabel.Text = I18n.T("StatDevicesLabel");

        // Settings
        SettingsAppearanceHeaderText.Text = I18n.T("SettingsAppearanceHeader");
        LanguageFieldLabel.Text = I18n.T("LblLanguage");
        StartWithWindowsChk.Content = I18n.T("ChkStartWithWindows");
        ShowTrayIconChk.Content = I18n.T("ChkShowTrayIcon");
        StartMenuShortcutChk.Content = I18n.T("ChkStartMenuShortcut");

        SettingsSheetHeaderText.Text = I18n.T("SettingsSheetHeader");
        SheetUrlLabel.Text = I18n.T("LblSheetUrl");
        SheetTokenLabel.Text = I18n.T("LblSheetToken");
        SheetTabLabel.Text = I18n.T("LblSheetTab");
        SheetStartColLabel.Text = I18n.T("LblSheetStartCol");
        AutoSyncChk.Content = I18n.T("ChkAutoSync");
        SaveConfigBtn.Content = I18n.T("BtnSaveConfig");
        TestConnectionBtn.Content = I18n.T("BtnTestConnection");
        ShowQrBtn.Content = I18n.T("BtnShowQr");
        ImportQrJsonBtn.Content = I18n.T("BtnImportQrJson");
        QrTitleText.Text = I18n.T("QrTitle");
        QrDescText.Text = I18n.T("QrDesc");

        SettingsPrivacyHeaderText.Text = I18n.T("SettingsPrivacyHeader");
        IgnorePasswordsChk.Content = I18n.T("ChkIgnorePasswords");
        BlacklistLabel.Text = I18n.T("LblBlacklist");
        ExpireDaysLabel.Text = I18n.T("LblExpireDays");
        BackupFolderLabel.Text = I18n.T("LblBackupFolder");
        BrowseFolderBtn.Content = I18n.T("BtnBrowseFolder");
        BackupNowBtn.Content = I18n.T("BtnBackupNow");
        RestoreJsonBtn.Content = I18n.T("BtnRestoreJson");
        SaveSettingsBtn.Content = I18n.T("BtnSaveSettings");

        SettingsUpdateHeaderText.Text = I18n.T("SettingsUpdateHeader");
        AutoCheckUpdatesChk.Content = I18n.T("ChkAutoCheckUpdates");
        PrimaryUpdateRepoLabel.Text = I18n.T("LblPrimaryUpdateRepo");
        FallbackUpdateUrlLabel.Text = I18n.T("LblFallbackUpdateUrl");
        CheckUpdatesBtn.Content = I18n.T("BtnCheckUpdates");
        RefreshUpdateVersionLabel();

        // About
        AboutTaglineText.Text = I18n.T("AboutTagline");
        AboutMetaText.Text = I18n.F("AboutMeta", UpdateService.CurrentVersionName, UpdateService.CurrentVersionCode);
        StorageModeText.Text = I18n.F(AppPaths.IsPortableMode ? "AboutStoragePortable" : "AboutStorageAppData", AppPaths.DatabasePath);
        AboutShortcutsText.Text = I18n.T("AboutShortcuts");
        AboutPrivacyNoteText.Text = I18n.T("AboutPrivacyNote");
        AboutExitAppBtn.Content = I18n.T("TrayExit");

        // Update Popup
        UpdateBadgeText.Text = I18n.T("UpdateBadge");
        UpdateSkipBtn.Content = I18n.T("BtnUpdateSkip");
        UpdateLaterBtn.Content = I18n.T("BtnUpdateLater");
        UpdateNowBtn.Content = I18n.T("BtnUpdateNow");
        if (_pendingUpdate != null)
        {
            UpdateDateText.Text = I18n.F("UpdateReleaseMeta", _pendingUpdate.ReleaseDate, _pendingUpdate.Source);
        }

        // Footer
        FooterCountText.Text = I18n.F("FooterItemsCount", _clips.Count);
        FooterShortcutsText.Text = I18n.F("FooterShortcuts", UpdateService.CurrentVersionName);

        _isLoadingUi = false;

        PopulateStaticFilterCombos();
        RefreshCategories();
        RefreshCaptureStatusBadge();
        UpdateLineNumbers();

        foreach (var clip in _clips)
        {
            clip.NotifyLocalizationChanged();
        }
    }

    private void RefreshUpdateVersionLabel()
    {
        var lastMs = _app.SettingsService.Current.LastUpdateCheckUtcMs;
        var lastStr = lastMs > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(lastMs).ToLocalTime().ToString("dd/MM/yyyy HH:mm")
            : I18n.T("LblNeverChecked");
        UpdateStatusLabel.Text = I18n.F("LblCurrentVersion", UpdateService.CurrentVersionName, lastStr);
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        AttachWin32Hooks();
    }

    private void AttachWin32Hooks()
    {
        if (_hwndSource != null) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;

        _hwndSource = HwndSource.FromHwnd(handle);
        _hwndSource?.AddHook(WndProc);
        Win32Interop.AddClipboardFormatListener(handle);

        Win32Interop.RegisterHotKey(handle, Win32Interop.HOTKEY_OPEN_APP,
            Win32Interop.MOD_CONTROL | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 0x56);

        for (int i = 1; i <= 9; i++)
        {
            Win32Interop.RegisterHotKey(handle, Win32Interop.HOTKEY_QUICK_PASTE_BASE + (i - 1),
                Win32Interop.MOD_ALT | Win32Interop.MOD_NOREPEAT, (uint)(0x30 + i));
        }
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_app.SettingsService.Current.AutoCheckUpdates)
        {
            var last = _app.SettingsService.Current.LastUpdateCheckUtcMs;
            var elapsed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - last;
            if (elapsed > TimeSpan.FromHours(24).TotalMilliseconds)
            {
                try
                {
                    await Task.Delay(5000, _lifecycleCts.Token);
                    await RunUpdateCheckAsync(manual: false);
                }
                catch (OperationCanceledException) { }
            }
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Interop.WM_CLIPBOARDUPDATE)
        {
            OnSystemClipboardUpdated();
            handled = true;
        }
        else if (msg == Win32Interop.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == Win32Interop.HOTKEY_OPEN_APP)
            {
                if (IsVisible && IsActive) HideOrMinimize();
                else _app.ShowMainWindow();
                handled = true;
            }
            else if (id >= Win32Interop.HOTKEY_QUICK_PASTE_BASE && id < Win32Interop.HOTKEY_QUICK_PASTE_BASE + 9)
            {
                QuickPasteSlot(id - Win32Interop.HOTKEY_QUICK_PASTE_BASE);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private void HideOrMinimize()
    {
        if (_app.SettingsService.Current.ShowTrayIcon)
        {
            Hide();
        }
        else
        {
            WindowState = WindowState.Minimized;
        }
    }

    private void OnSystemClipboardUpdated()
    {
        if (_ignoreNextClipboardEvent)
        {
            _ignoreNextClipboardEvent = false;
            return;
        }

        var settings = _app.SettingsService.Current;
        if (settings.CapturePaused) return;

        var activeProcess = Win32Interop.GetActiveProcessName();
        if (activeProcess.Equals("ClipSheet", StringComparison.OrdinalIgnoreCase)) return;
        if (TextTransformEngine.IsBlacklistedSource(activeProcess, settings.PrivacyBlacklistCsv)) return;

        try
        {
            string? capturedContent = null;
            string contentType = "text";
            string imagePath = string.Empty;

            if (WpfClipboard.ContainsFileDropList())
            {
                var files = WpfClipboard.GetFileDropList();
                var paths = new List<string>();
                foreach (var f in files) if (!string.IsNullOrEmpty(f)) paths.Add(f);
                if (paths.Count > 0)
                {
                    capturedContent = string.Join(Environment.NewLine, paths);
                    contentType = "file";
                }
            }
            else if (WpfClipboard.ContainsImage())
            {
                var bmp = WpfClipboard.GetImage();
                if (bmp != null)
                {
                    var fileName = $"clip_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.png";
                    imagePath = Path.Combine(AppPaths.ImagesDirectory, fileName);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bmp));
                    using var fs = File.Create(imagePath);
                    encoder.Save(fs);
                    capturedContent = $"[Image] {fileName}";
                    contentType = "image";
                }
            }
            else if (WpfClipboard.ContainsText())
            {
                var plain = WpfClipboard.GetText(System.Windows.TextDataFormat.UnicodeText);
                if (!string.IsNullOrWhiteSpace(plain))
                {
                    capturedContent = plain;
                    contentType = TextTransformEngine.DetectContentType(plain);
                }
            }

            if (string.IsNullOrWhiteSpace(capturedContent)) return;
            if (settings.IgnorePasswordsAndOtp && contentType == "text" && TextTransformEngine.LooksLikePasswordOrOtp(capturedContent))
            {
                ShowToast(I18n.T("ToastSkippedSensitive"));
                return;
            }

            var latest = _app.DatabaseService.GetLatestClip();
            if (latest != null && latest.Content == capturedContent) return;

            _app.DatabaseService.InsertClip(capturedContent, contentType, activeProcess, "PC", string.Empty, imagePath);
            RefreshClips();
            MaybeAutoBackup();

            if (settings.AutoSendToSheet && !string.IsNullOrWhiteSpace(settings.SheetWebAppUrl))
            {
                ScheduleDebouncedAutoSync();
            }
        }
        catch { }
    }

    private void ScheduleDebouncedAutoSync()
    {
        _autoSyncDebounceCts?.Cancel();
        _autoSyncDebounceCts = new CancellationTokenSource();
        var token = _autoSyncDebounceCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(2000, token);
                await Dispatcher.InvokeAsync(async () => await SyncUnsyncedAsync());
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    private void SetClipboardSelf(string text)
    {
        _ignoreNextClipboardEvent = true;
        WpfClipboard.SetText(text);
    }

    private void QuickPasteSlot(int zeroBasedIndex)
    {
        if (zeroBasedIndex < 0 || zeroBasedIndex >= _clips.Count) return;
        SetClipboardSelf(_clips[zeroBasedIndex].Content);
        _ = Task.Run(async () =>
        {
            await Task.Delay(80);
            Win32Interop.SimulateCtrlV();
        });
    }

    private void RefreshClips()
    {
        var search = SearchBox?.Text ?? string.Empty;
        var filterKey = (FilterCombo?.SelectedItem as FilterOptionItem)?.Key ?? "All";
        var categoryKey = (CategoryFilterCombo?.SelectedItem as FilterOptionItem)?.Key ?? "All";
        var deviceKey = (DeviceFilterCombo?.SelectedItem as FilterOptionItem)?.Key ?? "All";

        var selectedIds = _clips.Where(c => c.IsSelected).Select(c => c.Id).ToHashSet();
        var items = _app.DatabaseService.QueryClips(search, filterKey, categoryKey, deviceKey);

        _clips.Clear();
        foreach (var item in items)
        {
            item.IsSelected = selectedIds.Contains(item.Id);
            _clips.Add(item);
        }

        EmptyStatePanel.Visibility = _clips.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        FooterCountText.Text = I18n.F("FooterItemsCount", _clips.Count);
        RefreshStatistics();
    }

    private void RefreshCategories()
    {
        _isLoadingUi = true;
        var selectedFilterCat = (CategoryFilterCombo.SelectedItem as FilterOptionItem)?.Key ?? "All";
        var selectedAssignCat = (AssignCategoryCombo.SelectedItem as FilterOptionItem)?.Key ?? string.Empty;

        var cats = _app.DatabaseService.GetCategories();
        CategoryFilterCombo.Items.Clear();
        CategoryFilterCombo.Items.Add(new FilterOptionItem { Key = "All", Label = I18n.T("CategoryAll") });

        AssignCategoryCombo.Items.Clear();
        AssignCategoryCombo.Items.Add(new FilterOptionItem { Key = string.Empty, Label = I18n.T("CategoryNone") });

        int filterIdx = 0;
        int assignIdx = 0;
        for (int i = 0; i < cats.Count; i++)
        {
            var c = cats[i];
            CategoryFilterCombo.Items.Add(new FilterOptionItem { Key = c.Name, Label = c.Name });
            AssignCategoryCombo.Items.Add(new FilterOptionItem { Key = c.Name, Label = c.Name });
            if (c.Name == selectedFilterCat) filterIdx = i + 1;
            if (c.Name == selectedAssignCat) assignIdx = i + 1;
        }

        CategoryFilterCombo.SelectedIndex = filterIdx;
        AssignCategoryCombo.SelectedIndex = assignIdx;
        _isLoadingUi = false;
    }

    private void RefreshSnippets()
    {
        _snippets.Clear();
        foreach (var s in _app.DatabaseService.GetSnippets()) _snippets.Add(s);
    }

    private void RefreshStatistics()
    {
        var stats = _app.DatabaseService.GetStatistics();
        StatTodayText.Text = stats.TodayClips.ToString();
        StatTotalText.Text = stats.TotalClips.ToString();
        StatSyncedText.Text = stats.SyncedClips.ToString();
        StatDeviceText.Text = $"{stats.PcClips} | {stats.AndroidClips}";
    }

    public void RefreshCaptureStatusBadge()
    {
        bool paused = _app.SettingsService.Current.CapturePaused;
        CaptureStatusText.Text = paused ? I18n.T("StatusPaused") : I18n.T("StatusCapturing");
        CaptureStatusPill.SetResourceReference(Border.BackgroundProperty, paused ? "WarningSoft" : "AccentSoft");
        CaptureStatusText.SetResourceReference(TextBlock.ForegroundProperty, paused ? "WarningBrush" : "AccentText");
        PauseToggleBtn.Content = paused ? I18n.T("BtnResume") : I18n.T("BtnPause");
    }

    private List<ClipItem> GetEffectiveSelectedItems()
    {
        var checkedItems = _clips.Where(c => c.IsSelected).ToList();
        if (checkedItems.Count > 0) return checkedItems;
        return ClipsListBox.SelectedItems.Cast<ClipItem>().ToList();
    }

    private void CopySelectedAsRows_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) { ShowToast(I18n.T("ToastSelectFirst")); return; }

        var tsv = SheetFormatter.FormatAsTsvRows(items, _app.SettingsService.Current.ExportColumns);
        SetClipboardSelf(tsv);
        _app.DatabaseService.MarkExported(items.Select(i => i.Id));
        RefreshClips();
        ShowToast(I18n.F("ToastCopiedRows", items.Count));
    }

    private void CopySingleCell_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) { ShowToast(I18n.T("ToastSelectFirst")); return; }
        SetClipboardSelf(SheetFormatter.FormatAsSingleCell(items));
        ShowToast(I18n.F("ToastCopiedSingleCell", items.Count));
    }

    private void CopyNumberedList_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) { ShowToast(I18n.T("ToastSelectFirst")); return; }
        SetClipboardSelf(SheetFormatter.FormatAsNumberedList(items));
        ShowToast(I18n.F("ToastCopiedNumbered", items.Count));
    }

    private async void SendSelectedToSheet_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) { ShowToast(I18n.T("ToastSelectToSync")); return; }
        await SyncItemsAsync(items);
    }

    public async Task SyncUnsyncedAsync()
    {
        var unsynced = _app.DatabaseService.GetUnsyncedClips();
        if (unsynced.Count == 0) { ShowToast(I18n.T("ToastAllSynced")); return; }
        await SyncItemsAsync(unsynced);
    }

    private async Task SyncItemsAsync(IReadOnlyList<ClipItem> items)
    {
        ShowToast(I18n.F("ToastSyncing", items.Count));
        var result = await _app.SheetSyncService.SendItemsAsync(_app.SettingsService.Current, items);
        if (result.Success)
        {
            _app.DatabaseService.UpdateSyncStatus(items.Select(i => i.Id), "synced");
            ShowToast(result.Message);
        }
        else
        {
            _app.DatabaseService.UpdateSyncStatus(items.Select(i => i.Id), "failed", result.Message);
            ShowToast(I18n.F("ToastSyncFailed", result.Message));
        }
        RefreshClips();
    }

    private async void RetryFailed_Click(object sender, RoutedEventArgs e) => await SyncUnsyncedAsync();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        bool anyUnchecked = _clips.Any(c => !c.IsSelected);
        foreach (var c in _clips) c.IsSelected = anyUnchecked;
    }

    private void SelectToday_Click(object sender, RoutedEventArgs e)
    {
        var startOfDay = new DateTimeOffset(DateTime.Today).ToUnixTimeMilliseconds();
        foreach (var c in _clips) c.IsSelected = c.CreatedAt >= startOfDay;
    }

    private void SelectUnsynced_Click(object sender, RoutedEventArgs e)
    {
        foreach (var c in _clips) c.IsSelected = c.SyncStatus != "synced";
    }

    private void ClearUnpinned_Click(object sender, RoutedEventArgs e)
    {
        if (WpfMessageBox.Show(I18n.T("ConfirmClearUnpinned"), I18n.T("ConfirmClearTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        int removed = _app.DatabaseService.ClearUnpinned();
        RefreshClips();
        ShowToast(I18n.F("ToastClearedUnpinned", removed));
    }

    private void PinSelected_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in GetEffectiveSelectedItems())
        {
            item.Pinned = !item.Pinned;
            _app.DatabaseService.UpdateClip(item);
        }
        RefreshClips();
    }

    private void SaveEdit_Click(object sender, RoutedEventArgs e)
    {
        if (ClipsListBox.SelectedItem is not ClipItem item) return;
        item.Content = DetailEditor.Text;
        _app.DatabaseService.UpdateClip(item);
        RefreshClips();
        ShowToast(I18n.T("ToastClipUpdated"));
    }

    private void QuickPaste_Click(object sender, RoutedEventArgs e)
    {
        if (ClipsListBox.SelectedItem is not ClipItem item) return;
        SetClipboardSelf(item.Content);
        HideOrMinimize();
        _ = Task.Run(async () =>
        {
            await Task.Delay(120);
            Win32Interop.SimulateCtrlV();
        });
    }

    private void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) return;
        _app.DatabaseService.DeleteClips(items.Select(i => i.Id));
        DetailEditor.Text = string.Empty;
        RefreshClips();
        ShowToast(I18n.F("ToastDeletedItems", items.Count));
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e)
    {
        int idx = ClipsListBox.SelectedIndex;
        if (idx <= 0 || idx >= _clips.Count) return;
        _app.DatabaseService.SwapSortOrder(_clips[idx], _clips[idx - 1]);
        RefreshClips();
        ClipsListBox.SelectedIndex = idx - 1;
    }

    private void MoveDown_Click(object sender, RoutedEventArgs e)
    {
        int idx = ClipsListBox.SelectedIndex;
        if (idx < 0 || idx >= _clips.Count - 1) return;
        _app.DatabaseService.SwapSortOrder(_clips[idx], _clips[idx + 1]);
        RefreshClips();
        ClipsListBox.SelectedIndex = idx + 1;
    }

    private void MergeSelected_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count < 2) { ShowToast(I18n.T("ToastMergeNeedTwo")); return; }
        var merged = string.Join(Environment.NewLine, items.Select(i => i.Content));
        _app.DatabaseService.InsertClip(merged, "text", "ClipSheet Merge", "PC");
        RefreshClips();
        ShowToast(I18n.F("ToastMerged", items.Count));
    }

    private void SplitSelected_Click(object sender, RoutedEventArgs e)
    {
        if (ClipsListBox.SelectedItem is not ClipItem item) return;
        var lines = item.Content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length <= 1) { ShowToast(I18n.T("ToastSplitSingleLine")); return; }
        foreach (var line in lines) _app.DatabaseService.InsertClip(line, TextTransformEngine.DetectContentType(line), "ClipSheet Split", "PC", item.Category);
        RefreshClips();
        ShowToast(I18n.F("ToastSplitDone", lines.Length));
    }

    private void Transform_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<TextTransformType>(tag, out var transform)) return;
        DetailEditor.Text = TextTransformEngine.Apply(DetailEditor.Text, transform);
        if (ClipsListBox.SelectedItem is ClipItem item)
        {
            item.Content = DetailEditor.Text;
            _app.DatabaseService.UpdateClip(item);
            RefreshClips();
        }
        ShowToast(I18n.F("ToastTransformApplied", btn.Content?.ToString() ?? tag));
    }

    private void AssignCategory_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUi || ClipsListBox.SelectedItem is not ClipItem item) return;
        item.Category = (AssignCategoryCombo.SelectedItem as FilterOptionItem)?.Key ?? string.Empty;
        _app.DatabaseService.UpdateClip(item);
        RefreshClips();
    }

    private void ClipsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ClipsListBox.SelectedItem is ClipItem item)
        {
            _isLoadingUi = true;
            DetailEditor.Text = item.Content;
            UpdateInspectorPreview(item);
            for (int i = 0; i < AssignCategoryCombo.Items.Count; i++)
            {
                if ((AssignCategoryCombo.Items[i] as FilterOptionItem)?.Key == item.Category)
                {
                    AssignCategoryCombo.SelectedIndex = i;
                    break;
                }
            }
            _isLoadingUi = false;
        }
    }

    private void ClipsListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ClipsListBox.SelectedItem is ClipItem item)
        {
            SetClipboardSelf(item.Content);
            ShowToast(I18n.T("ToastCopiedClip"));
        }
    }

    private void ClipsListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
    }

    private void ClipsListBox_MouseMove(object sender, WpfMouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || ClipsListBox.SelectedItem is not ClipItem dragged) return;
        var pos = e.GetPosition(null);
        var diff = _dragStartPoint - pos;
        if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
        {
            WpfDragDrop.DoDragDrop(ClipsListBox, dragged, System.Windows.DragDropEffects.Move);
        }
    }

    private void ClipsListBox_Drop(object sender, WpfDragEventArgs e)
    {
        if (e.Data.GetData(typeof(ClipItem)) is ClipItem dragged &&
            (e.OriginalSource as FrameworkElement)?.DataContext is ClipItem target &&
            dragged.Id != target.Id)
        {
            _app.DatabaseService.SwapSortOrder(dragged, target);
            RefreshClips();
        }
    }

    private void DetailEditor_TextChanged(object sender, TextChangedEventArgs e) => UpdateLineNumbers();

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholderText.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        RefreshClips();
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoadingUi) RefreshClips();
    }

    private void ExportColChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi) return;
        var cols = _app.SettingsService.Current.ExportColumns;
        cols.IncludeContent = ColContentChk.IsChecked == true;
        cols.IncludeTimestamp = ColTimeChk.IsChecked == true;
        cols.IncludeSourceApp = ColSourceChk.IsChecked == true;
        cols.IncludeDevice = ColDeviceChk.IsChecked == true;
        cols.IncludeCategory = ColCategoryChk.IsChecked == true;
        _app.SettingsService.Save();
    }

    private void NewSnippet_Click(object sender, RoutedEventArgs e)
    {
        SnippetsListBox.SelectedItem = null;
        SnippetTitleBox.Text = string.Empty;
        SnippetContentBox.Text = string.Empty;
        SnippetTitleBox.Focus();
    }

    private void SnippetsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SnippetsListBox.SelectedItem is SnippetItem sn)
        {
            SnippetTitleBox.Text = sn.Title;
            SnippetContentBox.Text = sn.Content;
        }
    }

    private void SaveSnippet_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SnippetTitleBox.Text) || string.IsNullOrWhiteSpace(SnippetContentBox.Text)) return;
        var editing = SnippetsListBox.SelectedItem as SnippetItem ?? new SnippetItem();
        editing.Title = SnippetTitleBox.Text.Trim();
        editing.Content = SnippetContentBox.Text;
        _app.DatabaseService.SaveSnippet(editing);
        RefreshSnippets();
        ShowToast(I18n.T("ToastSnippetSaved"));
    }

    private void CopySnippet_Click(object sender, RoutedEventArgs e)
    {
        SetClipboardSelf(TextTransformEngine.ExpandSnippetVariables(SnippetContentBox.Text));
        ShowToast(I18n.T("ToastSnippetCopied"));
    }

    private void DeleteSnippet_Click(object sender, RoutedEventArgs e)
    {
        if (SnippetsListBox.SelectedItem is not SnippetItem sn) return;
        _app.DatabaseService.DeleteSnippet(sn.Id);
        SnippetTitleBox.Text = string.Empty;
        SnippetContentBox.Text = string.Empty;
        RefreshSnippets();
    }

    private void LoadSettingsIntoControls()
    {
        _isLoadingUi = true;
        var s = _app.SettingsService.Current;
        Topmost = s.AlwaysOnTop;

        ColContentChk.IsChecked = s.ExportColumns.IncludeContent;
        ColTimeChk.IsChecked = s.ExportColumns.IncludeTimestamp;
        ColSourceChk.IsChecked = s.ExportColumns.IncludeSourceApp;
        ColDeviceChk.IsChecked = s.ExportColumns.IncludeDevice;
        ColCategoryChk.IsChecked = s.ExportColumns.IncludeCategory;

        SheetUrlBox.Text = s.SheetWebAppUrl;
        SheetTokenBox.Text = s.SheetSecretToken;
        SheetTabBox.Text = s.SheetTabName;
        SheetStartColBox.Text = s.SheetStartColumn;
        AutoSyncChk.IsChecked = s.AutoSendToSheet;

        StartWithWindowsChk.IsChecked = s.StartWithWindows;
        ShowTrayIconChk.IsChecked = s.ShowTrayIcon;
        StartMenuShortcutChk.IsChecked = s.StartMenuShortcut;

        IgnorePasswordsChk.IsChecked = s.IgnorePasswordsAndOtp;
        BlacklistBox.Text = s.PrivacyBlacklistCsv;
        ExpireDaysBox.Text = s.AutoExpireDays.ToString();
        BackupFolderBox.Text = s.AutoBackupFolder;

        AutoCheckUpdatesChk.IsChecked = s.AutoCheckUpdates;
        GitHubRepoBox.Text = s.GitHubRepo;
        CustomUpdateUrlBox.Text = s.CustomUpdateUrl;
        _isLoadingUi = false;
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUi) return;
        if (LanguageCombo.SelectedItem is FilterOptionItem opt)
        {
            _app.SettingsService.Current.Language = opt.Key;
            _app.SettingsService.Save();
            I18n.SetLanguage(opt.Key);
        }
    }

    private void LangToggle_Click(object sender, RoutedEventArgs e)
    {
        I18n.ToggleLanguage();
        _app.SettingsService.Current.Language = I18n.CurrentLanguage;
        _app.SettingsService.Save();
    }

    private void SystemIntegrationToggled(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi) return;
        var s = _app.SettingsService.Current;

        s.StartWithWindows = StartWithWindowsChk.IsChecked == true;
        Win32Interop.SetStartWithWindows(s.StartWithWindows);

        s.ShowTrayIcon = ShowTrayIconChk.IsChecked == true;
        _app.SetTrayIconVisible(s.ShowTrayIcon);

        s.StartMenuShortcut = StartMenuShortcutChk.IsChecked == true;
        Win32Interop.SetStartMenuShortcut(s.StartMenuShortcut);

        _app.SettingsService.Save();
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        var s = _app.SettingsService.Current;
        s.SheetWebAppUrl = SheetUrlBox.Text.Trim();
        s.SheetSecretToken = SheetTokenBox.Text.Trim();
        s.SheetTabName = string.IsNullOrWhiteSpace(SheetTabBox.Text) ? "ClipSheet" : SheetTabBox.Text.Trim();
        s.SheetStartColumn = string.IsNullOrWhiteSpace(SheetStartColBox.Text) ? "A" : SheetStartColBox.Text.Trim().ToUpperInvariant();
        s.AutoSendToSheet = AutoSyncChk.IsChecked == true;

        s.StartWithWindows = StartWithWindowsChk.IsChecked == true;
        Win32Interop.SetStartWithWindows(s.StartWithWindows);

        s.ShowTrayIcon = ShowTrayIconChk.IsChecked == true;
        _app.SetTrayIconVisible(s.ShowTrayIcon);

        s.StartMenuShortcut = StartMenuShortcutChk.IsChecked == true;
        Win32Interop.SetStartMenuShortcut(s.StartMenuShortcut);

        s.IgnorePasswordsAndOtp = IgnorePasswordsChk.IsChecked == true;
        s.PrivacyBlacklistCsv = BlacklistBox.Text.Trim();
        if (int.TryParse(ExpireDaysBox.Text, out int days) && days >= 0) s.AutoExpireDays = days;
        s.AutoBackupFolder = BackupFolderBox.Text.Trim();

        s.AutoCheckUpdates = AutoCheckUpdatesChk.IsChecked == true;
        s.GitHubRepo = GitHubRepoBox.Text.Trim();
        s.CustomUpdateUrl = CustomUpdateUrlBox.Text.Trim();

        _app.SettingsService.Save();
        ShowToast(I18n.T("ToastSettingsSaved"));
    }

    private async void TestSheetConnection_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings_Click(sender, e);
        var outcome = await _app.SheetSyncService.TestConnectionAsync(_app.SettingsService.Current);
        WpfMessageBox.Show(outcome.Message, outcome.Success ? I18n.T("DialogConnVerified") : I18n.T("DialogConnFailed"),
            MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void ShowConfigQr_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings_Click(sender, e);
        var payload = SheetSyncService.SerializeQrConfig(_app.SettingsService.Current);
        QrImage.Source = QrCodeService.GenerateQrBitmap(payload);
        QrPanel.Visibility = Visibility.Visible;
    }

    private void ImportConfigJson_Click(object sender, RoutedEventArgs e)
    {
        var raw = WpfClipboard.ContainsText() ? WpfClipboard.GetText() : string.Empty;
        if (SheetSyncService.TryApplyQrConfig(raw, _app.SettingsService.Current))
        {
            _app.SettingsService.Save();
            LoadSettingsIntoControls();
            WpfMessageBox.Show(I18n.T("DialogQrImported"), I18n.T("DialogQrImportedTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            WpfMessageBox.Show(I18n.T("DialogQrImportFailed"), I18n.T("DialogQrImportFailedTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void BrowseBackupFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new WinForms.FolderBrowserDialog();
        if (dlg.ShowDialog() == WinForms.DialogResult.OK)
        {
            BackupFolderBox.Text = dlg.SelectedPath;
            _app.SettingsService.Current.AutoBackupFolder = dlg.SelectedPath;
            _app.SettingsService.Save();
        }
    }

    private void MaybeAutoBackup()
    {
        var folder = _app.SettingsService.Current.AutoBackupFolder;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (now - _app.SettingsService.Current.LastBackupUtcMs < TimeSpan.FromMinutes(15).TotalMilliseconds) return;
        try
        {
            _app.DatabaseService.ExportJsonBackup(Path.Combine(folder, "clipsheet-auto-backup.json"));
            _app.SettingsService.Current.LastBackupUtcMs = now;
            _app.SettingsService.Save();
        }
        catch { }
    }

    private void BackupNow_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "JSON Backup (*.json)|*.json", FileName = $"ClipSheet-Backup-{DateTime.Now:yyyyMMdd}.json" };
        if (dlg.ShowDialog() == true)
        {
            _app.DatabaseService.ExportJsonBackup(dlg.FileName);
            ShowToast(I18n.F("ToastBackupSaved", dlg.FileName));
        }
    }

    private void RestoreBackup_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "JSON Backup (*.json)|*.json" };
        if (dlg.ShowDialog() == true)
        {
            int count = _app.DatabaseService.ImportJsonBackup(dlg.FileName);
            RefreshCategories();
            RefreshClips();
            RefreshSnippets();
            ShowToast(I18n.F("ToastBackupRestored", count));
        }
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) items = _clips.ToList();
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV File (*.csv)|*.csv", FileName = $"ClipSheet-{DateTime.Now:yyyyMMdd}.csv" };
        if (dlg.ShowDialog() == true)
        {
            _app.DatabaseService.ExportCsv(dlg.FileName, items, _app.SettingsService.Current.ExportColumns);
            ShowToast(I18n.F("ToastCsvExported", items.Count));
        }
    }

    private async void ManualUpdateCheck_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings_Click(sender, e);
        UpdateStatusLabel.Text = I18n.T("UpdateChecking");
        await RunUpdateCheckAsync(manual: true);
    }

    public async Task RunManualUpdateCheckFromTrayAsync()
    {
        UpdateStatusLabel.Text = I18n.T("UpdateChecking");
        await RunUpdateCheckAsync(manual: true);
    }

    private async Task RunUpdateCheckAsync(bool manual)
    {
        var res = await _app.UpdateService.CheckForUpdatesAsync(_app.SettingsService.Current, manual, _lifecycleCts.Token);
        _app.SettingsService.Current.LastUpdateCheckUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _app.SettingsService.Save();

        if (!string.IsNullOrEmpty(res.ErrorMessage))
        {
            UpdateStatusLabel.Text = I18n.F("UpdateFailed", res.ErrorMessage);
            if (manual) WpfMessageBox.Show(res.ErrorMessage, I18n.T("UpdateErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (res.HasUpdate && res.Manifest != null)
        {
            _pendingUpdate = res.Manifest;
            UpdateTitleText.Text = $"LEHA ClipSheet v{res.Manifest.VersionName}";
            UpdateDateText.Text = I18n.F("UpdateReleaseMeta", res.Manifest.ReleaseDate, res.Manifest.Source);
            UpdateHighlightsText.Text = res.Manifest.Highlights.Count > 0
                ? string.Join(Environment.NewLine, res.Manifest.Highlights.Select(h => $"• {h}"))
                : I18n.T("UpdateDefaultHighlight");
            UpdateSkipBtn.Visibility = res.Manifest.ForceUpdate ? Visibility.Collapsed : Visibility.Visible;
            UpdateLaterBtn.Visibility = res.Manifest.ForceUpdate ? Visibility.Collapsed : Visibility.Visible;
            UpdateOverlay.Visibility = Visibility.Visible;
            UpdateStatusLabel.Text = I18n.F("UpdateAvailableStatus", res.Manifest.VersionName);
        }
        else
        {
            UpdateStatusLabel.Text = I18n.F("UpdateUpToDate", UpdateService.CurrentVersionName, DateTime.Now.ToString("HH:mm"));
            if (manual)
            {
                WpfMessageBox.Show(I18n.F("UpdateUpToDateDialog", UpdateService.CurrentVersionName), "LEHA ClipSheet", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }

    private async void UpdateNow_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate == null) return;
        UpdateNowBtn.IsEnabled = false;
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateProgressLabel.Visibility = Visibility.Visible;
        UpdateProgressLabel.Text = I18n.F("UpdateDownloading", 0);

        var progress = new Progress<double>(pct =>
        {
            UpdateProgressBar.Value = pct;
            UpdateProgressLabel.Text = I18n.F("UpdateDownloading", pct.ToString("F0"));
        });

        var (ok, pathOrErr) = await _app.UpdateService.DownloadAndVerifyInstallerAsync(_pendingUpdate, progress, _lifecycleCts.Token);
        if (!ok)
        {
            UpdateNowBtn.IsEnabled = true;
            UpdateProgressLabel.Text = pathOrErr;
            WpfMessageBox.Show(pathOrErr, I18n.T("UpdateVerifyErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        UpdateProgressLabel.Text = I18n.T("UpdateVerifiedReady");
        if (WpfMessageBox.Show(I18n.T("UpdateInstallPrompt"), I18n.T("UpdateInstallTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            Process.Start(new ProcessStartInfo(pathOrErr) { UseShellExecute = true });
            _app.ExitApplication();
        }
        else
        {
            UpdateNowBtn.IsEnabled = true;
        }
    }

    private void UpdateLater_Click(object sender, RoutedEventArgs e) => UpdateOverlay.Visibility = Visibility.Collapsed;

    private void UpdateSkip_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate != null)
        {
            _app.SettingsService.Current.SkippedVersion = _pendingUpdate.VersionName;
            _app.SettingsService.Save();
        }
        UpdateOverlay.Visibility = Visibility.Collapsed;
    }

    private void SwitchWorkspace(string name)
    {
        HistoryView.Visibility = name == "History" ? Visibility.Visible : Visibility.Collapsed;
        SnippetsView.Visibility = name == "Snippets" ? Visibility.Visible : Visibility.Collapsed;
        StatsView.Visibility = name == "Stats" ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = name == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        AboutView.Visibility = name == "About" ? Visibility.Visible : Visibility.Collapsed;
        if (name == "Stats") RefreshStatistics();
    }

    private void NavHistory_Click(object sender, RoutedEventArgs e) => SwitchWorkspace("History");
    private void NavSnippets_Click(object sender, RoutedEventArgs e) => SwitchWorkspace("Snippets");
    private void NavStats_Click(object sender, RoutedEventArgs e) => SwitchWorkspace("Stats");
    private void NavSettings_Click(object sender, RoutedEventArgs e) => SwitchWorkspace("Settings");
    private void NavAbout_Click(object sender, RoutedEventArgs e) => SwitchWorkspace("About");

    private void AboutExitApp_Click(object sender, RoutedEventArgs e) => _app.ExitApplication();

    private void PauseToggle_Click(object sender, RoutedEventArgs e) => _app.TogglePauseCapture();

    private void AlwaysOnTop_Click(object sender, RoutedEventArgs e)
    {
        _app.SettingsService.Current.AlwaysOnTop = !_app.SettingsService.Current.AlwaysOnTop;
        Topmost = _app.SettingsService.Current.AlwaysOnTop;
        AlwaysOnTopBtn.Content = Topmost ? I18n.T("BtnPinned") : I18n.T("BtnPinWindow");
        _app.SettingsService.Save();
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        _app.SettingsService.Current.DarkMode = !_app.SettingsService.Current.DarkMode;
        _app.ApplyTheme(_app.SettingsService.Current.DarkMode);
        ThemeToggleBtn.Content = _app.SettingsService.Current.DarkMode ? I18n.T("BtnLightMode") : I18n.T("BtnDarkMode");
        _app.SettingsService.Save();
    }

    private void UpdateInspectorPreview(ClipItem item)
    {
        BlockLangLabel.Text = item.ContentType.ToUpperInvariant();
        if (item.ContentType == "image" && !string.IsNullOrWhiteSpace(item.ImagePath) && File.Exists(item.ImagePath))
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(item.ImagePath);
            bmp.EndInit();
            DetailImagePreview.Source = bmp;
            DetailImagePreview.Visibility = Visibility.Visible;
            DetailEditor.Visibility = Visibility.Collapsed;
        }
        else
        {
            DetailImagePreview.Visibility = Visibility.Collapsed;
            DetailEditor.Visibility = Visibility.Visible;
        }
        UpdateLineNumbers();
    }

    private void UpdateLineNumbers()
    {
        var text = DetailEditor?.Text ?? string.Empty;
        var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
        int count = Math.Max(1, lines.Length);
        if (DetailLineCount != null) DetailLineCount.Text = I18n.F("LinesCount", count);
        if (LineNumbersBlock != null) LineNumbersBlock.Text = string.Join("\n", Enumerable.Range(1, count));
    }

    private void ToggleCodeBlockCollapse_Click(object sender, RoutedEventArgs e)
    {
        _codeBlockCollapsed = !_codeBlockCollapsed;
        CodeBlockBody.Visibility = _codeBlockCollapsed ? Visibility.Collapsed : Visibility.Visible;
        CollapseBlockBtn.Content = _codeBlockCollapsed ? ">" : "v";
    }

    private void ToggleWrap_Click(object sender, RoutedEventArgs e)
    {
        _wrapEnabled = !_wrapEnabled;
        DetailEditor.TextWrapping = _wrapEnabled ? TextWrapping.Wrap : TextWrapping.NoWrap;
        WrapToggleBtn.Content = _wrapEnabled ? I18n.T("BtnWrap") : I18n.T("BtnNoWrap");
    }

    private void FontSmaller_Click(object sender, RoutedEventArgs e)
    {
        DetailEditor.FontSize = Math.Max(10, DetailEditor.FontSize - 1.5);
        LineNumbersBlock.FontSize = DetailEditor.FontSize;
    }

    private void FontLarger_Click(object sender, RoutedEventArgs e)
    {
        DetailEditor.FontSize = Math.Min(24, DetailEditor.FontSize + 1.5);
        LineNumbersBlock.FontSize = DetailEditor.FontSize;
    }

    private void CopyInspectorContent_Click(object sender, RoutedEventArgs e)
    {
        SetClipboardSelf(DetailEditor.Text);
        ShowToast(I18n.T("ToastCopiedInspector"));
    }

    private void ShowToast(string message) => ToastBanner.Text = message;

    private void RestoreWindowGeometry()
    {
        var s = _app.SettingsService.Current;
        if (s.WindowWidth >= MinWidth) Width = s.WindowWidth;
        if (s.WindowHeight >= MinHeight) Height = s.WindowHeight;
        if (!double.IsNaN(s.WindowLeft) && !double.IsNaN(s.WindowTop))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = s.WindowLeft;
            Top = s.WindowTop;
        }
    }

    private void SaveWindowGeometry()
    {
        if (WindowState != WindowState.Normal) return;
        var s = _app.SettingsService.Current;
        s.WindowWidth = Width;
        s.WindowHeight = Height;
        s.WindowLeft = Left;
        s.WindowTop = Top;
        _app.SettingsService.Save();
    }

    private void Window_KeyDown(object sender, WpfKeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            FocusSearchBox();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (UpdateOverlay.Visibility == Visibility.Visible)
            {
                UpdateOverlay.Visibility = Visibility.Collapsed;
            }
            else
            {
                HideOrMinimize();
            }
            e.Handled = true;
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveWindowGeometry();
        if (!_allowClose)
        {
            e.Cancel = true;
            HideOrMinimize();
            return;
        }

        _lifecycleCts.Cancel();
        if (_hwndSource != null)
        {
            var handle = _hwndSource.Handle;
            Win32Interop.RemoveClipboardFormatListener(handle);
            Win32Interop.UnregisterHotKey(handle, Win32Interop.HOTKEY_OPEN_APP);
            for (int i = 0; i < 9; i++) Win32Interop.UnregisterHotKey(handle, Win32Interop.HOTKEY_QUICK_PASTE_BASE + i);
            _hwndSource.RemoveHook(WndProc);
        }
    }
}
