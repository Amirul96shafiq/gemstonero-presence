using System.Text;
using System.Text.RegularExpressions;

namespace GemstoneRoPresence;

public static class GameVersion
{
    public const string Title = "SyphonPC (Gemstone RO Private Server)";

    static readonly byte[] Marker = "SyphonGo-PC/pc-"u8.ToArray();

    public static string PresenceName(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return Title;
        }

        return $"{Title} {version.Trim()}";
    }

    public static string? ReadRunningGame()
    {
        var path = GameWindow.TryGetExecutablePath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            return Read(File.ReadAllBytes(path));
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static string? Read(ReadOnlySpan<byte> content)
    {
        string? found = null;
        var searchFrom = 0;
        while (searchFrom < content.Length)
        {
            var relative = content[searchFrom..].IndexOf(Marker);
            if (relative < 0)
            {
                break;
            }

            var index = searchFrom + relative;
            var version = VersionBefore(content, index);
            if (version is not null)
            {
                found = version;
            }

            searchFrom = index + Marker.Length;
        }

        return found;
    }

    static string? VersionBefore(ReadOnlySpan<byte> content, int markerIndex)
    {
        var start = Math.Max(0, markerIndex - 80);
        var window = Encoding.ASCII.GetString(content.Slice(start, markerIndex - start));
        var match = Regex.Match(
            window,
            @"(\d+\.\d+\.\d+)\s+[0-9a-fA-F]{6,}",
            RegexOptions.RightToLeft);
        return match.Success ? match.Groups[1].Value : null;
    }
}
