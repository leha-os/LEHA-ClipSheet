// Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
// See LICENSE in the project root for full license information.

using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using LEHA.ClipSheet.Core;
using LEHA.ClipSheet.Data;
using LEHA.ClipSheet.Native;
using LEHA.ClipSheet.Views;
using DrawingIcon = System.Drawing.Icon;
using DrawingSystemIcons = System.Drawing.SystemIcons;
using WinForms = System.Windows.Forms;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;

namespace LEHA.ClipSheet;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private WinForms.NotifyIcon? _trayIcon;
    private TrayPopupWindow? _trayPopup;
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
            var existing = Process.GetProcessesByName("ClipSheet")
                .FirstOrDefault(p => p.Id != Environment.ProcessId);
            if (existing != null)
            {
                Win32Interop.BringProcessWindowToFront(existing.MainWindowHandle);
            }
            Shutdown();
            return;
        }

        SettingsService.Load();
        if (string.IsNullOrWhiteSpace(SettingsService.Current.Language))
        {
            SettingsService.Current.Language = I18n.DetectDefaultLanguage();
            SettingsService.Save();
        }
        I18n.SetLanguage(SettingsService.Current.Language);
        I18n.LanguageChanged += OnLanguageChanged;

        DatabaseService = new DatabaseService();
        DatabaseService.PurgeExpiredUnpinned(SettingsService.Current.AutoExpireDays);

        ApplyTheme(SettingsService.Current.DarkMode);

        if (!AppPaths.IsPortableMode)
        {
            Win32Interop.SetStartMenuShortcut(SettingsService.Current.StartMenuShortcut);
        }

        _mainWindow = new MainWindow(this);
        MainWindow = _mainWindow;

        InitializeTrayIcon();

        bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized || !SettingsService.Current.ShowTrayIcon)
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
        SetBrush("BgCanvas", dark ? "#080A0E" : "#F1F5F9");
        SetBrush("BgSurface", dark ? "#0F131B" : "#FFFFFF");
        SetBrush("BgSurfaceHover", dark ? "#19202D" : "#E2E8F0");
        SetBrush("BgSurfaceSelected", dark ? "#112E25" : "#D1FAE5");
        SetBrush("BgInput", dark ? "#0B0E14" : "#FFFFFF");
        SetBrush("BorderSubtle", dark ? "#263042" : "#CBD5E1");
        SetBrush("BorderStrong", dark ? "#37455E" : "#94A3B8");
        SetBrush("TextPrimary", dark ? "#F8FAFC" : "#0F172A");
        SetBrush("TextSecondary", dark ? "#CBD5E1" : "#334155");
        SetBrush("TextMuted", dark ? "#94A3B8" : "#475569");
        SetBrush("TextDisabled", dark ? "#64748B" : "#94A3B8");
        SetBrush("AccentPrimary", "#047857");
        SetBrush("AccentHover", "#065F46");
        SetBrush("AccentText", dark ? "#34D399" : "#047857");
        SetBrush("AccentSoft", dark ? "#092920" : "#D1FAE5");
        SetBrush("DangerBrush", dark ? "#F87171" : "#DC2626");
        SetBrush("DangerSoft", dark ? "#2C1014" : "#FEE2E2");
        SetBrush("WarningBrush", dark ? "#FBBF24" : "#B45309");
        SetBrush("WarningSoft", dark ? "#312107" : "#FEF3C7");
    }

    private void SetBrush(string key, string hex)
    {
        var color = (WpfColor)WpfColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Resources[key] = brush;
    }

    private static DrawingIcon LoadEmbeddedAppIcon()
    {
        try
        {
            var resInfo = GetResourceStream(new Uri("pack://application:,,,/Resources/ClipSheet.ico"));
            if (resInfo?.Stream != null)
            {
                using var s = resInfo.Stream;
                return new DrawingIcon(s);
            }
        }
        catch { }

        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
            {
                var assoc = DrawingIcon.ExtractAssociatedIcon(exePath);
                if (assoc != null) return assoc;
            }
        }
        catch { }

        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "Resources", "ClipSheet.ico");
            if (File.Exists(icoPath)) return new DrawingIcon(icoPath);
        }
        catch { }

        return DrawingSystemIcons.Application;
    }

    private void InitializeTrayIcon()
    {
        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = LoadEmbeddedAppIcon(),
            Text = TruncateNotifyText(I18n.T("TrayTooltip")),
            Visible = SettingsService.Current.ShowTrayIcon
        };

        _trayIcon.MouseUp += (_, args) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (args.Button == WinForms.MouseButtons.Right)
                {
                    _trayPopup ??= new TrayPopupWindow(this);
                    _trayPopup.ShowNearCursor();
                }
                else if (args.Button == WinForms.MouseButtons.Left)
                {
                    ShowMainWindow();
                }
            });
        };
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    private static string TruncateNotifyText(string text)
        => text.Length > 63 ? text[..63] : text;

    private void OnLanguageChanged()
    {
        if (_trayIcon != null)
        {
            _trayIcon.Text = TruncateNotifyText(I18n.T("TrayTooltip"));
        }
        _trayPopup?.RefreshLocalizedText();
        _mainWindow?.ApplyLocalization();
    }

    public void SetTrayIconVisible(bool visible)
    {
        SettingsService.Current.ShowTrayIcon = visible;
        if (_trayIcon != null)
        {
            _trayIcon.Visible = visible;
        }
        if (!visible && _mainWindow != null && !_mainWindow.IsVisible)
        {
            ShowMainWindow();
        }
    }

    public void UpdateTrayPauseLabel()
    {
        _trayPopup?.RefreshLocalizedText();
    }

    public void TogglePauseCapture()
    {
        SettingsService.Current.CapturePaused = !SettingsService.Current.CapturePaused;
        SettingsService.Save();
        UpdateTrayPauseLabel();
        _mainWindow?.RefreshCaptureStatusBadge();
    }

    public async Task SyncUnsyncedFromTrayAsync()
    {
        if (_mainWindow != null)
        {
            await _mainWindow.SyncUnsyncedAsync();
        }
    }

    public async Task TriggerManualUpdateCheckAsync()
    {
        if (_mainWindow != null)
        {
            await _mainWindow.RunManualUpdateCheckFromTrayAsync();
        }
    }

    public void ShowMainWindow(string? workspace = null)
    {
        Dispatcher.Invoke(() =>
        {
            if (_mainWindow == null) return;
            if (!string.IsNullOrWhiteSpace(workspace))
            {
                _mainWindow.NavigateToWorkspace(workspace);
            }
            if (!_mainWindow.IsVisible) _mainWindow.Show();
            if (_mainWindow.WindowState == WindowState.Minimized) _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Topmost = true;
            _mainWindow.Activate();
            _mainWindow.Topmost = SettingsService.Current.AlwaysOnTop;
            if (workspace is null or "History")
            {
                _mainWindow.FocusSearchBox();
            }
        });
    }

    public void ExitApplication()
    {
        I18n.LanguageChanged -= OnLanguageChanged;
        if (_trayPopup != null)
        {
            _trayPopup.Close();
            _trayPopup = null;
        }
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        _mainWindow?.AllowClose();
        _mainWindow?.Close();
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}
