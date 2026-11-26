using System.Runtime.InteropServices;
using LT95Studio.Models;

namespace LT95Studio.Services;

/// <summary>
/// 轻量原生 Win32 系统托盘服务（Shell_NotifyIconW + 隐藏消息窗口 + 动态实时电量图标）
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private const uint WM_USER = 0x0400;
    private const uint WM_TRAY = WM_USER + 42;
    private const uint WM_LBUTTONDBLCLK = 0x0203;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_COMMAND = 0x0111;
    private const uint WM_SETTINGCHANGE = 0x001A;

    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_MODIFY = 0x00000001;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;

    private const uint MF_STRING = 0x0000;
    private const uint MF_GRAYED = 0x0001;
    private const uint MF_SEPARATOR = 0x0800;

    private const int CMD_SHOW = 1001;
    private const int CMD_SYNC_TIME = 1002;
    private const int CMD_LIGHT_RAINBOW = 1003;
    private const int CMD_LIGHT_OFF = 1004;
    private const int CMD_EXIT = 1005;

    private readonly IntPtr _hwnd;
    private readonly WndProcDelegate _wndProc;
    private readonly IntPtr _defaultIcon;
    private readonly bool _ownsDefaultIcon;
    private IntPtr _dynamicIcon;
    private bool _added;

    private bool _hasRendered;
    private bool _showBatteryIcon;
    private bool _lastConnected;
    private ConnectionMode _lastMode;
    private int? _lastBattery;
    private bool _lastLightTaskbar;
    private string _statusMenuText = "LT95 Studio · 未连接键盘";

    public event Action? ShowRequested;
    public event Action? SyncTimeRequested;
    public event Action? RainbowLightRequested;
    public event Action? OffLightRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _wndProc = WndProc;
        string clsName = "LT95StudioTrayHost_" + Guid.NewGuid().ToString("N")[..8];
        var wc = new WNDCLASS
        {
            lpfnWndProc = _wndProc,
            lpszClassName = clsName
        };
        RegisterClass(ref wc);
        _hwnd = CreateWindowEx(0, clsName, string.Empty, 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

        string icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        IntPtr loadedIcon = File.Exists(icoPath)
            ? LoadImage(IntPtr.Zero, icoPath, IMAGE_ICON, 32, 32, LR_LOADFROMFILE)
            : IntPtr.Zero;
        if (loadedIcon != IntPtr.Zero)
        {
            _defaultIcon = loadedIcon;
            _ownsDefaultIcon = true;
        }
        else
        {
            _defaultIcon = LoadIcon(IntPtr.Zero, new IntPtr(32512));
            _ownsDefaultIcon = false;
        }

        var nid = new NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAY,
            hIcon = _defaultIcon,
            szTip = "LT95 Studio · 键盘控制中心"
        };
        _added = Shell_NotifyIcon(NIM_ADD, ref nid);
    }

    public void UpdateTooltip(string tip)
    {
        if (!_added) return;
        var nid = new NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NIF_TIP,
            szTip = tip.Length > 120 ? tip[..120] : tip
        };
        Shell_NotifyIcon(NIM_MODIFY, ref nid);
    }

    public void UpdateDeviceState(DeviceStatus status, bool showBatteryIcon)
    {
        if (!_added) return;

        if (status.Connected)
        {
            string modeLabel = status.Mode == ConnectionMode.Usb ? "USB 有线" : "2.4G 无线";
            _statusMenuText = status.Battery.HasValue
                ? $"{status.ProductName} · {modeLabel} · 电量 {status.Battery}%"
                : $"{status.ProductName} · {modeLabel}";
        }
        else
        {
            _statusMenuText = "LT95 Studio · 未连接键盘";
        }

        bool isLightTaskbar = BatteryTrayIconRenderer.IsSystemLightTaskbar();
        if (_hasRendered &&
            _showBatteryIcon == showBatteryIcon &&
            _lastConnected == status.Connected &&
            _lastMode == status.Mode &&
            _lastBattery == status.Battery &&
            _lastLightTaskbar == isLightTaskbar)
        {
            return;
        }

        _hasRendered = true;
        _showBatteryIcon = showBatteryIcon;
        _lastConnected = status.Connected;
        _lastMode = status.Mode;
        _lastBattery = status.Battery;
        _lastLightTaskbar = isLightTaskbar;

        ApplyCurrentIcon();
    }

    private void ApplyCurrentIcon()
    {
        if (!_added) return;

        IntPtr targetIcon = _defaultIcon;
        IntPtr newDynamicIcon = IntPtr.Zero;

        if (_showBatteryIcon)
        {
            newDynamicIcon = BatteryTrayIconRenderer.CreateBatteryIcon(
                _lastConnected, _lastMode, _lastBattery, _lastLightTaskbar);
            if (newDynamicIcon != IntPtr.Zero)
                targetIcon = newDynamicIcon;
        }

        var nid = new NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NIF_ICON,
            hIcon = targetIcon
        };
        Shell_NotifyIcon(NIM_MODIFY, ref nid);

        if (_dynamicIcon != IntPtr.Zero)
        {
            DestroyIcon(_dynamicIcon);
            _dynamicIcon = IntPtr.Zero;
        }
        _dynamicIcon = newDynamicIcon;
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_TRAY)
        {
            uint mouseMsg = (uint)lParam.ToInt64() & 0xFFFF;
            if (mouseMsg == WM_LBUTTONDBLCLK)
            {
                ShowRequested?.Invoke();
            }
            else if (mouseMsg == WM_RBUTTONUP)
            {
                ShowContextMenu();
            }
            return IntPtr.Zero;
        }

        if (msg == WM_SETTINGCHANGE && _showBatteryIcon && _hasRendered)
        {
            bool isLightTaskbar = BatteryTrayIconRenderer.IsSystemLightTaskbar();
            if (isLightTaskbar != _lastLightTaskbar)
            {
                _lastLightTaskbar = isLightTaskbar;
                ApplyCurrentIcon();
            }
        }

        if (msg == WM_COMMAND)
        {
            int cmd = (int)(wParam.ToInt64() & 0xFFFF);
            switch (cmd)
            {
                case CMD_SHOW: ShowRequested?.Invoke(); break;
                case CMD_SYNC_TIME: SyncTimeRequested?.Invoke(); break;
                case CMD_LIGHT_RAINBOW: RainbowLightRequested?.Invoke(); break;
                case CMD_LIGHT_OFF: OffLightRequested?.Invoke(); break;
                case CMD_EXIT: ExitRequested?.Invoke(); break;
            }
            return IntPtr.Zero;
        }

        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void ShowContextMenu()
    {
        IntPtr menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;
        try
        {
            AppendMenu(menu, MF_STRING | MF_GRAYED, 0, _statusMenuText);
            AppendMenu(menu, MF_SEPARATOR, 0, string.Empty);
            AppendMenu(menu, MF_STRING, CMD_SHOW, "打开 LT95 Studio");
            AppendMenu(menu, MF_STRING, CMD_SYNC_TIME, "一键同步小屏时间");
            AppendMenu(menu, MF_SEPARATOR, 0, string.Empty);
            AppendMenu(menu, MF_STRING, CMD_LIGHT_RAINBOW, "灯光：随波逐流（彩虹）");
            AppendMenu(menu, MF_STRING, CMD_LIGHT_OFF, "灯光：关闭背光");
            AppendMenu(menu, MF_SEPARATOR, 0, string.Empty);
            AppendMenu(menu, MF_STRING, CMD_EXIT, "退出 LT95 Studio");

            GetCursorPos(out POINT pt);
            SetForegroundWindow(_hwnd);
            TrackPopupMenu(menu, 0x0100 | 0x0002, pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            var nid = new NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1
            };
            Shell_NotifyIcon(NIM_DELETE, ref nid);
            _added = false;
        }
        if (_dynamicIcon != IntPtr.Zero)
        {
            DestroyIcon(_dynamicIcon);
            _dynamicIcon = IntPtr.Zero;
        }
        if (_ownsDefaultIcon && _defaultIcon != IntPtr.Zero)
        {
            DestroyIcon(_defaultIcon);
        }
        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
        }
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASS
    {
        public uint style;
        public WndProcDelegate lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClass(ref WNDCLASS lpWndClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x00000010;

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImage(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, int uIDNewItem, string lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
