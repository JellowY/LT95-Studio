using System.Globalization;
using LT95Studio.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace LT95Studio.Controls;

public enum KeyboardVisualMode
{
    Keymap,
    Lighting,
    CustomRgb
}

public sealed partial class KeyboardCanvas : UserControl
{
    private readonly Dictionary<int, (Border Border, TextBlock Main, TextBlock Sub, KeyDef Def)> _keyVisuals = new();
    private readonly DispatcherTimer _animTimer;
    private double _phase;
    private bool _isPainting;

    public KeyboardVisualMode Mode { get; set; } = KeyboardVisualMode.Keymap;
    public bool IsFnLayer { get; set; }
    public int? SelectedKeyIndex { get; set; }
    public Dictionary<int, KeyBinding> Bindings { get; set; } = new();
    public LightingConfig Lighting { get; set; } = new();
    public Dictionary<int, string> CustomColors { get; set; } = new();
    public int ActiveScreenSlot { get; set; }

    public double MaxPreviewHeight
    {
        get => RootViewbox.MaxHeight;
        set => RootViewbox.MaxHeight = value;
    }

    public event Action<KeyDef>? KeySelected;
    public event Action<int>? KeyPainted;
    public event Action? ScreenClicked;

    public KeyboardCanvas()
    {
        InitializeComponent();
        BuildKeys();

        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        _animTimer.Tick += (_, _) =>
        {
            TftClockText.Text = DateTime.Now.ToString("HH:mm");
            if (Mode == KeyboardVisualMode.Lighting && Lighting.Mode > 1)
            {
                double step = 0.06 + Lighting.Speed * 0.035;
                _phase = (_phase + step) % 10000.0;
                RefreshVisuals();
            }
        };
        Loaded += (_, _) =>
        {
            TftClockText.Text = DateTime.Now.ToString("HH:mm");
            RefreshVisuals();
            _animTimer.Start();
        };
        Unloaded += (_, _) => _animTimer.Stop();
        PointerReleased += (_, _) => _isPainting = false;
    }

    private void BuildKeys()
    {
        foreach (var key in Lt95Layout.Keys)
        {
            var mainText = new TextBlock
            {
                Text = key.Name,
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
            };
            var subText = new TextBlock
            {
                FontSize = 9,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Visibility = Visibility.Collapsed
            };
            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 1,
                Children = { mainText, subText }
            };

            var border = new Border
            {
                Width = key.Width,
                Height = key.Height,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1.2),
                Padding = new Thickness(2),
                Child = stack,
            };

            ToolTipService.SetToolTip(border, $"{key.Desc} (KeyIndex #{key.KeyIndex}, HID 0x{key.Code:X2})");

            border.PointerPressed += (_, e) =>
            {
                if (Mode == KeyboardVisualMode.CustomRgb)
                {
                    _isPainting = true;
                    KeyPainted?.Invoke(key.LightIndex);
                    e.Handled = true;
                }
                else if (Mode == KeyboardVisualMode.Keymap)
                {
                    if (IsFnLayer && key.FnLayerDisable) return;
                    SelectedKeyIndex = key.KeyIndex;
                    KeySelected?.Invoke(key);
                    RefreshVisuals();
                    e.Handled = true;
                }
            };

            border.PointerEntered += (_, _) =>
            {
                if (_isPainting && Mode == KeyboardVisualMode.CustomRgb)
                {
                    KeyPainted?.Invoke(key.LightIndex);
                }
            };

