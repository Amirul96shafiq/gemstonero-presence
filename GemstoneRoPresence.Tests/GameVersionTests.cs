using System.Text;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class GameVersionTests
{
    [Fact]
    public void ReadsTheVersionStampedBeforeTheSyphonMarker()
    {
        var stamp = Encoding.ASCII.GetBytes(
            "noise 1.0.69 windows.1.0.70..1.0.70 71a3f03a5....SyphonGo-PC/pc-%.10s");

        Assert.Equal("1.0.70", GameVersion.Read(stamp));
    }

    [Fact]
    public void MissingStampHasNoVersion()
    {
        var content = Encoding.ASCII.GetBytes("SyphonPC 1.0.69 only");

        Assert.Null(GameVersion.Read(content));
        Assert.Equal("SyphonPC (Gemstone RO Private Server)", GameVersion.PresenceName(null));
    }

    [Fact]
    public void PresenceNameIncludesTheDetectedVersion()
    {
        Assert.Equal("SyphonPC (Gemstone RO Private Server) 1.0.70", GameVersion.PresenceName("1.0.70"));
    }
}
