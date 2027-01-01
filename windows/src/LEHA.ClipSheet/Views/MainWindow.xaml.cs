// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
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
        LoadSettingsIntoControls();
        RefreshCategories();
        RefreshClips();
        RefreshSnippets();
        RefreshCaptureStatusBadge();

        AboutMetaText.Text = $"Version {UpdateService.CurrentVersionName} (versionCode {UpdateService.CurrentVersionCode})  |  MIT License  |  Copyright (c) 2026 LEHA";
        StorageModeText.Text = $"Storage ({(AppPaths.IsPortableMode ? "Portable Mode" : "AppData")}): {AppPaths.DatabasePath}";

        Loaded += MainWindow_Loaded;
        SourceInitialized += MainWindow_SourceInitialized;
    }

    public void EnsureHandleForBackgroundCapture()
    {
        _ = new WindowInteropHelper(this).EnsureHandle();
        AttachWin32Hooks();
    }

    public void AllowClose() => _allowClose = true;

    public void FocusSearchBox()
    {
        SwitchWorkspace("History");
        SearchBox.Focus();
        SearchBox.SelectAll();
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
                if (IsVisible && IsActive) Hide();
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
                ShowToast("Skipped sensitive password or OTP string.");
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
        var filter = (FilterCombo?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All";
        var category = CategoryFilterCombo?.SelectedItem?.ToString() ?? "All";
        var device = (DeviceFilterCombo?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All";

        var selectedIds = _clips.Where(c => c.IsSelected).Select(c => c.Id).ToHashSet();
        var items = _app.DatabaseService.QueryClips(search, filter, category, device);

        _clips.Clear();
        foreach (var item in items)
        {
            item.IsSelected = selectedIds.Contains(item.Id);
            _clips.Add(item);
        }

        FooterCountText.Text = $"{_clips.Count} item(s) displayed";
        RefreshStatistics();
    }

    private void RefreshCategories()
    {
        _isLoadingUi = true;
        var cats = _app.DatabaseService.GetCategories();
        CategoryFilterCombo.Items.Clear();
        CategoryFilterCombo.Items.Add("All");
        AssignCategoryCombo.Items.Clear();
        AssignCategoryCombo.Items.Add(string.Empty);
        foreach (var c in cats)
        {
            CategoryFilterCombo.Items.Add(c.Name);
            AssignCategoryCombo.Items.Add(c.Name);
        }
        CategoryFilterCombo.SelectedIndex = 0;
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
        CaptureStatusText.Text = paused ? "PAUSED" : "CAPTURING";
        PauseToggleBtn.Content = paused ? "Resume" : "Pause";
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
        if (items.Count == 0) { ShowToast("Select one or more items first."); return; }

        var tsv = SheetFormatter.FormatAsTsvRows(items, _app.SettingsService.Current.ExportColumns);
        SetClipboardSelf(tsv);
        _app.DatabaseService.MarkExported(items.Select(i => i.Id));
        RefreshClips();
        ShowToast($"Copied {items.Count} row(s) — paste into Sheet with Ctrl+V.");
    }

    private void CopySingleCell_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) { ShowToast("Select one or more items first."); return; }
        SetClipboardSelf(SheetFormatter.FormatAsSingleCell(items));
        ShowToast($"Copied {items.Count} item(s) as a single spreadsheet cell.");
    }

    private void CopyNumberedList_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) { ShowToast("Select one or more items first."); return; }
        SetClipboardSelf(SheetFormatter.FormatAsNumberedList(items));
        ShowToast($"Copied {items.Count} item(s) as a numbered list.");
    }

    private async void SendSelectedToSheet_Click(object sender, RoutedEventArgs e)
    {
        var items = GetEffectiveSelectedItems();
        if (items.Count == 0) { ShowToast("Select items to sync to Google Sheets."); return; }
        await SyncItemsAsync(items);
    }

    public async Task SyncUnsyncedAsync()
    {
        var unsynced = _app.DatabaseService.GetUnsyncedClips();
        if (unsynced.Count == 0) { ShowToast("All items are already synced."); return; }
        await SyncItemsAsync(unsynced);
    }

    private async Task SyncItemsAsync(IReadOnlyList<ClipItem> items)
    {
        ShowToast($"Syncing {items.Count} item(s) to Google Sheets...");
        var result = await _app.SheetSyncService.SendItemsAsync(_app.SettingsService.Current, items);
        if (result.Success)
        {
            _app.DatabaseService.UpdateSyncStatus(items.Select(i => i.Id), "synced");
            ShowToast(result.Message);
        }
        else
        {
            _app.DatabaseService.UpdateSyncStatus(items.Select(i => i.Id), "failed", result.Message);
            ShowToast($"Sync failed: {result.Message}");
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
        if (WpfMessageBox.Show("Remove all unpinned clipboard items?", "Clear Unpinned", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        int removed = _app.DatabaseService.ClearUnpinned();
        RefreshClips();
        ShowToast($"Removed {removed} unpinned item(s).");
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
        ShowToast("Clip updated.");
    }

    private void QuickPaste_Click(object sender, RoutedEventArgs e)
    {
        if (ClipsListBox.SelectedItem is not ClipItem item) return;
        SetClipboardSelf(item.Content);
        Hide();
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
        ShowToast($"Deleted {items.Count} item(s).");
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
        if (items.Count < 2) { ShowToast("Select at least two items to merge."); return; }
        var merged = string.Join(Environment.NewLine, items.Select(i => i.Content));
        _app.DatabaseService.InsertClip(merged, "text", "ClipSheet Merge", "PC");
        RefreshClips();
        ShowToast($"Merged {items.Count} items into one new clip.");
    }

    private void SplitSelected_Click(object sender, RoutedEventArgs e)
    {
        if (ClipsListBox.SelectedItem is not ClipItem item) return;
        var lines = item.Content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length <= 1) { ShowToast("Selected clip contains only one line."); return; }
        foreach (var line in lines) _app.DatabaseService.InsertClip(line, TextTransformEngine.DetectContentType(line), "ClipSheet Split", "PC", item.Category);
        RefreshClips();
        ShowToast($"Split into {lines.Length} separate row items.");
    }

    private void Transform_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<TextTransformType>(tag, out var transform)) return;
        DetailEditor.Text = TextTransformEngine.Apply(DetailEditor.Text, transform);
        if (ClipsListBox.SelectedItem is ClipItem item)
        {
            item.Content = DetailEditor.Text;
            _app.DatabaseService.UpdateClip(item);
            RefreshClips();
        }
        ShowToast($"Applied transform: {tag}");
    }

    private void AssignCategory_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUi || ClipsListBox.SelectedItem is not ClipItem item) return;
        item.Category = AssignCategoryCombo.SelectedItem?.ToString() ?? string.Empty;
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
            AssignCategoryCombo.SelectedItem = item.Category;
            _isLoadingUi = false;
        }
    }

    private void ClipsListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ClipsListBox.SelectedItem is ClipItem item)
        {
            SetClipboardSelf(item.Content);
            ShowToast("Copied selected clip to clipboard.");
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

    private void DetailEditor_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateLineNumbers();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshClips();
    private void FilterChanged(object sender, SelectionChangedEventArgs e) { if (!_isLoadingUi) RefreshClips(); }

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
        ShowToast("Snippet saved.");
    }

    private void CopySnippet_Click(object sender, RoutedEventArgs e)
    {
        SetClipboardSelf(TextTransformEngine.ExpandSnippetVariables(SnippetContentBox.Text));
        ShowToast("Expanded snippet copied to clipboard.");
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
        AlwaysOnTopBtn.Content = s.AlwaysOnTop ? "Pinned" : "Pin Window";
        ThemeToggleBtn.Content = s.DarkMode ? "Light Mode" : "Dark Mode";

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
        IgnorePasswordsChk.IsChecked = s.IgnorePasswordsAndOtp;
        BlacklistBox.Text = s.PrivacyBlacklistCsv;
        ExpireDaysBox.Text = s.AutoExpireDays.ToString();
        BackupFolderBox.Text = s.AutoBackupFolder;

        AutoCheckUpdatesChk.IsChecked = s.AutoCheckUpdates;
        GitHubRepoBox.Text = s.GitHubRepo;
        CustomUpdateUrlBox.Text = s.CustomUpdateUrl;
        _isLoadingUi = false;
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

        s.IgnorePasswordsAndOtp = IgnorePasswordsChk.IsChecked == true;
        s.PrivacyBlacklistCsv = BlacklistBox.Text.Trim();
        if (int.TryParse(ExpireDaysBox.Text, out int days) && days >= 0) s.AutoExpireDays = days;
        s.AutoBackupFolder = BackupFolderBox.Text.Trim();

        s.AutoCheckUpdates = AutoCheckUpdatesChk.IsChecked == true;
        s.GitHubRepo = GitHubRepoBox.Text.Trim();
        s.CustomUpdateUrl = CustomUpdateUrlBox.Text.Trim();

        _app.SettingsService.Save();
        ShowToast("Settings saved.");
    }

    private async void TestSheetConnection_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings_Click(sender, e);
        var outcome = await _app.SheetSyncService.TestConnectionAsync(_app.SettingsService.Current);
        WpfMessageBox.Show(outcome.Message, outcome.Success ? "Connection Verified" : "Connection Failed",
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
            WpfMessageBox.Show("Google Sheets configuration imported from clipboard JSON.", "Config Imported", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            WpfMessageBox.Show("Copy a valid LEHA ClipSheet QR config JSON payload to your clipboard first.", "Import Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            ShowToast($"Backup written to {dlg.FileName}");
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
            ShowToast($"Restored {count} clip(s) from backup.");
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
            ShowToast($"Exported {items.Count} row(s) to CSV.");
        }
    }

    private async void ManualUpdateCheck_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings_Click(sender, e);
        UpdateStatusLabel.Text = "Checking for updates...";
        await RunUpdateCheckAsync(manual: true);
    }

    private async Task RunUpdateCheckAsync(bool manual)
    {
        var res = await _app.UpdateService.CheckForUpdatesAsync(_app.SettingsService.Current, manual, _lifecycleCts.Token);
        _app.SettingsService.Current.LastUpdateCheckUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _app.SettingsService.Save();

        if (!string.IsNullOrEmpty(res.ErrorMessage))
        {
            UpdateStatusLabel.Text = $"Update check failed: {res.ErrorMessage}";
            if (manual) WpfMessageBox.Show(res.ErrorMessage, "Update Check", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (res.HasUpdate && res.Manifest != null)
        {
            _pendingUpdate = res.Manifest;
            UpdateTitleText.Text = $"LEHA ClipSheet v{res.Manifest.VersionName}";
            UpdateDateText.Text = $"Released {res.Manifest.ReleaseDate}  |  Source: {res.Manifest.Source}";
            UpdateHighlightsText.Text = res.Manifest.Highlights.Count > 0
                ? string.Join(Environment.NewLine, res.Manifest.Highlights.Select(h => $"• {h}"))
                : "Maintenance and reliability improvements.";
            UpdateSkipBtn.Visibility = res.Manifest.ForceUpdate ? Visibility.Collapsed : Visibility.Visible;
            UpdateLaterBtn.Visibility = res.Manifest.ForceUpdate ? Visibility.Collapsed : Visibility.Visible;
            UpdateOverlay.Visibility = Visibility.Visible;
            UpdateStatusLabel.Text = $"New version available: v{res.Manifest.VersionName}";
        }
        else
        {
            UpdateStatusLabel.Text = $"Up to date: v{UpdateService.CurrentVersionName} (checked {DateTime.Now:HH:mm})";
            if (manual) WpfMessageBox.Show($"You are running the latest version (v{UpdateService.CurrentVersionName}).", "LEHA ClipSheet", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async void UpdateNow_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate == null) return;
        UpdateNowBtn.IsEnabled = false;
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateProgressLabel.Visibility = Visibility.Visible;
        UpdateProgressLabel.Text = "Downloading verified installer...";

        var progress = new Progress<double>(pct =>
        {
            UpdateProgressBar.Value = pct;
            UpdateProgressLabel.Text = $"Downloading installer... {pct:F0}%";
        });

        var (ok, pathOrErr) = await _app.UpdateService.DownloadAndVerifyInstallerAsync(_pendingUpdate, progress, _lifecycleCts.Token);
        if (!ok)
        {
            UpdateNowBtn.IsEnabled = true;
            UpdateProgressLabel.Text = pathOrErr;
            WpfMessageBox.Show(pathOrErr, "Update Verification Error", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        UpdateProgressLabel.Text = "SHA-256 verified. Ready to install.";
        if (WpfMessageBox.Show("Installer verified with SHA-256. Close LEHA ClipSheet and run the installer now? Your clips and settings will be preserved.",
            "Install Update", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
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

    private void PauseToggle_Click(object sender, RoutedEventArgs e)
    {
        _app.SettingsService.Current.CapturePaused = !_app.SettingsService.Current.CapturePaused;
        _app.SettingsService.Save();
        _app.UpdateTrayPauseLabel();
        RefreshCaptureStatusBadge();
    }

    private void AlwaysOnTop_Click(object sender, RoutedEventArgs e)
    {
        _app.SettingsService.Current.AlwaysOnTop = !_app.SettingsService.Current.AlwaysOnTop;
        Topmost = _app.SettingsService.Current.AlwaysOnTop;
        AlwaysOnTopBtn.Content = Topmost ? "Pinned" : "Pin Window";
        _app.SettingsService.Save();
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        _app.SettingsService.Current.DarkMode = !_app.SettingsService.Current.DarkMode;
        _app.ApplyTheme(_app.SettingsService.Current.DarkMode);
        ThemeToggleBtn.Content = _app.SettingsService.Current.DarkMode ? "Light Mode" : "Dark Mode";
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
        var text = DetailEditor.Text ?? string.Empty;
        var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
        int count = Math.Max(1, lines.Length);
        DetailLineCount.Text = $"{count} lines";
        LineNumbersBlock.Text = string.Join("\n", Enumerable.Range(1, count));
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
        WrapToggleBtn.Content = _wrapEnabled ? "Wrap" : "NoWrap";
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
        ShowToast("Đã copy nội dung từ khung xem trước.");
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
            Hide();
            e.Handled = true;
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveWindowGeometry();
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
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
