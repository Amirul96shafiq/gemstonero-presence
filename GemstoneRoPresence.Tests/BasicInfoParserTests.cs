using Xunit;

namespace GemstoneRoPresence.Tests;

public class BasicInfoParserTests
{
    [Fact]
    public void ParsesNameJobAndLevelsFromTheBasicInfoLayout()
    {
        var result = BasicInfoParser.Parse(SamplePanel(), cropWidth: 320);

        Assert.Equal(PanelParseStatus.Ok, result.Status);
        Assert.NotNull(result.Character);
        Assert.Equal("Paul Greyrat", result.Character.Name);
        Assert.Equal("Dragon Knight", result.Character.Job);
        Assert.Equal(275, result.Character.BaseLevel);
        Assert.Equal(60, result.Character.JobLevel);
    }

    [Fact]
    public void RejectsANormalSpaceInsteadOfGuessingTheJob()
    {
        var words = new List<OcrWord>
        {
            Word("Basic", 12, 8, 48, 16),
            Word("Info", 64, 8, 36, 16),
            Word("Paul", 12, 40, 40, 18),
            Word("Greyrat", 58, 40, 70, 18),
            Word("275", 36, 78, 48, 32),
            Word("60", 210, 82, 36, 28),
        };

        var result = BasicInfoParser.Parse(words, cropWidth: 320);

        Assert.Equal(PanelParseStatus.Incomplete, result.Status);
        Assert.Null(result.Character);
    }

    [Fact]
    public void RejectsAReadWhenALevelIsMissing()
    {
        var words = SamplePanel().Where(word => word.Text != "60").ToList();

        var result = BasicInfoParser.Parse(words, cropWidth: 320);

        Assert.Equal(PanelParseStatus.Incomplete, result.Status);
        Assert.Null(result.Character);
    }

    [Fact]
    public void RejectsBaseAndJobLabelsAsTheNameAndJob()
    {
        var words = new List<OcrWord>
        {
            Word("Basic", 12, 8, 48, 16),
            Word("Info", 64, 8, 36, 16),
            Word("BASE", 20, 40, 40, 18),
            Word("LV", 66, 40, 24, 18),
            Word("JOB", 190, 40, 40, 18),
            Word("LV", 236, 40, 24, 18),
            Word("275", 36, 78, 48, 32),
            Word("60", 210, 82, 36, 28),
        };

        var result = BasicInfoParser.Parse(words, cropWidth: 320);

        Assert.Equal(PanelParseStatus.Incomplete, result.Status);
        Assert.Null(result.Character);
    }

    [Fact]
    public void TreatsAMissingHeaderAsAClosedPanel()
    {
        var words = new List<OcrWord> { Word("Hello", 12, 40, 50, 18) };

        var result = BasicInfoParser.Parse(words, cropWidth: 320);

        Assert.Equal(PanelParseStatus.PanelNotFound, result.Status);
        Assert.Null(result.Character);
    }

    [Fact]
    public void PrefersTheLargerCircleDigitOverANearbyNoiseNumber()
    {
        var words = SamplePanel();
        words.Add(Word("8", 30, 120, 10, 10));

        var result = BasicInfoParser.Parse(words, cropWidth: 320);

        Assert.Equal(PanelParseStatus.Ok, result.Status);
        Assert.Equal(275, result.Character?.BaseLevel);
        Assert.Equal(60, result.Character?.JobLevel);
    }

    [Fact]
    public void ParsesRealPanelBoxesAndIgnoresTheStatNumbers()
    {
        var words = new List<OcrWord>
        {
            Word("Basic", 39, 23, 134, 42),
            Word("Info", 191, 23, 90, 42),
            Word("Paul", 39, 127, 114, 42),
            Word("Greyrat", 175, 127, 206, 54),
            Word("275", 83, 295, 94, 46),
            Word("60", 315, 295, 62, 46),
            Word("244", 1167, 87, 81, 38),
            Word("DRAGON", 655, 131, 198, 34),
            Word("KNIGHT", 875, 131, 174, 34),
            Word("338", 1167, 219, 82, 38),
            Word("418401", 666, 259, 163, 42),
            Word("418401", 883, 258, 159, 43),
            Word("BASE", 35, 430, 118, 32),
            Word("LV", 178, 431, 56, 31),
            Word("JOB", 266, 431, 88, 31),
            Word("LV", 378, 431, 56, 31),
            Word("MAX", 75, 483, 106, 34),
            Word("MAX", 291, 483, 106, 34),
            Word("5546", 779, 407, 110, 42),
            Word("5546", 939, 406, 110, 44),
            Word("200", 835, 555, 82, 42),
            Word("200", 967, 554, 83, 43),
            Word("1514", 1148, 328, 100, 61),
        };

        var result = BasicInfoParser.Parse(words, cropWidth: 1280);

        Assert.Equal(PanelParseStatus.Ok, result.Status);
        Assert.Equal("Paul Greyrat", result.Character?.Name);
        Assert.Equal("DRAGON KNIGHT", result.Character?.Job);
        Assert.Equal(275, result.Character?.BaseLevel);
        Assert.Equal(60, result.Character?.JobLevel);
    }

    [Fact]
    public void ReferenceWindowUsesTheStatedCrop()
    {
        var crop = WindowCapture.BasicInfoRectangle(1919, 1079);

        Assert.Equal(0, crop.X);
        Assert.Equal(0, crop.Y);
        Assert.Equal(320, crop.Width);
        Assert.Equal(175, crop.Height);
    }

    [Fact]
    public void CropScalesWithTheClientSize()
    {
        var crop = WindowCapture.BasicInfoRectangle(1919 * 2, 1079 * 2);

        Assert.Equal(640, crop.Width);
        Assert.Equal(350, crop.Height);
    }

    static List<OcrWord> SamplePanel() =>
    [
        Word("Basic", 12, 8, 48, 16),
        Word("Info", 64, 8, 36, 16),
        Word("Paul", 12, 40, 40, 18),
        Word("Greyrat", 58, 40, 70, 18),
        Word("Dragon", 190, 40, 64, 18),
        Word("Knight", 260, 40, 52, 18),
        Word("275", 36, 78, 48, 32),
        Word("60", 210, 82, 36, 28),
        Word("BASE", 28, 128, 44, 14),
        Word("LV", 76, 128, 22, 14),
        Word("JOB", 200, 128, 36, 14),
        Word("LV", 240, 128, 22, 14),
    ];

    static OcrWord Word(string text, double x, double y, double width, double height) =>
        new(text, x, y, width, height);
}
