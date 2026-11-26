using System.Text.Json;
using LT95Studio.Models;
using Microsoft.Win32;

namespace LT95Studio.Services;

public sealed class LocalStoreService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath;
    public AppStoreData Data { get; private set; }

    public LocalStoreService()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LT95Studio");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "store.json");
        Data = Load();
    }

    private AppStoreData Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                string json = File.ReadAllText(_filePath);
                var parsed = JsonSerializer.Deserialize<AppStoreData>(json, JsonOptions);
                if (parsed != null && parsed.Profiles.Count > 0)
                    return parsed;
            }
        }
        catch { }
        return new AppStoreData();
    }

    public void Save()
    {
        try
        {
            string json = JsonSerializer.Serialize(Data, JsonOptions);
            File.WriteAllText(_filePath, json);
            ApplyAutoStart(Data.Preferences.AutoStart, Data.Preferences.StartMinimizedToTray);
        }
        catch { }
    }

    private static void ApplyAutoStart(bool enable, bool startMinimized)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (key == null) return;
            if (enable)
            {
                string? exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe))
                {
                    string cmd = startMinimized ? $"\"{exe}\" --autorun" : $"\"{exe}\"";
                    key.SetValue("LT95Studio", cmd);
                }
            }
            else
            {
                key.DeleteValue("LT95Studio", false);
            }
        }
        catch { }
    }
}
