using LT95Studio.Models;

namespace LT95Studio.Services;

public sealed class TftSlotInfo
{
    public int SlotIndex { get; set; }
    public string Title => $"槽位 {SlotIndex + 1}";
    public string FolderName { get; set; } = string.Empty;
    public string SourceDesc { get; set; } = string.Empty;
    public int MaxFrames => SlotIndex == 0 ? 123 : 1;
    public int FrameCount => FramePaths.Count;
    public string FrameBadge => FrameCount > 1 ? $"{FrameCount} 帧动画" : (FrameCount == 1 ? "静态图片" : "空槽位");
    public string ResolutionText => $"{Lt95Layout.ScreenWidth} × {Lt95Layout.ScreenHeight} · RGB565";
    public string? CoverPath => FramePaths.FirstOrDefault() ?? FallbackGifPath;
    public string? FallbackGifPath { get; set; }
    public List<string> FramePaths { get; set; } = new();
}

public static class TftScreenLibraryService
{
    public static List<TftSlotInfo> LoadSlots()
    {
        var result = new List<TftSlotInfo>();

        string localLedRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LANGTU Driver Files", "led", "LT95");

        string localDefaultRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LANGTU Driver Files", "default_led", "LT95");

        string programGifRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "LANGTU Driver", "gif", "LT95");

        var ledDirs = Directory.Exists(localLedRoot)
            ? Directory.GetDirectories(localLedRoot).OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToList()
            : new List<string>();

        for (int i = 0; i < 3; i++)
        {
            var slot = new TftSlotInfo { SlotIndex = i };

            if (i < ledDirs.Count)
            {
                string dir = ledDirs[i];
                var pngs = Directory.GetFiles(dir, "*.png")
                    .OrderBy(f =>
                    {
                        string name = Path.GetFileNameWithoutExtension(f);
                        return int.TryParse(name, out int n) ? n : int.MaxValue;
                    })
                    .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                slot.FolderName = Path.GetFileName(dir);
                slot.FramePaths = pngs;
                slot.SourceDesc = $"本地驱动屏库 ({slot.FolderName})";
            }

            if (slot.FramePaths.Count == 0)
            {
                string defaultPng = Path.Combine(localDefaultRoot, $"{i}.png");
                if (File.Exists(defaultPng))
                {
                    slot.FramePaths.Add(defaultPng);
                    slot.SourceDesc = "官方默认槽位图";
                }
            }

            string gifPath = Path.Combine(programGifRoot, $"{i}.gif");
            if (File.Exists(gifPath))
            {
                slot.FallbackGifPath = gifPath;
                if (string.IsNullOrEmpty(slot.SourceDesc))
                    slot.SourceDesc = $"官方内置动画 ({i}.gif)";
            }

            if (string.IsNullOrEmpty(slot.SourceDesc))
                slot.SourceDesc = "未找到本地缓存";

            result.Add(slot);
        }

        return result;
    }
}
