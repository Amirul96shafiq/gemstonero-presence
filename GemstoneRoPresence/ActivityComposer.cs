namespace GemstoneRoPresence;

public sealed record ActivityButton(string Label, string Url);

public sealed record ActivityPresentation(
    string Name,
    string Details,
    string State,
    long? StartedAtUnix,
    string? LargeImage,
    string? LargeText,
    string? SmallImage,
    string? SmallText,
    IReadOnlyList<ActivityButton> Buttons);

public static class ActivityComposer
{
    public const string LargeImageKey = "syphongo";
    public const string PlayLabel = "Play Gemstone";
    public const string JoinLabel = "Join Discord";
    public const string HiddenDetails = "Gemstone RO";
    public const int MaxButtonUrlLength = 512;

    public static ActivityPresentation Compose(
        string activityName,
        CharacterSnapshot snapshot,
        PresenceSettings settings,
        DateTimeOffset sessionStarted,
        string? levelUpMessage,
        string? flavorLine = null)
    {
        var details = !string.IsNullOrWhiteSpace(levelUpMessage)
            ? levelUpMessage.Trim()
            : settings.HideCharacterName
                ? HiddenDetails
                : snapshot.Details;
        var largeText = settings.FlavorText && !string.IsNullOrWhiteSpace(flavorLine)
            ? flavorLine.Trim()
            : null;
        string? smallImage = null;
        string? smallText = null;
        if (JobIcons.TryGetUploadedBadge(snapshot.Job, out var jobKey, out var jobName))
        {
            smallImage = jobKey;
            smallText = jobName;
        }

        var buttons = new List<ActivityButton>();
        if (IsButtonUrl(settings.PlayGemstoneUrl))
        {
            buttons.Add(new(PlayLabel, settings.PlayGemstoneUrl.Trim()));
        }

        if (settings.ShowJoinDiscordButton && IsHttpUrl(settings.JoinDiscordUrl))
        {
            buttons.Add(new(JoinLabel, settings.JoinDiscordUrl.Trim()));
        }

        return new ActivityPresentation(
            activityName,
            details,
            snapshot.State,
            sessionStarted.ToUnixTimeSeconds(),
            LargeImageKey,
            largeText,
            smallImage,
            smallText,
            buttons);
    }

    public static bool IsHttpUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    public static bool IsButtonUrl(string? url) =>
        IsHttpUrl(url) && url!.Trim().Length <= MaxButtonUrlLength;
}
