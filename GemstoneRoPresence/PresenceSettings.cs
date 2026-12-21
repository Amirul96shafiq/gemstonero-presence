using System.Text.Json;

namespace GemstoneRoPresence;

public sealed class PresenceSettings
{
    public const string DefaultJoinUrl = "https://discord.gg/C8HzjVCVp";

    public const string PlayUrlPlaceholder = "https://gemstonero.com/i/YOURCODE";

    public const string ReferralPageUrl = "https://gemstonero.com/?module=referral";

    public static IReadOnlyList<string> DefaultFlavorLines { get; } =
    [
        "Murdering Poring like no tomorrow.",
        "Looking for a party.",
        "Grinding zeny, one mob at a time.",
        "Auto-hunting through the night.",
        "AFK in Prontera... maybe.",
        "Hunting MVP cards.",
        "Refining gear and praying.",
    ];

    public bool PrivacyMode { get; set; }

    public bool LevelUpMoment { get; set; } = true;

    public bool FlavorText { get; set; } = true;

    public int FlavorIntervalMinutes { get; set; } = 10;

    public List<string> FlavorLines { get; set; } = new(DefaultFlavorLines);

    public string JoinDiscordUrl { get; set; } = DefaultJoinUrl;

    public string PlayGemstoneUrl { get; set; } = "";

    public bool ShowJoinDiscordButton { get; set; } = true;

    public static PresenceSettings CreateDefault() => new();

    public void Normalize()
    {
        FlavorIntervalMinutes = Math.Max(1, FlavorIntervalMinutes);
        FlavorLines ??= new(DefaultFlavorLines);
        JoinDiscordUrl ??= DefaultJoinUrl;
        PlayGemstoneUrl = string.IsNullOrWhiteSpace(PlayGemstoneUrl) ? "" : PlayGemstoneUrl.Trim();
    }

    public static bool TryParse(string json, out PresenceSettings settings, out string? problem)
    {
        try
        {
            var loaded = JsonSerializer.Deserialize<PresenceSettings>(json, SettingsStore.JsonOptions);
            if (loaded is null)
            {
                settings = CreateDefault();
                problem = "settings file was empty";
                return false;
            }

            ApplyLegacyPrivacyMode(json, loaded);
            loaded.Normalize();
            settings = loaded;
            problem = null;
            return true;
        }
        catch (JsonException ex)
        {
            settings = CreateDefault();
            problem = ex.Message;
            return false;
        }
    }

    static void ApplyLegacyPrivacyMode(string json, PresenceSettings settings)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || HasProperty(root, "privacyMode"))
        {
            return;
        }

        if (TryGetBoolean(root, "hideCharacterName", out var hideCharacterName))
        {
            settings.PrivacyMode = hideCharacterName;
        }
    }

    static bool HasProperty(JsonElement root, string name)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    static bool TryGetBoolean(JsonElement root, string name, out bool value)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (property.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                value = property.Value.GetBoolean();
                return true;
            }

            break;
        }

        value = false;
        return false;
    }
}

public sealed class SettingsStore : IDisposable
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    readonly object _gate = new();
    readonly string _path;
    PresenceSettings _current = PresenceSettings.CreateDefault();
    FileSystemWatcher? _watcher;
    System.Threading.Timer? _debounce;
    int _version;
    int _disposed;
    string? _pendingProblem;

    public SettingsStore(string path)
    {
        _path = path;
    }

    public string Path => _path;

    public PresenceSettings Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public int Version
    {
        get
        {
            lock (_gate)
            {
                return _version;
            }
        }
    }

    public string? LoadInitial()
    {
        try
        {
            if (!File.Exists(_path))
            {
                var defaults = PresenceSettings.CreateDefault();
                Save(defaults);
                lock (_gate)
                {
                    _current = defaults;
                }

                return null;
            }

            if (!TryRead(out var settings, out var problem))
            {
                lock (_gate)
                {
                    _current = PresenceSettings.CreateDefault();
                }

                return problem;
            }

            lock (_gate)
            {
                _current = settings;
            }

            return null;
        }
        catch (IOException ex)
        {
            lock (_gate)
            {
                _current = PresenceSettings.CreateDefault();
            }

            return ex.Message;
        }
    }

    public void Save(PresenceSettings settings)
    {
        settings.Normalize();
        var directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, _path, overwrite: true);
    }

    public void Watch()
    {
        var directory = System.IO.Path.GetDirectoryName(_path);
        var name = System.IO.Path.GetFileName(_path);
        if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(name))
        {
            return;
        }

        Directory.CreateDirectory(directory);
        _watcher = new FileSystemWatcher(directory, name)
        {
            NotifyFilter = NotifyFilters.FileName
                | NotifyFilters.LastWrite
                | NotifyFilters.Size
                | NotifyFilters.CreationTime,
            EnableRaisingEvents = true,
        };
        FileSystemEventHandler changed = (_, _) => ScheduleReload();
        RenamedEventHandler renamed = (_, _) => ScheduleReload();
        _watcher.Changed += changed;
        _watcher.Created += changed;
        _watcher.Renamed += renamed;
    }

    public SettingsView View()
    {
        lock (_gate)
        {
            var problem = _pendingProblem;
            _pendingProblem = null;
            return new SettingsView(_current, _version, problem);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _watcher?.Dispose();
        lock (_gate)
        {
            _debounce?.Dispose();
            _debounce = null;
        }
    }

    void ScheduleReload()
    {
        if (Volatile.Read(ref _disposed) == 1)
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed == 1)
            {
                return;
            }

            _debounce?.Dispose();
            _debounce = new System.Threading.Timer(_ => ReloadFromDisk(), null, 300, Timeout.Infinite);
        }
    }

    public string? Reload()
    {
        if (!File.Exists(_path))
        {
            var defaults = PresenceSettings.CreateDefault();
            Save(defaults);
            Replace(defaults);
            return null;
        }

        if (!TryRead(out var settings, out var problem))
        {
            NoteProblem(problem ?? "settings file could not be read");
            return problem;
        }

        Replace(settings);
        return null;
    }

    void ReloadFromDisk()
    {
        if (Volatile.Read(ref _disposed) == 1)
        {
            return;
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (attempt > 0)
            {
                Thread.Sleep(50);
            }

            try
            {
                Reload();
                return;
            }
            catch (IOException ex)
            {
                if (attempt < 2)
                {
                    continue;
                }

                NoteProblem(ex.Message);
                return;
            }
        }
    }

    bool TryRead(out PresenceSettings settings, out string? problem)
    {
        try
        {
            var json = File.ReadAllText(_path);
            return PresenceSettings.TryParse(json, out settings, out problem);
        }
        catch (IOException ex)
        {
            settings = PresenceSettings.CreateDefault();
            problem = ex.Message;
            return false;
        }
    }

    void Replace(PresenceSettings settings)
    {
        lock (_gate)
        {
            _current = settings;
            _version++;
        }
    }

    void NoteProblem(string problem)
    {
        lock (_gate)
        {
            _pendingProblem = problem;
        }
    }

}

public readonly record struct SettingsView(PresenceSettings Settings, int Version, string? Problem);
