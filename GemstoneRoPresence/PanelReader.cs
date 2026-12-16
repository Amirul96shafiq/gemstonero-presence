using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace GemstoneRoPresence;

public sealed record OcrPage(IReadOnlyList<OcrWord> Words, double Width, double Height)
{
    public string RawText
    {
        get
        {
            var text = string.Join(
                " ",
                Words.OrderBy(word => word.Y).ThenBy(word => word.X).Select(word => word.Text.Trim()));
            return text.Replace("\r", " ").Replace("\n", " ").Trim();
        }
    }
}

public sealed class PanelReader
{
    readonly OcrEngine? _engine;

    public PanelReader()
    {
        _engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (_engine is not null)
        {
            return;
        }

        var english = new Language("en-US");
        if (OcrEngine.IsLanguageSupported(english))
        {
            _engine = OcrEngine.TryCreateFromLanguage(english);
        }
    }

    public bool IsAvailable => _engine is not null;

    public OcrPage? Recognize(Bitmap crop)
    {
        if (_engine is null)
        {
            return null;
        }

        using var prepared = HideCircleRings(crop);
        using var scaled = Scale(prepared, 4);
        using var software = ToSoftwareBitmap(scaled);
        var result = _engine.RecognizeAsync(software).AsTask().GetAwaiter().GetResult();
        var words = new List<OcrWord>();
        foreach (var line in result.Lines)
        {
            foreach (var word in line.Words)
            {
                var box = word.BoundingRect;
                words.Add(new OcrWord(word.Text, box.X, box.Y, box.Width, box.Height));
            }
        }

        return new OcrPage(words, scaled.Width, scaled.Height);
    }

    static Bitmap HideCircleRings(Bitmap source)
    {
        var copy = new Bitmap(source);
        var left = (int)Math.Round(copy.Width * 0.02);
        var top = (int)Math.Round(copy.Height * 0.32);
        var right = (int)Math.Round(copy.Width * 0.50);
        var bottom = (int)Math.Round(copy.Height * 0.56);
        // The level digits sit inside bright blue rings. Removing those rings lets OCR read them.
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var color = copy.GetPixel(x, y);
                if (color.B > 120 && color.B > color.R + 35 && color.B > color.G + 15)
                {
                    copy.SetPixel(x, y, Color.White);
                }
            }
        }

        return copy;
    }

    static Bitmap Scale(Bitmap source, int factor)
    {
        var scaled = new Bitmap(source.Width * factor, source.Height * factor, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(scaled);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.CompositingQuality = CompositingQuality.HighQuality;
        graphics.DrawImage(source, new Rectangle(0, 0, scaled.Width, scaled.Height));
        return scaled;
    }

    static SoftwareBitmap ToSoftwareBitmap(Bitmap source)
    {
        using var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(copy))
        {
            graphics.DrawImage(source, 0, 0, source.Width, source.Height);
        }

        var bounds = new Rectangle(0, 0, copy.Width, copy.Height);
        var data = copy.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var width = copy.Width;
            var height = copy.Height;
            var rowBytes = width * 4;
            var pixels = new byte[rowBytes * height];
            for (var y = 0; y < height; y++)
            {
                var row = data.Scan0 + (y * data.Stride);
                Marshal.Copy(row, pixels, y * rowBytes, rowBytes);
            }

            for (var index = 3; index < pixels.Length; index += 4)
            {
                pixels[index] = 255;
            }

            return SoftwareBitmap.CreateCopyFromBuffer(
                pixels.AsBuffer(),
                BitmapPixelFormat.Bgra8,
                width,
                height,
                BitmapAlphaMode.Ignore);
        }
        finally
        {
            copy.UnlockBits(data);
        }
    }
}
