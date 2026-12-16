using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text;

namespace GemstoneRoPresence;

public static class Program
{
    const int PollSeconds = 5;
    const int WatchSeconds = 3;
    const string HelperMutexName = @"Local\GemstoneRoPresence";
    const string WatchMutexName = @"Local\GemstoneRoPresence.Watch";

    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        SynchronizationContext.SetSynchronizationContext(null);

        if (args.Any(arg => string.Equals(arg, "--watch", StringComparison.OrdinalIgnoreCase)))
        {
            return Watch();
        }

        using var mutex = new Mutex(false, HelperMutexName);
        var ownsMutex = false;
        try
        {
            ownsMutex = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            ownsMutex = true;
        }

        if (!ownsMutex)
        {
            Console.WriteLine("Gemstone Discord Presence is already running.");
            return 1;
        }

        try
        {
            Run(args.Any(arg => string.Equals(arg, "--debug", StringComparison.OrdinalIgnoreCase)));
            return 0;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    static void Run(bool debug)
    {
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GemstoneRoPresence");
        Directory.CreateDirectory(dataDirectory);

        var log = new ReadLog(Path.Combine(dataDirectory, "presence.log"));
        if (GameWindow.Find().Status == GameWindowStatus.NotRunning)
        {
            log.Write("read fail game_not_running | exit");
            return;
        }

        var presenceName = GameVersion.PresenceName(GameVersion.ReadRunningGame());
        log.Write($"presence {presenceName}");
        var store = new SnapshotStore(Path.Combine(dataDirectory, "last.json"));
        using var discord = new DiscordPresence(presenceName);
        var reader = new PanelReader();
        using var stop = new CancellationTokenSource();
        var debugPath = debug ? Path.Combine(dataDirectory, "last-crop.png") : null;
        var pendingSend = store.Current is not null;
        var discordDown = false;

        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            stop.Cancel();
        };

        log.Write("Close CustomRP while this helper is running. Both would overwrite the same presence.");
        if (pendingSend && store.Current is not null && TrySend(discord, store.Current, log, ref discordDown))
        {
            pendingSend = false;
        }

        using var wait = new ManualResetEventSlim(false);
        while (!stop.IsCancellationRequested)
        {
            var gameOpen = true;
            try
            {
                gameOpen = Tick(reader, store, log, debugPath, ref pendingSend);
            }
            catch (Exception ex)
            {
                log.Write($"read fail capture_failed | kept | {ex.Message}");
            }

            if (!gameOpen)
            {
                break;
            }

            if (pendingSend && store.Current is not null && TrySend(discord, store.Current, log, ref discordDown))
            {
                pendingSend = false;
            }

            try
            {
                wait.Wait(TimeSpan.FromSeconds(PollSeconds), stop.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    static bool Tick(
        PanelReader reader,
        SnapshotStore store,
        ReadLog log,
        string? debugPath,
        ref bool pendingSend)
    {
        var window = GameWindow.Find();
        if (window.Status == GameWindowStatus.NotRunning)
        {
            log.Write("read fail game_not_running | exit");
            return false;
        }

        if (window.Status == GameWindowStatus.Minimized)
        {
            log.Write("read fail minimized | kept");
            return true;
        }

        if (!reader.IsAvailable)
        {
            log.Write("read fail capture_failed | kept | Windows OCR is unavailable");
            return true;
        }

        using var crop = WindowCapture.CaptureBasicInfo(window.Handle);
        if (crop is null)
        {
            log.Write("read fail capture_failed | kept");
            return true;
        }

        if (debugPath is not null)
        {
            try
            {
                crop.Save(debugPath, ImageFormat.Png);
            }
            catch (Exception)
            {
                // A debug image is optional. The read still counts.
            }
        }

        var page = reader.Recognize(crop);
        if (page is null)
        {
            log.Write("read fail capture_failed | kept | Windows OCR is unavailable");
            return true;
        }

        var parsed = BasicInfoParser.Parse(page.Words, page.Width);
        if (parsed.Status != PanelParseStatus.Ok || parsed.Character is null)
        {
            var reason = parsed.Status == PanelParseStatus.PanelNotFound
                ? "panel_not_found"
                : "incomplete";
            log.Write(WithRaw($"read fail {reason} | kept", page.RawText));
            return true;
        }

        var character = parsed.Character;
        var snapshot = new CharacterSnapshot(
            character.Name,
            character.Job,
            character.BaseLevel,
            character.JobLevel,
            DateTimeOffset.Now);
        var replaced = store.TryApply(snapshot);
        if (replaced)
        {
            pendingSend = true;
        }

        var action = replaced ? "replaced" : "kept";
        log.Write($"read ok {character.Name} | {character.Job} | {character.BaseLevel}/{character.JobLevel} | {action}");
        return true;
    }

    static int Watch()
    {
        if (!TryOwnMutex(WatchMutexName, out var mutex))
        {
            return 0;
        }

        using (mutex)
        {
            var dataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GemstoneRoPresence");
            Directory.CreateDirectory(dataDirectory);
            var log = new ReadLog(Path.Combine(dataDirectory, "presence.log"));
            log.Write("watch started");

            using var stop = new CancellationTokenSource();
            Console.CancelKeyPress += (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                stop.Cancel();
            };

            using var wait = new ManualResetEventSlim(false);
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    if (SyphonIsRunning() && !HelperIsRunning())
                    {
                        StartHelper();
                        log.Write("watch launch helper");
                    }
                }
                catch (Exception ex)
                {
                    log.Write($"watch fail | {ex.Message}");
                }

                try
                {
                    wait.Wait(TimeSpan.FromSeconds(WatchSeconds), stop.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            return 0;
        }
    }

    static bool TryOwnMutex(string name, out Mutex mutex)
    {
        mutex = new Mutex(false, name);
        try
        {
            if (mutex.WaitOne(0))
            {
                return true;
            }
        }
        catch (AbandonedMutexException)
        {
            return true;
        }

        mutex.Dispose();
        return false;
    }

    static bool SyphonIsRunning()
    {
        var processes = Process.GetProcessesByName("SyphonPC");
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    static bool HelperIsRunning()
    {
        if (!TryOwnMutex(HelperMutexName, out var mutex))
        {
            return true;
        }

        mutex.ReleaseMutex();
        mutex.Dispose();
        return false;
    }

    static void StartHelper()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory,
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Minimized,
        });
    }

    static bool TrySend(DiscordPresence discord, CharacterSnapshot snapshot, ReadLog log, ref bool discordDown)
    {
        if (discord.TrySet(snapshot))
        {
            if (discordDown)
            {
                log.Write("discord connected");
            }

            discordDown = false;
            return true;
        }

        if (!discordDown)
        {
            log.Write("discord unavailable");
            discordDown = true;
        }

        return false;
    }

    static string WithRaw(string line, string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return line;
        }

        var raw = rawText.Length <= 500 ? rawText : rawText[..500];
        return $"{line} | {raw}";
    }

    sealed class ReadLog
    {
        readonly string _path;

        public ReadLog(string path)
        {
            _path = path;
        }

        public void Write(string line)
        {
            var text = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {line}";
            Console.WriteLine(text);
            try
            {
                File.AppendAllText(_path, text + Environment.NewLine, Encoding.UTF8);
            }
            catch (IOException)
            {
                // The console line is already visible.
            }
        }
    }
}
