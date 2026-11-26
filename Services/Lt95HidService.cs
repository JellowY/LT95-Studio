using System.Globalization;
using LT95Studio.Models;

namespace LT95Studio.Services;

public sealed class Lt95HidService : IDisposable
{
    private readonly NativeHidTransport _transport = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly List<HidLogEntry> _logs = new();

    public DeviceStatus Status { get; private set; } = new();
    public event Action<DeviceStatus>? StatusChanged;
    public event Action<HidLogEntry>? LogAdded;

    public IReadOnlyList<HidLogEntry> GetLogs()
    {
        lock (_logs) return _logs.ToList();
    }

    public void ClearLogs()
    {
        lock (_logs) _logs.Clear();
    }

    private void AddLog(string direction, string summary, byte[]? data = null)
    {
        string? hex = data != null
            ? string.Join(" ", data.Take(24).Select(b => b.ToString("X2"))) + (data.Length > 24 ? $" ... ({data.Length}B)" : "")
            : null;
        var entry = new HidLogEntry(DateTime.Now, direction, summary, hex);
        lock (_logs)
        {
            _logs.Add(entry);
            if (_logs.Count > 200) _logs.RemoveAt(0);
        }
        LogAdded?.Invoke(entry);
    }

    private void NotifyStatus()
    {
        Status.LastUpdated = DateTime.Now;
        StatusChanged?.Invoke(Status);
    }

