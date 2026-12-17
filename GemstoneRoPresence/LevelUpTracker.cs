namespace GemstoneRoPresence;

public sealed class LevelUpTracker
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(60);

    CharacterSnapshot? _baseline;
    string? _message;
    DateTimeOffset? _until;

    public string? Message => _message;

    public bool Observe(CharacterSnapshot current, DateTimeOffset now, bool enabled)
    {
        if (_baseline is null)
        {
            _baseline = current;
            return false;
        }

        var previous = _baseline;
        _baseline = current;
        if (!enabled)
        {
            return Clear();
        }

        if (!string.Equals(previous.Name, current.Name, StringComparison.Ordinal))
        {
            return Clear();
        }

        string? next = null;
        if (current.BaseLevel > previous.BaseLevel)
        {
            next = $"Just hit Base Lv {current.BaseLevel}!";
        }
        else if (current.BaseLevel == previous.BaseLevel && current.JobLevel > previous.JobLevel)
        {
            next = $"Job Lv {current.JobLevel}!";
        }

        if (next is null)
        {
            return false;
        }

        _message = next;
        _until = now + Duration;
        return true;
    }

    public bool Expire(DateTimeOffset now)
    {
        if (_message is null || _until is null || now < _until.Value)
        {
            return false;
        }

        return Clear();
    }

    bool Clear()
    {
        if (_message is null)
        {
            return false;
        }

        _message = null;
        _until = null;
        return true;
    }
}
