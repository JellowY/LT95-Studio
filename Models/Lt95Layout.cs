using Windows.System;

namespace LT95Studio.Models;

public static class Lt95Layout
{
    public const ushort UsbVid = 0x0C45;
    public const ushort UsbPid = 0x8009;
    public const string UsbInterfaceMatch = "MI_03";
    public const ushort UsbUsagePage = 0xFF13;

    public const ushort WirelessVid = 0x05AC;
    public const ushort WirelessPid = 0x024F;
    public const string WirelessInterfaceMatch = "MI_03";

    public const int CmdDelayMs = 35;
    public const int ScreenWidth = 240;
    public const int ScreenHeight = 135;
    public const int ScreenGifHeadLength = 256;

    public static readonly IReadOnlyList<LightModeDef> LightModes = new LightModeDef[]
    {
        new(1, "静态恒亮", "全键常亮单色背光", true, false, false),
        new(2, "单点亮", "按下按键瞬间点亮并渐隐", true, true, false),
        new(3, "单熄灭", "常亮背景下按下瞬间熄灭", true, true, false),
        new(4, "繁星点点", "星光随机闪烁", true, true, false),
        new(5, "漫天飞雪", "雪花飘落般随机点亮", true, true, false),
        new(6, "百花争艳", "多彩随机渐亮渐灭", true, true, false),
        new(7, "动态呼吸", "全键柔和呼吸明暗循环", true, true, false),
        new(8, "光谱循环", "全键平滑过渡彩虹光谱", false, true, false),
        new(9, "彩泉涌动", "由中心向外喷涌彩光", true, true, true),
        new(10, "多彩纵横", "纵横交错彩色流光", true, true, true),
        new(11, "随波逐流", "经典彩虹波浪流动（默认）", true, true, true),
        new(12, "峰回路转", "S 形蛇形巡回光带", true, true, true),
        new(13, "一触即发", "按键触发整行光波", true, true, false),
        new(14, "一石二鸟", "按键向左右扩散光束", true, true, false),
        new(15, "涟漪扩散", "按键中心水波涟漪扩散", true, true, false),
        new(16, "川流不息", "持续横向霓虹流光", true, true, true),
        new(17, "重峦叠嶂", "层叠起伏渐变光效", true, true, true),
        new(18, "斜风细雨", "斜向雨滴滑落流光", true, true, true),
        new(19, "来回穿梭", "光点左右往复扫描", true, true, true),
        new(0, "关闭背光", "完全关闭键盘灯光省电", false, false, false),
    };

    public static readonly IReadOnlyList<SleepOptionDef> SleepOptions = new SleepOptionDef[]
    {
        new(0, "不休眠", "保持常连，不自动休眠"),
        new(1, "5 分钟", "无操作 5 分钟后进入休眠"),
        new(2, "15 分钟", "无操作 15 分钟后进入休眠"),
        new(3, "30 分钟", "无操作 30 分钟后进入休眠"),
    };

    public static readonly IReadOnlyList<RespondTimeOptionDef> RespondTimeOptions = new RespondTimeOptionDef[]
    {
        new(1, "一档（极速）", "约 2-3 ms", "约 5-6 ms", "约 12-13 ms"),
        new(2, "二档（竞技）", "约 5-6 ms", "约 7-9 ms", "约 15-16 ms"),
        new(3, "三档（均衡）", "约 8-9 ms", "约 10-12 ms", "约 18-19 ms"),
        new(4, "四档（稳定）", "约 13-14 ms", "约 15-17 ms", "约 23-24 ms"),
        new(5, "五档（防连击）", "约 17-18 ms", "约 19-21 ms", "约 27-28 ms"),
    };

    public static readonly IReadOnlyList<MediaActionDef> MediaActions = new MediaActionDef[]
    {
        new("播放 / 暂停", 0x00CD),
        new("停止播放", 0x00B7),
        new("上一首", 0x00B6),
        new("下一首", 0x00B5),
        new("音量 +", 0x00E9),
        new("音量 -", 0x00EA),
        new("静音", 0x00E2),
        new("计算器", 0x0192),
        new("我的电脑", 0x0194),
        new("邮箱", 0x018A),
        new("浏览器主页", 0x0223),
        new("网页后退", 0x0224),
        new("网页前进", 0x0225),
        new("网页刷新", 0x0227),
        new("网页搜索", 0x0221),
    };

    public static readonly IReadOnlyList<MouseActionDef> MouseActions = new MouseActionDef[]
    {
        new("鼠标左键", 0x01),
        new("鼠标右键", 0x02),
        new("鼠标中键", 0x04),
        new("鼠标侧键 4（后退）", 0x08),
        new("鼠标侧键 5（前进）", 0x10),
    };

