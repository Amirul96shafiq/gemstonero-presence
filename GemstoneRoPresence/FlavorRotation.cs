namespace GemstoneRoPresence;

public sealed class FlavorRotation
{
    DateTimeOffset _pickedAt;

    public string? Current { get; private set; }

    public bool Advance(DateTimeOffset now, PresenceSettings settings)
    {
        if (!settings.FlavorText)
        {
            return false;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, settings.FlavorIntervalMinutes));
        var lines = settings.FlavorLines ?? PresenceSettings.DefaultFlavorLines;
        if (Current is not null && now - _pickedAt < interval
            && lines.Any(line => line?.Trim() == Current))
        {
            return false;
        }

        var choices = lines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (choices.Count > 1 && Current is not null)
        {
            choices.Remove(Current);
        }

        var previous = Current;
        Current = choices.Count == 0 ? null : choices[Random.Shared.Next(choices.Count)];
        _pickedAt = now;
        return previous != Current;
    }
}
