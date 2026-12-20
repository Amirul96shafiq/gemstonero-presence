using System.Runtime.CompilerServices;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class JobIconsTests
{
    [Theory]
    [InlineData("WINDHAWK", "windhawk", "Windhawk")]
    [InlineData("Wind Hawk", "windhawk", "Windhawk")]
    [InlineData("DRAGON KNIGHT", "dragonknight", "Dragon Knight")]
    [InlineData("IMPERIAL GUARD", "imperialguard", "Imperial Guard")]
    [InlineData("BIOLO", "biolo", "Biolo")]
    [InlineData("SWORDMAN", "swordsman", "Swordsman")]
    [InlineData("ARCHBISHOP", "archbishop", "Arch Bishop")]
    public void OcrJobTextResolvesToTheCatalogIcon(string job, string assetKey, string displayName)
    {
        Assert.True(JobIcons.TryResolve(job, out var icon));
        Assert.Equal(assetKey, icon.AssetKey);
        Assert.Equal(displayName, icon.DisplayName);
    }

    [Fact]
    public void UnknownJobDoesNotResolve()
    {
        Assert.False(JobIcons.TryResolve("UNKNOWN CLASS", out _));
        Assert.False(JobIcons.TryResolve(" ", out _));
        Assert.False(JobIcons.TryResolve(null, out _));
    }

    [Fact]
    public void CatalogJobsWithSourceIconsHaveDiscordArtFiles()
    {
        var jobsDirectory = FindJobsDirectory();
        foreach (var icon in JobIcons.All)
        {
            if (icon.AssetKey is "druid" or "karnos")
            {
                Assert.False(File.Exists(Path.Combine(jobsDirectory, icon.AssetKey + ".png")));
                continue;
            }

            Assert.True(
                File.Exists(Path.Combine(jobsDirectory, icon.AssetKey + ".png")),
                icon.AssetKey + " is missing a Discord art file.");
        }
    }

    static string FindJobsDirectory([CallerFilePath] string sourceFile = "")
    {
        var testsDirectory = Path.GetDirectoryName(sourceFile);
        var repoRoot = Path.GetDirectoryName(testsDirectory);
        var jobsDirectory = Path.Combine(repoRoot!, "GemstoneRoPresence", "Assets", "jobs");
        if (!Directory.Exists(jobsDirectory))
        {
            throw new DirectoryNotFoundException(jobsDirectory);
        }

        return jobsDirectory;
    }
}
