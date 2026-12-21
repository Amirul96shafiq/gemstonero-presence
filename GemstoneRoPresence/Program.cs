using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text;
using Microsoft.Win32;

namespace GemstoneRoPresence;

public static class Program
{
    const int PollSeconds = 5;
    const int WatchSeconds = 3;
    const string HelperMutexName = @"Local\GemstoneRoPresence";
    const string WatchMutexName = @"Local\GemstoneRoPresence.Watch";
    const string StartupValueName = "GemstoneRoPresence";

    [STAThread]
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        SynchronizationContext.SetSynchronizationContext(null);

        var watch = args.Any(arg => string.Equals(arg, "--watch", StringComparison.OrdinalIgnoreCase));
        if (watch)
        {
            ConsoleWindow.Detach();
        }

        RegisterStartup();
        if (watch)
        {
            return Watch();
        }

        ConsoleWindow.HideIfOwned();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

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
            EnsureWatcher();
            MessageBox.Show(
                "Gemstone Discord Presence is already running.",
                GameVersion.Title,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return 1;
        }

        try
        {
            EnsureWatcher();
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

        var sessionStarted = DateTimeOffset.UtcNow;
        using var settings = new SettingsStore(Path.Combine(dataDirectory, "settings.json"));
        var settingsProblem = settings.LoadInitial();
        if (settingsProblem is not null)
        {
            log.Write($"settings unreadable | defaults | {settingsProblem}");
        }

        var presenceName = GameVersion.PresenceName(GameVersion.ReadRunningGame());
        log.Write($"presence {presenceName}");
        var store = new SnapshotStore(Path.Combine(dataDirectory, "last.json"));
        using var discord = new DiscordPresence(presenceName);
        var reader = new PanelReader();
        var levelUp = new LevelUpTracker();
        var flavor = new FlavorRotation();
        using var stop = new CancellationTokenSource();
        var debugPath = debug ? Path.Combine(dataDirectory, "last-crop.png") : null;
        var pendingSend = store.Current is not null;
        var discordDown = false;
        string? lastActivity = null;

        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
        };

        using var tray = new TrayHost(settings, presenceName, () => stop.Cancel());
        log.Attach(tray.AppendLog);
        if (store.Current is not null)
        {
            tray.SetCharacter(store.Current.Name);
            flavor.Advance(DateTimeOffset.UtcNow, settings.Current);
        }

        log.Write("Close CustomRP while this helper is running. Both would overwrite the same presence.");
        if (pendingSend && store.Current is not null && TrySend(
                discord,
                store.Current,
                settings.Current,
                sessionStarted,
                presenceName,
                levelUpMessage: null,
                flavor.Current,
                log,
                ref discordDown,
                ref lastActivity))
        {
            pendingSend = false;
        }

