using System.Globalization;
using LT95Studio.Controls;
using LT95Studio.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace LT95Studio.Pages;

public sealed partial class LightingPage : Page
{
    private readonly DispatcherTimer _autoApplyTimer;
    private bool _suppress;
    private string _paintHex = "#32ADE6";
    private KeyboardProfile Profile => App.Store.Data.ActiveProfile;

    public LightingPage()
    {
        InitializeComponent();

        _autoApplyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _autoApplyTimer.Tick += async (_, _) =>
        {
            _autoApplyTimer.Stop();
            if (App.Hid.Status.Connected && ModeTab.SelectedIndex == 0)
            {
                await App.Hid.ApplyLightingAsync(Profile.Lighting);
            }
        };

        ModesGrid.ItemsSource = Lt95Layout.LightModes;
        PresetColorsGrid.ItemsSource = Lt95Layout.PresetColors;
        PaintColorsGrid.ItemsSource = Lt95Layout.PresetColors;

        KeyboardView.KeyPainted += OnKeyPainted;
        KeyboardView.ScreenClicked += () => App.CurrentWindow?.NavigateTo("screen");
        Loaded += (_, _) => SyncFromProfile();
        Unloaded += (_, _) => _autoApplyTimer.Stop();
    }

    private void ScheduleAutoApply()
    {
        if (!App.Hid.Status.Connected) return;
        _autoApplyTimer.Stop();
        _autoApplyTimer.Start();
    }

    private static Color ParseHexColor(string hex)
    {
        var clean = hex.TrimStart('#');
        if (clean.Length == 6 && int.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v))
            return Color.FromArgb(255, (byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
        return Color.FromArgb(255, 50, 173, 230);
    }

    private void SyncFromProfile()
    {
        _suppress = true;
        var l = Profile.Lighting;
        BrightnessSlider.Value = l.Brightness;
        SpeedSlider.Value = l.Speed;
        ColorfulToggle.IsOn = l.Colorful;
        DirectionToggle.IsOn = l.Direction != 0;
        CustomColorPicker.Color = ParseHexColor(l.ColorHex);

        int idx = 0;
        for (int i = 0; i < Lt95Layout.LightModes.Count; i++)
        {
            if (Lt95Layout.LightModes[i].Id == l.Mode) { idx = i; break; }
        }
        ModesGrid.SelectedIndex = idx;
        _suppress = false;

        UpdateInspectorSummary();
        RefreshKeyboard();
    }

    private void UpdateInspectorSummary()
    {
        var l = Profile.Lighting;
        var def = Lt95Layout.LightModes.FirstOrDefault(m => m.Id == l.Mode) ?? Lt95Layout.LightModes[0];
        ActiveModeTitle.Text = def.Name;
        ActiveModeDesc.Text = def.Desc;
        BrightnessValueText.Text = $"{l.Brightness} / 5";
        SpeedValueText.Text = $"{l.Speed} / 5";
        SpeedSlider.IsEnabled = def.SupportsSpeed;
        DirectionToggle.IsEnabled = def.SupportsDirection;
        ColorPreviewSwatch.Background = new SolidColorBrush(ParseHexColor(l.ColorHex));
    }

    private void RefreshKeyboard()
    {
        KeyboardView.Mode = ModeTab.SelectedIndex == 0 ? KeyboardVisualMode.Lighting : KeyboardVisualMode.CustomRgb;
        KeyboardView.Lighting = Profile.Lighting;
        KeyboardView.CustomColors = Profile.CustomColors;
        KeyboardView.ActiveScreenSlot = Profile.ActiveScreenSlot;
        KeyboardView.RefreshVisuals();
    }

    private void ModeTab_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        bool isPreset = ModeTab.SelectedIndex == 0;
        PresetPanel.Visibility = isPreset ? Visibility.Visible : Visibility.Collapsed;
        CustomPanel.Visibility = isPreset ? Visibility.Collapsed : Visibility.Visible;
        ApplyBtn.Content = isPreset ? "应用灯效到键盘" : "下发逐键 RGB";
        RefreshKeyboard();
    }

