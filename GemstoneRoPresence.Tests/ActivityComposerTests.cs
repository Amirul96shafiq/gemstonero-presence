using System.Text.Json;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class ActivityComposerTests
{
    static readonly DateTimeOffset Session = DateTimeOffset.Parse("2026-12-17T03:04:05Z");

    [Fact]
    public void PrivacyHidesTheCharacterName()
    {
        var settings = PresenceSettings.CreateDefault();
        settings.HideCharacterName = true;
        var hidden = ActivityComposer.Compose(
            "SyphonPC (Gemstone)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        Assert.Equal("Gemstone RO", hidden.Details);
        Assert.Equal(Sample().State, hidden.State);

        settings.HideCharacterName = false;
        var shown = ActivityComposer.Compose(
            "SyphonPC (Gemstone)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);
        Assert.Equal("IGN: Paul Greyrat", shown.Details);
    }

    [Fact]
    public void PayloadKeepsTheSessionTimerAndBothButtons()
    {
        var settings = PresenceSettings.CreateDefault();
        var first = ActivityComposer.Compose(
            "SyphonPC (Gemstone) 1.0.70",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);
        var second = ActivityComposer.Compose(
            "SyphonPC (Gemstone) 1.0.70",
            Sample() with { BaseLevel = 276 },
            settings,
            Session,
            levelUpMessage: "Just hit Base Lv 276!");

        Assert.Equal(Session.ToUnixTimeSeconds(), first.StartedAtUnix);
        Assert.Equal(first.StartedAtUnix, second.StartedAtUnix);

        using var firstDocument = JsonDocument.Parse(DiscordPresence.BuildSetActivityJson(first, 42, "nonce-1"));
        using var secondDocument = JsonDocument.Parse(DiscordPresence.BuildSetActivityJson(second, 42, "nonce-2"));
        var firstActivity = Activity(firstDocument);
        var secondActivity = Activity(secondDocument);

        Assert.Equal(firstActivity.GetProperty("timestamps").GetProperty("start").GetInt64(), secondActivity.GetProperty("timestamps").GetProperty("start").GetInt64());
        Assert.Equal("IGN: Paul Greyrat", firstActivity.GetProperty("details").GetString());
        Assert.Equal("Just hit Base Lv 276!", secondActivity.GetProperty("details").GetString());
        Assert.Equal("Dragon Knight \u00B7 Lv. 275/60", firstActivity.GetProperty("state").GetString());
        Assert.Equal("syphongo", firstActivity.GetProperty("assets").GetProperty("large_image").GetString());
        Assert.False(firstActivity.GetProperty("assets").TryGetProperty("large_text", out _));
        Assert.False(secondActivity.GetProperty("assets").TryGetProperty("large_text", out _));

        var buttons = firstActivity.GetProperty("buttons");
        Assert.Equal(2, buttons.GetArrayLength());
        Assert.Equal("Play Gemstone", buttons[0].GetProperty("label").GetString());
        Assert.Equal("https://gemstonero.com/i/GREY7288", buttons[0].GetProperty("url").GetString());
        Assert.Equal("Join Discord", buttons[1].GetProperty("label").GetString());
        Assert.Equal("https://discord.gg/C8HzjVCVp", buttons[1].GetProperty("url").GetString());
        Assert.Equal(ActivityComposer.PlayUrl, secondActivity.GetProperty("buttons")[0].GetProperty("url").GetString());
    }

    [Fact]
    public void JoinButtonCanBeOmittedWhileTheTimerStays()
    {
        var settings = PresenceSettings.CreateDefault();
        settings.ShowJoinDiscordButton = false;
        var activity = ActivityComposer.Compose(
            "SyphonPC (Gemstone)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        Assert.Equal(Session.ToUnixTimeSeconds(), activity.StartedAtUnix);
        Assert.Single(activity.Buttons);
        Assert.Equal(ActivityComposer.PlayLabel, activity.Buttons[0].Label);
        Assert.Equal(ActivityComposer.PlayUrl, activity.Buttons[0].Url);

        using var document = JsonDocument.Parse(DiscordPresence.BuildSetActivityJson(activity, 7, "nonce"));
        var payload = Activity(document);
        Assert.Equal(Session.ToUnixTimeSeconds(), payload.GetProperty("timestamps").GetProperty("start").GetInt64());
        Assert.Equal(1, payload.GetProperty("buttons").GetArrayLength());
        Assert.Equal("syphongo", payload.GetProperty("assets").GetProperty("large_image").GetString());
        Assert.False(payload.GetProperty("assets").TryGetProperty("large_text", out _));
    }

    [Fact]
    public void ABadJoinUrlDropsTheSecondButton()
    {
        var settings = PresenceSettings.CreateDefault();
        settings.JoinDiscordUrl = "discord.gg/not-a-url";
        var activity = ActivityComposer.Compose(
            "SyphonPC (Gemstone)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        var button = Assert.Single(activity.Buttons);
        Assert.Equal("https://gemstonero.com/i/GREY7288", button.Url);
    }

    static CharacterSnapshot Sample() =>
        new("Paul Greyrat", "Dragon Knight", 275, 60, Session);

    static JsonElement Activity(JsonDocument document) =>
        document.RootElement.GetProperty("args").GetProperty("activity");
}
