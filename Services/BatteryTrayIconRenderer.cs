using System.Runtime.InteropServices;
using LT95Studio.Models;
using Microsoft.Win32;

namespace LT95Studio.Services;

/// <summary>
/// Windows 11 Fluent Design 2 风格系统托盘电量图标渲染器
/// 满画布大圆角电池徽章 + 超大号高对比度居中电量数字，在 16px/20px/24px 任务栏中清晰易读
/// </summary>
public static class BatteryTrayIconRenderer
{
    private const int Size = 32;
    private static readonly object GdiPlusLock = new();
    private static IntPtr _gdiPlusToken;
    private static bool _gdiPlusReady;

    private static bool EnsureGdiPlus()
    {
        if (_gdiPlusReady) return true;
        lock (GdiPlusLock)
        {
            if (_gdiPlusReady) return true;
            var input = new GdiplusStartupInput { GdiplusVersion = 1 };
            int status = GdiplusStartup(out _gdiPlusToken, ref input, IntPtr.Zero);
            _gdiPlusReady = status == 0;
            return _gdiPlusReady;
        }
    }

    public static bool IsSystemLightTaskbar()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("SystemUsesLightTheme") is int val)
                return val != 0;
        }
        catch
        {
            // ignore
        }
        return false;
    }

    public static IntPtr CreateBatteryIcon(bool connected, ConnectionMode mode, int? battery, bool isLightTaskbar)
    {
        if (!EnsureGdiPlus()) return IntPtr.Zero;

        var pixels = RenderPixels(connected, mode, battery, isLightTaskbar);
        return CreateIconFromBgraPixels(pixels, Size, Size);
    }

    internal static byte[] RenderPixels(bool connected, ConnectionMode mode, int? battery, bool isLightTaskbar)
    {
        var buffer = new byte[Size * Size * 4];
        if (!EnsureGdiPlus()) return buffer;

        var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        IntPtr bitmap = IntPtr.Zero;
        IntPtr graphics = IntPtr.Zero;

        try
        {
            // PixelFormat32bppPARGB = 0x000E200B
            if (GdipCreateBitmapFromScan0(Size, Size, Size * 4, 0x000E200B, handle.AddrOfPinnedObject(), out bitmap) != 0)
                return buffer;
            if (GdipGetImageGraphicsContext(bitmap, out graphics) != 0)
                return buffer;

            GdipSetSmoothingMode(graphics, 4);        // SmoothingModeAntiAlias
            GdipSetPixelOffsetMode(graphics, 4);      // PixelOffsetModeHighQuality
            GdipSetCompositingQuality(graphics, 2);   // CompositingQualityHighQuality
            GdipSetTextRenderingHint(graphics, 3);    // TextRenderingHintAntiAliasGridFit
            GdipGraphicsClear(graphics, 0x00000000);

            int pct = connected ? Math.Clamp(battery ?? (mode == ConnectionMode.Usb ? 100 : 0), 0, 100) : -1;
            bool isUsb = connected && mode == ConnectionMode.Usb;

            // Fluent 2 语义色板（确保高饱和度 + 高对比度文字可读性）
            uint outlineColor = isLightTaskbar ? Argb(220, 32, 38, 46) : Argb(235, 235, 240, 248);
            uint mutedOutline = isLightTaskbar ? Argb(170, 96, 106, 120) : Argb(175, 150, 162, 178);
            uint wellBg = isLightTaskbar ? Argb(220, 42, 48, 58) : Argb(215, 26, 32, 42);

            uint fillTop, fillBottom;
            if (!connected)
            {
                fillTop = Argb(190, 90, 98, 112);
                fillBottom = Argb(190, 68, 76, 88);
            }
            else if (isUsb)
            {
                // Fluent Accent Blue（有线供电/满电）
                fillTop = Argb(255, 36, 160, 248);
                fillBottom = Argb(255, 0, 112, 204);
            }
            else if (pct <= 20)
            {
                // Fluent Critical Red
                fillTop = Argb(255, 244, 78, 78);
                fillBottom = Argb(255, 198, 28, 28);
            }
            else if (pct <= 49)
            {
                // Fluent Amber
                fillTop = Argb(255, 242, 168, 24);
                fillBottom = Argb(255, 204, 118, 0);
            }
            else
            {
                // Fluent Emerald Green
                fillTop = Argb(255, 46, 192, 92);
                fillBottom = Argb(255, 20, 146, 64);
            }

            // 满画布 Fluent 大圆角电池主体 (宽 27.5px, 高 24px, 几乎撑满整个托盘图标)
            float bx = 1.0f, by = 4.0f, bw = 27.0f, bh = 24.0f, br = 5.5f;

            // 1) 深色半透明 Fluent 玻璃内底（确保电池未填满部分文字依然清晰）
            FillRoundedRectSolid(graphics, bx + 1.0f, by + 1.0f, bw - 2.0f, bh - 2.0f, br - 0.8f, wellBg);

            // 2) 电池内部水平渐变能量条（按实际电量裁切在圆角内部）
            if (connected && pct > 0)
            {
                float innerX = bx + 2.0f;
                float innerY = by + 2.0f;
                float innerW = bw - 4.0f;
                float innerH = bh - 4.0f;
                float fillW = Math.Max(4.0f, innerW * (pct / 100f));

                IntPtr clipPath = CreateRoundedRectPath(innerX, innerY, innerW, innerH, 3.8f);
                if (clipPath != IntPtr.Zero)
                {
                    try
                    {
                        GdipSetClipPath(graphics, clipPath, 0); // CombineModeReplace
                        FillRectGradient(graphics, innerX, innerY, fillW, innerH, fillTop, fillBottom);
                        GdipResetClip(graphics);
                    }
                    finally
                    {
                        GdipDeletePath(clipPath);
                    }
                }
            }

            // 3) Fluent 外框描边 + 右侧圆润正极胶囊帽
            uint borderCol = connected ? outlineColor : mutedOutline;
            DrawRoundedRectStroke(graphics, bx, by, bw, bh, br, borderCol, 1.8f);
            FillRoundedRectSolid(graphics, bx + bw + 0.8f, by + 7.5f, 2.6f, 9.0f, 1.3f, borderCol);

            // 4) 居中超大号高对比度数字（Bahnschrift / Segoe UI Variable）
            string label = !connected ? "--" : (battery.HasValue ? pct.ToString() : (isUsb ? "100" : "--"));
            float fontSize = label.Length >= 3 ? 14.5f : 18.0f;
            uint textColor = connected ? Argb(255, 255, 255, 255) : Argb(220, 215, 222, 232);
            uint shadowColor = Argb(175, 10, 14, 22);

            // 轻微暗色投影提升在彩色/暗色交界处的锐度
            DrawCenteredText(graphics, label, fontSize, bx, by + 1.0f, bw, bh, shadowColor);
            DrawCenteredText(graphics, label, fontSize, bx, by + 0.2f, bw, bh, textColor);
        }
        finally
        {
            if (graphics != IntPtr.Zero) GdipDeleteGraphics(graphics);
            if (bitmap != IntPtr.Zero) GdipDisposeImage(bitmap);
            if (handle.IsAllocated) handle.Free();
        }

        return buffer;
    }

    private static void DrawCenteredText(IntPtr graphics, string text, float emSize, float x, float y, float w, float h, uint color)
    {
        IntPtr family = IntPtr.Zero;
        IntPtr font = IntPtr.Zero;
        IntPtr format = IntPtr.Zero;
        IntPtr brush = IntPtr.Zero;

        try
        {
            // 3 位数优先用紧凑高挑的 Bahnschrift（Windows 原生字体），2 位数优先用 Segoe UI Variable
            string[] candidates = text.Length >= 3
                ? new[] { "Bahnschrift", "Segoe UI Variable Small", "Segoe UI" }
                : new[] { "Segoe UI Variable Display", "Segoe UI Variable Small", "Bahnschrift", "Segoe UI" };

            foreach (var name in candidates)
            {
                if (GdipCreateFontFamilyFromName(name, IntPtr.Zero, out family) == 0 && family != IntPtr.Zero)
                    break;
            }
            if (family == IntPtr.Zero) return;

            // FontStyleBold = 1, UnitPixel = 2
            if (GdipCreateFont(family, emSize, 1, 2, out font) != 0) return;
            // StringFormatFlagsNoWrap = 0x1000 | StringFormatFlagsNoClip = 0x4000
            if (GdipCreateStringFormat(0x5000, 0, out format) != 0) return;

            GdipSetStringFormatAlign(format, 1);     // Center horizontally
            GdipSetStringFormatLineAlign(format, 1); // Center vertically

            if (GdipCreateSolidFill(color, out brush) != 0) return;

            var rect = new RectF(x - 3f, y, w + 6f, h);
            GdipDrawString(graphics, text, text.Length, font, ref rect, format, brush);
        }
        finally
        {
            if (brush != IntPtr.Zero) GdipDeleteBrush(brush);
            if (format != IntPtr.Zero) GdipDeleteStringFormat(format);
            if (font != IntPtr.Zero) GdipDeleteFont(font);
            if (family != IntPtr.Zero) GdipDeleteFontFamily(family);
        }
    }

    private static IntPtr CreateRoundedRectPath(float x, float y, float w, float h, float r)
    {
        if (GdipCreatePath(0, out IntPtr path) != 0) return IntPtr.Zero;
        float d = Math.Min(r * 2f, Math.Min(w, h));
        if (d <= 0.1f)
        {
            GdipAddPathRectangle(path, x, y, w, h);
            return path;
        }
        GdipAddPathArc(path, x, y, d, d, 180, 90);
        GdipAddPathArc(path, x + w - d, y, d, d, 270, 90);
        GdipAddPathArc(path, x + w - d, y + h - d, d, d, 0, 90);
        GdipAddPathArc(path, x, y + h - d, d, d, 90, 90);
        GdipClosePathFigure(path);
        return path;
    }

    private static void FillRoundedRectSolid(IntPtr graphics, float x, float y, float w, float h, float r, uint color)
    {
        IntPtr path = CreateRoundedRectPath(x, y, w, h, r);
        if (path == IntPtr.Zero) return;
        try
        {
            if (GdipCreateSolidFill(color, out IntPtr brush) == 0)
            {
                GdipFillPath(graphics, brush, path);
                GdipDeleteBrush(brush);
            }
        }
        finally
        {
            GdipDeletePath(path);
        }
    }

    private static void FillRectGradient(IntPtr graphics, float x, float y, float w, float h, uint topColor, uint bottomColor)
    {
        var pt1 = new PointF(x, y);
        var pt2 = new PointF(x, y + h);
        if (GdipCreateLineBrush(ref pt1, ref pt2, topColor, bottomColor, 0, out IntPtr brush) == 0)
        {
            GdipFillRectangle(graphics, brush, x, y, w, h);
            GdipDeleteBrush(brush);
        }
    }

    private static void DrawRoundedRectStroke(IntPtr graphics, float x, float y, float w, float h, float r, uint color, float width)
    {
        IntPtr path = CreateRoundedRectPath(x, y, w, h, r);
        if (path == IntPtr.Zero) return;
        try
        {
            if (GdipCreatePen1(color, width, 2, out IntPtr pen) == 0)
            {
                GdipDrawPath(graphics, pen, path);
                GdipDeletePen(pen);
            }
        }
        finally
        {
            GdipDeletePath(path);
        }
    }

    private static uint Argb(byte a, byte r, byte g, byte b) =>
        ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;

    private static IntPtr CreateIconFromBgraPixels(byte[] bgraPixels, int width, int height)
    {
        var bi = new BITMAPV5HEADER
        {
            bV5Size = (uint)Marshal.SizeOf<BITMAPV5HEADER>(),
            bV5Width = width,
            bV5Height = -height, // top-down DIB
            bV5Planes = 1,
            bV5BitCount = 32,
            bV5Compression = BI_BITFIELDS,
            bV5RedMask = 0x00FF0000,
            bV5GreenMask = 0x0000FF00,
            bV5BlueMask = 0x000000FF,
            bV5AlphaMask = 0xFF000000
        };

        IntPtr hdc = GetDC(IntPtr.Zero);
        IntPtr hColorBitmap = IntPtr.Zero;
        IntPtr hMaskBitmap = IntPtr.Zero;
        try
        {
            hColorBitmap = CreateDIBSection(hdc, ref bi, 0, out IntPtr bitsPtr, IntPtr.Zero, 0);
            if (hColorBitmap == IntPtr.Zero || bitsPtr == IntPtr.Zero)
                return IntPtr.Zero;

            Marshal.Copy(bgraPixels, 0, bitsPtr, bgraPixels.Length);

            hMaskBitmap = CreateBitmap(width, height, 1, 1, IntPtr.Zero);
            var ii = new ICONINFO
            {
                fIcon = true,
                xHotspot = 0,
                yHotspot = 0,
                hbmMask = hMaskBitmap,
                hbmColor = hColorBitmap
            };
            return CreateIconIndirect(ref ii);
        }
        finally
        {
            if (hColorBitmap != IntPtr.Zero) DeleteObject(hColorBitmap);
            if (hMaskBitmap != IntPtr.Zero) DeleteObject(hMaskBitmap);
            if (hdc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, hdc);
        }
    }

    #region GDI+ & Win32 P/Invoke

    private const uint BI_BITFIELDS = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiplusStartupInput
    {
        public uint GdiplusVersion;
        public IntPtr DebugEventCallback;
        public int SuppressBackgroundThread;
        public int SuppressExternalCodecs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointF
    {
        public float X;
        public float Y;
        public PointF(float x, float y) { X = x; Y = y; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectF
    {
        public float X;
        public float Y;
        public float Width;
        public float Height;
        public RectF(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPV5HEADER
    {
        public uint bV5Size;
        public int bV5Width;
        public int bV5Height;
        public ushort bV5Planes;
        public ushort bV5BitCount;
        public uint bV5Compression;
        public uint bV5SizeImage;
        public int bV5XPelsPerMeter;
        public int bV5YPelsPerMeter;
        public uint bV5ClrUsed;
        public uint bV5ClrImportant;
        public uint bV5RedMask;
        public uint bV5GreenMask;
        public uint bV5BlueMask;
        public uint bV5AlphaMask;
        public uint bV5CSType;
        public int bV5Endpoints_rx, bV5Endpoints_ry, bV5Endpoints_rz;
        public int bV5Endpoints_gx, bV5Endpoints_gy, bV5Endpoints_gz;
        public int bV5Endpoints_bx, bV5Endpoints_by, bV5Endpoints_bz;
        public uint bV5GammaRed;
        public uint bV5GammaGreen;
        public uint bV5GammaBlue;
        public uint bV5Intent;
        public uint bV5ProfileData;
        public uint bV5ProfileSize;
        public uint bV5Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [DllImport("gdiplus.dll")]
    private static extern int GdiplusStartup(out IntPtr token, ref GdiplusStartupInput input, IntPtr output);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, IntPtr scan0, out IntPtr bitmap);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageGraphicsContext(IntPtr image, out IntPtr graphics);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteGraphics(IntPtr graphics);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDisposeImage(IntPtr image);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGraphicsClear(IntPtr graphics, uint argb);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetSmoothingMode(IntPtr graphics, int smoothingMode);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetPixelOffsetMode(IntPtr graphics, int pixelOffsetMode);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetCompositingQuality(IntPtr graphics, int compositingQuality);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetTextRenderingHint(IntPtr graphics, int hint);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetClipPath(IntPtr graphics, IntPtr path, int combineMode);

    [DllImport("gdiplus.dll")]
    private static extern int GdipResetClip(IntPtr graphics);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreatePath(int brushMode, out IntPtr path);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeletePath(IntPtr path);

    [DllImport("gdiplus.dll")]
    private static extern int GdipClosePathFigure(IntPtr path);

    [DllImport("gdiplus.dll")]
    private static extern int GdipAddPathRectangle(IntPtr path, float x, float y, float w, float h);

    [DllImport("gdiplus.dll")]
    private static extern int GdipAddPathArc(IntPtr path, float x, float y, float w, float h, float startAngle, float sweepAngle);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateSolidFill(uint color, out IntPtr brush);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateLineBrush(ref PointF pt1, ref PointF pt2, uint color1, uint color2, int wrapMode, out IntPtr lineGradient);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteBrush(IntPtr brush);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreatePen1(uint color, float width, int unit, out IntPtr pen);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeletePen(IntPtr pen);

    [DllImport("gdiplus.dll")]
    private static extern int GdipFillPath(IntPtr graphics, IntPtr brush, IntPtr path);

    [DllImport("gdiplus.dll")]
    private static extern int GdipFillRectangle(IntPtr graphics, IntPtr brush, float x, float y, float width, float height);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDrawPath(IntPtr graphics, IntPtr pen, IntPtr path);

    [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)]
    private static extern int GdipCreateFontFamilyFromName(string name, IntPtr fontCollection, out IntPtr fontFamily);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteFontFamily(IntPtr fontFamily);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateFont(IntPtr fontFamily, float emSize, int style, int unit, out IntPtr font);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteFont(IntPtr font);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateStringFormat(int formatAttributes, int language, out IntPtr format);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteStringFormat(IntPtr format);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetStringFormatAlign(IntPtr format, int align);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetStringFormatLineAlign(IntPtr format, int align);

    [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)]
    private static extern int GdipDrawString(IntPtr graphics, string text, int length, IntPtr font, ref RectF layoutRect, IntPtr stringFormat, IntPtr brush);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPV5HEADER pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint nPlanes, uint nBitCount, IntPtr lpBits);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref ICONINFO piconinfo);

    #endregion
}