    private void ModesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || ModesGrid.SelectedItem is not LightModeDef def) return;
        Profile.Lighting.Mode = def.Id;
        App.Store.Save();
        UpdateInspectorSummary();
        RefreshKeyboard();
        ScheduleAutoApply();
    }

    private void ModesGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ModesGrid.ItemsPanelRoot is ItemsWrapGrid wrap && e.NewSize.Width > 200)
        {
            const int cols = 4;
            double itemW = Math.Floor((e.NewSize.Width - 6) / cols);
            if (itemW > 100) wrap.ItemWidth = itemW;

            if (e.NewSize.Height > 200)
            {
                const int rows = 5;
                double itemH = Math.Clamp(Math.Floor((e.NewSize.Height - 6) / rows), 52, 74);
                wrap.ItemHeight = itemH;
            }
        }
    }

    private void Param_Changed(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        Profile.Lighting.Brightness = (int)BrightnessSlider.Value;
        Profile.Lighting.Speed = (int)SpeedSlider.Value;
        App.Store.Save();
        UpdateInspectorSummary();
        RefreshKeyboard();
        ScheduleAutoApply();
    }

    private void Param_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        Profile.Lighting.Colorful = ColorfulToggle.IsOn;
        Profile.Lighting.Direction = DirectionToggle.IsOn ? 1 : 0;
        App.Store.Save();
        UpdateInspectorSummary();
        RefreshKeyboard();
        ScheduleAutoApply();
    }

    private void CustomColorPicker_ColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        if (_suppress || !IsLoaded) return;
        var c = args.NewColor;
        Profile.Lighting.ColorHex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        Profile.Lighting.Colorful = false;
        _suppress = true;
        ColorfulToggle.IsOn = false;
        _suppress = false;
        App.Store.Save();
        UpdateInspectorSummary();
        RefreshKeyboard();
        ScheduleAutoApply();
    }

    private void PresetColorsGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not string hex) return;
        Profile.Lighting.ColorHex = hex;
        Profile.Lighting.Colorful = false;
        _suppress = true;
        ColorfulToggle.IsOn = false;
        CustomColorPicker.Color = ParseHexColor(hex);
        _suppress = false;
        App.Store.Save();
        UpdateInspectorSummary();
        RefreshKeyboard();
        ScheduleAutoApply();
    }

    private void PaintColorsGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not string hex) return;
        _paintHex = hex;
        PaintBrushPreview.Background = new SolidColorBrush(ParseHexColor(hex));
        EraserBtn.IsChecked = false;
    }

    private void OnKeyPainted(int lightIndex)
    {
        if (EraserBtn.IsChecked == true)
            Profile.CustomColors.Remove(lightIndex);
        else
            Profile.CustomColors[lightIndex] = _paintHex;

        App.Store.Save();
        RefreshKeyboard();
    }

    private void BulkPaint(Func<KeyDef, bool> pred, string? hex)
    {
        foreach (var k in Lt95Layout.Keys)
        {
            if (pred(k))
            {
                if (string.IsNullOrEmpty(hex)) Profile.CustomColors.Remove(k.LightIndex);
                else Profile.CustomColors[k.LightIndex] = hex;
            }
        }
        App.Store.Save();
        RefreshKeyboard();
    }

    private void FillAllBtn_Click(object sender, RoutedEventArgs e) => BulkPaint(_ => true, _paintHex);
    private void FillWasdBtn_Click(object sender, RoutedEventArgs e) =>
        BulkPaint(k => new[] { "W", "A", "S", "D", "↑", "↓", "←", "→" }.Contains(k.Name), _paintHex);
    private void FillFKeysBtn_Click(object sender, RoutedEventArgs e) => BulkPaint(k => k.Row == 0, _paintHex);
    private void FillNumpadBtn_Click(object sender, RoutedEventArgs e) => BulkPaint(k => k.Col >= 14, _paintHex);
    private void ClearCustomBtn_Click(object sender, RoutedEventArgs e)
    {
        Profile.CustomColors.Clear();
        App.Store.Save();
        RefreshKeyboard();
    }

    private void ThemeFpsBtn_Click(object sender, RoutedEventArgs e)
    {
        var hot = new HashSet<string> { "W", "A", "S", "D", "↑", "↓", "←", "→", "Esc", "Space", "Shift", "Ctrl" };
        foreach (var k in Lt95Layout.Keys)
            Profile.CustomColors[k.LightIndex] = hot.Contains(k.Name) ? "#FF3B30" : "#32ADE6";
        App.Store.Save();
        RefreshKeyboard();
    }

    private void ThemeCyberBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var k in Lt95Layout.Keys)
            Profile.CustomColors[k.LightIndex] = (k.Row == 0 || k.Col == 0 || k.Col >= 13) ? "#AF52DE" : "#00C7BE";
        App.Store.Save();
        RefreshKeyboard();
    }

    private void ThemeOfficeBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var k in Lt95Layout.Keys)
            Profile.CustomColors[k.LightIndex] = "#E2E8F0";
        App.Store.Save();
        RefreshKeyboard();
    }

    private async void QuickOffBtn_Click(object sender, RoutedEventArgs e)
    {
        Profile.Lighting.Mode = 0;
        App.Store.Save();
        SyncFromProfile();
        var res = await App.Hid.ApplyLightingAsync(Profile.Lighting);
        App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
    }

    private async void ApplyBtn_Click(object sender, RoutedEventArgs e)
    {
        ApplyBtn.IsEnabled = false;
        try
        {
            var res = ModeTab.SelectedIndex == 0
                ? await App.Hid.ApplyLightingAsync(Profile.Lighting)
                : await App.Hid.ApplyCustomColorsAsync(Profile.CustomColors);
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
        finally
        {
            ApplyBtn.IsEnabled = true;
        }
    }
}
