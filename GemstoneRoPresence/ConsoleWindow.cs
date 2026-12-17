using System.Runtime.InteropServices;

namespace GemstoneRoPresence;

static class ConsoleWindow
{
    const int SwHide = 0;

    // The console window belongs to conhost. Closing it always ends this process,
    // so this window stays hidden and the tray opens a log window instead.
    public static void HideIfOwned()
    {
        var window = GetConsoleWindow();
        if (window == IntPtr.Zero)
        {
            return;
        }

        var processIds = new uint[16];
        var count = GetConsoleProcessList(processIds, (uint)processIds.Length);
        if (count != 1)
        {
            return;
        }

        ShowWindow(window, SwHide);
    }

    public static void Detach()
    {
        FreeConsole();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool FreeConsole();

    [DllImport("kernel32.dll")]
    static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll")]
    static extern uint GetConsoleProcessList(uint[] processIds, uint processCount);

    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window, int command);
}
