using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Drawing.Text;
using System.Windows.Forms;
using Accio.Services.Core;

namespace Accio.Controls;

internal static class TreeIcons
{
    public const string FolderClosed = "folder";
    public const string FolderOpen = "folder-open";
    public const string File = "file";

    private const uint SiidDocNoAssoc = 0;
    private const uint SiidFolder = 3;
    private const uint SiidFolderOpen = 4;
    private const uint ShgsiIcon = 0x000000100;
    private const uint ShgsiSmallIcon = 0x000000001;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StockIconInfo
    {
        public uint cbSize;
        public IntPtr hIcon;
        public int iSysImageIndex;
        public int iIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szPath;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetStockIconInfo(uint siid, uint uFlags, ref StockIconInfo psii);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static readonly Dictionary<string, (string Label, Color Color)> Badges = new(StringComparer.OrdinalIgnoreCase)
    {
        [".sql"] = ("SQL", Color.FromArgb(214, 108, 38)),
        [".txt"] = ("TXT", Color.FromArgb(110, 120, 130)),
        [".md"] = ("MD", Color.FromArgb(60, 70, 85)),
        [".csv"] = ("CSV", Color.FromArgb(33, 140, 72)),
        [".json"] = ("{ }", Color.FromArgb(190, 150, 20)),
        [".xml"] = ("XML", Color.FromArgb(0, 120, 180)),
        [".yml"] = ("YML", Color.FromArgb(170, 40, 60)),
        [".yaml"] = ("YML", Color.FromArgb(170, 40, 60)),
        [".ini"] = ("INI", Color.FromArgb(120, 90, 160)),
        [".cfg"] = ("CFG", Color.FromArgb(120, 90, 160)),
        [".conf"] = ("CNF", Color.FromArgb(120, 90, 160)),
        [".log"] = ("LOG", Color.FromArgb(140, 110, 80)),
        [".ps1"] = ("PS", Color.FromArgb(1, 36, 86)),
        [".bat"] = ("BAT", Color.FromArgb(40, 40, 40)),
        [".cmd"] = ("CMD", Color.FromArgb(40, 40, 40)),
        [".sh"] = ("SH", Color.FromArgb(30, 110, 50)),
        [".py"] = ("PY", Color.FromArgb(55, 118, 171)),
    };

    public static string ForFile(string name)
    {
        var ext = Path.GetExtension(name);
        return string.IsNullOrEmpty(ext) || !FileTreeService.AllowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)
            ? File
            : "ext" + ext.ToLowerInvariant();
    }

    public static ImageList Create()
    {
        var size = SystemInformation.SmallIconSize;
        var list = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = size };
        list.Images.Add(FolderClosed, StockIcon(SiidFolder, size) ?? DrawFolder(size, open: false));
        list.Images.Add(FolderOpen, StockIcon(SiidFolderOpen, size) ?? DrawFolder(size, open: true));
        list.Images.Add(File, StockIcon(SiidDocNoAssoc, size) ?? DrawFile(size));

        using var unknown = AssociatedIcon(".accio-unknown-type", size);
        using var noAssoc = StockIcon(SiidDocNoAssoc, size);
        var text = AssociatedIcon(".txt", size);
        if (text is not null && IsBlank(text, unknown, noAssoc))
        {
            text.Dispose();
            text = null;
        }

