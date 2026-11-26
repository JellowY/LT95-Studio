using System.Diagnostics;
using LT95Studio.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace LT95Studio.Pages;

public sealed record MacroEventRow(string ActionLabel, string KeyName, string DelayLabel);

public sealed partial class MacroPage : Page
{
    private readonly Stopwatch _sw = new();
    private MacroDef? _active;
    private bool _suppress;

    public MacroPage()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewKeyUp += OnPreviewKeyUp;
        Loaded += (_, _) => ReloadList();
    }

    private void ReloadList()
    {
        MacroList.ItemsSource = null;
        MacroList.ItemsSource = App.Store.Data.Macros;
        if (App.Store.Data.Macros.Count > 0)
        {
            int idx = _active != null ? App.Store.Data.Macros.IndexOf(_active) : 0;
            MacroList.SelectedIndex = Math.Max(0, idx);
        }
        else
        {
            _active = null;
            RefreshEvents();
        }
    }

    private void RefreshEvents()
    {
        _suppress = true;
        MacroNameBox.Text = _active?.Name ?? string.Empty;
        MacroNameBox.IsEnabled = _active != null;
        RecordBtn.IsEnabled = _active != null;
        _suppress = false;

        EventsList.ItemsSource = _active?.Events
            .Select(ev => new MacroEventRow(ev.IsDown ? "▼ 按下" : "▲ 松开", ev.KeyName, $"{ev.DelayMs} ms"))
            .ToList();
    }

    private void MacroList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RecordBtn.IsChecked = false;
        _active = MacroList.SelectedItem as MacroDef;
        RefreshEvents();
    }

    private void NewMacroBtn_Click(object sender, RoutedEventArgs e)
    {
        var m = new MacroDef { Name = $"新建宏 {App.Store.Data.Macros.Count + 1}" };
        App.Store.Data.Macros.Add(m);
        App.Store.Save();
        _active = m;
        ReloadList();
    }

    private void DeleteMacroBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_active == null) return;
        App.Store.Data.Macros.Remove(_active);
        App.Store.Save();
        _active = null;
        ReloadList();
    }

    private void MacroNameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppress || _active == null) return;
        _active.Name = MacroNameBox.Text;
        App.Store.Save();
    }

    private void RecordBtn_Checked(object sender, RoutedEventArgs e)
    {
        RecordBtn.Content = "停止录制";
        RecordingBanner.IsOpen = true;
        _sw.Restart();
    }

    private void RecordBtn_Unchecked(object sender, RoutedEventArgs e)
    {
        RecordBtn.Content = "开始录制按键";
        RecordingBanner.IsOpen = false;
        _sw.Stop();
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (RecordBtn.IsChecked != true || _active == null || e.KeyStatus.WasKeyDown) return;
        RecordKey(e, true);
    }

    private void OnPreviewKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (RecordBtn.IsChecked != true || _active == null) return;
        RecordKey(e, false);
    }

    private void RecordKey(KeyRoutedEventArgs e, bool isDown)
    {
        if (!Lt95Layout.TryMapVirtualKey(e.Key, out byte hid, out string label)) return;
        int delay = FixedDelayCheck.IsChecked == true
            ? (int)Math.Clamp(FixedDelayBox.Value, 1, 5000)
            : (int)Math.Max(5, _sw.ElapsedMilliseconds);
        _sw.Restart();

        _active!.Events.Add(new MacroEvent
        {
            KeyName = label,
            HidCode = hid,
            IsDown = isDown,
            DelayMs = delay
        });
        App.Store.Save();
        RefreshEvents();
        e.Handled = true;
    }

    private void ClearEventsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_active == null) return;
        _active.Events.Clear();
        App.Store.Save();
        RefreshEvents();
    }

    private async void SyncMacrosBtn_Click(object sender, RoutedEventArgs e)
    {
        SyncMacrosBtn.IsEnabled = false;
        try
        {
            var res = await App.Hid.ApplyMacrosAsync(App.Store.Data.Macros);
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
        finally
        {
            SyncMacrosBtn.IsEnabled = true;
        }
    }
}
