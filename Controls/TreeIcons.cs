using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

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

    public static ImageList Create()
    {
        var size = SystemInformation.SmallIconSize;
        var list = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = size };
        list.Images.Add(FolderClosed, StockIcon(SiidFolder, size) ?? DrawFolder(size, open: false));
        list.Images.Add(FolderOpen, StockIcon(SiidFolderOpen, size) ?? DrawFolder(size, open: true));
        list.Images.Add(File, StockIcon(SiidDocNoAssoc, size) ?? DrawFile(size));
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
