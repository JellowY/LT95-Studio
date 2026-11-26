using System.Text.Json;
using LT95Studio.Models;
using LT95Studio.Pages;
using LT95Studio.Services;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;

namespace LT95Studio;

public sealed partial class MainWindow : Window
{
    private readonly TrayIconService _tray;
    private readonly DispatcherTimer _pollTimer;
    private readonly DispatcherTimer _toastTimer;
    private AppWindow _appWindow;
    private bool _isExiting;
    private bool _suppressProfileEvent;

    public MainWindow()
    {
        InitializeComponent();

        // Setup Windows 11 custom title bar & window size
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        WindowId winId = Win32Interop.GetWindowIdFromWindow(hwnd);
        _appWindow = AppWindow.GetFromWindowId(winId);
        string icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(icoPath))
            _appWindow.SetIcon(icoPath);
        _appWindow.Resize(new SizeInt32(1260, 820));
        _appWindow.Closing += AppWindow_Closing;

        // Tray icon integration
        _tray = new TrayIconService();
        _tray.ShowRequested += () => DispatcherQueue.TryEnqueue(RestoreWindow);
        _tray.SyncTimeRequested += () => DispatcherQueue.TryEnqueue(async () =>
        {
            var res = await App.Hid.SyncScreenTimeAsync(App.Store.Data.ActiveProfile.ActiveScreenSlot);
            ShowToast(res.Message, !res.Ok);
        });
        _tray.RainbowLightRequested += () => DispatcherQueue.TryEnqueue(async () =>
        {
            var res = await App.Hid.ApplyLightingAsync(new LightingConfig { Mode = 11, Brightness = 5, Speed = 3, Colorful = true });
            ShowToast(res.Message, !res.Ok);
        });
        _tray.OffLightRequested += () => DispatcherQueue.TryEnqueue(async () =>
        {
            var res = await App.Hid.ApplyLightingAsync(new LightingConfig { Mode = 0, Brightness = 0, Speed = 0, Colorful = false });
            ShowToast(res.Message, !res.Ok);
        });
        _tray.ExitRequested += () => DispatcherQueue.TryEnqueue(() =>
        {
            _isExiting = true;
            _tray.Dispose();
            App.Hid.Dispose();
            Close();
        });

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        _toastTimer.Tick += (_, _) =>
        {
            ToastBar.IsOpen = false;
            _toastTimer.Stop();
        };

        App.Hid.StatusChanged += status => DispatcherQueue.TryEnqueue(() => UpdateDeviceStatusUI(status));

        RefreshProfileCombo();
        NavView.SelectedItem = NavView.MenuItems[0];

        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _pollTimer.Tick += async (_, _) => await App.Hid.DetectAndConnectAsync();
        _pollTimer.Start();

