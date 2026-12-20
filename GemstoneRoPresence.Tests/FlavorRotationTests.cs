using Xunit;

namespace GemstoneRoPresence.Tests;

public class FlavorRotationTests
{
    static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;

    [Fact]
    public void PicksImmediatelyAndKeepsTheDeadlineAcrossSettingsReloads()
    {
        var rotation = new FlavorRotation();
        var settings = PresenceSettings.CreateDefault();

        Assert.True(rotation.Advance(Start, settings));
        var first = rotation.Current;
        Assert.Contains(first, settings.FlavorLines);

        var reloaded = PresenceSettings.CreateDefault();
        reloaded.HideCharacterName = true;
        Assert.False(rotation.Advance(Start.AddMinutes(9), reloaded));
        Assert.Equal(first, rotation.Current);
        Assert.True(rotation.Advance(Start.AddMinutes(10), reloaded));
        Assert.NotEqual(first, rotation.Current);
    }

    [Fact]
    public void IgnoresBlanksAndDuplicatesWhenAvoidingRepeats()
    {
        var rotation = new FlavorRotation();
        var settings = new PresenceSettings
        {
            FlavorLines = [" A ", "A", "", "  ", "B", "B"],
            FlavorIntervalMinutes = 1,
        };

        Assert.True(rotation.Advance(Start, settings));
        var first = rotation.Current;
        Assert.True(first is "A" or "B");
        Assert.False(rotation.Advance(Start.AddSeconds(59), settings));
        Assert.True(rotation.Advance(Start.AddMinutes(1), settings));
        Assert.Equal(first == "A" ? "B" : "A", rotation.Current);
        Assert.True(rotation.Advance(Start.AddMinutes(2), settings));
        Assert.Equal(first, rotation.Current);
    }

    [Fact]
    public void EmptyAndSingleLineListsOnlySendWhenTheTextChanges()
    {
        var rotation = new FlavorRotation();
        var settings = new PresenceSettings { FlavorLines = [] };

        Assert.False(rotation.Advance(Start, settings));
        Assert.Null(rotation.Current);
        settings.FlavorLines = ["Only line"];
        Assert.True(rotation.Advance(Start.AddSeconds(5), settings));
        Assert.Equal("Only line", rotation.Current);
        Assert.False(rotation.Advance(Start.AddMinutes(11), settings));

        settings.FlavorLines = [" ", ""];
        Assert.True(rotation.Advance(Start.AddMinutes(12), settings));
        Assert.Null(rotation.Current);
        Assert.False(rotation.Advance(Start.AddMinutes(13), settings));
    }

    [Fact]
    public void DisabledRotationWaitsUntilEnabled()
    {
        var rotation = new FlavorRotation();
        var settings = new PresenceSettings { FlavorText = false };

        Assert.False(rotation.Advance(Start, settings));
        Assert.Null(rotation.Current);
        settings.FlavorText = true;
        Assert.True(rotation.Advance(Start.AddSeconds(5), settings));
    }
}
