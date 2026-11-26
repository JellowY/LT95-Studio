using System.Runtime.InteropServices.WindowsRuntime;
using LT95Studio.Models;
using LT95Studio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace LT95Studio.Pages;

public sealed partial class ScreenPage : Page
{
    private readonly DispatcherTimer _playTimer;
    private List<TftSlotInfo> _slots = new();
    private List<BitmapImage> _cachedFrames = new();
    private int _currentFrameIdx;
    private bool _isPlaying = true;
    private bool _isCustomImageMode;
    private byte[] _customBgra = Array.Empty<byte>();
    private bool _suppress;

    private KeyboardProfile Profile => App.Store.Data.ActiveProfile;

    public ScreenPage()
    {
        InitializeComponent();

        _playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(66) };
        _playTimer.Tick += (_, _) =>
        {
            if (!_isPlaying || _isCustomImageMode || _cachedFrames.Count <= 1) return;
            _currentFrameIdx = (_currentFrameIdx + 1) % _cachedFrames.Count;
            ShowCurrentFrame();
        };

        Loaded += (_, _) => LoadLibraryAndSelect(Math.Clamp(Profile.ActiveScreenSlot, 0, 2));
        Unloaded += (_, _) => _playTimer.Stop();
    }

    private void LoadLibraryAndSelect(int slotIndex)
    {
        _slots = TftScreenLibraryService.LoadSlots();
        _suppress = true;
        SlotsGrid.ItemsSource = null;
        SlotsGrid.ItemsSource = _slots;
        SlotsGrid.SelectedIndex = Math.Clamp(slotIndex, 0, Math.Max(0, _slots.Count - 1));
        _suppress = false;

        LoadSlotPreview(Math.Clamp(slotIndex, 0, Math.Max(0, _slots.Count - 1)));
    }

    private void LoadSlotPreview(int slotIndex)
    {
        _isCustomImageMode = false;
        _playTimer.Stop();
        _cachedFrames.Clear();
        _currentFrameIdx = 0;

        if (slotIndex < 0 || slotIndex >= _slots.Count) return;
        var slot = _slots[slotIndex];

        ActiveSlotBadge.Text = $"当前：{slot.Title}";
        SlotInfoSummary.Text = $"{slot.SourceDesc} · 共 {slot.FrameCount} 帧（上限 {slot.MaxFrames} 帧）";
        PickedFileText.Text = $"当前正在预览 {slot.Title} 原图";
        DropZoneTitleText.Text = "拖拽图片到此处，或点击选择本地图片";

        if (slot.FramePaths.Count > 0)
        {
            foreach (var p in slot.FramePaths)
            {
                _cachedFrames.Add(new BitmapImage(new Uri(p)));
            }
        }
        else if (!string.IsNullOrEmpty(slot.FallbackGifPath))
        {
            _cachedFrames.Add(new BitmapImage(new Uri(slot.FallbackGifPath)));
        }

        _suppress = true;
        FrameSlider.Minimum = 0;
        FrameSlider.Maximum = Math.Max(0, _cachedFrames.Count - 1);
        FrameSlider.Value = 0;
        FrameSlider.IsEnabled = _cachedFrames.Count > 1;
        PlayPauseBtn.IsEnabled = _cachedFrames.Count > 1;
        _suppress = false;

        ShowCurrentFrame();

        if (_cachedFrames.Count > 1 && _isPlaying)
        {
            _playTimer.Start();
        }
    }

    private void ShowCurrentFrame()
    {
        if (_cachedFrames.Count == 0)
        {
            PreviewImage.Source = null;
            FrameCounterText.Text = "0 / 0";
            return;
        }
        _currentFrameIdx = Math.Clamp(_currentFrameIdx, 0, _cachedFrames.Count - 1);
        PreviewImage.Source = _cachedFrames[_currentFrameIdx];
        FrameCounterText.Text = $"{_currentFrameIdx + 1} / {_cachedFrames.Count}";

        _suppress = true;
        FrameSlider.Value = _currentFrameIdx;
        _suppress = false;
    }

    private async void SlotsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || !IsLoaded || SlotsGrid.SelectedIndex < 0) return;
        int idx = SlotsGrid.SelectedIndex;
        Profile.ActiveScreenSlot = idx;
        App.Store.Save();
        LoadSlotPreview(idx);

        if (App.Hid.Status.Connected && App.Hid.Status.Mode == ConnectionMode.Usb)
        {
            var res = await App.Hid.SwitchScreenSlotAsync(idx);
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
    }

    private void PlayPauseBtn_Click(object sender, RoutedEventArgs e)
    {
        _isPlaying = !_isPlaying;
        if (_isPlaying)
        {
            PlayPauseIcon.Glyph = "\uE769";
            PlayPauseLabel.Text = "暂停";
            if (_cachedFrames.Count > 1 && !_isCustomImageMode) _playTimer.Start();
        }
        else
        {
            PlayPauseIcon.Glyph = "\uE768";
            PlayPauseLabel.Text = "播放";
            _playTimer.Stop();
        }
    }

    private void FrameSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_suppress || _isCustomImageMode || _cachedFrames.Count <= 1) return;
        _currentFrameIdx = (int)FrameSlider.Value;
        ShowCurrentFrame();
    }

    private void FpsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_playTimer == null || FpsCombo.SelectedItem is not ComboBoxItem item) return;
        if (int.TryParse(item.Tag as string, out int ms))
        {
            _playTimer.Interval = TimeSpan.FromMilliseconds(ms);
        }
    }

    private void ReloadSlotsBtn_Click(object sender, RoutedEventArgs e)
    {
        LoadLibraryAndSelect(Math.Clamp(Profile.ActiveScreenSlot, 0, 2));
        App.CurrentWindow?.ShowToast("已重新扫描本地键盘 TFT 屏库");
    }

    private void RestoreSlotPreviewBtn_Click(object sender, RoutedEventArgs e)
    {
        LoadSlotPreview(Math.Clamp(Profile.ActiveScreenSlot, 0, 2));
    }

    private async void PickImageBtn_Click(object sender, RoutedEventArgs e)
    {
        await PickLocalImageAsync();
    }

    private async void DropZone_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        await PickLocalImageAsync();
    }

    private void DropZone_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = "松开以载入 240×135 屏幕预览";
        }
    }

    private async void DropZone_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        var items = await e.DataView.GetStorageItemsAsync();
        if (items.FirstOrDefault() is StorageFile file)
        {
            string ext = Path.GetExtension(file.Name).ToLowerInvariant();
            if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif")
            {
                await LoadCustomImageFileAsync(file);
            }
            else
            {
                App.CurrentWindow?.ShowToast("仅支持 PNG / JPG / BMP / GIF 图片格式", true);
            }
        }
    }

    private async Task PickLocalImageAsync()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".bmp");
        picker.FileTypeFilter.Add(".gif");

        if (App.CurrentWindow != null)
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.CurrentWindow));

        var file = await picker.PickSingleFileAsync();
        if (file == null) return;
        await LoadCustomImageFileAsync(file);
    }

    private async Task LoadCustomImageFileAsync(StorageFile file)
    {
        _customBgra = await DecodeFileToBgraAsync(file);
        _isCustomImageMode = true;
        _playTimer.Stop();

        var wb = new WriteableBitmap(Lt95Layout.ScreenWidth, Lt95Layout.ScreenHeight);
        using (var stream = wb.PixelBuffer.AsStream())
            stream.Write(_customBgra, 0, _customBgra.Length);

        PreviewImage.Source = wb;
        FrameCounterText.Text = "自定义图";
        PickedFileText.Text = $"已载入自定义图片：{file.Name}";
        DropZoneTitleText.Text = $"已就绪：{file.Name}（点击或拖入新图片可替换）";
    }

    private static async Task<byte[]> DecodeFileToBgraAsync(StorageFile file)
    {
        using var ras = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(ras);
        var transform = new BitmapTransform
        {
            ScaledWidth = (uint)Lt95Layout.ScreenWidth,
            ScaledHeight = (uint)Lt95Layout.ScreenHeight,
            InterpolationMode = BitmapInterpolationMode.Fant
        };
        var pixelData = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Straight,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage);
        return pixelData.DetachPixelData();
    }

    private async void SyncTimeBtn_Click(object sender, RoutedEventArgs e)
    {
        SyncTimeBtn.IsEnabled = false;
        try
        {
            var res = await App.Hid.SyncScreenTimeAsync(Profile.ActiveScreenSlot);
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
        finally
        {
            SyncTimeBtn.IsEnabled = true;
        }
    }

    private async void UploadBtn_Click(object sender, RoutedEventArgs e)
    {
        UploadBtn.IsEnabled = false;
        try
        {
            byte[] bgra;
            if (_isCustomImageMode && _customBgra.Length >= Lt95Layout.ScreenWidth * Lt95Layout.ScreenHeight * 4)
            {
                bgra = _customBgra;
            }
            else
            {
                int slotIdx = Math.Clamp(Profile.ActiveScreenSlot, 0, Math.Max(0, _slots.Count - 1));
                var slot = _slots[slotIdx];
                string? framePath = slot.FramePaths.ElementAtOrDefault(_currentFrameIdx) ?? slot.CoverPath;
                if (string.IsNullOrEmpty(framePath) || !File.Exists(framePath))
                {
                    App.CurrentWindow?.ShowToast("当前槽位没有可上传的图像文件", true);
                    return;
                }
                var sf = await StorageFile.GetFileFromPathAsync(framePath);
                bgra = await DecodeFileToBgraAsync(sf);
            }

            int pixels = Lt95Layout.ScreenWidth * Lt95Layout.ScreenHeight;
            var rgb565 = new byte[pixels * 2];
            for (int i = 0, p = 0; i < pixels * 4; i += 4, p += 2)
            {
                int b = bgra[i] >> 3;
                int g = bgra[i + 1] >> 2;
                int r = bgra[i + 2] >> 3;
                int val = (r << 11) | (g << 5) | b;
                rgb565[p] = (byte)((val >> 8) & 0xFF);
                rgb565[p + 1] = (byte)(val & 0xFF);
            }
            var res = await App.Hid.UploadScreenImageAsync(Profile.ActiveScreenSlot, rgb565, 1, 100);
            App.CurrentWindow?.ShowToast(res.Message, !res.Ok);
        }
        finally
        {
            UploadBtn.IsEnabled = true;
        }
    }
}
