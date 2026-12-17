using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace GemstoneRoPresence;

public static class SyphonIcon
{
    public static Icon Create()
    {
        using var bitmap = CreateBitmap(32);
        var handle = bitmap.GetHicon();
        try
        {
            using var icon = Icon.FromHandle(handle);
            return (Icon)icon.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    public static Bitmap CreateBitmap(int size)
    {
        var dimension = Math.Max(16, size);
        var bitmap = new Bitmap(dimension, dimension, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Transparent);

        var scale = dimension / 32f;
        graphics.ScaleTransform(scale, scale);

        using var ear = new SolidBrush(Color.FromArgb(255, 255, 150, 186));
        graphics.FillEllipse(ear, 4, 1, 9, 12);
        graphics.FillEllipse(ear, 19, 1, 9, 12);

        using var body = new SolidBrush(Color.FromArgb(255, 255, 170, 198));
        graphics.FillEllipse(body, 2, 7, 28, 23);

        using var blush = new SolidBrush(Color.FromArgb(90, 220, 90, 120));
        graphics.FillEllipse(blush, 5, 18, 5, 3);
        graphics.FillEllipse(blush, 22, 18, 5, 3);

        using var white = new SolidBrush(Color.White);
        graphics.FillEllipse(white, 8, 13, 6, 7);
        graphics.FillEllipse(white, 18, 13, 6, 7);

        using var pupil = new SolidBrush(Color.FromArgb(255, 72, 42, 64));
        graphics.FillEllipse(pupil, 11, 16, 3, 3);
        graphics.FillEllipse(pupil, 20, 16, 3, 3);

        using var smile = new Pen(Color.FromArgb(255, 168, 72, 104), 1.2f);
        graphics.DrawArc(smile, 12, 19, 8, 5, 15, 150);
        return bitmap;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool DestroyIcon(IntPtr handle);
}