        foreach (var ext in FileTreeService.AllowedExtensions)
        {
            var key = "ext" + ext.ToLowerInvariant();
            if (list.Images.ContainsKey(key))
            {
                continue;
            }

            var icon = AssociatedIcon(ext, size);
            if (icon is null || IsBlank(icon, unknown, noAssoc))
            {
                icon?.Dispose();
                icon = text is null ? DrawBadge(size, ext) : new Bitmap(text);
            }
            list.Images.Add(key, icon);
        }
        text?.Dispose();
        return list;
    }

    private static Bitmap? StockIcon(uint siid, Size size)
    {
        try
        {
            var info = new StockIconInfo { cbSize = (uint)Marshal.SizeOf<StockIconInfo>() };
            if (SHGetStockIconInfo(siid, ShgsiIcon | ShgsiSmallIcon, ref info) != 0 || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                using var icon = Icon.FromHandle(info.hIcon);
                using var raw = icon.ToBitmap();
                var bmp = new Bitmap(size.Width, size.Height);
                using var g = Graphics.FromImage(bmp);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(raw, new Rectangle(Point.Empty, size));
                return bmp;
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileInfo
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref ShFileInfo psfi, uint cbFileInfo, uint uFlags);

    private static Bitmap? AssociatedIcon(string ext, Size size)
    {
        try
        {
            var info = new ShFileInfo();
            var result = SHGetFileInfo("file" + ext, 0x80, ref info, (uint)Marshal.SizeOf<ShFileInfo>(), 0x100 | 0x1 | 0x10);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                using var icon = Icon.FromHandle(info.hIcon);
                using var raw = icon.ToBitmap();
                var bmp = new Bitmap(size.Width, size.Height);
                using var g = Graphics.FromImage(bmp);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(raw, new Rectangle(Point.Empty, size));
                return bmp;
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            return null;
        }
    }

    private static bool IsBlank(Bitmap icon, params Bitmap?[] blanks)
    {
        foreach (var blank in blanks)
        {
            if (blank is not null && Looks(icon, blank))
            {
                return true;
            }
        }
        return false;
    }

    private static bool Looks(Bitmap a, Bitmap b)
    {
        if (a.Size != b.Size)
        {
            return false;
        }

        long diff = 0;
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                var p = a.GetPixel(x, y);
                var q = b.GetPixel(x, y);
                diff += Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) + Math.Abs(p.A - q.A);
            }
        }
        return diff / (double)(a.Width * a.Height) < 12;
    }

    internal static Bitmap DrawBadge(Size size, string ext)
    {
        var (label, color) = Badges.TryGetValue(ext, out var badge)
            ? badge
            : (ext.TrimStart('.').ToUpperInvariant(), Color.FromArgb(110, 120, 130));
        if (label.Length > 3)
        {
            label = label[..3];
        }

        var bmp = new Bitmap(size.Width, size.Height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float w = size.Width, h = size.Height;
        float left = w * 0.16f, right = w * 0.84f, top = h * 0.04f, bottom = h * 0.96f, fold = w * 0.26f;

        using (var page = new GraphicsPath())
        {
            page.AddPolygon(new[] { new PointF(left, top), new PointF(right - fold, top), new PointF(right, top + fold), new PointF(right, bottom), new PointF(left, bottom) });
            g.FillPath(Brushes.White, page);
            using var border = new Pen(Color.FromArgb(150, 150, 150), Math.Max(1f, w / 16f));
            g.DrawPath(border, page);
        }

        using (var band = new SolidBrush(color))
        {
            g.FillRectangle(band, 0, h * 0.46f, w, h * 0.42f);
        }

        var fontPx = label.Length >= 3 ? h * 0.34f : h * 0.4f;
        using var font = new Font("Segoe UI", fontPx, FontStyle.Bold, GraphicsUnit.Pixel);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(label, font, Brushes.White, new RectangleF(-w * 0.1f, h * 0.46f, w * 1.2f, h * 0.42f), sf);
        return bmp;
    }

    private static Bitmap DrawFolder(Size size, bool open)
    {
        var bmp = new Bitmap(size.Width, size.Height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float w = size.Width, h = size.Height;
        using var back = new SolidBrush(Color.FromArgb(230, 180, 60));
        using var front = new SolidBrush(Color.FromArgb(250, 205, 90));
        g.FillRectangle(back, w * 0.05f, h * 0.2f, w * 0.4f, h * 0.15f);
        g.FillRectangle(back, w * 0.05f, h * 0.3f, w * 0.9f, h * 0.55f);
        if (open)
        {
            g.FillPolygon(front, new[] { new PointF(w * 0.2f, h * 0.45f), new PointF(w * 0.98f, h * 0.45f), new PointF(w * 0.8f, h * 0.85f), new PointF(w * 0.02f, h * 0.85f) });
        }
        else
        {
            g.FillRectangle(front, w * 0.05f, h * 0.4f, w * 0.9f, h * 0.45f);
        }
        return bmp;
    }

    private static Bitmap DrawFile(Size size)
    {
        var bmp = new Bitmap(size.Width, size.Height);
        using var g = Graphics.FromImage(bmp);
        float w = size.Width, h = size.Height;
        g.FillRectangle(Brushes.White, w * 0.2f, h * 0.08f, w * 0.6f, h * 0.84f);
        using var pen = new Pen(Color.Gray);
        g.DrawRectangle(pen, w * 0.2f, h * 0.08f, w * 0.6f, h * 0.84f);
        return bmp;
    }
}