            Canvas.SetLeft(border, key.Left + 8);
            Canvas.SetTop(border, key.Top + 8);
            KeysHost.Children.Add(border);
            _keyVisuals[key.KeyIndex] = (border, mainText, subText, key);
        }
    }

    public void RefreshVisuals()
    {
        TftSlotText.Text = $"TFT · 槽位 {ActiveScreenSlot + 1}";

        var defaultBg = Application.Current.Resources["ControlFillColorDefaultBrush"] as Brush;
        var defaultBorder = Application.Current.Resources["ControlStrokeColorDefaultBrush"] as Brush;
        var accentBrush = Application.Current.Resources["AccentFillColorDefaultBrush"] as Brush;

        foreach (var (keyIndex, item) in _keyVisuals)
        {
            var (border, _, sub, def) = item;
            bool fnBlocked = Mode == KeyboardVisualMode.Keymap && IsFnLayer && def.FnLayerDisable;
            border.Opacity = fnBlocked ? 0.35 : 1.0;

            if (Mode == KeyboardVisualMode.Keymap)
            {
                bool isSelected = SelectedKeyIndex == keyIndex;
                bool hasBinding = Bindings.TryGetValue(keyIndex, out var b) && b.Type != "default";

                border.Background = defaultBg;
                border.BorderBrush = isSelected
                    ? accentBrush
                    : hasBinding
                        ? new SolidColorBrush(Color.FromArgb(220, 139, 92, 246))
                        : defaultBorder;
                border.BorderThickness = isSelected ? new Thickness(2) : new Thickness(1.2);

                if (hasBinding && b != null)
                {
                    sub.Text = b.Type == "disabled" ? "禁用" : b.Label;
                    sub.Foreground = accentBrush;
                    sub.Visibility = Visibility.Visible;
                }
                else
                {
                    sub.Visibility = Visibility.Collapsed;
                }
            }
            else if (Mode == KeyboardVisualMode.CustomRgb)
            {
                sub.Visibility = Visibility.Collapsed;
                border.BorderThickness = new Thickness(1.5);
                if (CustomColors.TryGetValue(def.LightIndex, out var hex) && !string.IsNullOrEmpty(hex))
                {
                    var c = ParseColor(hex);
                    border.BorderBrush = new SolidColorBrush(c);
                    border.Background = new SolidColorBrush(Color.FromArgb(95, c.R, c.G, c.B));
                }
                else
                {
                    border.Background = defaultBg;
                    border.BorderBrush = defaultBorder;
                }
            }
            else // Real-time 20-mode lighting preview
            {
                sub.Visibility = Visibility.Collapsed;
                border.BorderThickness = new Thickness(1.4);
                if (Lighting.Mode == 0 || Lighting.Brightness == 0)
                {
                    border.Background = defaultBg;
                    border.BorderBrush = defaultBorder;
                }
                else
                {
                    var (glow, intensity) = ComputeLightingEffect(def);
                    double brightScale = 0.28 + (Lighting.Brightness / 5.0) * 0.72;
                    double level = Math.Clamp(intensity, 0.0, 1.0) * brightScale;

                    if (level < 0.06)
                    {
                        border.Background = defaultBg;
                        border.BorderBrush = defaultBorder;
                    }
                    else
                    {
                        byte bgAlpha = (byte)Math.Clamp(level * 145, 16, 170);
                        byte borderAlpha = (byte)Math.Clamp(80 + level * 175, 90, 255);
                        border.BorderBrush = new SolidColorBrush(Color.FromArgb(borderAlpha, glow.R, glow.G, glow.B));
                        border.Background = new SolidColorBrush(Color.FromArgb(bgAlpha, glow.R, glow.G, glow.B));
                    }
                }
            }
        }
    }

    private static double Hash01(int seed)
    {
        unchecked
        {
            uint x = (uint)(seed * 374761393 + 668265263);
            x = (x ^ (x >> 13)) * 1274126177;
            return ((x ^ (x >> 16)) & 0xFFFF) / 65535.0;
        }
    }

    /// <summary>
    /// 对应 LT95 官方 20 种内置灯效的独立动画预览模型 (mode 0..19)
    /// </summary>
    private (Color Color, double Intensity) ComputeLightingEffect(KeyDef def)
    {
        double t = _phase;
        int dir = Lighting.Direction != 0 ? -1 : 1;
        Color baseColor = ParseColor(Lighting.ColorHex);

        Color PickColor(double hueOffset) =>
            Lighting.Colorful ? HslToColor((hueOffset % 360 + 360) % 360, 0.90, 0.56) : baseColor;

        switch (Lighting.Mode)
        {
            case 1: // 静态恒亮
                return (baseColor, 1.0);

            case 2: // 单点亮（模拟随机按键触发高亮后渐隐）
            {
                int slot = (int)(t * 1.4);
                double frac = (t * 1.4) - slot;
                double best = 0.0;
                double hue = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    int s = slot - k;
                    int targetIdx = (int)(Hash01(s * 97 + 13) * Lt95Layout.Keys.Count);
                    if (Lt95Layout.Keys[targetIdx].KeyIndex == def.KeyIndex)
                    {
                        double age = frac + k;
                        double v = Math.Max(0.0, 1.0 - age * 0.55);
                        if (v > best) { best = v; hue = s * 53; }
                    }
                }
                return (PickColor(hue), best);
            }

            case 3: // 单熄灭（全键常亮，随机按键瞬间熄灭后渐亮恢复）
            {
                int slot = (int)(t * 1.4);
                double frac = (t * 1.4) - slot;
                double dim = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    int s = slot - k;
                    int targetIdx = (int)(Hash01(s * 83 + 29) * Lt95Layout.Keys.Count);
                    if (Lt95Layout.Keys[targetIdx].KeyIndex == def.KeyIndex)
                    {
                        double age = frac + k;
                        dim = Math.Max(dim, Math.Max(0.0, 1.0 - age * 0.55));
                    }
                }
                return (PickColor(t * 25 + def.Col * 12), Math.Max(0.0, 1.0 - dim));
            }

            case 4: // 繁星点点（稀疏星光闪烁）
            {
                double seed = Hash01(def.KeyIndex * 31 + 7);
                double wave = Math.Sin(t * (2.2 + seed * 2.5) + seed * 25.0);
                double sparkle = wave > 0.65 ? (wave - 0.65) / 0.35 : 0.0;
                return (PickColor(seed * 360 + t * 20), sparkle);
            }

            case 5: // 漫天飞雪（光点自上而下飘落）
            {
                double colPhase = Hash01(def.Col * 41 + 19) * 8.0;
                double dropY = ((t * 2.4 + colPhase) % 8.0) - 1.0;
                double dist = dropY - def.Row;
                double v = dist >= 0 && dist < 2.2 ? 1.0 - dist / 2.2 : 0.0;
                return (Lighting.Colorful ? HslToColor((def.Col * 22 + t * 30) % 360, 0.75, 0.72) : baseColor, v);
            }

            case 6: // 百花争艳（每键独立随机多彩呼吸）
            {
                double seed = Hash01(def.KeyIndex * 59 + 11);
                double v = 0.5 + 0.5 * Math.Sin(t * (1.2 + seed * 1.8) + seed * 31.4);
                return (PickColor(seed * 360 + t * 18), v);
            }

            case 7: // 动态呼吸（全键同步柔和呼吸）
            {
                double breath = 0.5 - 0.5 * Math.Cos(t * 1.6);
                int cycle = (int)(t * 1.6 / (Math.PI * 2));
                return (PickColor(cycle * 65), 0.08 + breath * 0.92);
            }

            case 8: // 光谱循环（全键同色平滑彩虹循环）
                return (HslToColor((t * 36) % 360, 0.90, 0.56), 1.0);

            case 9: // 彩泉涌动（从中心向外喷涌同心圆）
            {
                double dx = def.Col - 8.5;
                double dy = (def.Row - 2.5) * 1.6;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                double hue = dist * 28 - dir * t * 55;
                double pulse = 0.55 + 0.45 * Math.Sin(dist * 0.9 - dir * t * 2.6);
                return (PickColor(hue), pulse);
            }

            case 10: // 多彩纵横（横纵波交错）
            {
                double waveX = Math.Sin(def.Col * 0.55 - dir * t * 2.4);
                double waveY = Math.Sin(def.Row * 0.95 + dir * t * 2.0);
                double v = 0.35 + 0.65 * Math.Max(0, (waveX + waveY) * 0.5 + 0.5);
                double hue = (def.Col * 16 - def.Row * 32) + dir * t * 40;
                return (PickColor(hue), v);
            }

            case 11: // 随波逐流（经典斜向彩虹波浪）
            {
                double hue = def.Col * 18 + def.Row * 14 - dir * t * 52;
                return (PickColor(hue), 1.0);
            }

            case 12: // 峰回路转（S 形蛇形巡回光带）
            {
                int snakeCol = def.Row % 2 == 0 ? def.Col : (17 - def.Col);
                int snakeIdx = def.Row * 18 + snakeCol;
                const int total = 108;
                double head = ((dir > 0 ? t * 22 : total - (t * 22) % total) % total + total) % total;
                double dist = (head - snakeIdx + total) % total;
                double v = dist < 18 ? 1.0 - dist / 18.0 : 0.0;
                return (PickColor(snakeIdx * 3.5 + t * 25), v);
            }

            case 13: // 一触即发（整行左右光波发射）
            {
                int burst = (int)(t * 0.9);
                double age = (t * 0.9) - burst;
                int row = (int)(Hash01(burst * 37 + 5) * 6);
                int originCol = (int)(Hash01(burst * 71 + 13) * 18);
                if (def.Row != row) return (baseColor, 0.0);
                double radius = age * 20.0;
                double d = Math.Abs(Math.Abs(def.Col - originCol) - radius);
                double v = d < 2.5 ? (1.0 - d / 2.5) * (1.0 - age * 0.5) : 0.0;
                return (PickColor(burst * 67 + def.Col * 10), v);
            }

            case 14: // 一石二鸟（中心向左右对称双光束）
            {
                double spread = (t * 10.0) % 11.0;
                double d = Math.Abs(Math.Abs(def.Col - 8.5) - spread);
                double v = d < 2.2 ? 1.0 - d / 2.2 : 0.0;
                return (PickColor(def.Col * 18 + t * 40), v);
            }

            case 15: // 涟漪扩散（中心向外环形水波）
            {
                int burst = (int)(t * 0.85);
                double age = (t * 0.85) - burst;
                double cx = Hash01(burst * 43 + 3) * 16.0 + 1.0;
                double cy = Hash01(burst * 61 + 17) * 4.0 + 1.0;
                double dist = Math.Sqrt(Math.Pow(def.Col - cx, 2) + Math.Pow((def.Row - cy) * 1.5, 2));
                double radius = age * 16.0;
                double ring = Math.Abs(dist - radius);
                double v = ring < 1.9 ? (1.0 - ring / 1.9) * (1.0 - age * 0.45) : 0.0;
                return (PickColor(burst * 80 + dist * 20), v);
            }

            case 16: // 川流不息（纯横向霓虹流光）
            {
                double hue = def.Col * 20 - dir * t * 60;
                double wave = 0.6 + 0.4 * Math.Sin(def.Col * 0.45 - dir * t * 2.5);
                return (PickColor(hue), wave);
            }

            case 17: // 重峦叠嶂（层叠起伏波峰）
            {
                double peak = 0.5 + 0.5 * Math.Sin(def.Col * 0.55 - dir * t * 1.8) * Math.Cos(def.Row * 0.7 - t * 1.1);
                double hue = def.Row * 45 + def.Col * 10 + t * 22;
                return (PickColor(hue), 0.15 + peak * 0.85);
            }

            case 18: // 斜风细雨（斜向 45° 雨滴滑落）
            {
                double diag = def.Col + def.Row * 1.4;
                double wave = ((diag - dir * t * 5.0) % 6.0 + 6.0) % 6.0;
                double v = wave < 1.8 ? 1.0 - wave / 1.8 : 0.0;
                return (PickColor(diag * 18 + t * 20), v);
            }

            case 19: // 来回穿梭（左右往复扫描光柱）
            {
                double scanX = 8.5 + 8.5 * Math.Sin(t * 2.2 * dir);
                double d = Math.Abs(def.Col - scanX);
                double v = d < 2.8 ? 1.0 - d / 2.8 : 0.0;
                return (PickColor(scanX * 20 + t * 30), v);
            }

            default:
                return (baseColor, 0.0);
        }
    }

    private static Color ParseColor(string hex)
    {
        var clean = hex.TrimStart('#');
        if (clean.Length == 6 && int.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v))
            return Color.FromArgb(255, (byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
        return Color.FromArgb(255, 56, 189, 248);
    }

    private static Color HslToColor(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s;
        double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        double m = l - c / 2;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };
        return Color.FromArgb(255, (byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }

    private void TftModule_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        ScreenClicked?.Invoke();
    }
}
