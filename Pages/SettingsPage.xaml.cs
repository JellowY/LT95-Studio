using LT95Studio.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LT95Studio.Pages;

public sealed record LogRow(string Header, string Hex);

public sealed partial class SettingsPage : Page
{
    private bool _suppress;
    private KeyboardProfile Profile => App.Store.Data.ActiveProfile;

    public SettingsPage()
    {
        InitializeComponent();

        foreach (var r in Lt95Layout.RespondTimeOptions)
            RespondCombo.Items.Add(r.Label);
        foreach (var s in Lt95Layout.SleepOptions)
            SleepCombo.Items.Add($"{s.Label} — {s.Desc}");

        App.Hid.LogAdded += _ => DispatcherQueue.TryEnqueue(RefreshLogs);
        Loaded += (_, _) => SyncFromStore();
    }

    private void SyncFromStore()
    {
        _suppress = true;
        var sys = Profile.System;
        RespondCombo.SelectedIndex = Math.Clamp(sys.KeyRespondTime - 1, 0, Lt95Layout.RespondTimeOptions.Count - 1);
        SleepCombo.SelectedIndex = Math.Clamp(sys.SleepTime, 0, Lt95Layout.SleepOptions.Count - 1);
        DisableWinToggle.IsOn = sys.DisableWin;
        DisableAltF4Toggle.IsOn = sys.DisableAltF4;
        DisableAltTabToggle.IsOn = sys.DisableAltTab;
        FnSwitchToggle.IsOn = sys.FnSwitch;

        var prefs = App.Store.Data.Preferences;
        AutoStartCheck.IsChecked = prefs.AutoStart;
        StartMinimizedCheck.IsChecked = prefs.StartMinimizedToTray;
        StartMinimizedCheck.IsEnabled = prefs.AutoStart;
        ExitBehaviorRadio.SelectedIndex = prefs.MinimizeToTray ? 0 : 1;
        ShowBatteryTrayToggle.IsOn = prefs.ShowBatteryTrayIcon;
        AutoSyncTimeToggle.IsOn = prefs.AutoSyncTimeOnConnect;
        _suppress = false;

        UpdateRespondDesc();
        RefreshLogs();
    }

    private void UpdateRespondDesc()
    {
        int idx = Math.Clamp(RespondCombo.SelectedIndex, 0, Lt95Layout.RespondTimeOptions.Count - 1);
        var opt = Lt95Layout.RespondTimeOptions[idx];
        RespondDetailText.Text = $"有线 {opt.Wired} · 2.4G {opt.Wireless} · 蓝牙 {opt.Bluetooth}（若出现连击请适当调高档位）";
    }

    private void RefreshLogs()
    {
        LogsList.ItemsSource = App.Hid.GetLogs()
            .Reverse()
            .Select(l => new LogRow($"[{l.Time:HH:mm:ss}] [{l.Direction.ToUpper()}] {l.Summary}", l.Hex ?? string.Empty))
            .ToList();
    }

    private void SystemParam_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        Profile.System.KeyRespondTime = RespondCombo.SelectedIndex + 1;
        Profile.System.SleepTime = SleepCombo.SelectedIndex;
        App.Store.Save();
        UpdateRespondDesc();
    }

    private void SystemToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        Profile.System.DisableWin = DisableWinToggle.IsOn;
        Profile.System.DisableAltF4 = DisableAltF4Toggle.IsOn;
        Profile.System.DisableAltTab = DisableAltTabToggle.IsOn;
        Profile.System.FnSwitch = FnSwitchToggle.IsOn;
        App.Store.Save();
    }

    private void StartupCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        bool autoStart = AutoStartCheck.IsChecked == true;
        StartMinimizedCheck.IsEnabled = autoStart;
        if (!autoStart)
        {
            _suppress = true;
            StartMinimizedCheck.IsChecked = false;
            _suppress = false;
        }
        App.Store.Data.Preferences.AutoStart = autoStart;
        App.Store.Data.Preferences.StartMinimizedToTray = StartMinimizedCheck.IsChecked == true;
        App.Store.Save();
    }

    private void ExitBehaviorRadio_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || !IsLoaded || ExitBehaviorRadio.SelectedIndex < 0) return;
        App.Store.Data.Preferences.MinimizeToTray = ExitBehaviorRadio.SelectedIndex == 0;
        App.Store.Save();
    }

    private void PrefToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        App.Store.Data.Preferences.ShowBatteryTrayIcon = ShowBatteryTrayToggle.IsOn;
        App.Store.Data.Preferences.AutoSyncTimeOnConnect = AutoSyncTimeToggle.IsOn;
        App.Store.Save();
        App.CurrentWindow?.RefreshTrayBatteryIcon();
    }

    private async void ApplySystemBtn_Click(object sender, RoutedEventArgs e)
    {
        ApplySystemBtn.IsEnabled = false;
        try
        {
            var res = await App.Hid.ApplySystemConfigAsync(Profile.System);
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
        finally
        {
            ApplySystemBtn.IsEnabled = true;
        }
    }

    private async void FactoryResetBtn_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = "确认恢复出厂设置",
            Content = "此操作将清除键盘板载的所有改键、宏与灯光配置，确定继续吗？",
            PrimaryButtonText = "立即恢复",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        FactoryResetBtn.IsEnabled = false;
        try
        {
            var res = await App.Hid.FactoryResetAsync();
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
        finally
        {
            FactoryResetBtn.IsEnabled = true;
        }
    }

    private void ClearLogsBtn_Click(object sender, RoutedEventArgs e)
    {
        App.Hid.ClearLogs();
        RefreshLogs();
    }
}
