using System.Drawing;

namespace Accio.Forms;

internal static class AppIcon
{
    private const string ResourceName = "Accio.ico";

    public static Icon Load(Size size)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream(ResourceName);
        return stream is null ? (Icon)SystemIcons.Application.Clone() : new Icon(stream, size);
    }

    public static Bitmap LoadBitmap(int pixels)
    {
        using var icon = Load(new Size(pixels, pixels));
        return icon.ToBitmap();
    }
}
