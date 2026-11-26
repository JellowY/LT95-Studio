using LT95Studio.Controls;
using LT95Studio.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace LT95Studio.Pages;

public sealed partial class KeymapPage : Page
{
    private bool _isFnLayer;
    private KeyDef? _selectedKey;

    private KeyboardProfile Profile => App.Store.Data.ActiveProfile;
    private Dictionary<int, KeyBinding> CurrentLayerMap => _isFnLayer ? Profile.FnLayer : Profile.MainLayer;

    public KeymapPage()
    {
        InitializeComponent();

        KeyboardView.Mode = KeyboardVisualMode.Keymap;
        KeyboardView.KeySelected += OnKeySelected;
        KeyboardView.ScreenClicked += () => App.CurrentWindow?.NavigateTo("screen");

        MediaGrid.ItemsSource = Lt95Layout.MediaActions;
        foreach (var m in Lt95Layout.MouseActions)
        {
            var btn = new Button { Content = m.Label };
            btn.Click += (_, _) =>
            {
                if (_selectedKey == null) return;
                SetBinding(_selectedKey.KeyIndex, new KeyBinding
                {
                    Type = "mouse",
                    Label = m.Label,
                    MouseButton = m.MouseButton
                });
            };
            MouseButtonsPanel.Children.Add(btn);
        }

        PreviewKeyDown += KeymapPage_PreviewKeyDown;
        Loaded += (_, _) => RefreshAll();
    }

    private void RefreshAll()
    {
        KeyboardView.IsFnLayer = _isFnLayer;
        KeyboardView.Bindings = CurrentLayerMap;
        KeyboardView.ActiveScreenSlot = Profile.ActiveScreenSlot;
        KeyboardView.RefreshVisuals();

        MacroCombo.Items.Clear();
        foreach (var m in App.Store.Data.Macros)
            MacroCombo.Items.Add(new ComboBoxItem { Content = $"{m.Name} ({m.Events.Count} 步)", Tag = m });
        if (MacroCombo.Items.Count > 0) MacroCombo.SelectedIndex = 0;

        RefreshEditor();
    }

    private void OnKeySelected(KeyDef def)
    {
        _selectedKey = def;
        CaptureKeyBtn.IsChecked = false;
        RefreshEditor();
    }

    private void RefreshEditor()
    {
        if (_selectedKey == null)
        {
            EmptyHintText.Visibility = Visibility.Visible;
            EditorGrid.Visibility = Visibility.Collapsed;
            return;
        }
        EmptyHintText.Visibility = Visibility.Collapsed;
        EditorGrid.Visibility = Visibility.Visible;

        SelectedKeyName.Text = _selectedKey.Name;
        SelectedKeyDesc.Text = _selectedKey.Desc;
        SelectedKeyMeta.Text = $"索引 #{_selectedKey.KeyIndex} · HID 0x{_selectedKey.Code:X2}";

        if (CurrentLayerMap.TryGetValue(_selectedKey.KeyIndex, out var b) && b.Type != "default")
        {
            CurrentBindingText.Text = b.Type == "disabled" ? "已禁用此按键" : b.Label;
        }
        else
        {
            CurrentBindingText.Text = $"默认（{_selectedKey.Desc}）";
        }
    }

    private void SetBinding(int keyIndex, KeyBinding? binding)
    {
        if (binding == null || binding.Type == "default")
            CurrentLayerMap.Remove(keyIndex);
        else
            CurrentLayerMap[keyIndex] = binding;

        App.Store.Save();
        KeyboardView.Bindings = CurrentLayerMap;
        KeyboardView.RefreshVisuals();
        RefreshEditor();
    }

    private void LayerSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        _isFnLayer = LayerSelector.SelectedIndex == 1;
        _selectedKey = null;
        KeyboardView.SelectedKeyIndex = null;
        RefreshAll();
    }

    private void CaptureKeyBtn_Checked(object sender, RoutedEventArgs e)
    {
        CaptureKeyBtn.Content = "请按下键盘任意目标按键...";
    }

    private void CaptureKeyBtn_Unchecked(object sender, RoutedEventArgs e)
    {
        CaptureKeyBtn.Content = "点击捕获目标按键";
    }

    private void KeymapPage_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (CaptureKeyBtn.IsChecked != true || _selectedKey == null) return;
        if (!Lt95Layout.TryMapVirtualKey(e.Key, out byte hid, out string label)) return;

        byte mods = 0;
        var modNames = new List<string>();
        if (ModCtrl.IsChecked == true) { mods |= 1; modNames.Add("Ctrl"); }
        if (ModShift.IsChecked == true) { mods |= 2; modNames.Add("Shift"); }
        if (ModAlt.IsChecked == true) { mods |= 4; modNames.Add("Alt"); }
        if (ModWin.IsChecked == true) { mods |= 8; modNames.Add("Win"); }

        string fullLabel = modNames.Count > 0 ? $"{string.Join("+", modNames)}+{label}" : label;
        SetBinding(_selectedKey.KeyIndex, new KeyBinding
        {
            Type = mods > 0 ? "combo" : "key",
            Label = fullLabel,
            HidCode = hid,
            Modifiers = mods
        });
        CaptureKeyBtn.IsChecked = false;
        e.Handled = true;
    }

    private void MediaGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (_selectedKey == null || e.ClickedItem is not MediaActionDef media) return;
        SetBinding(_selectedKey.KeyIndex, new KeyBinding
        {
            Type = "media",
            Label = media.Label,
            ConsumerCode = media.ConsumerCode
        });
    }

    private void BindMacroBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedKey == null) return;
        if (MacroCombo.SelectedItem is not ComboBoxItem item || item.Tag is not MacroDef macro)
        {
            App.CurrentWindow?.ShowToast("请先选择一个已录制的宏", true);
            return;
        }
        string mode = (MacroModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "once";
        int count = (int)Math.Clamp(MacroCountBox.Value, 1, 255);
        SetBinding(_selectedKey.KeyIndex, new KeyBinding
        {
            Type = "macro",
            Label = $"宏:{macro.Name}",
            MacroId = macro.Id,
            MacroLoopMode = mode,
            MacroLoopCount = count
        });
    }

    private void DisableKeyBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedKey == null) return;
        SetBinding(_selectedKey.KeyIndex, new KeyBinding { Type = "disabled", Label = "禁用" });
    }

    private void RestoreDefaultBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedKey == null) return;
        SetBinding(_selectedKey.KeyIndex, null);
    }

    private void ResetLayerBtn_Click(object sender, RoutedEventArgs e)
    {
        CurrentLayerMap.Clear();
        App.Store.Save();
        RefreshAll();
        App.CurrentWindow?.ShowToast($"已重置{(_isFnLayer ? "Fn 层" : "主层")}映射");
    }

    private async void ApplyBtn_Click(object sender, RoutedEventArgs e)
    {
        ApplyBtn.IsEnabled = false;
        try
        {
            var res = await App.Hid.ApplyKeymapAsync(_isFnLayer, CurrentLayerMap, App.Store.Data.Macros);
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
        finally
        {
            ApplyBtn.IsEnabled = true;
        }
    }
}
