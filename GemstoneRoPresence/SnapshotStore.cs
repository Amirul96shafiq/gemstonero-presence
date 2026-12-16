using System.Text.Json;
using System.Text.Json.Serialization;

namespace GemstoneRoPresence;

public sealed record CharacterSnapshot(
    string Name,
    string Job,
    int BaseLevel,
    int JobLevel,
    DateTimeOffset ReadAt)
{
    [JsonIgnore]
    public string Details => $"IGN: {Name}";

    [JsonIgnore]
    public string State => $"{Job} \u00B7 Lv. {BaseLevel}/{JobLevel}";

    [JsonIgnore]
    public bool IsDisplayable =>
        IsPersonText(Name)
        && IsPersonText(Job)
        && IsLevel(BaseLevel)
        && IsLevel(JobLevel);

    public bool SameIdentity(CharacterSnapshot other) =>
        string.Equals(Name, other.Name, StringComparison.Ordinal)
        && string.Equals(Job, other.Job, StringComparison.Ordinal)
        && BaseLevel == other.BaseLevel
        && JobLevel == other.JobLevel;

    public static bool IsPersonText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = Normalize(text);
        if (normalized.Length == 0 || !normalized.Any(char.IsLetter))
        {
            return false;
        }

        return !IsRejectedLabel(normalized);
    }

    public static bool IsLevel(int level) => level >= 0 && level <= 9999;

    public static string Normalize(string text)
    {
        var parts = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", parts);
    }

    static bool IsRejectedLabel(string normalized)
    {
        var key = normalized.ToLowerInvariant();
        return key is "basic"
            or "info"
            or "basic info"
            or "base"
            or "job"
            or "lv"
            or "base lv"
            or "job lv"
            or "baselv"
            or "joblv";
    }
}

public sealed class SnapshotStore
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public SnapshotStore(string path)
    {
        Path = path;
        Current = ReadFile();
    }

    public string Path { get; }

    public CharacterSnapshot? Current { get; private set; }

    public bool TryApply(CharacterSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsDisplayable)
        {
            return false;
        }

        if (Current is not null && Current.SameIdentity(snapshot))
        {
            return false;
        }

        Write(snapshot);
        Current = snapshot;
        return true;
    }

    CharacterSnapshot? ReadFile()
    {
        if (!File.Exists(Path))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(Path);
            var snapshot = JsonSerializer.Deserialize<CharacterSnapshot>(json, JsonOptions);
            if (snapshot is null || !snapshot.IsDisplayable)
            {
                return null;
            }

            return snapshot;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    void Write(CharacterSnapshot snapshot)
    {
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        var temporary = Path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, Path, overwrite: true);
    }
}