    public static readonly IReadOnlyList<string> PresetColors = new[]
    {
        "#FF3B30", "#FF9500", "#FFCC00", "#34C759",
        "#00C7BE", "#32ADE6", "#007AFF", "#5856D6",
        "#AF52DE", "#FF2D55", "#FFFFFF", "#000000",
    };

    public static readonly IReadOnlyList<KeyDef> Keys = new KeyDef[]
    {
        // Row 0
        new(0x29, "Esc", "Esc", 1, 1, 0, 0, 5, 5, 43, 43, true),
        new(0x3A, "F1", "F1", 2, 2, 0, 1, 70, 5, 43, 43, true),
        new(0x3B, "F2", "F2", 3, 3, 0, 2, 118, 5, 43, 43, true),
        new(0x3C, "F3", "F3", 4, 4, 0, 3, 166, 5, 43, 43, true),
        new(0x3D, "F4", "F4", 5, 5, 0, 4, 214, 5, 43, 43, true),
        new(0x3E, "F5", "F5", 6, 6, 0, 5, 272, 5, 43, 43, true),
        new(0x3F, "F6", "F6", 7, 7, 0, 6, 320, 5, 43, 43, true),
        new(0x40, "F7", "F7", 8, 8, 0, 7, 368, 5, 43, 43, true),
        new(0x41, "F8", "F8", 9, 9, 0, 8, 416, 5, 43, 43, true),
        new(0x42, "F9", "F9", 10, 10, 0, 9, 474, 5, 43, 43, true),
        new(0x43, "F10", "F10", 11, 11, 0, 10, 522, 5, 43, 43, true),
        new(0x44, "F11", "F11", 12, 12, 0, 11, 570, 5, 43, 43, true),
        new(0x45, "F12", "F12", 13, 13, 0, 12, 618, 5, 43, 43, true),
        new(0x4C, "Del", "Delete", 119, 119, 0, 13, 676, 5, 43, 43, true),

        // Row 1
        new(0x35, "`~", "~`", 19, 19, 1, 0, 5, 70, 43, 43, false),
        new(0x1E, "1", "!1", 20, 20, 1, 1, 53, 70, 43, 43, false),
        new(0x1F, "2", "@2", 21, 21, 1, 2, 101, 70, 43, 43, false),
        new(0x20, "3", "#3", 22, 22, 1, 3, 149, 70, 43, 43, false),
        new(0x21, "4", "$4", 23, 23, 1, 4, 197, 70, 43, 43, false),
        new(0x22, "5", "%5", 24, 24, 1, 5, 245, 70, 43, 43, false),
        new(0x23, "6", "^6", 25, 25, 1, 6, 293, 70, 43, 43, false),
        new(0x24, "7", "&7", 26, 26, 1, 7, 341, 70, 43, 43, false),
        new(0x25, "8", "*8", 27, 27, 1, 8, 389, 70, 43, 43, false),
        new(0x26, "9", "(9", 28, 28, 1, 9, 437, 70, 43, 43, false),
        new(0x27, "0", ")0", 29, 29, 1, 10, 485, 70, 43, 43, false),
        new(0x2D, "-_", "_-", 30, 30, 1, 11, 533, 70, 43, 43, true),
        new(0x2E, "=+", "+=", 31, 31, 1, 12, 581, 70, 43, 43, true),
        new(0x2A, "Bksp", "Backspace", 103, 103, 1, 13, 629, 70, 90, 43, true),
        new(0x53, "Num", "NumLock", 32, 32, 1, 14, 744, 70, 43, 43, false),
        new(0x54, "/", "Num /", 33, 33, 1, 15, 792, 70, 43, 43, false),
        new(0x55, "*", "Num *", 34, 34, 1, 16, 840, 70, 43, 43, false),
        new(0x56, "-", "Num -", 122, 122, 1, 17, 888, 70, 43, 43, false),

        // Row 2
        new(0x2B, "Tab", "Tab", 37, 37, 2, 0, 5, 128, 60, 43, true),
        new(0x14, "Q", "Q", 38, 38, 2, 1, 70, 128, 43, 43, true),
        new(0x1A, "W", "W", 39, 39, 2, 2, 118, 128, 43, 43, true),
        new(0x08, "E", "E", 40, 40, 2, 3, 166, 128, 43, 43, true),
        new(0x15, "R", "R", 41, 41, 2, 4, 214, 128, 43, 43, true),
        new(0x17, "T", "T", 42, 42, 2, 5, 262, 128, 43, 43, false),
        new(0x1C, "Y", "Y", 43, 43, 2, 6, 310, 128, 43, 43, false),
        new(0x18, "U", "U", 44, 44, 2, 7, 358, 128, 43, 43, false),
        new(0x0C, "I", "I", 45, 45, 2, 8, 406, 128, 43, 43, false),
        new(0x12, "O", "O", 46, 46, 2, 9, 454, 128, 43, 43, true),
        new(0x13, "P", "P", 47, 47, 2, 10, 502, 128, 43, 43, true),
        new(0x2F, "[", "{[", 48, 48, 2, 11, 550, 128, 43, 43, false),
        new(0x30, "]", "}]", 49, 49, 2, 12, 598, 128, 43, 43, false),
        new(0x31, "\\", "|\\", 67, 67, 2, 13, 646, 128, 73, 43, true),
        new(0x5F, "7", "Num 7", 50, 50, 2, 14, 744, 128, 43, 43, false),
        new(0x60, "8", "Num 8", 51, 51, 2, 15, 792, 128, 43, 43, false),
        new(0x61, "9", "Num 9", 52, 52, 2, 16, 840, 128, 43, 43, false),
        new(0x57, "+", "Num +", 123, 123, 2, 17, 888, 128, 43, 98, false),

        // Row 3
        new(0x39, "Caps", "CapsLock", 55, 55, 3, 0, 5, 182, 70, 43, false),
        new(0x04, "A", "A", 56, 56, 3, 1, 80, 182, 43, 43, false),
        new(0x16, "S", "S", 57, 57, 3, 2, 128, 182, 43, 43, false),
        new(0x07, "D", "D", 58, 58, 3, 3, 176, 182, 43, 43, false),
        new(0x09, "F", "F", 59, 59, 3, 4, 224, 182, 43, 43, false),
        new(0x0A, "G", "G", 60, 60, 3, 5, 272, 182, 43, 43, false),
        new(0x0B, "H", "H", 61, 61, 3, 6, 320, 182, 43, 43, false),
        new(0x0D, "J", "J", 62, 62, 3, 7, 368, 182, 43, 43, false),
        new(0x0E, "K", "K", 63, 63, 3, 8, 416, 182, 43, 43, false),
        new(0x0F, "L", "L", 64, 64, 3, 9, 464, 182, 43, 43, false),
        new(0x33, ";", ":;", 65, 65, 3, 10, 512, 182, 43, 43, false),
        new(0x34, "'", "\"'", 66, 66, 3, 11, 560, 182, 43, 43, false),
        new(0x28, "Enter", "Enter", 85, 85, 3, 13, 608, 182, 111, 43, false),
        new(0x5C, "4", "Num 4", 68, 68, 3, 14, 744, 182, 43, 43, false),
        new(0x5D, "5", "Num 5", 69, 69, 3, 15, 792, 182, 43, 43, false),
        new(0x5E, "6", "Num 6", 70, 70, 3, 16, 840, 182, 43, 43, false),

        // Row 4
        new(0xE1, "Shift", "Shift_L", 73, 73, 4, 0, 5, 235, 95, 43, false),
        new(0x1D, "Z", "Z", 74, 74, 4, 2, 105, 235, 43, 43, false),
        new(0x1B, "X", "X", 75, 75, 4, 3, 153, 235, 43, 43, true),
        new(0x06, "C", "C", 76, 76, 4, 4, 201, 235, 43, 43, false),
        new(0x19, "V", "V", 77, 77, 4, 5, 249, 235, 43, 43, false),
        new(0x05, "B", "B", 78, 78, 4, 6, 297, 235, 43, 43, false),
        new(0x11, "N", "N", 79, 79, 4, 7, 345, 235, 43, 43, false),
        new(0x10, "M", "M", 80, 80, 4, 8, 393, 235, 43, 43, false),
        new(0x36, ",", ",<", 81, 81, 4, 9, 441, 235, 43, 43, false),
        new(0x37, ".", ".>", 82, 82, 4, 10, 489, 235, 43, 43, false),
        new(0x38, "/", "/?", 83, 83, 4, 11, 537, 235, 43, 43, false),
        new(0xE5, "Shift", "Shift_R", 84, 84, 4, 12, 585, 235, 80, 43, false),
        new(0x52, "↑", "↑", 101, 101, 4, 13, 680, 245, 43, 43, true),
        new(0x59, "1", "Num 1", 86, 86, 4, 14, 744, 235, 43, 43, false),
        new(0x5A, "2", "Num 2", 87, 87, 4, 15, 792, 235, 43, 43, false),
        new(0x5B, "3", "Num 3", 88, 88, 4, 16, 840, 235, 43, 43, false),
        new(0x58, "Ent", "Num Enter", 106, 106, 4, 17, 888, 235, 43, 98, true),

        // Row 5
        new(0xE0, "Ctrl", "Ctrl_L", 91, 91, 5, 0, 5, 290, 55, 43, false),
        new(0xE3, "Win", "Win_L", 92, 92, 5, 1, 65, 290, 55, 43, true),
        new(0xE2, "Alt", "Alt_L", 93, 93, 5, 2, 125, 290, 55, 43, false),
        new(0x2C, "Space", "Space", 94, 94, 5, 6, 185, 290, 290, 43, false),
        new(0xE6, "Alt", "Alt_R", 95, 95, 5, 9, 480, 290, 43, 43, false),
        new(0xAF, "Fn", "Fn", 96, 96, 5, 10, 528, 290, 43, 43, true),
        new(0xE4, "Ctrl", "Ctrl_R", 98, 98, 5, 11, 576, 290, 43, 43, false),
        new(0x50, "←", "←", 99, 99, 5, 12, 632, 300, 43, 43, true),
        new(0x51, "↓", "↓", 100, 100, 5, 13, 680, 300, 43, 43, true),
        new(0x4F, "→", "→", 102, 102, 5, 14, 728, 300, 43, 43, true),
        new(0x62, "0", "Num 0", 104, 104, 5, 15, 792, 290, 43, 43, false),
        new(0x63, ".", "Num .", 105, 105, 5, 16, 840, 290, 43, 43, false),
    };

