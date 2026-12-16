using System.Drawing;
using System.Drawing.Text;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class PanelReaderTests
{
    [Fact]
    public void WindowsOcrReadsADrawnBasicInfoPanel()
    {
        var reader = new PanelReader();
        Assert.True(reader.IsAvailable, "Windows OCR has no supported language.");

        using var bitmap = new Bitmap(320, 175);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.FromArgb(255, 18, 22, 32));
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var title = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
            using var body = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel);
            using var level = new Font("Segoe UI", 32, FontStyle.Bold, GraphicsUnit.Pixel);
            using var label = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
            graphics.DrawString("Basic Info", title, Brushes.White, 8, 6);
            graphics.DrawString("Paul Greyrat", body, Brushes.White, 8, 34);
            graphics.DrawString("Dragon Knight", body, Brushes.DeepSkyBlue, 176, 34);
            graphics.DrawString("275", level, Brushes.White, 24, 68);
            graphics.DrawString("60", level, Brushes.White, 196, 68);
            graphics.DrawString("BASE LV", label, Brushes.Gainsboro, 20, 128);
            graphics.DrawString("JOB LV", label, Brushes.Gainsboro, 188, 128);
        }

        var page = reader.Recognize(bitmap);
        Assert.NotNull(page);
        var parsed = BasicInfoParser.Parse(page.Words, page.Width);
        Assert.True(parsed.Status == PanelParseStatus.Ok, page.RawText);
        Assert.Equal("Paul Greyrat", parsed.Character?.Name);
        Assert.Equal("Dragon Knight", parsed.Character?.Job);
        Assert.Equal(275, parsed.Character?.BaseLevel);
        Assert.Equal(60, parsed.Character?.JobLevel);
    }
}
