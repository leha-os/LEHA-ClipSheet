// Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
// See LICENSE in the project root for full license information.

using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LEHA.ClipSheet.Core;
using LEHA.ClipSheet.Native;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace LEHA.ClipSheet.Views;

public partial class TrayPopupWindow : Window
{
    private readonly App _app;

    public TrayPopupWindow(App app)
    {
        _app = app;
        InitializeComponent();
        RefreshLocalizedText();
    }

    public void RefreshLocalizedText()
    {
        bool paused = _app.SettingsService.Current.CapturePaused;
        var statusWord = paused ? I18n.T("TrayStatusPaused") : I18n.T("TrayStatusActive");
        HeaderStatusText.Text = $"v{UpdateService.CurrentVersionName} • {statusWord}";

        MenuOpenText.Text = I18n.T("TrayOpen");
        MenuPauseText.Text = paused ? I18n.T("TrayResume") : I18n.T("TrayPause");
        PauseResumeIcon.Data = Geometry.Parse(paused ? "M 6,4 L 16,10 L 6,16 Z" : "M 6,4 L 6,16 M 14,4 L 14,16");
        MenuSyncText.Text = I18n.T("TraySyncNow");
        MenuSettingsText.Text = I18n.T("TraySettings");
        MenuUpdatesText.Text = I18n.T("TrayCheckUpdates");
        MenuAboutText.Text = I18n.T("TrayAbout");
        MenuExitText.Text = I18n.T("TrayExit");
        LangQuickBtn.ToolTip = I18n.T("TooltipLangToggle");
    }

    public void ShowNearCursor()
    {
        RefreshLocalizedText();

        if (!IsVisible)
        {
            Show();
        }
        UpdateLayout();

        double dpiX = 1.0;
        double dpiY = 1.0;
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            dpiX = source.CompositionTarget.TransformFromDevice.M11;
            dpiY = source.CompositionTarget.TransformFromDevice.M22;
        }

        double cursorDipX = SystemParameters.WorkArea.Right - ActualWidth - 12;
        double cursorDipY = SystemParameters.WorkArea.Bottom - ActualHeight - 12;

        if (Win32Interop.GetCursorPos(out var pt))
        {
            cursorDipX = pt.X * dpiX;
            cursorDipY = pt.Y * dpiY;
        }

        var workArea = SystemParameters.WorkArea;
        double targetLeft = cursorDipX - (ActualWidth / 2.0);
        double targetTop = cursorDipY - ActualHeight - 4;

        // If taskbar is at top, open downward instead
        if (targetTop < workArea.Top + 4)
        {
            targetTop = cursorDipY + 8;
        }

        Left = Math.Clamp(targetLeft, workArea.Left + 6, Math.Max(workArea.Left + 6, workArea.Right - ActualWidth - 6));
        Top = Math.Clamp(targetTop, workArea.Top + 6, Math.Max(workArea.Top + 6, workArea.Bottom - ActualHeight - 6));

        Activate();
        Focus();
    }

    private void LangQuick_Click(object sender, RoutedEventArgs e)
    {
        I18n.ToggleLanguage();
        _app.SettingsService.Current.Language = I18n.CurrentLanguage;
        _app.SettingsService.Save();
        RefreshLocalizedText();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _app.ShowMainWindow("History");
    }

    private void PauseResume_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _app.TogglePauseCapture();
    }

    private async void SyncNow_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        await _app.SyncUnsyncedFromTrayAsync();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _app.ShowMainWindow("Settings");
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _app.ShowMainWindow("Settings");
        await _app.TriggerManualUpdateCheckAsync();
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _app.ShowMainWindow("About");
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _app.ExitApplication();
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (IsVisible) Hide();
    }

    private void Window_KeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
    }
}