    public static bool TryMapVirtualKey(VirtualKey vk, out byte hidCode, out string label)
    {
        if (vk >= VirtualKey.A && vk <= VirtualKey.Z)
        {
            hidCode = (byte)(0x04 + (vk - VirtualKey.A));
            label = vk.ToString();
            return true;
        }
        if (vk >= VirtualKey.Number1 && vk <= VirtualKey.Number9)
        {
            hidCode = (byte)(0x1E + (vk - VirtualKey.Number1));
            label = ((int)(vk - VirtualKey.Number0)).ToString();
            return true;
        }
        if (vk == VirtualKey.Number0)
        {
            hidCode = 0x27;
            label = "0";
            return true;
        }
        if (vk >= VirtualKey.F1 && vk <= VirtualKey.F12)
        {
            hidCode = (byte)(0x3A + (vk - VirtualKey.F1));
            label = vk.ToString();
            return true;
        }

        (hidCode, label) = vk switch
        {
            VirtualKey.Enter => ((byte)0x28, "Enter"),
            VirtualKey.Escape => ((byte)0x29, "Esc"),
            VirtualKey.Back => ((byte)0x2A, "Backspace"),
            VirtualKey.Tab => ((byte)0x2B, "Tab"),
            VirtualKey.Space => ((byte)0x2C, "Space"),
            VirtualKey.CapitalLock => ((byte)0x39, "CapsLock"),
            VirtualKey.Insert => ((byte)0x49, "Ins"),
            VirtualKey.Home => ((byte)0x4A, "Home"),
            VirtualKey.PageUp => ((byte)0x4B, "PgUp"),
            VirtualKey.Delete => ((byte)0x4C, "Del"),
            VirtualKey.End => ((byte)0x4D, "End"),
            VirtualKey.PageDown => ((byte)0x4E, "PgDn"),
            VirtualKey.Right => ((byte)0x4F, "→"),
            VirtualKey.Left => ((byte)0x50, "←"),
            VirtualKey.Down => ((byte)0x51, "↓"),
            VirtualKey.Up => ((byte)0x52, "↑"),
            VirtualKey.LeftControl or VirtualKey.Control => ((byte)0xE0, "Ctrl"),
            VirtualKey.LeftShift or VirtualKey.Shift => ((byte)0xE1, "Shift"),
            VirtualKey.LeftMenu or VirtualKey.Menu => ((byte)0xE2, "Alt"),
            VirtualKey.LeftWindows => ((byte)0xE3, "Win"),
            VirtualKey.RightControl => ((byte)0xE4, "Ctrl_R"),
            VirtualKey.RightShift => ((byte)0xE5, "Shift_R"),
            VirtualKey.RightMenu => ((byte)0xE6, "Alt_R"),
            _ => ((byte)0, string.Empty),
        };
        return hidCode != 0;
    }
}