        settings.Watch();
        var worker = new Thread(() =>
        {
            try
            {
                Loop(
                    reader,
                    store,
                    log,
                    debugPath,
                    discord,
                    settings,
                    levelUp,
                    flavor,
                    sessionStarted,
                    presenceName,
                    tray,
                    stop,
                    ref pendingSend,
                    ref discordDown,
                    ref lastActivity);
            }
            catch (Exception ex)
            {
                log.Write($"read fail capture_failed | kept | {ex.Message}");
            }
            finally
            {
                tray.BeginExit();
            }
        })
        {
            IsBackground = true,
            Name = "Presence",
        };
        worker.Start();
        Application.Run(tray);
        stop.Cancel();
        worker.Join(TimeSpan.FromSeconds(15));
    }

    static void Loop(
        PanelReader reader,
        SnapshotStore store,
        ReadLog log,
        string? debugPath,
        DiscordPresence discord,
        SettingsStore settings,
        LevelUpTracker levelUp,
        FlavorRotation flavor,
        DateTimeOffset sessionStarted,
        string presenceName,
        TrayHost tray,
        CancellationTokenSource stop,
        ref bool pendingSend,
        ref bool discordDown,
        ref string? lastActivity)
    {
        using var wait = new ManualResetEventSlim(false);
        var seenSettingsVersion = settings.Version;
        while (!stop.IsCancellationRequested)
        {
            CharacterSnapshot? read = null;
            var snapshotChanged = false;
            var gameOpen = true;
            try
            {
                (gameOpen, snapshotChanged, read) = Tick(reader, store, log, debugPath);
            }
            catch (Exception ex)
            {
                log.Write($"read fail capture_failed | kept | {ex.Message}");
            }

            if (!gameOpen)
            {
                break;
            }

            var now = DateTimeOffset.UtcNow;
            var view = settings.View();
            var celebrationsEnabled = view.Settings.LevelUpMoment && !view.Settings.PrivacyMode;
            if (read is { IsDisplayable: true })
            {
                tray.SetCharacter(read.Name);
                if (levelUp.Observe(read, now, celebrationsEnabled))
                {
                    snapshotChanged = true;
                }
            }

            var levelExpired = levelUp.Expire(now);
            var settingsChanged = view.Version != seenSettingsVersion;
            if (settingsChanged)
            {
                seenSettingsVersion = view.Version;
            }

            if (view.Problem is not null)
            {
                log.Write($"settings unreadable | kept | {view.Problem}");
            }

            var levelUpMessage = celebrationsEnabled ? levelUp.Message : null;
            var flavorChanged = store.Current is not null && flavor.Advance(now, view.Settings);
            var shouldSend = pendingSend || snapshotChanged || levelExpired || settingsChanged || flavorChanged;
            if (shouldSend && store.Current is not null)
            {
                pendingSend = !TrySend(
                    discord,
                    store.Current,
                    view.Settings,
                    sessionStarted,
                    presenceName,
                    levelUpMessage,
                    flavor.Current,
                    log,
                    ref discordDown,
                    ref lastActivity);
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

    static (bool GameOpen, bool SnapshotChanged, CharacterSnapshot? Snapshot) Tick(
        PanelReader reader,
        SnapshotStore store,
        ReadLog log,
        string? debugPath)
    {
        var window = GameWindow.Find();
        if (window.Status == GameWindowStatus.NotRunning)
        {
            log.Write("read fail game_not_running | exit");
            return (false, false, null);
        }

        if (window.Status == GameWindowStatus.Minimized)
        {
            log.Write("read fail minimized | kept");
            return (true, false, null);
        }

        if (!reader.IsAvailable)
        {
            log.Write("read fail capture_failed | kept | Windows OCR is unavailable");
            return (true, false, null);
        }

        using var crop = WindowCapture.CaptureBasicInfo(window.Handle);
        if (crop is null)
        {
            log.Write("read fail capture_failed | kept");
            return (true, false, null);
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
            return (true, false, null);
        }

        var parsed = BasicInfoParser.Parse(page.Words, page.Width);
        if (parsed.Status != PanelParseStatus.Ok || parsed.Character is null)
        {
            var reason = parsed.Status == PanelParseStatus.PanelNotFound
                ? "panel_not_found"
                : "incomplete";
            log.Write(WithRaw($"read fail {reason} | kept", page.RawText));
            return (true, false, null);
        }

        var character = parsed.Character;
        var snapshot = new CharacterSnapshot(
            character.Name,
            character.Job,
            character.BaseLevel,
            character.JobLevel,
            DateTimeOffset.Now);
        var replaced = store.TryApply(snapshot);
        var action = replaced ? "replaced" : "kept";
        log.Write($"read ok {character.Name} | {character.Job} | {character.BaseLevel}/{character.JobLevel} | {action}");
        return (true, replaced, snapshot);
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

    static void RegisterStartup()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            return;
        }

        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GemstoneRoPresence");
        Directory.CreateDirectory(directory);
        var scriptPath = Path.Combine(directory, "start-watch.vbs");
        File.WriteAllText(
            scriptPath,
            "CreateObject(\"Wscript.Shell\").Run \"\"\"" + exe + "\"\" --watch\", 0, False" + Environment.NewLine);
        var command = "wscript.exe //B //Nologo \"" + scriptPath + "\"";
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            key?.SetValue(StartupValueName, command);
        }
        catch (Exception)
        {
            // A failed startup entry must not stop the watcher.
        }

        try
        {
            var leftoverPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "GemstoneRoPresence.vbs");
            if (File.Exists(leftoverPath))
            {
                File.Delete(leftoverPath);
            }
        }
        catch (Exception)
        {
            // A leftover Startup script must not stop the watcher.
        }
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

    static bool WatchIsRunning()
    {
        if (!TryOwnMutex(WatchMutexName, out var mutex))
        {
            return true;
        }

        mutex.ReleaseMutex();
        mutex.Dispose();
        return false;
    }

    static void EnsureWatcher()
    {
        if (WatchIsRunning())
        {
            return;
        }

        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = exe,
            Arguments = "--watch",
            WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory,
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        });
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
            WindowStyle = ProcessWindowStyle.Hidden,
        });
    }

    static bool TrySend(
        DiscordPresence discord,
        CharacterSnapshot snapshot,
        PresenceSettings settings,
        DateTimeOffset sessionStarted,
        string presenceName,
        string? levelUpMessage,
        string? flavorLine,
        ReadLog log,
        ref bool discordDown,
        ref string? lastActivity)
    {
        var activity = ActivityComposer.Compose(
            presenceName,
            snapshot,
            settings,
            sessionStarted,
            levelUpMessage,
            flavorLine);
        var body = DiscordPresence.BuildActivityJson(activity);
        if (string.Equals(body, lastActivity, StringComparison.Ordinal))
        {
            return true;
        }

        if (!discord.TrySet(activity))
        {
            if (!discordDown)
            {
                log.Write("discord unavailable");
                discordDown = true;
            }

            return false;
        }

        if (discordDown)
        {
            log.Write("discord connected");
        }

        discordDown = false;
        lastActivity = body;
        return true;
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

        readonly object _gate = new();
        readonly List<string> _history = new();
        Action<string>? _mirror;

        public void Attach(Action<string> mirror)
        {
            string[] prior;
            lock (_gate)
            {
                _mirror = mirror;
                prior = _history.ToArray();
            }

            foreach (var line in prior)
            {
                mirror(line);
            }
        }

        public void Write(string line)
        {
            var text = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {line}";
            Console.WriteLine(text);
            Action<string>? mirror;
            lock (_gate)
            {
                _history.Add(text);
                if (_history.Count > 500)
                {
                    _history.RemoveAt(0);
                }

                mirror = _mirror;
            }

            try
            {
                mirror?.Invoke(text);
            }
            catch (Exception)
            {
                // The log window is optional.
            }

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
