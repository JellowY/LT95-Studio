using System.Text.Json.Serialization;

namespace LT95Studio.Models;

public enum ConnectionMode
{
    Disconnected,
    Usb,
    Wireless24G
}

public sealed class DeviceStatus
{
    public bool Connected { get; set; }
    public ConnectionMode Mode { get; set; } = ConnectionMode.Disconnected;
    public string ProductName { get; set; } = "未连接（演示模式）";
    public ushort Vid { get; set; }
    public ushort Pid { get; set; }
    public string? Path { get; set; }
    public int? Battery { get; set; }
    public DateTime LastUpdated { get; set; } = DateTime.Now;
}

public sealed record KeyDef(
    byte Code,
    string Name,
    string Desc,
    int KeyIndex,
    int LightIndex,
    int Row,
    int Col,
    double Left,
    double Top,
    double Width,
    double Height,
    bool FnLayerDisable);

public sealed record LightModeDef(
    int Id,
    string Name,
    string Desc,
    bool SupportsColor,
    bool SupportsSpeed,
    bool SupportsDirection);

public sealed record MediaActionDef(string Label, ushort ConsumerCode);
public sealed record MouseActionDef(string Label, byte MouseButton);
public sealed record SleepOptionDef(int Value, string Label, string Desc);
public sealed record RespondTimeOptionDef(int Level, string Label, string Wired, string Wireless, string Bluetooth);

public sealed class KeyBinding
{
    public string Type { get; set; } = "default"; // default | disabled | key | combo | mouse | media | macro
    public string Label { get; set; } = string.Empty;
    public byte HidCode { get; set; }
    public byte Modifiers { get; set; }
    public byte MouseButton { get; set; }
    public ushort ConsumerCode { get; set; }
    public string? MacroId { get; set; }
    public string MacroLoopMode { get; set; } = "once"; // once | count | release | toggle
    public int MacroLoopCount { get; set; } = 1;
}

public sealed class LightingConfig
{
    public int Mode { get; set; } = 11;
    public string ColorHex { get; set; } = "#32ADE6";
    public int Brightness { get; set; } = 5;
    public int Speed { get; set; } = 3;
    public int Direction { get; set; } = 0;
    public bool Colorful { get; set; } = true;
}

public sealed class MacroEvent
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string KeyName { get; set; } = string.Empty;
    public byte HidCode { get; set; }
    public bool IsDown { get; set; } = true;
    public int DelayMs { get; set; } = 30;
}

public sealed class MacroDef
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "新建宏";
    public List<MacroEvent> Events { get; set; } = new();
}

public sealed class SystemConfig
{
    public bool DisableWin { get; set; }
    public bool DisableAltF4 { get; set; }
    public bool DisableAltTab { get; set; }
    public bool FnSwitch { get; set; }
    public int SleepTime { get; set; } = 1;
    public int KeyRespondTime { get; set; } = 2;
}

public sealed class AppPreferences
{
    public bool MinimizeToTray { get; set; } = true;
    public bool AutoStart { get; set; }
    public bool StartMinimizedToTray { get; set; }
    public bool AutoSyncTimeOnConnect { get; set; } = true;
    public bool ShowBatteryTrayIcon { get; set; } = true;
}

public sealed class KeyboardProfile
{
    public string Id { get; set; } = "default";
    public string Name { get; set; } = "默认办公";
    public LightingConfig Lighting { get; set; } = new();
    public Dictionary<int, string> CustomColors { get; set; } = new();
    public Dictionary<int, KeyBinding> MainLayer { get; set; } = new();
    public Dictionary<int, KeyBinding> FnLayer { get; set; } = new();
    public SystemConfig System { get; set; } = new();
    public int ActiveScreenSlot { get; set; } = 0;
}

public sealed class AppStoreData
{
    public string ActiveProfileId { get; set; } = "default";
    public List<KeyboardProfile> Profiles { get; set; } = new() { new KeyboardProfile() };
    public List<MacroDef> Macros { get; set; } = new();
    public AppPreferences Preferences { get; set; } = new();

    [JsonIgnore]
    public KeyboardProfile ActiveProfile =>
        Profiles.FirstOrDefault(p => p.Id == ActiveProfileId) ?? Profiles[0];
}

public sealed record HidLogEntry(DateTime Time, string Direction, string Summary, string? Hex = null);
public sealed record ActionResult(bool Ok, string Message);
