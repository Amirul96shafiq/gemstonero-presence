using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using WinRT;

namespace GemstoneRoPresence;

public static class PanelLayout
{
    public const int ReferenceWidth = 1919;
    public const int ReferenceHeight = 1079;
    public const int Width = 320;
    public const int Height = 175;
}

public static class WindowCapture
{
    const uint PrintWindowFullContent = 2;
    const int CaptureTimeoutMilliseconds = 500;
    static readonly Guid GraphicsCaptureItemIid = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    static readonly Guid DxgiDeviceIid = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");

    public static Rectangle BasicInfoRectangle(int clientWidth, int clientHeight)
    {
        if (clientWidth <= 0 || clientHeight <= 0)
        {
            return Rectangle.Empty;
        }

        var cropWidth = (int)Math.Round(PanelLayout.Width * (clientWidth / (double)PanelLayout.ReferenceWidth));
        var cropHeight = (int)Math.Round(PanelLayout.Height * (clientHeight / (double)PanelLayout.ReferenceHeight));
        cropWidth = Math.Clamp(cropWidth, 1, clientWidth);
        cropHeight = Math.Clamp(cropHeight, 1, clientHeight);
        return new Rectangle(0, 0, cropWidth, cropHeight);
    }

    public static Bitmap? CaptureBasicInfo(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        using (var captured = TryCaptureClient(hwnd))
        {
            var crop = CropBasicInfo(captured);
            if (crop is not null && !IsMostlyBlack(crop))
            {
                return crop;
            }

            crop?.Dispose();
        }

        using var printed = TryPrintClient(hwnd);
        var printedCrop = CropBasicInfo(printed);
        if (printedCrop is null || IsMostlyBlack(printedCrop))
        {
            printedCrop?.Dispose();
            return null;
        }

        return printedCrop;
    }

    public static Bitmap? CropBasicInfo(Bitmap? client)
    {
        if (client is null)
        {
            return null;
        }

        var crop = BasicInfoRectangle(client.Width, client.Height);
        if (crop.IsEmpty)
        {
            return null;
        }

        return client.Clone(crop, PixelFormat.Format32bppArgb);
    }

