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

            Assert.False(store.Current.HideCharacterName);
            Assert.True(store.Current.LevelUpMoment);
            Assert.Equal(PresenceSettings.DefaultJoinUrl, store.Current.JoinDiscordUrl);
            Assert.True(store.Current.ShowJoinDiscordButton);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            Assert.False(root.GetProperty("hideCharacterName").GetBoolean());
            Assert.True(root.GetProperty("levelUpMoment").GetBoolean());
            Assert.False(root.TryGetProperty("showTimer", out _));
            Assert.False(root.TryGetProperty("flavorText", out _));
            Assert.False(root.TryGetProperty("flavorLines", out _));
            Assert.Equal("https://discord.gg/C8HzjVCVp", root.GetProperty("joinDiscordUrl").GetString());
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
            Assert.False(store.Current.HideCharacterName);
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

            Assert.True(store.Current.HideCharacterName);
            Assert.True(store.Current.LevelUpMoment);
            Assert.Equal(PresenceSettings.DefaultJoinUrl, store.Current.JoinDiscordUrl);
        }
        finally
        {
            Delete(directory);
        }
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
            edited.HideCharacterName = true;
            edited.JoinDiscordUrl = "https://discord.gg/custom";
            store.Save(edited);
            Assert.Null(store.Reload());
            Assert.True(store.Current.HideCharacterName);

            File.WriteAllText(path, "{");
            Assert.False(string.IsNullOrWhiteSpace(store.Reload()));
            Assert.True(store.Current.HideCharacterName);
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
