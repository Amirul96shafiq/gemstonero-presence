using Xunit;

namespace GemstoneRoPresence.Tests;

public class SnapshotStoreTests
{
    [Fact]
    public void BadReadDoesNotOverwriteAGoodSnapshot()
    {
        var directory = Path.Combine(Path.GetTempPath(), "gemstone-ro-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "last.json");
        try
        {
            var store = new SnapshotStore(path);
            var good = new CharacterSnapshot(
                "Paul Greyrat",
                "Dragon Knight",
                275,
                60,
                DateTimeOffset.Parse("2026-12-17T00:00:00Z"));

            Assert.True(store.TryApply(good));
            var saved = File.ReadAllText(path);

            Assert.False(store.TryApply(null));
            Assert.False(store.TryApply(new CharacterSnapshot("", "", 1, 1, DateTimeOffset.UnixEpoch)));
            Assert.False(store.TryApply(good with { ReadAt = DateTimeOffset.Parse("2026-12-17T00:05:00Z") }));
            Assert.Equal(saved, File.ReadAllText(path));

            var reloaded = new SnapshotStore(path);
            Assert.NotNull(reloaded.Current);
            Assert.Equal("Paul Greyrat", reloaded.Current.Name);
            Assert.Equal("Dragon Knight", reloaded.Current.Job);
            Assert.Equal(275, reloaded.Current.BaseLevel);
            Assert.Equal(60, reloaded.Current.JobLevel);
            Assert.Equal("IGN: Paul Greyrat", reloaded.Current.Details);
            Assert.Equal("Dragon Knight \u00B7 Lv. 275/60", reloaded.Current.State);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void ADifferentCharacterReplacesTheSavedSnapshot()
    {
        var directory = Path.Combine(Path.GetTempPath(), "gemstone-ro-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "last.json");
        try
        {
            var store = new SnapshotStore(path);
            Assert.True(store.TryApply(new CharacterSnapshot(
                "Paul Greyrat",
                "Dragon Knight",
                275,
                60,
                DateTimeOffset.Parse("2026-12-17T00:00:00Z"))));

            Assert.True(store.TryApply(new CharacterSnapshot(
                "Rudeus Greyrat",
                "Arch Mage",
                200,
                50,
                DateTimeOffset.Parse("2026-12-17T01:00:00Z"))));

            var reloaded = new SnapshotStore(path);
            Assert.Equal("Rudeus Greyrat", reloaded.Current?.Name);
            Assert.Equal("Arch Mage", reloaded.Current?.Job);
            Assert.Equal(200, reloaded.Current?.BaseLevel);
            Assert.Equal(50, reloaded.Current?.JobLevel);
            Assert.Equal("IGN: Rudeus Greyrat", reloaded.Current?.Details);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
