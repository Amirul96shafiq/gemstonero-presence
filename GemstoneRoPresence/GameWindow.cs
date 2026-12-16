using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GemstoneRoPresence;

public enum GameWindowStatus
{
    NotRunning,
    Minimized,
    Found,
}

public sealed class GameWindowLookup
{
    GameWindowLookup(GameWindowStatus status, IntPtr handle)
    {
        Status = status;
        Handle = handle;
    }

    public GameWindowStatus Status { get; }

    public IntPtr Handle { get; }

    public static GameWindowLookup NotRunning() => new(GameWindowStatus.NotRunning, IntPtr.Zero);

    public static GameWindowLookup Minimized() => new(GameWindowStatus.Minimized, IntPtr.Zero);

    public static GameWindowLookup Found(IntPtr handle) => new(GameWindowStatus.Found, handle);
}

public static class GameWindow
{
    public static GameWindowLookup Find()
    {
        var processIds = SyphonProcessIds();
        if (processIds.Count == 0)
        {
            return GameWindowLookup.NotRunning();
        }

        var matches = new List<WindowCandidate>();
        var callback = new EnumWindowsProc((hwnd, _) =>
        {
            try
            {
                CollectWindow(hwnd, processIds, matches);
            }
            catch (Exception)
            {
                // One bad window should not hide the game window.
            }

            return true;
        });

        EnumWindows(callback, IntPtr.Zero);
        GC.KeepAlive(callback);

        var visible = matches
            .Where(candidate => !candidate.Iconic && candidate.Area > 0)
            .MaxBy(candidate => candidate.Area);
        if (visible is not null)
        {
            return GameWindowLookup.Found(visible.Handle);
        }

        return GameWindowLookup.Minimized();
    }

    public static string? TryGetExecutablePath()
    {
        var processes = Process.GetProcessesByName("SyphonPC");
        try
        {
            foreach (var process in processes)
            {
                var path = QueryImagePath((uint)process.Id);
                if (!string.IsNullOrWhiteSpace(path))
                {
                    return path;
                }
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }

        return null;
    }

    static void CollectWindow(IntPtr hwnd, HashSet<uint> processIds, List<WindowCandidate> matches)
    {
        if (!IsWindowVisible(hwnd))
        {
            return;
        }

        GetWindowThreadProcessId(hwnd, out var processId);
        if (!processIds.Contains(processId))
        {
            return;
        }

        matches.Add(new WindowCandidate(hwnd, IsIconic(hwnd), ClientArea(hwnd)));
    }

    static HashSet<uint> SyphonProcessIds()
    {
        var ids = new HashSet<uint>();
        var processes = Process.GetProcessesByName("SyphonPC");
        try
        {
            foreach (var process in processes)
            {
                ids.Add((uint)process.Id);
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }

        return ids;
    }

    static long ClientArea(IntPtr hwnd)
    {
        if (!GetClientRect(hwnd, out var rect))
        {
            return 0;
        }

        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0)
        {
            return 0;
        }

        return (long)width * height;
    }

    sealed record WindowCandidate(IntPtr Handle, bool Iconic, long Area);

    delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(
        IntPtr process,
        int flags,
        StringBuilder name,
        ref int size);

    static string? QueryImagePath(uint processId)
    {
        var handle = OpenProcess(0x1000, false, processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var name = new StringBuilder(32768);
            var size = name.Capacity;
            return QueryFullProcessImageName(handle, 0, name, ref size) ? name.ToString() : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }
}
