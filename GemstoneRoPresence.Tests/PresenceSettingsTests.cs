using System.Text.Json;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class PresenceSettingsTests
{
    [Fact]
    public void MissingFileIsCreatedWithDefaults()
    {
        var directory = TempDirectory();
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new SettingsStore(path);
            Assert.Null(store.LoadInitial());

            Assert.False(store.Current.PrivacyMode);
            Assert.True(store.Current.LevelUpMoment);
            Assert.Equal(PresenceSettings.DefaultJoinUrl, store.Current.JoinDiscordUrl);
            Assert.Equal("", store.Current.PlayGemstoneUrl);
            Assert.True(store.Current.ShowJoinDiscordButton);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            Assert.False(root.GetProperty("privacyMode").GetBoolean());
            Assert.False(root.TryGetProperty("hideCharacterName", out _));
            Assert.True(root.GetProperty("levelUpMoment").GetBoolean());
            Assert.False(root.TryGetProperty("showTimer", out _));
            Assert.True(root.GetProperty("flavorText").GetBoolean());
            Assert.Equal(10, root.GetProperty("flavorIntervalMinutes").GetInt32());
            var lines = root.GetProperty("flavorLines");
            Assert.Equal(7, lines.GetArrayLength());
            Assert.Equal(PresenceSettings.DefaultFlavorLines, lines.EnumerateArray().Select(line => line.GetString()));
            Assert.Equal("https://discord.gg/C8HzjVCVp", root.GetProperty("joinDiscordUrl").GetString());
            Assert.Equal("", root.GetProperty("playGemstoneUrl").GetString());
            Assert.True(root.GetProperty("showJoinDiscordButton").GetBoolean());
        }
        finally
        {
            Delete(directory);
        }
    }

    [Fact]
    public void BrokenFileUsesDefaultsAndIsLeftAlone()
    {
        var directory = TempDirectory();
        var path = Path.Combine(directory, "settings.json");
        try
        {
            File.WriteAllText(path, "{");
            var store = new SettingsStore(path);
            var problem = store.LoadInitial();

            Assert.False(string.IsNullOrWhiteSpace(problem));
            Assert.False(store.Current.PrivacyMode);
            Assert.Equal("{", File.ReadAllText(path));
        }
        finally
        {
            Delete(directory);
        }
    }

    [Fact]
    public void PartialFileKeepsMissingDefaults()
    {
        var directory = TempDirectory();
        var path = Path.Combine(directory, "settings.json");
        try
        {
            File.WriteAllText(path, """{"hideCharacterName": true}""");
            var store = new SettingsStore(path);
            Assert.Null(store.LoadInitial());

            Assert.True(store.Current.PrivacyMode);
            Assert.True(store.Current.LevelUpMoment);
            Assert.True(store.Current.FlavorText);
            Assert.Equal(10, store.Current.FlavorIntervalMinutes);
            Assert.Equal(PresenceSettings.DefaultFlavorLines, store.Current.FlavorLines);
            Assert.Equal(PresenceSettings.DefaultJoinUrl, store.Current.JoinDiscordUrl);
            Assert.Equal("", store.Current.PlayGemstoneUrl);
        }
        finally
        {
            Delete(directory);
        }
    }

    [Fact]
    public void InvalidFlavorIntervalIsClampedAndNullLinesUseDefaults()
    {
        const string json = """{"flavorText":false,"flavorIntervalMinutes":0,"flavorLines":null}""";

        Assert.True(PresenceSettings.TryParse(json, out var settings, out _));
        Assert.False(settings.FlavorText);
        Assert.Equal(1, settings.FlavorIntervalMinutes);
        Assert.Equal(PresenceSettings.DefaultFlavorLines, settings.FlavorLines);
    }

    [Fact]
    public void PrivacyModeWinsOverLegacyHideCharacterName()
    {
        const string json = """{"privacyMode":false,"hideCharacterName":true}""";

        Assert.True(PresenceSettings.TryParse(json, out var settings, out _));
        Assert.False(settings.PrivacyMode);
    }

    [Fact]
    public void BlankPlayGemstoneUrlStaysEmpty()
    {
        const string json = """{"playGemstoneUrl":"   "}""";

        Assert.True(PresenceSettings.TryParse(json, out var settings, out _));
        Assert.Equal("", settings.PlayGemstoneUrl);
    }

    [Fact]
    public void BrokenReloadKeepsTheLastGoodSettings()
    {
        var directory = TempDirectory();
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new SettingsStore(path);
            Assert.Null(store.LoadInitial());
            var edited = PresenceSettings.CreateDefault();
            edited.PrivacyMode = true;
            edited.JoinDiscordUrl = "https://discord.gg/custom";
            store.Save(edited);
            Assert.Null(store.Reload());
            Assert.True(store.Current.PrivacyMode);

            File.WriteAllText(path, "{");
            Assert.False(string.IsNullOrWhiteSpace(store.Reload()));
            Assert.True(store.Current.PrivacyMode);
            Assert.Equal("https://discord.gg/custom", store.Current.JoinDiscordUrl);
            Assert.Equal("{", File.ReadAllText(path));
        }
        finally
        {
            Delete(directory);
        }
    }

    static string TempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "gemstone-ro-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    static void Delete(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