    public async Task<DeviceStatus> DetectAndConnectAsync()
    {
        if (!await _lock.WaitAsync(0)) return Status;
        try
        {
            var devices = NativeHidTransport.EnumerateDevices();
            var usbTarget = devices.FirstOrDefault(d =>
                d.VendorId == Lt95Layout.UsbVid &&
                d.ProductId == Lt95Layout.UsbPid &&
                (d.FeatureReportByteLength == 65 ||
                 d.UsagePage == Lt95Layout.UsbUsagePage ||
                 d.Path.Contains(Lt95Layout.UsbInterfaceMatch, StringComparison.OrdinalIgnoreCase)));

            var wirelessTarget = usbTarget == null
                ? devices.FirstOrDefault(d =>
                    d.VendorId == Lt95Layout.WirelessVid &&
                    d.ProductId == Lt95Layout.WirelessPid &&
                    (d.OutputReportByteLength == 33 ||
                     d.Path.Contains(Lt95Layout.WirelessInterfaceMatch, StringComparison.OrdinalIgnoreCase)))
                : null;

            var target = usbTarget ?? wirelessTarget;
            var mode = usbTarget != null
                ? ConnectionMode.Usb
                : wirelessTarget != null
                    ? ConnectionMode.Wireless24G
                    : ConnectionMode.Disconnected;

            if (target == null)
            {
                if (Status.Connected)
                {
                    _transport.Close();
                    Status = new DeviceStatus();
                    AddLog("info", "键盘已断开连接");
                    NotifyStatus();
                }
                return Status;
            }

            if (Status.Connected && Status.Path == target.Path && _transport.IsOpen)
            {
                if (mode == ConnectionMode.Wireless24G)
                {
                    await QueryBatteryInternalAsync();
                }
                return Status;
            }

            if (!_transport.Open(target.Path))
            {
                AddLog("error", "无法打开键盘 HID 句柄（请先完全退出官方 LANGTU Driver）");
                return Status;
            }

            Status = new DeviceStatus
            {
                Connected = true,
                Mode = mode,
                ProductName = string.IsNullOrWhiteSpace(target.ProductName)
                    ? (mode == ConnectionMode.Usb ? "LT95PRO-USB" : "LT95PRO-2.4G")
                    : target.ProductName,
                Vid = target.VendorId,
                Pid = target.ProductId,
                Path = target.Path,
                Battery = mode == ConnectionMode.Usb ? 100 : null,
                LastUpdated = DateTime.Now
            };
            AddLog("info", $"已连接 {Status.ProductName} ({(mode == ConnectionMode.Usb ? "USB" : "2.4G")})");
            if (mode == ConnectionMode.Wireless24G)
            {
                await QueryBatteryInternalAsync();
            }
            NotifyStatus();
            return Status;
        }
        catch (Exception ex)
        {
            AddLog("error", $"设备检测失败: {ex.Message}");
            return Status;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<ActionResult> RunLockedAsync(string actionName, Func<Task<ActionResult>> work)
    {
        if (!Status.Connected || !_transport.IsOpen)
        {
            AddLog("info", $"[演示模式] {actionName} 已保存到本地配置（连接键盘后可同步下发）");
            return new ActionResult(true, $"{actionName}已保存（当前未连接键盘，处于演示模式）");
        }

        await _lock.WaitAsync();
        try
        {
            return await work();
        }
        catch (Exception ex)
        {
            AddLog("error", $"{actionName}失败: {ex.Message}");
            return new ActionResult(false, $"{actionName}失败: {ex.Message}");
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<bool> SendFeatureAsync(byte[] payload, bool waitAck = false)
    {
        async Task<bool> SendChunk(byte[] chunk64)
        {
            var report = new byte[65];
            report[0] = 0x00;
            Array.Copy(chunk64, 0, report, 1, Math.Min(64, chunk64.Length));

            await Task.Delay(Lt95Layout.CmdDelayMs);
            bool sent = _transport.SendFeatureReport(report);
            AddLog("tx", $"USB Feature ({(waitAck ? "ACK" : "NO-ACK")})", chunk64);
            if (!sent) return false;

            if (waitAck)
            {
                await Task.Delay(Lt95Layout.CmdDelayMs);
                var resp = new byte[65];
                if (_transport.GetFeatureReport(resp))
                {
                    AddLog("rx", "USB Feature ACK", resp);
                }
            }
            return true;
        }

        if (payload.Length <= 64) return await SendChunk(payload);

        int chunks = (payload.Length + 63) / 64;
        for (int c = 0; c < chunks; c++)
        {
            var chunk = new byte[64];
            int len = Math.Min(64, payload.Length - c * 64);
            Array.Copy(payload, c * 64, chunk, 0, len);
            bool ok = false;
            for (int retry = 0; retry < 5; retry++)
            {
                if (await SendChunk(chunk))
                {
                    ok = true;
                    break;
                }
                await Task.Delay(Lt95Layout.CmdDelayMs);
            }
            if (!ok) return false;
        }
        return true;
    }

    private async Task<byte[]?> SendRecv24GAsync(byte[] packet33)
    {
        var pkt = new byte[33];
        Array.Copy(packet33, 0, pkt, 0, Math.Min(32, packet33.Length));
        int sum = 0;
        for (int i = 0; i < 32; i++) sum = (sum + pkt[i]) & 0xFF;
        pkt[32] = (byte)sum;

        AddLog("tx", "2.4G Write (33B)", pkt);
        if (!_transport.WriteOutputReport(pkt))
        {
            await Task.Delay(10);
            if (!_transport.WriteOutputReport(pkt)) return null;
        }

        await Task.Delay(5);
        for (int retry = 0; retry < 20; retry++)
        {
            var resp = _transport.ReadInputReport(33, 15);
            if (resp != null && resp.Length >= 4 && resp[0] == pkt[1] && resp[1] == pkt[2])
            {
                AddLog("rx", "2.4G Resp", resp);
                return resp;
            }
            await Task.Delay(10);
        }
        return null;
    }

    private async Task UsbStartAsync()
    {
        var p = new byte[64];
        p[0] = 0x04;
        p[1] = 0x18;
        await SendFeatureAsync(p, true);
    }

    private async Task UsbHeaderAsync(byte cmd, int packets, byte subArg = 0)
    {
        var p = new byte[64];
        p[0] = 0x04;
        p[1] = cmd;
        p[2] = subArg;
        p[8] = (byte)(packets & 0xFF);
        p[9] = (byte)((packets >> 8) & 0xFF);
        await SendFeatureAsync(p, true);
    }

    private async Task UsbCommitAsync(bool refresh = false)
    {
        var end = new byte[64];
        end[0] = 0x04;
        end[1] = 0x02;
        await SendFeatureAsync(end, true);
        if (refresh)
        {
            var rf = new byte[64];
            rf[0] = 0x04;
            rf[1] = 0xF0;
            await SendFeatureAsync(rf, false);
        }
    }

    private static (byte R, byte G, byte B) ParseHex(string hex)
    {
        var clean = hex.TrimStart('#');
        if (clean.Length == 6 && int.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v))
            return ((byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
        return (50, 173, 230);
    }

    public Task<ActionResult> ApplyLightingAsync(LightingConfig cfg) =>
        RunLockedAsync("应用灯光模式", async () =>
        {
            var (r, g, b) = ParseHex(cfg.ColorHex);
            if (Status.Mode == ConnectionMode.Usb)
            {
                await UsbStartAsync();
                await UsbHeaderAsync(0x13, 1);
                var payload = new byte[64];
                payload[0] = (byte)cfg.Mode;
                if (cfg.Mode != 0)
                {
                    payload[1] = r;
                    payload[2] = g;
                    payload[3] = b;
                    payload[8] = (byte)(cfg.Colorful ? 1 : 0);
                    payload[9] = (byte)Math.Clamp(cfg.Brightness, 0, 5);
                    payload[10] = (byte)Math.Clamp(cfg.Speed, 0, 5);
                    payload[11] = (byte)(cfg.Direction != 0 ? 1 : 0);
                }
                payload[14] = 0xAA;
                payload[15] = 0x55;
                await SendFeatureAsync(payload, false);
                await UsbCommitAsync(true);
            }
            else
            {
                var pkt = new byte[33];
                pkt[1] = 0x05;
                pkt[2] = 0x10;
                pkt[4] = (byte)cfg.Mode;
                if (cfg.Mode != 0)
                {
                    pkt[5] = r;
                    pkt[6] = g;
                    pkt[7] = b;
                    pkt[12] = (byte)(cfg.Colorful ? 1 : 0);
                    pkt[13] = (byte)Math.Clamp(cfg.Brightness, 0, 5);
                    pkt[14] = (byte)Math.Clamp(cfg.Speed, 0, 5);
                    pkt[15] = (byte)(cfg.Direction != 0 ? 1 : 0);
                }
                pkt[18] = 0xAA;
                pkt[19] = 0x55;
                await SendRecv24GAsync(pkt);
            }
            return new ActionResult(true, "灯光模式已同步到键盘");
        });

    public Task<ActionResult> ApplyCustomColorsAsync(Dictionary<int, string> colors) =>
        RunLockedAsync("应用自定义单键灯光", async () =>
        {
            if (Status.Mode != ConnectionMode.Usb)
                return new ActionResult(false, "自定义逐键 RGB 仅支持 USB 有线模式，请插入数据线后重试");

            await UsbStartAsync();
            await UsbHeaderAsync(0x13, 1);
            var modePayload = new byte[64];
            modePayload[0] = 0x80;
            modePayload[14] = 0xAA;
            modePayload[15] = 0x55;
            await SendFeatureAsync(modePayload, false);
            await UsbCommitAsync(true);

            await UsbStartAsync();
            await UsbHeaderAsync(0x23, 9);
            var rgbTable = new byte[576];
            foreach (var key in Lt95Layout.Keys)
            {
                int off = key.LightIndex * 4;
                if (off + 3 < rgbTable.Length)
                {
                    rgbTable[off] = (byte)key.LightIndex;
                    if (colors.TryGetValue(key.LightIndex, out var hex) && !string.IsNullOrEmpty(hex))
                    {
                        var (r, g, b) = ParseHex(hex);
                        rgbTable[off + 1] = r;
                        rgbTable[off + 2] = g;
                        rgbTable[off + 3] = b;
                    }
                }
            }
            await SendFeatureAsync(rgbTable, false);
            await UsbCommitAsync(true);
            return new ActionResult(true, "自定义逐键 RGB 已同步到键盘");
        });

    private static (byte b0, byte b1, byte b2, byte b3) EncodeKey(KeyBinding binding, List<MacroDef> macros)
    {
        return binding.Type switch
        {
            "disabled" => (0x05, 0x03, 0x00, 0x00),
            "mouse" => (0x01, binding.MouseButton == 0 ? (byte)0x01 : binding.MouseButton, 0x00, 0x00),
            "media" => (0x03, (byte)(binding.ConsumerCode & 0xFF), (byte)((binding.ConsumerCode >> 8) & 0xFF), 0x00),
            "macro" => (
                0x09,
                (byte)Math.Max(0, macros.FindIndex(m => m.Id == binding.MacroId)),
                binding.MacroLoopMode switch { "count" => (byte)2, "release" => (byte)3, "toggle" => (byte)4, _ => (byte)1 },
                (byte)Math.Clamp(binding.MacroLoopCount, 1, 255)
            ),
            "key" or "combo" => binding.Modifiers == 0 && binding.HidCode is >= 0xE0 and <= 0xE7
                ? ((byte)0x02, (byte)(1 << (binding.HidCode - 0xE0)), (byte)0x00, (byte)0x00)
                : ((byte)0x02, binding.Modifiers, binding.HidCode, (byte)0x00),
            _ => (0x00, 0x00, 0x00, 0x00)
        };
    }

    public Task<ActionResult> ApplyKeymapAsync(bool isFnLayer, Dictionary<int, KeyBinding> bindings, List<MacroDef> macros) =>
        RunLockedAsync(isFnLayer ? "写入 Fn 层按键映射" : "写入主层按键映射", async () =>
        {
            if (Status.Mode == ConnectionMode.Usb)
            {
                await UsbStartAsync();
                await UsbHeaderAsync(isFnLayer ? (byte)0x27 : (byte)0x11, 16);
                var table = new byte[1024];
                foreach (var (keyIndex, binding) in bindings)
                {
                    if (binding.Type == "default") continue;
                    int off = keyIndex * 4;
                    if (off + 3 < table.Length - 2)
                    {
                        var (b0, b1, b2, b3) = EncodeKey(binding, macros);
                        table[off] = b0;
                        table[off + 1] = b1;
                        table[off + 2] = b2;
                        table[off + 3] = b3;
                    }
                }
                table[1022] = 0xAA;
                table[1023] = 0x55;
                await SendFeatureAsync(table, false);
                await UsbCommitAsync(false);
            }
            else
            {
                foreach (var (keyIndex, binding) in bindings)
                {
                    var (b0, b1, b2, b3) = EncodeKey(binding, macros);
                    var pkt = new byte[33];
                    pkt[1] = 0x04;
                    pkt[2] = isFnLayer ? (byte)0x02 : (byte)0x00;
                    pkt[3] = 0x02;
                    pkt[4] = (byte)keyIndex;
                    pkt[5] = b0;
                    pkt[6] = b1;
                    pkt[7] = b2;
                    pkt[8] = b3;
                    await SendRecv24GAsync(pkt);
                }
            }
            return new ActionResult(true, $"{(isFnLayer ? "Fn 层" : "主层")}按键映射已写入键盘");
        });

    public Task<ActionResult> ApplyMacrosAsync(List<MacroDef> macros) =>
        RunLockedAsync("同步宏定义到键盘", async () =>
        {
            if (Status.Mode != ConnectionMode.Usb)
                return new ActionResult(false, "批量同步宏库请在 USB 有线模式下进行");

            var erase = new byte[64];
            erase[0] = 0x04;
            erase[1] = 0x19;
            await SendFeatureAsync(erase, true);

            const int headerSize = 128;
            var header = new byte[headerSize];
            var body = new List<byte>();

            for (int i = 0; i < Math.Min(32, macros.Count); i++)
            {
                var m = macros[i];
                int startOff = headerSize + body.Count;
                header[i * 4] = (byte)(startOff & 0xFF);
                header[i * 4 + 1] = (byte)((startOff >> 8) & 0xFF);
                header[i * 4 + 2] = (byte)(m.Events.Count & 0xFF);
                header[i * 4 + 3] = (byte)((m.Events.Count >> 8) & 0xFF);

                foreach (var ev in m.Events)
                {
                    int d = Math.Clamp(ev.DelayMs, 1, 65535);
                    body.Add(ev.IsDown ? (byte)0x00 : (byte)0x80);
                    body.Add(ev.HidCode);
                    body.Add((byte)(d & 0xFF));
                    body.Add((byte)((d >> 8) & 0xFF));
                }
            }

            int rawLen = headerSize + body.Count + 2;
            int packets = Math.Max(2, (rawLen + 63) / 64);
            var payload = new byte[packets * 64];
            Array.Copy(header, 0, payload, 0, headerSize);
            body.CopyTo(payload, headerSize);
            payload[^2] = 0xAA;
            payload[^1] = 0x55;

            await UsbHeaderAsync(0x15, packets);
            await Task.Delay(30);
            await SendFeatureAsync(payload, false);
            await Task.Delay(30);
            await UsbCommitAsync(false);

            return new ActionResult(true, $"已同步 {macros.Count} 个宏到键盘");
        });

    public Task<ActionResult> ApplySystemConfigAsync(SystemConfig cfg) =>
        RunLockedAsync("应用系统参数", async () =>
        {
            if (Status.Mode == ConnectionMode.Usb)
            {
                await UsbStartAsync();
                await UsbHeaderAsync(0x17, 1, 0x01);
                var p = new byte[64];
                p[1] = 0x01;
                p[2] = (byte)(cfg.DisableWin ? 1 : 0);
                p[3] = (byte)(cfg.DisableAltF4 ? 1 : 0);
                p[4] = (byte)(cfg.DisableAltTab ? 1 : 0);
                p[5] = (byte)(cfg.FnSwitch ? 1 : 0);
                p[6] = (byte)Math.Clamp(cfg.SleepTime, 0, 3);
                p[8] = (byte)Math.Clamp(cfg.KeyRespondTime, 1, 5);
                p[62] = 0xAA;
                p[63] = 0x55;
                await SendFeatureAsync(p, false);
                await UsbCommitAsync(false);
            }
            else
            {
                var pkt = new byte[33];
                pkt[1] = 0x07;
                pkt[2] = 0x10;
                pkt[5] = 0x01;
                pkt[6] = (byte)(cfg.DisableWin ? 1 : 0);
                pkt[7] = (byte)(cfg.DisableAltF4 ? 1 : 0);
                pkt[8] = (byte)(cfg.DisableAltTab ? 1 : 0);
                pkt[9] = (byte)(cfg.FnSwitch ? 1 : 0);
                pkt[10] = (byte)Math.Clamp(cfg.SleepTime, 0, 3);
                pkt[12] = (byte)Math.Clamp(cfg.KeyRespondTime, 1, 5);
                pkt[18] = 0xAA;
                pkt[19] = 0x55;
                await SendRecv24GAsync(pkt);
            }
            return new ActionResult(true, "系统参数（防抖/休眠/游戏防护）已写入键盘");
        });

    public Task<ActionResult> SyncScreenTimeAsync(int slot) =>
        RunLockedAsync("同步小屏时间", async () =>
        {
            var now = DateTime.Now;
            byte yearMod = (byte)(now.Year % 2000);
            if (Status.Mode == ConnectionMode.Usb)
            {
                await UsbStartAsync();
                await UsbHeaderAsync(0x28, 1);
                var p = new byte[64];
                p[1] = (byte)(slot + 1);
                p[2] = 0x5A;
                p[3] = yearMod;
                p[4] = (byte)now.Month;
                p[5] = (byte)now.Day;
                p[6] = (byte)now.Hour;
                p[7] = (byte)now.Minute;
                p[8] = (byte)now.Second;
                p[10] = (byte)now.DayOfWeek;
                p[62] = 0xAA;
                p[63] = 0x55;
                await SendFeatureAsync(p, true);
                await UsbCommitAsync(false);
            }
            else
            {
                var pkt = new byte[33];
                pkt[1] = 0x0C;
                pkt[2] = 0x10;
                pkt[5] = (byte)(slot + 1);
                pkt[6] = 0x5A;
                pkt[7] = yearMod;
                pkt[8] = (byte)now.Month;
                pkt[9] = (byte)now.Day;
                pkt[10] = (byte)now.Hour;
                pkt[11] = (byte)now.Minute;
                pkt[12] = (byte)now.Second;
                pkt[14] = (byte)now.DayOfWeek;
                pkt[18] = 0xAA;
                pkt[19] = 0x55;
                await SendRecv24GAsync(pkt);
            }
            return new ActionResult(true, $"已同步系统时间 ({now:HH:mm:ss}) 到键盘 TFT 屏幕");
        });

    public Task<ActionResult> SwitchScreenSlotAsync(int slot) =>
        RunLockedAsync("切换屏幕槽位", async () =>
        {
            if (Status.Mode != ConnectionMode.Usb)
                return new ActionResult(false, "TFT 屏幕槽位切换仅支持 USB 有线模式");

            await UsbStartAsync();
            await UsbHeaderAsync(0x28, 1);
            var p1 = new byte[64];
            p1[0] = 0x5A;
            p1[1] = (byte)(slot + 1);
            p1[62] = 0xAA;
            p1[63] = 0x55;
            await SendFeatureAsync(p1, true);
            await Task.Delay(80);
            await UsbCommitAsync(false);

            await UsbStartAsync();
            await UsbHeaderAsync(0x17, 1);
            var p2 = new byte[64];
            p2[6] = 0x02;
            p2[7] = 0x07;
            p2[8] = 0x02;
            p2[62] = 0xAA;
            p2[63] = 0x55;
            await SendFeatureAsync(p2, true);
            await Task.Delay(80);
            await UsbCommitAsync(false);

            return new ActionResult(true, $"已切换到屏幕槽位 {slot + 1}");
        });

    public Task<ActionResult> UploadScreenImageAsync(int slot, byte[] rgb565Data, int frameCount = 1, int delayMs = 100) =>
        RunLockedAsync("上传屏幕图像", async () =>
        {
            if (Status.Mode != ConnectionMode.Usb)
                return new ActionResult(false, "TFT 屏幕图像上传仅支持 USB 有线模式，请连接 USB 线");

            var header = new byte[Lt95Layout.ScreenGifHeadLength];
            header[0] = (byte)(frameCount & 0xFF);
            header[1] = (byte)((frameCount >> 8) & 0xFF);
            header[2] = (byte)(Lt95Layout.ScreenWidth & 0xFF);
            header[3] = (byte)((Lt95Layout.ScreenWidth >> 8) & 0xFF);
            header[4] = (byte)(Lt95Layout.ScreenHeight & 0xFF);
            header[5] = (byte)((Lt95Layout.ScreenHeight >> 8) & 0xFF);
            header[6] = (byte)(delayMs & 0xFF);
            header[7] = (byte)((delayMs >> 8) & 0xFF);

            int totalRaw = header.Length + rgb565Data.Length;
            int blocks = (totalRaw + 4095) / 4096;
            var padded = new byte[blocks * 4096];
            Array.Copy(header, 0, padded, 0, header.Length);
            Array.Copy(rgb565Data, 0, padded, header.Length, rgb565Data.Length);

            await UsbStartAsync();
            await UsbHeaderAsync(0x72, blocks, (byte)slot);
            await SendFeatureAsync(padded, false);
            await UsbCommitAsync(false);

            return new ActionResult(true, $"屏幕图像已上传至槽位 {slot + 1} ({blocks} 个数据块)");
        });

    public Task<ActionResult> FactoryResetAsync() =>
        RunLockedAsync("恢复出厂设置", async () =>
        {
            if (Status.Mode != ConnectionMode.Usb)
                return new ActionResult(false, "恢复出厂设置请在 USB 有线模式下操作");

            await UsbStartAsync();
            await UsbHeaderAsync(0x2D, 1);
            var p = new byte[64];
            p[0] = 0x01;
            p[1] = 0x01;
            p[62] = 0xAA;
            p[63] = 0x55;
            await SendFeatureAsync(p, true);
            await UsbCommitAsync(false);
            return new ActionResult(true, "键盘已恢复出厂设置");
        });

    private async Task QueryBatteryInternalAsync()
    {
        var pkt = new byte[33];
        pkt[1] = 0x20;
        pkt[2] = 0x01;
        var resp = await SendRecv24GAsync(pkt);
        if (resp != null && resp[0] == 0x20 && resp[3] > 0)
        {
            int pct = Math.Min(100, (int)resp[3]);
            if (Status.Battery != pct)
            {
                Status.Battery = pct;
                NotifyStatus();
            }
        }
    }

    public void Dispose()
    {
        _transport.Dispose();
        _lock.Dispose();
    }
}
