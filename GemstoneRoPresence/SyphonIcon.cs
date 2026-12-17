using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GemstoneRoPresence;

/// <summary>
/// The lightly cleaned SG badge (ribbon sparkles and the stars under the letters removed),
/// embedded from Assets\syphon-badge.ico. The drawn pink face is only a fallback.
/// </summary>
public static class SyphonIcon
{
    const string ResourceName = "GemstoneRoPresence.Assets.syphon-badge.ico";

    static readonly Lazy<Badge?> Embedded = new(LoadEmbedded, LazyThreadSafetyMode.ExecutionAndPublication);

    public static Icon Create()
    {
        var badge = Embedded.Value;
        if (badge is not null)
        {
            try
            {
                // Ask for the tray's small-icon size so Windows gets the matching frame.
                var traySize = SystemInformation.SmallIconSize;
                using var stream = new MemoryStream(badge.Bytes, writable: false);
                using var icon = new Icon(stream, traySize.Width, traySize.Height);
                return (Icon)icon.Clone();
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or ExternalException)
            {
            }
        }

        using var bitmap = DrawPlaceholder(32);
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
        var badge = Embedded.Value;
        if (badge is not null)
        {
            try
            {
                return badge.CreateBitmap(dimension);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or ExternalException or InvalidDataException)
            {
            }
        }

        return DrawPlaceholder(dimension);
    }

    static Badge? LoadEmbedded()
    {
        try
        {
            using var stream = typeof(SyphonIcon).Assembly.GetManifestResourceStream(ResourceName);
            if (stream is null)
            {
                return null;
            }

            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return Badge.Parse(buffer.ToArray());
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or BadImageFormatException)
        {
            return null;
        }
    }

    static Bitmap DrawPlaceholder(int dimension)
    {
        var bitmap = new Bitmap(dimension, dimension, PixelFormat.Format32bppArgb);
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

    sealed class Badge
    {
        readonly record struct Frame(int Width, int Offset, int Length);

        readonly Frame[] _frames;

        Badge(byte[] bytes, Frame[] frames)
        {
            Bytes = bytes;
            _frames = frames;
        }

        public byte[] Bytes { get; }

        public static Badge? Parse(byte[] bytes)
        {
            if (bytes.Length < 6 || BitConverter.ToUInt16(bytes, 0) != 0 || BitConverter.ToUInt16(bytes, 2) != 1)
            {
                return null;
            }

            int count = BitConverter.ToUInt16(bytes, 4);
            var frames = new List<Frame>();
            for (var i = 0; i < count; i++)
            {
                var entry = 6 + 16 * i;
                if (entry + 16 > bytes.Length)
                {
                    break;
                }

                var width = bytes[entry] == 0 ? 256 : bytes[entry];
                var length = BitConverter.ToInt32(bytes, entry + 8);
                var offset = BitConverter.ToInt32(bytes, entry + 12);
                if (length <= 0 || offset < 0 || offset + length > bytes.Length)
                {
                    continue;
                }

                frames.Add(new Frame(width, offset, length));
            }

            return frames.Count == 0 ? null : new Badge(bytes, frames.OrderBy(frame => frame.Width).ToArray());
        }

        public Bitmap CreateBitmap(int dimension)
        {
            var frame = PickFrame(dimension);
            using var source = DecodeFrame(frame);
            if (source.Width == dimension && source.Height == dimension)
            {
                return CopyPixels(source);
            }

            // No exact frame: scale the closest one, keeping proportions (square frames stay square).
            var scaled = new Bitmap(dimension, dimension, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(scaled);
            graphics.Clear(Color.Transparent);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            using var attributes = new ImageAttributes();
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            graphics.DrawImage(
                source,
                new Rectangle(0, 0, dimension, dimension),
                0,
                0,
                source.Width,
                source.Height,
                GraphicsUnit.Pixel,
                attributes);
            return scaled;
        }

        Frame PickFrame(int dimension)
        {
            foreach (var frame in _frames)
            {
                if (frame.Width == dimension)
                {
                    return frame;
                }
            }

            // Closest frame; on a tie prefer the larger one so it is scaled down, not up.
            return _frames
                .OrderBy(frame => Math.Abs(frame.Width - dimension))
                .ThenByDescending(frame => frame.Width)
                .First();
        }

        // Copy the decoded pixels verbatim. Drawing the image instead lets GDI+ apply
        // colour correction, which shifts the badge colours by a few levels.
        static Bitmap CopyPixels(Image image)
        {
            using var source = image is Bitmap bitmap ? null : new Bitmap(image);
            var from = (image as Bitmap) ?? source!;
            var copy = new Bitmap(from.Width, from.Height, PixelFormat.Format32bppArgb);
            var rect = new Rectangle(0, 0, from.Width, from.Height);
            var srcData = from.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var dstData = copy.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                var rowBytes = from.Width * 4;
                var row = new byte[rowBytes];
                for (var y = 0; y < from.Height; y++)
                {
                    Marshal.Copy(srcData.Scan0 + y * srcData.Stride, row, 0, rowBytes);
                    Marshal.Copy(row, 0, dstData.Scan0 + y * dstData.Stride, rowBytes);
                }
            }
            finally
            {
                from.UnlockBits(srcData);
                copy.UnlockBits(dstData);
            }

            return copy;
        }
        Bitmap DecodeFrame(Frame frame)
        {
            var png = frame.Length > 8 && Bytes[frame.Offset] == 0x89 && Bytes[frame.Offset + 1] == 0x50;
            if (png)
            {
                using var stream = new MemoryStream(Bytes, frame.Offset, frame.Length, writable: false);
                using var image = Image.FromStream(stream);
                return CopyPixels(image);
            }

            // BMP (DIB) frame: wrap the whole icon and let System.Drawing pick this size.
            using var whole = new MemoryStream(Bytes, writable: false);
            using var icon = new Icon(whole, frame.Width, frame.Width);
            return icon.ToBitmap();
        }
    }
}