    static Bitmap? TryCaptureClient(IntPtr hwnd)
    {
        if (!TryGetRects(hwnd, out var windowRect, out var clientOrigin, out var clientSize))
        {
            return null;
        }

        GraphicsCaptureItem? item = null;
        Direct3D11CaptureFramePool? pool = null;
        GraphicsCaptureSession? session = null;
        IDirect3DDevice? device = null;
        Direct3D11CaptureFrame? latest = null;
        using var arrived = new ManualResetEventSlim(false);
        TypedEventHandler<Direct3D11CaptureFramePool, object>? handler = null;
        try
        {
            device = CreateDevice();
            item = CreateItemForWindow(hwnd);
            var size = item.Size;
            if (size.Width <= 0 || size.Height <= 0)
            {
                return null;
            }

            pool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                device,
                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                2,
                size);
            handler = (sender, _) =>
            {
                var next = sender.TryGetNextFrame();
                if (next is null)
                {
                    return;
                }

                var previous = Interlocked.Exchange(ref latest, next);
                previous?.Dispose();
                try
                {
                    arrived.Set();
                }
                catch (ObjectDisposedException)
                {
                    // The wait already ended.
                }
            };
            pool.FrameArrived += handler;
            session = pool.CreateCaptureSession(item);
            session.IsCursorCaptureEnabled = false;
            session.IsBorderRequired = false;
            session.StartCapture();
            if (!arrived.Wait(TimeSpan.FromMilliseconds(CaptureTimeoutMilliseconds)))
            {
                return null;
            }

            var frame = Interlocked.Exchange(ref latest, null);
            if (frame is null)
            {
                return null;
            }

            try
            {
                using var windowBitmap = CopySurface(frame.Surface);
                return windowBitmap is null
                    ? null
                    : CropClientArea(windowBitmap, windowRect, clientOrigin, clientSize);
            }
            finally
            {
                frame.Dispose();
            }
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (pool is not null && handler is not null)
            {
                pool.FrameArrived -= handler;
            }

            session?.Dispose();
            pool?.Dispose();
            var leftover = Interlocked.Exchange(ref latest, null);
            leftover?.Dispose();
            device?.Dispose();
        }
    }

    static Bitmap? CropClientArea(Bitmap windowBitmap, RECT windowRect, Point clientOrigin, Size clientSize)
    {
        Rectangle clientRect;
        if (windowBitmap.Width == clientSize.Width && windowBitmap.Height == clientSize.Height)
        {
            clientRect = new Rectangle(0, 0, clientSize.Width, clientSize.Height);
        }
        else
        {
            var windowWidth = windowRect.Right - windowRect.Left;
            var windowHeight = windowRect.Bottom - windowRect.Top;
            if (windowWidth <= 0 || windowHeight <= 0)
            {
                return null;
            }

            var scaleX = windowBitmap.Width / (double)windowWidth;
            var scaleY = windowBitmap.Height / (double)windowHeight;
            var x = (int)Math.Round((clientOrigin.X - windowRect.Left) * scaleX);
            var y = (int)Math.Round((clientOrigin.Y - windowRect.Top) * scaleY);
            var width = (int)Math.Round(clientSize.Width * scaleX);
            var height = (int)Math.Round(clientSize.Height * scaleY);
            clientRect = Rectangle.Intersect(
                new Rectangle(x, y, width, height),
                new Rectangle(0, 0, windowBitmap.Width, windowBitmap.Height));
        }

        if (clientRect.Width <= 0 || clientRect.Height <= 0)
        {
            return null;
        }

        return windowBitmap.Clone(clientRect, PixelFormat.Format32bppArgb);
    }

    static Bitmap? CopySurface(IDirect3DSurface surface)
    {
        var software = SoftwareBitmap.CreateCopyFromSurfaceAsync(surface).AsTask().GetAwaiter().GetResult();
        try
        {
            if (software.BitmapPixelFormat == BitmapPixelFormat.Bgra8)
            {
                return ToGdiBitmap(software);
            }

            using var converted = SoftwareBitmap.Convert(
                software,
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied);
            return ToGdiBitmap(converted);
        }
        finally
        {
            software.Dispose();
        }
    }

    static Bitmap ToGdiBitmap(SoftwareBitmap software)
    {
        var width = software.PixelWidth;
        var height = software.PixelHeight;
        var rowBytes = width * 4;
        var pixels = new byte[rowBytes * height];
        software.CopyToBuffer(pixels.AsBuffer());
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var data = bitmap.LockBits(
            new Rectangle(0, 0, width, height),
            ImageLockMode.WriteOnly,
            PixelFormat.Format32bppArgb);
        try
        {
            for (var y = 0; y < height; y++)
            {
                Marshal.Copy(pixels, y * rowBytes, data.Scan0 + (y * data.Stride), rowBytes);
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        return bitmap;
    }

    static GraphicsCaptureItem CreateItemForWindow(IntPtr hwnd)
    {
        var factory = ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem");
        try
        {
            var interop = factory.AsInterface<IGraphicsCaptureItemInterop>();
            var iid = GraphicsCaptureItemIid;
            var abi = interop.CreateForWindow(hwnd, ref iid);
            try
            {
                return GraphicsCaptureItem.FromAbi(abi);
            }
            finally
            {
                Marshal.Release(abi);
            }
        }
        finally
        {
            factory.Dispose();
        }
    }

    static IDirect3DDevice CreateDevice()
    {
        var hr = D3D11CreateDevice(
            IntPtr.Zero,
            1,
            IntPtr.Zero,
            0x20,
            IntPtr.Zero,
            0,
            7,
            out var devicePointer,
            out _,
            out var contextPointer);
        if (hr < 0)
        {
            hr = D3D11CreateDevice(
                IntPtr.Zero,
                5,
                IntPtr.Zero,
                0x20,
                IntPtr.Zero,
                0,
                7,
                out devicePointer,
                out _,
                out contextPointer);
        }

        Marshal.ThrowExceptionForHR(hr);
        Marshal.Release(contextPointer);
        var iid = DxgiDeviceIid;
        hr = Marshal.QueryInterface(devicePointer, ref iid, out var dxgiDevice);
        Marshal.Release(devicePointer);
        Marshal.ThrowExceptionForHR(hr);
        try
        {
            hr = CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out var graphicsDevice);
            Marshal.ThrowExceptionForHR(hr);
            try
            {
                return MarshalInterface<IDirect3DDevice>.FromAbi(graphicsDevice);
            }
            finally
            {
                Marshal.Release(graphicsDevice);
            }
        }
        finally
        {
            Marshal.Release(dxgiDevice);
        }
    }

    static Bitmap? TryPrintClient(IntPtr hwnd)
    {
        if (!TryGetRects(hwnd, out var windowRect, out var clientOrigin, out var clientSize))
        {
            return null;
        }

        var windowWidth = windowRect.Right - windowRect.Left;
        var windowHeight = windowRect.Bottom - windowRect.Top;
        if (windowWidth <= 0 || windowHeight <= 0)
        {
            return null;
        }

        Bitmap? windowBitmap = new Bitmap(windowWidth, windowHeight, PixelFormat.Format32bppArgb);
        try
        {
            using var graphics = Graphics.FromImage(windowBitmap);
            var hdc = graphics.GetHdc();
            try
            {
                PrintWindow(hwnd, hdc, PrintWindowFullContent);
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }

            if (windowBitmap.Width == clientSize.Width && windowBitmap.Height == clientSize.Height)
            {
                var sameSize = windowBitmap;
                windowBitmap = null;
                return sameSize;
            }

            var offsetX = clientOrigin.X - windowRect.Left;
            var offsetY = clientOrigin.Y - windowRect.Top;
            var clientRect = new Rectangle(offsetX, offsetY, clientSize.Width, clientSize.Height);
            var bounds = new Rectangle(0, 0, windowBitmap.Width, windowBitmap.Height);
            if (!bounds.Contains(clientRect))
            {
                return null;
            }

            return windowBitmap.Clone(clientRect, PixelFormat.Format32bppArgb);
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            windowBitmap?.Dispose();
        }
    }

    static bool TryGetRects(IntPtr hwnd, out RECT windowRect, out Point clientOrigin, out Size clientSize)
    {
        clientOrigin = Point.Empty;
        clientSize = Size.Empty;
        windowRect = default;
        if (!GetWindowRect(hwnd, out windowRect) || !GetClientRect(hwnd, out var clientRect))
        {
            return false;
        }

        var origin = new POINT { X = 0, Y = 0 };
        if (!ClientToScreen(hwnd, ref origin))
        {
            return false;
        }

        var width = clientRect.Right - clientRect.Left;
        var height = clientRect.Bottom - clientRect.Top;
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        clientOrigin = new Point(origin.X, origin.Y);
        clientSize = new Size(width, height);
        return true;
    }

    public static bool IsMostlyBlack(Bitmap bitmap)
    {
        if (bitmap.Width <= 0 || bitmap.Height <= 0)
        {
            return true;
        }

        var stepX = Math.Max(1, bitmap.Width / 16);
        var stepY = Math.Max(1, bitmap.Height / 16);
        var dark = 0;
        var count = 0;
        for (var y = 0; y < bitmap.Height; y += stepY)
        {
            for (var x = 0; x < bitmap.Width; x += stepX)
            {
                var color = bitmap.GetPixel(x, y);
                var luma = (color.R + color.G + color.B) / 3;
                if (luma < 8)
                {
                    dark++;
                }

                count++;
            }
        }

        return count == 0 || dark >= count * 0.98;
    }

    [ComImport]
    [Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(IntPtr window, ref Guid iid);

        IntPtr CreateForMonitor(IntPtr monitor, ref Guid iid);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("d3d11.dll", ExactSpelling = true)]
    static extern int D3D11CreateDevice(
        IntPtr adapter,
        int driverType,
        IntPtr software,
        uint flags,
        IntPtr featureLevels,
        uint featureLevelCount,
        uint sdkVersion,
        out IntPtr device,
        out int featureLevel,
        out IntPtr immediateContext);

    [DllImport("d3d11.dll", ExactSpelling = true)]
    static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);

    [DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
}
