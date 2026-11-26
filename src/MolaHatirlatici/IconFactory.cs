using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MolaHatirlatici;

/// <summary>Göz simgesini kodla çizer; durum rengi değiştikçe ayrı .ico dosyasına gerek kalmaz.</summary>
internal static class IconFactory
{
    public static readonly Color ActiveColor = Color.FromArgb(13, 148, 136);
    public static readonly Color PausedColor = Color.FromArgb(107, 114, 128);

    public static Bitmap CreateEyeBitmap(Color color, int size)
    {
        var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);

        float cx = size / 2f;
        float cy = size / 2f;
        float left = size * 0.06f;
        float right = size * 0.94f;

        using var outline = new GraphicsPath();
        outline.AddBezier(left, cy, size * 0.30f, size * 0.12f, size * 0.70f, size * 0.12f, right, cy);
        outline.AddBezier(right, cy, size * 0.70f, size * 0.88f, size * 0.30f, size * 0.88f, left, cy);
        outline.CloseFigure();

        using var white = new SolidBrush(Color.White);
        using var pen = new Pen(color, size * 0.09f) { LineJoin = LineJoin.Round };
        using var iris = new SolidBrush(color);

        graphics.FillPath(white, outline);
        graphics.DrawPath(pen, outline);

        float r = size * 0.17f;
        graphics.FillEllipse(iris, cx - r, cy - r, 2 * r, 2 * r);

        float glint = r * 0.32f;
        graphics.FillEllipse(white, cx + r * 0.25f - glint, cy - r * 0.35f - glint, 2 * glint, 2 * glint);

        return bitmap;
    }

    public static Icon CreateEyeIcon(Color color, int size = 32)
    {
        using var bitmap = CreateEyeBitmap(color, size);
        IntPtr handle = bitmap.GetHicon();
        try
        {
            // Kopyası kendi tanıtıcısına sahip olur; geçici tanıtıcı hemen serbest bırakılır.
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