        _ = InitDeviceAsync();
    }

    private async Task InitDeviceAsync()
    {
        var st = await App.Hid.DetectAndConnectAsync();
        UpdateDeviceStatusUI(st);
        if (st.Connected && App.Store.Data.Preferences.AutoSyncTimeOnConnect)
        {
            await App.Hid.SyncScreenTimeAsync(App.Store.Data.ActiveProfile.ActiveScreenSlot);
        }
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_isExiting && App.Store.Data.Preferences.MinimizeToTray)
        {
            args.Cancel = true;
            _appWindow.Hide();
        }
        else
        {
            _pollTimer.Stop();
            _tray.Dispose();
            App.Hid.Dispose();
        }
    }

    public void RestoreWindow()
    {
        _appWindow.Show();
        Activate();
    }

    public void HideToTray()
    {
        _appWindow.Hide();
    }

    public void NavigateTo(string tag)
    {
        foreach (var item in NavView.MenuItems.OfType<NavigationViewItem>())
        {
            if (item.Tag as string == tag)
            {
                NavView.SelectedItem = item;
                break;
            }
        }
    }

    public void ShowToast(string message, bool isError = false)
    {
        ToastBar.Title = isError ? "操作提示" : "完成";
        ToastBar.Message = message;
        ToastBar.Severity = isError ? InfoBarSeverity.Warning : InfoBarSeverity.Success;
        ToastBar.IsOpen = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    public void RefreshTrayBatteryIcon()
    {
        _tray.UpdateDeviceState(App.Hid.Status, App.Store.Data.Preferences.ShowBatteryTrayIcon);
    }

    private void UpdateDeviceStatusUI(DeviceStatus st)
    {
        if (st.Connected)
        {
            var green = new SolidColorBrush(Color.FromArgb(255, 52, 211, 153));
            StatusDot.Fill = green;
            CompactStatusDot.Fill = green;
            StatusTitleText.Text = st.ProductName;
            string modeLabel = st.Mode == ConnectionMode.Usb ? "USB 有线" : "2.4G 无线";
            StatusSubText.Text = st.Battery.HasValue ? $"{modeLabel} · 电量 {st.Battery}%" : modeLabel;
            string tip = $"{st.ProductName}（{StatusSubText.Text}）";
            ToolTipService.SetToolTip(CompactStatusBadge, tip);
            _tray.UpdateTooltip($"LT95 Studio · {tip}");
        }
        else
        {
            var amber = new SolidColorBrush(Color.FromArgb(255, 251, 191, 36));
            StatusDot.Fill = amber;
            CompactStatusDot.Fill = amber;
            StatusTitleText.Text = "未连接键盘";
            StatusSubText.Text = "演示模式（可先编辑配置）";
            ToolTipService.SetToolTip(CompactStatusBadge, "未连接键盘（演示模式）");
            _tray.UpdateTooltip("LT95 Studio · 未连接（演示模式）");
        }
        _tray.UpdateDeviceState(st, App.Store.Data.Preferences.ShowBatteryTrayIcon);
    }

    private void NavView_PaneOpening(NavigationView sender, object args)
    {
        ExpandedFooterPanel.Visibility = Visibility.Visible;
        CompactFooterPanel.Visibility = Visibility.Collapsed;
    }

    private void NavView_PaneClosing(NavigationView sender, NavigationViewPaneClosingEventArgs args)
    {
        ExpandedFooterPanel.Visibility = Visibility.Collapsed;
        CompactFooterPanel.Visibility = Visibility.Visible;
    }

    private void RefreshProfileCombo()
    {
        _suppressProfileEvent = true;
        ProfileCombo.Items.Clear();
        int activeIdx = 0;
        for (int i = 0; i < App.Store.Data.Profiles.Count; i++)
        {
            var p = App.Store.Data.Profiles[i];
            ProfileCombo.Items.Add(p.Name);
            if (p.Id == App.Store.Data.ActiveProfileId) activeIdx = i;
        }
        ProfileCombo.SelectedIndex = activeIdx;
        _suppressProfileEvent = false;
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProfileEvent || ProfileCombo.SelectedIndex < 0) return;
        var profile = App.Store.Data.Profiles[ProfileCombo.SelectedIndex];
        App.Store.Data.ActiveProfileId = profile.Id;
        App.Store.Save();
        ReloadCurrentPage();
    }

    private void NewProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        var p = new KeyboardProfile
        {
            Id = "profile-" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Name = $"配置方案 {App.Store.Data.Profiles.Count + 1}"
        };
        App.Store.Data.Profiles.Add(p);
        App.Store.Data.ActiveProfileId = p.Id;
        App.Store.Save();
        RefreshProfileCombo();
        ReloadCurrentPage();
        ShowToast($"已新建「{p.Name}」");
    }

    private async void ExportProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileSavePicker
        {
            SuggestedFileName = App.Store.Data.ActiveProfile.Name
        };
        picker.FileTypeChoices.Add("LT95 配置文件", new List<string> { ".json" });
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
        var file = await picker.PickSaveFileAsync();
        if (file == null) return;
        string json = JsonSerializer.Serialize(App.Store.Data.ActiveProfile, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(file.Path, json);
        ShowToast($"配置已导出到 {file.Name}");
    }

    private async void RefreshDeviceBtn_Click(object sender, RoutedEventArgs e)
    {
        var st = await App.Hid.DetectAndConnectAsync();
        UpdateDeviceStatusUI(st);
        ShowToast(
            st.Connected
                ? $"已连接 {st.ProductName} ({(st.Mode == ConnectionMode.Usb ? "USB" : "2.4G")})"
                : "未检测到 LT95 USB 或 2.4G 接收器（请唤醒键盘或退出官方驱动）",
            !st.Connected);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is NavigationViewItem item && item.Tag is string tag)
        {
            NavigatePageByTag(tag);
        }
    }

    private void ReloadCurrentPage()
    {
        if (NavView.SelectedItem is NavigationViewItem item && item.Tag is string tag)
            NavigatePageByTag(tag);
    }

    private void NavigatePageByTag(string tag)
    {
        Type target = tag switch
        {
            "lighting" => typeof(LightingPage),
            "macro" => typeof(MacroPage),
            "screen" => typeof(ScreenPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(KeymapPage)
        };
        ContentFrame.Navigate(target, null, new EntranceNavigationTransitionInfo());
    }
}
