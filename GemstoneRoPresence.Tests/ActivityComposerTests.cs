using System.Text.Json;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class ActivityComposerTests
{
    static readonly DateTimeOffset Session = DateTimeOffset.Parse("2026-12-17T03:04:05Z");

    [Fact]
    public void PrivacyHidesCharacterJobLevelAndBadge()
    {
        const string flavorLine = "Looking for a party.";
        JobIcons.MarkUploaded(["dragonknight"]);
        var settings = PresenceSettings.CreateDefault();
        settings.PrivacyMode = true;
        var hidden = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Sample(),
            settings,
            Session,
            levelUpMessage: "Just hit Base Lv 276!",
            flavorLine);

        Assert.Null(hidden.Details);
        Assert.Null(hidden.State);
        Assert.Null(hidden.SmallImage);
        Assert.Null(hidden.SmallText);
        Assert.Equal(flavorLine, hidden.LargeText);
        Assert.Equal(ActivityComposer.LargeImageKey, hidden.LargeImage);
        Assert.Equal(Session.ToUnixTimeSeconds(), hidden.StartedAtUnix);

        var payload = DiscordPresence.BuildActivityJson(hidden);
        Assert.DoesNotContain(Sample().Name, payload);
        Assert.DoesNotContain("\"details\"", payload);
        Assert.DoesNotContain(Sample().Job, payload);
        Assert.DoesNotContain("275/60", payload);
        Assert.DoesNotContain("Just hit Base Lv 276!", payload);
        Assert.DoesNotContain("dragonknight", payload);

        using var document = JsonDocument.Parse(payload);
        Assert.False(document.RootElement.TryGetProperty("details", out _));
        Assert.False(document.RootElement.TryGetProperty("state", out _));
        var assets = document.RootElement.GetProperty("assets");
        Assert.Equal("syphongo", assets.GetProperty("large_image").GetString());
        Assert.Equal(flavorLine, assets.GetProperty("large_text").GetString());
        Assert.False(assets.TryGetProperty("small_image", out _));
        Assert.False(assets.TryGetProperty("small_text", out _));

        settings.PrivacyMode = false;
        var shown = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null,
            flavorLine);
        Assert.Equal("IGN: Paul Greyrat", shown.Details);
        Assert.Equal(Sample().State, shown.State);
        Assert.Equal("dragonknight", shown.SmallImage);
        Assert.Equal(hidden.LargeText, shown.LargeText);
    }

    [Fact]
    public void PayloadKeepsTheSessionTimerAndBothButtons()
    {
        var settings = PresenceSettings.CreateDefault();
        settings.PlayGemstoneUrl = "https://gemstonero.com/i/PLAYER1";
        var first = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server) 1.0.70",
            Sample(),
            settings,
            Session,
            levelUpMessage: null,
            flavorLine: "  Hunting MVP cards.  ");
        var second = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server) 1.0.70",
            Sample() with { BaseLevel = 276 },
            settings,
            Session,
            levelUpMessage: "Just hit Base Lv 276!",
            flavorLine: "Refining gear and praying.");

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
        Assert.Equal("Hunting MVP cards.", firstActivity.GetProperty("assets").GetProperty("large_text").GetString());
        Assert.Equal("Refining gear and praying.", secondActivity.GetProperty("assets").GetProperty("large_text").GetString());

        var buttons = firstActivity.GetProperty("buttons");
        Assert.Equal(2, buttons.GetArrayLength());
        Assert.Equal("Play Gemstone", buttons[0].GetProperty("label").GetString());
        Assert.Equal("https://gemstonero.com/i/PLAYER1", buttons[0].GetProperty("url").GetString());
        Assert.Equal("Join Discord", buttons[1].GetProperty("label").GetString());
        Assert.Equal("https://discord.gg/C8HzjVCVp", buttons[1].GetProperty("url").GetString());
        Assert.Equal("https://gemstonero.com/i/PLAYER1", secondActivity.GetProperty("buttons")[0].GetProperty("url").GetString());
    }

    [Theory]
    [InlineData(false, "Looking for a party.")]
    [InlineData(true, "   ")]
    [InlineData(true, null)]
    public void DisabledOrMissingFlavorOmitsOnlyTheTooltip(bool enabled, string? line)
    {
        var settings = new PresenceSettings { FlavorText = enabled };
        var activity = ActivityComposer.Compose(GameVersion.Title, Sample(), settings, Session, null, line);

        using var document = JsonDocument.Parse(DiscordPresence.BuildActivityJson(activity));
        var assets = document.RootElement.GetProperty("assets");
        Assert.Equal("syphongo", assets.GetProperty("large_image").GetString());
        Assert.False(assets.TryGetProperty("large_text", out _));
    }

    [Fact]
    public void TooltipIsLimitedTo128Characters()
    {
        var activity = ActivityComposer.Compose(
            GameVersion.Title, Sample(), PresenceSettings.CreateDefault(), Session, null, new string('a', 150));

        using var document = JsonDocument.Parse(DiscordPresence.BuildActivityJson(activity));
        Assert.Equal(new string('a', 128), document.RootElement.GetProperty("assets").GetProperty("large_text").GetString());
    }

    [Fact]
    public void JoinButtonCanBeOmittedWhileTheTimerStays()
    {
        var settings = PresenceSettings.CreateDefault();
        settings.PlayGemstoneUrl = "https://gemstonero.com/i/PLAYER1";
        settings.ShowJoinDiscordButton = false;
        var activity = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        Assert.Equal(Session.ToUnixTimeSeconds(), activity.StartedAtUnix);
        Assert.Single(activity.Buttons);
        Assert.Equal(ActivityComposer.PlayLabel, activity.Buttons[0].Label);
        Assert.Equal("https://gemstonero.com/i/PLAYER1", activity.Buttons[0].Url);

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
        settings.PlayGemstoneUrl = "https://gemstonero.com/i/PLAYER1";
        settings.JoinDiscordUrl = "discord.gg/not-a-url";
        var activity = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        var button = Assert.Single(activity.Buttons);
        Assert.Equal("https://gemstonero.com/i/PLAYER1", button.Url);
    }

    [Fact]
    public void CustomPlayUrlIsSentOnTheFirstButton()
    {
        var settings = PresenceSettings.CreateDefault();
        settings.PlayGemstoneUrl = "https://gemstonero.com/i/CUSTOM99";
        var activity = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        Assert.Equal(2, activity.Buttons.Count);
        Assert.Equal(ActivityComposer.PlayLabel, activity.Buttons[0].Label);
        Assert.Equal("https://gemstonero.com/i/CUSTOM99", activity.Buttons[0].Url);
    }

    [Fact]
    public void MissingOrBadPlayUrlOmitsThePlayButton()
    {
        var settings = PresenceSettings.CreateDefault();
        var missing = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        var joinOnly = Assert.Single(missing.Buttons);
        Assert.Equal(ActivityComposer.JoinLabel, joinOnly.Label);

        settings.PlayGemstoneUrl = "gemstonero.com/i/not-a-url";
        var invalid = ActivityComposer.Compose(
            "SyphonPC (Gemstone RO Private Server)",
            Sample(),
            settings,
            Session,
            levelUpMessage: null);

        var remaining = Assert.Single(invalid.Buttons);
        Assert.Equal(ActivityComposer.JoinLabel, remaining.Label);
        Assert.Equal(PresenceSettings.DefaultJoinUrl, remaining.Url);
    }

    [Theory]
    [InlineData("WINDHAWK", "windhawk", "Windhawk")]
    [InlineData("DRAGON KNIGHT", "dragonknight", "Dragon Knight")]
    public void UploadedJobSendsTheSmallImageAndJobName(string job, string assetKey, string displayName)
    {
        JobIcons.MarkUploaded([assetKey]);
        var snapshot = Sample() with { Job = job };
        var activity = ActivityComposer.Compose(
            GameVersion.Title,
            snapshot,
            PresenceSettings.CreateDefault(),
            Session,
            null,
            "Looking for a party.");

        Assert.Equal(assetKey, activity.SmallImage);
        Assert.Equal(displayName, activity.SmallText);
        Assert.Equal("Looking for a party.", activity.LargeText);

        using var document = JsonDocument.Parse(DiscordPresence.BuildActivityJson(activity));
        var assets = document.RootElement.GetProperty("assets");
        Assert.Equal("syphongo", assets.GetProperty("large_image").GetString());
        Assert.Equal(assetKey, assets.GetProperty("small_image").GetString());
        Assert.Equal(displayName, assets.GetProperty("small_text").GetString());
        Assert.Equal("Looking for a party.", assets.GetProperty("large_text").GetString());
    }

    [Fact]
    public void UnknownJobOmitsTheSmallImageAndKeepsTheLargeImage()
    {
        var snapshot = Sample() with { Job = "UNKNOWN CLASS" };
        var activity = ActivityComposer.Compose(
            GameVersion.Title,
            snapshot,
            PresenceSettings.CreateDefault(),
            Session,
            null,
            "Hunting MVP cards.");

        Assert.Null(activity.SmallImage);
        Assert.Null(activity.SmallText);

        using var document = JsonDocument.Parse(DiscordPresence.BuildActivityJson(activity));
        var assets = document.RootElement.GetProperty("assets");
        Assert.Equal("syphongo", assets.GetProperty("large_image").GetString());
        Assert.False(assets.TryGetProperty("small_image", out _));
        Assert.False(assets.TryGetProperty("small_text", out _));
        Assert.Equal("Hunting MVP cards.", assets.GetProperty("large_text").GetString());
    }

    [Fact]
    public void PrivacyDoesNotPutTheIgnOrJobInThePayload()
    {
        JobIcons.MarkUploaded(["dragonknight"]);
        var settings = PresenceSettings.CreateDefault();
        settings.PrivacyMode = true;
        var activity = ActivityComposer.Compose(
            GameVersion.Title,
            Sample(),
            settings,
            Session,
            null,
            "Looking for a party.");

        Assert.Null(activity.Details);
        Assert.Null(activity.State);
        Assert.Null(activity.SmallImage);
        Assert.Null(activity.SmallText);
        var payload = DiscordPresence.BuildActivityJson(activity);
        Assert.DoesNotContain(Sample().Name, payload);
        Assert.DoesNotContain("Dragon Knight", payload);
        Assert.DoesNotContain("dragonknight", payload);
    }

    [Fact]
    public void SmallTextIsLimitedTo128Characters()
    {
        var activity = new ActivityPresentation(
            GameVersion.Title,
            "IGN: Paul Greyrat",
            Sample().State,
            Session.ToUnixTimeSeconds(),
            ActivityComposer.LargeImageKey,
            "Looking for a party.",
            "dragonknight",
            new string('b', 150),
            [new ActivityButton(ActivityComposer.PlayLabel, "https://gemstonero.com/i/PLAYER1")]);

        using var document = JsonDocument.Parse(DiscordPresence.BuildActivityJson(activity));
        Assert.Equal(new string('b', 128), document.RootElement.GetProperty("assets").GetProperty("small_text").GetString());
    }

    static CharacterSnapshot Sample() =>
        new("Paul Greyrat", "Dragon Knight", 275, 60, Session);

    static JsonElement Activity(JsonDocument document) =>
        document.RootElement.GetProperty("args").GetProperty("activity");
}
