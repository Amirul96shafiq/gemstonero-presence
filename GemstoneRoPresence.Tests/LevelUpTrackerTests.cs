using Xunit;

namespace GemstoneRoPresence.Tests;

public class LevelUpTrackerTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-17T00:00:00Z");

    [Fact]
    public void FirstReadOfASessionDoesNotAnnounce()
    {
        var tracker = new LevelUpTracker();

        Assert.False(tracker.Observe(Snap("Paul Greyrat", 276, 61), Now, enabled: true));
        Assert.Null(tracker.Message);
    }

    [Fact]
    public void BaseLevelUpReplacesDetailsForSixtySeconds()
    {
        var tracker = new LevelUpTracker();
        var session = Now;
        Assert.False(tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true));

        Assert.True(tracker.Observe(Snap("Paul Greyrat", 276, 60), Now.AddMinutes(1), enabled: true));
        Assert.Equal("Just hit Base Lv 276!", tracker.Message);

        var settings = PresenceSettings.CreateDefault();
        var during = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Snap("Paul Greyrat", 276, 60),
            settings,
            session,
            tracker.Message);
        Assert.Equal("Just hit Base Lv 276!", during.Details);
        Assert.Equal("Dragon Knight \u00B7 Lv. 276/60", during.State);

        Assert.False(tracker.Expire(Now.AddMinutes(1).AddSeconds(59)));
        Assert.True(tracker.Expire(Now.AddMinutes(1).AddSeconds(60)));
        Assert.Null(tracker.Message);

        var restored = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Snap("Paul Greyrat", 276, 60),
            settings,
            session,
            tracker.Message);
        Assert.Equal("IGN: Paul Greyrat", restored.Details);
        Assert.Equal(during.State, restored.State);
        Assert.Equal(during.StartedAtUnix, restored.StartedAtUnix);
    }

    [Fact]
    public void JobLevelUpUsesTheJobLineWhenBaseDoesNotRise()
    {
        var tracker = new LevelUpTracker();
        tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true);

        Assert.True(tracker.Observe(Snap("Paul Greyrat", 275, 61), Now.AddSeconds(5), enabled: true));
        Assert.Equal("Job Lv 61!", tracker.Message);
    }

    [Fact]
    public void BothLevelsPreferTheBaseLine()
    {
        var tracker = new LevelUpTracker();
        tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true);

        Assert.True(tracker.Observe(Snap("Paul Greyrat", 276, 61), Now.AddSeconds(5), enabled: true));
        Assert.Equal("Just hit Base Lv 276!", tracker.Message);
    }

    [Fact]
    public void CharacterSwitchDoesNotAnnounceAndClearsAMoment()
    {
        var tracker = new LevelUpTracker();
        tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true);
        tracker.Observe(Snap("Paul Greyrat", 276, 60), Now, enabled: true);
        Assert.Equal("Just hit Base Lv 276!", tracker.Message);

        Assert.True(tracker.Observe(Snap("Rudeus Greyrat", 300, 70), Now.AddSeconds(5), enabled: true));
        Assert.Null(tracker.Message);
    }

    [Fact]
    public void ALowerLevelDoesNotAnnounce()
    {
        var tracker = new LevelUpTracker();
        tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true);

        Assert.False(tracker.Observe(Snap("Paul Greyrat", 270, 60), Now.AddSeconds(5), enabled: true));
        Assert.Null(tracker.Message);
    }

    [Fact]
    public void JobIncreaseWhileBaseDropsDoesNotAnnounce()
    {
        var tracker = new LevelUpTracker();
        tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true);

        Assert.False(tracker.Observe(Snap("Paul Greyrat", 274, 61), Now.AddSeconds(5), enabled: true));
        Assert.Null(tracker.Message);
    }

    [Fact]
    public void PrivacyModeDoesNotPublishTheCelebrationLine()
    {
        var tracker = new LevelUpTracker();
        tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true);
        Assert.True(tracker.Observe(Snap("Paul Greyrat", 276, 60), Now.AddSeconds(5), enabled: true));

        var settings = PresenceSettings.CreateDefault();
        settings.PrivacyMode = true;
        var activity = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Snap("Paul Greyrat", 276, 60),
            settings,
            Now,
            tracker.Message);

        Assert.Null(activity.Details);
        Assert.Null(activity.State);
        Assert.DoesNotContain("Just hit Base Lv 276!", DiscordPresence.BuildActivityJson(activity));
        Assert.DoesNotContain("276/60", DiscordPresence.BuildActivityJson(activity));
    }

    [Fact]
    public void DisabledSettingSkipsTheMessage()
    {
        var tracker = new LevelUpTracker();
        tracker.Observe(Snap("Paul Greyrat", 275, 60), Now, enabled: true);

        Assert.False(tracker.Observe(Snap("Paul Greyrat", 276, 60), Now.AddSeconds(5), enabled: false));
        Assert.Null(tracker.Message);
    }

    static CharacterSnapshot Snap(string name, int baseLevel, int jobLevel) =>
        new(name, "Dragon Knight", baseLevel, jobLevel, Now);
}
