// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using LEHA.ClipSheet.Core;
using LEHA.ClipSheet.Data;
using LEHA.ClipSheet.Views;
using WinForms = System.Windows.Forms;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;

namespace LEHA.ClipSheet;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ToolStripMenuItem? _pauseMenuItem;
    private MainWindow? _mainWindow;

    public SettingsService SettingsService { get; } = new();
    public DatabaseService DatabaseService { get; private set; } = null!;
    public SheetSyncService SheetSyncService { get; } = new();
    public UpdateService UpdateService { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, "LEHA.ClipSheet.SingleInstance.Mutex", out bool isNew);
        if (!isNew)
        {
            // Bring existing instance to front instead of silently exiting
            var existing = System.Diagnostics.Process.GetProcessesByName("ClipSheet")
                .FirstOrDefault(p => p.Id != System.Diagnostics.Environment.ProcessId);
            if (existing != null)
            {
                Native.Win32Interop.BringProcessWindowToFront(existing.MainWindowHandle);
            }
            Shutdown();
            return;
        }

        SettingsService.Load();
        DatabaseService = new DatabaseService();
        DatabaseService.PurgeExpiredUnpinned(SettingsService.Current.AutoExpireDays);

        ApplyTheme(SettingsService.Current.DarkMode);

        _mainWindow = new MainWindow(this);
        MainWindow = _mainWindow;

        InitializeTrayIcon();

        bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            _mainWindow.Show();
            _mainWindow.Activate();
        }
        else
        {
            _mainWindow.EnsureHandleForBackgroundCapture();
        }
    }

    public void ApplyTheme(bool dark)
    {
        SetBrush("BgCanvas", dark ? "#08090C" : "#F8FAFC");
        SetBrush("BgSurface", dark ? "#0D1016" : "#FFFFFF");
        SetBrush("BgSurfaceHover", dark ? "#151923" : "#F1F5F9");
        SetBrush("BgInput", dark ? "#0B0D12" : "#F8FAFC");
        SetBrush("BorderSubtle", dark ? "#242934" : "#E2E8F0");
        SetBrush("TextPrimary", dark ? "#F4F6F9" : "#0F172A");
        SetBrush("TextSecondary", dark ? "#94A3B8" : "#475569");
        SetBrush("TextMuted", dark ? "#64748B" : "#64748B");
        SetBrush("AccentPrimary", "#10B981");
        SetBrush("AccentHover", "#059669");
        SetBrush("AccentSoft", dark ? "#07241C" : "#D1FAE5");
    }

    private void SetBrush(string key, string hex)
    {
        var color = (WpfColor)WpfColorConverter.ConvertFromString(hex);
        Resources[key] = new SolidColorBrush(color);
    }

    private void InitializeTrayIcon()
    {
        var icoPath = Path.Combine(AppContext.BaseDirectory, "Resources", "ClipSheet.ico");
        Icon trayIco = File.Exists(icoPath) ? new Icon(icoPath) : SystemIcons.Application;

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Mở LEHA ClipSheet", null, (_, _) => ShowMainWindow());

        _pauseMenuItem = new WinForms.ToolStripMenuItem(
            SettingsService.Current.CapturePaused ? "Tiếp tục lưu clipboard" : "Tạm dừng lưu clipboard",
            null,
            (_, _) => TogglePauseFromTray());
        menu.Items.Add(_pauseMenuItem);

        menu.Items.Add("Gửi mục chưa đồng bộ lên Sheet", null, async (_, _) =>
        {
            if (_mainWindow != null) await _mainWindow.SyncUnsyncedAsync();
        });
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Thoát", null, (_, _) => ExitApplication());

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = trayIco,
            Text = "LEHA ClipSheet - Copy là lưu, dán là thành hàng",
            Visible = true,
            ContextMenuStrip = menu
        };
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    public void UpdateTrayPauseLabel()
    {
        if (_pauseMenuItem != null)
        {
            _pauseMenuItem.Text = SettingsService.Current.CapturePaused ? "Tiếp tục lưu clipboard" : "Tạm dừng lưu clipboard";
        }
    }

    private void TogglePauseFromTray()
    {
        SettingsService.Current.CapturePaused = !SettingsService.Current.CapturePaused;
        SettingsService.Save();
        UpdateTrayPauseLabel();
        _mainWindow?.RefreshCaptureStatusBadge();
    }

    public void ShowMainWindow()
    {
        Dispatcher.Invoke(() =>
        {
            if (_mainWindow == null) return;
            if (!_mainWindow.IsVisible) _mainWindow.Show();
            if (_mainWindow.WindowState == WindowState.Minimized) _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Topmost = true;
            _mainWindow.Activate();
            _mainWindow.Topmost = _app.SettingsService.Current.AlwaysOnTop;
            _mainWindow.FocusSearchBox();
        });
    }

    public void ExitApplication()
    {
        _trayIcon?.Dispose();
        _trayIcon = null;
        _mainWindow?.AllowClose();
        _mainWindow?.Close();
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}
