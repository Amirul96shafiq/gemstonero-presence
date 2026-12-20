using System.Drawing;
using System.Drawing.Drawing2D;

namespace GemstoneRoPresence;

static class SyphonTheme
{
    public static readonly Color Royal = Color.FromArgb(0x0F, 0x27, 0xA8);
    public static readonly Color RoyalHover = Color.FromArgb(0x0A, 0x1B, 0x82);
    public static readonly Color RoyalSoft = Color.FromArgb(0x3A, 0x52, 0xC2);

    public static readonly Color Ink = Color.FromArgb(0x2C, 0x21, 0x18);
    public static readonly Color InkSoft = Color.FromArgb(0x4E, 0x40, 0x34);
    public static readonly Color InkMuted = Color.FromArgb(0x66, 0x54, 0x42);

    public static readonly Color GoldBrown = Color.FromArgb(0x85, 0x56, 0x1A);
    public static readonly Color GoldPale = Color.FromArgb(0xFB, 0xE3, 0x9A);
    public static readonly Color GoldBright = Color.FromArgb(0xF3, 0xC6, 0x5A);
    public static readonly Color GoldLight = Color.FromArgb(0xE9, 0xC4, 0x77);
    public static readonly Color GoldMid = Color.FromArgb(0xE7, 0xB4, 0x4E);
    public static readonly Color GoldLine = Color.FromArgb(0xD6, 0xAA, 0x5A);
    public static readonly Color Gold = Color.FromArgb(0xCF, 0x95, 0x36);
    public static readonly Color GoldDeep = Color.FromArgb(0x9B, 0x6A, 0x1E);
    public static readonly Color GoldShadow = Color.FromArgb(0x8A, 0x5F, 0x17);
    public static readonly Color WellFrame = Color.FromArgb(0xB0, 0x82, 0x40);

    public static readonly Color ParchmentHi = Color.FromArgb(0xFF, 0xFA, 0xF0);
    public static readonly Color Parchment = Color.FromArgb(0xFC, 0xF4, 0xE0);
    public static readonly Color ParchmentLo = Color.FromArgb(0xF7, 0xEA, 0xD0);
    public static readonly Color ParchmentEdge = Color.FromArgb(0xEC, 0xD6, 0xAA);
    public static readonly Color OnParchmentLine = Color.FromArgb(56, 0x9B, 0x6A, 0x1E);

    public static readonly Color CardSurface = Color.FromArgb(245, 0xFF, 0xFA, 0xF0);
    public static readonly Color CardSurfaceBottom = Color.FromArgb(0xF9, 0xEE, 0xD6);
    public static readonly Color CardHover = Color.FromArgb(255, 0xFF, 0xFD, 0xF6);
    public static readonly Color CardPressed = Color.FromArgb(255, 0xF6, 0xE9, 0xCC);
    public static readonly Color CardPressedBottom = Color.FromArgb(0xF0, 0xDF, 0xBB);
    public static readonly Color CardDisabledSurface = Color.FromArgb(220, 0xF7, 0xEA, 0xD0);
    public static readonly Color CardDisabledSurfaceBottom = Color.FromArgb(220, 0xF3, 0xE4, 0xC4);
    public static readonly Color CardBorder = Color.FromArgb(140, 0xD6, 0xAA, 0x5A);
    public static readonly Color CardBorderHover = Color.FromArgb(230, 0xB0, 0x82, 0x40);
    public static readonly Color CardBorderDisabled = Color.FromArgb(90, 0xD6, 0xAA, 0x5A);
    public static readonly Color WellBorderDisabled = Color.FromArgb(110, 0xD6, 0xAA, 0x5A);
    public static readonly Color WellFrameDisabled = Color.FromArgb(110, 0xB0, 0x82, 0x40);

    public const float CardMargin = 1.5f;
    public const float CardRadius = 10f;
    public const float CardBorderWidth = 1.15f;
    public const float WellRadius = 7f;
    public const float WellBorderWidth = 1.2f;

    public static readonly Color GreenHi = Color.FromArgb(0x4C, 0xBD, 0x4E);
    public static readonly Color GreenTop = Color.FromArgb(0x1C, 0x8B, 0x2C);
    public static readonly Color Green = Color.FromArgb(0x22, 0x94, 0x30);
    public static readonly Color GreenMid = Color.FromArgb(0x11, 0x7A, 0x26);
    public static readonly Color GreenLo = Color.FromArgb(0x05, 0x62, 0x1C);
    public static readonly Color GreenEdge = Color.FromArgb(0x0A, 0x4A, 0x12);
    public static readonly Color OnGreen = Color.FromArgb(0xFF, 0xFC, 0xF0);
    public static readonly Color GreenTextShadow = Color.FromArgb(0x14, 0x46, 0x14);

    public static readonly Color SecondaryBottom = Color.FromArgb(0xF6, 0xE6, 0xC3);
    public static readonly Color SecondaryHoverBottom = Color.FromArgb(0xF8, 0xEB, 0xCC);

    public static readonly Color ToggleOffTop = Color.FromArgb(0xE8, 0xD4, 0xAA);
    public static readonly Color ToggleOffBottom = Color.FromArgb(0xF3, 0xE3, 0xC1);

    public static float Scale(float logicalPixels, int deviceDpi) =>
        logicalPixels * Math.Max(96, deviceDpi) / 96f;

    public static int ScaleInt(int logicalPixels, int deviceDpi) =>
        (int)Math.Round(Scale(logicalPixels, deviceDpi));

    public static Font CreateSerifFont(float sizePoints, FontStyle style = FontStyle.Regular)
    {
        try
        {
            return new Font("Georgia", sizePoints, style, GraphicsUnit.Point);
        }
        catch (ArgumentException)
        {
            return new Font(FontFamily.GenericSerif, sizePoints, style, GraphicsUnit.Point);
        }
    }

    public static Font CreateUiFont(float sizePoints, FontStyle style = FontStyle.Regular)
    {
        try
        {
            return new Font("Segoe UI", sizePoints, style, GraphicsUnit.Point);
        }
        catch (ArgumentException)
        {
            return new Font(FontFamily.GenericSansSerif, sizePoints, style, GraphicsUnit.Point);
        }
    }

    public static GraphicsPath CreateRoundedRectPath(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return path;
        }

        var clamped = Math.Max(0f, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f));
        if (clamped <= 0.1f)
        {
            path.AddRectangle(bounds);
            path.CloseFigure();
            return path;
        }

        var diameter = clamped * 2f;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180f, 90f);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270f, 90f);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0f, 90f);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    public static LinearGradientBrush CreateGoldTrimBrush(RectangleF bounds)
    {
        var safeBounds = new RectangleF(
            bounds.X,
            bounds.Y,
            Math.Max(1f, bounds.Width),
            Math.Max(1f, bounds.Height));
        var brush = new LinearGradientBrush(safeBounds, GoldPale, GoldBright, LinearGradientMode.Vertical);
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [GoldPale, GoldMid, Color.FromArgb(0xB9, 0x7C, 0x22), Color.FromArgb(0xE9, 0xBD, 0x5C)],
            Positions = [0f, 0.38f, 0.62f, 1f],
        };
        return brush;
    }

    public static void DrawParchmentSurface(Graphics graphics, Rectangle clientBounds, float cornerRadius, int deviceDpi)
    {
        if (clientBounds.Width <= 0 || clientBounds.Height <= 0)
        {
            return;
        }

        var outerRect = new RectangleF(0, 0, clientBounds.Width, clientBounds.Height);
        using (var bgBrush = new LinearGradientBrush(outerRect, ParchmentHi, ParchmentLo, LinearGradientMode.Vertical))
        {
            bgBrush.InterpolationColors = new ColorBlend
            {
                Colors = [ParchmentHi, Parchment, ParchmentLo],
                Positions = [0f, 0.52f, 1f],
            };
            graphics.FillRectangle(bgBrush, outerRect);
        }

        // Subtle warm top glow echoing syphongo.com's --sun-light highlight.
        var glowBounds = new RectangleF(
            -clientBounds.Width * 0.15f,
            -clientBounds.Height * 0.25f,
            clientBounds.Width * 1.3f,
            clientBounds.Height * 0.65f);
        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(glowBounds);
            using var glowBrush = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(95, 0xFF, 0xFE, 0xF5),
                SurroundColors = [Color.FromArgb(0, 0xFF, 0xFA, 0xF0)],
            };
            graphics.FillEllipse(glowBrush, glowBounds);
        }

        var outerStroke = Scale(2f, deviceDpi);
        var borderRect = new RectangleF(
            outerStroke / 2f,
            outerStroke / 2f,
            clientBounds.Width - outerStroke,
            clientBounds.Height - outerStroke);
        using (var outerPath = CreateRoundedRectPath(borderRect, cornerRadius))
        using (var goldBrush = CreateGoldTrimBrush(borderRect))
        using (var goldPen = new Pen(goldBrush, outerStroke))
        {
            graphics.DrawPath(goldPen, outerPath);
        }

        var inset = Scale(4.5f, deviceDpi);
        var innerRect = new RectangleF(
            inset,
            inset,
            clientBounds.Width - inset * 2f,
            clientBounds.Height - inset * 2f);
        using (var innerPath = CreateRoundedRectPath(innerRect, Math.Max(2f, cornerRadius - inset + 1f)))
        using (var innerPen = new Pen(Color.FromArgb(145, ParchmentEdge), Scale(1f, deviceDpi)))
        {
            graphics.DrawPath(innerPen, innerPath);
        }
    }

    public static void DrawGoldDiamondRule(Graphics graphics, float left, float right, float centerY, int deviceDpi)
    {
        var width = right - left;
        if (width <= 12f)
        {
            return;
        }

        var centerX = (left + right) / 2f;
        var diamondRadius = Scale(4.8f, deviceDpi);
        var lineHeight = Math.Max(1f, Scale(1.25f, deviceDpi));
        var ruleRect = new RectangleF(left, centerY - lineHeight / 2f, width, lineHeight);

        using (var ruleBrush = new LinearGradientBrush(ruleRect, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
        {
            ruleBrush.InterpolationColors = new ColorBlend
            {
                Colors =
                [
                    Color.FromArgb(0, GoldLine),
                    GoldLine,
                    GoldLight,
                    GoldLine,
                    Color.FromArgb(0, GoldLine),
                ],
                Positions = [0f, 0.18f, 0.5f, 0.82f, 1f],
            };
            graphics.FillRectangle(ruleBrush, ruleRect);
        }

        DrawFacetedDiamond(graphics, centerX, centerY, diamondRadius, deviceDpi);
    }

    public static void DrawFacetedDiamond(Graphics graphics, float centerX, float centerY, float radius, int deviceDpi)
    {
        var outer = new[]
        {
            new PointF(centerX, centerY - radius),
            new PointF(centerX + radius, centerY),
            new PointF(centerX, centerY + radius),
            new PointF(centerX - radius, centerY),
        };
        var bounds = new RectangleF(centerX - radius, centerY - radius, radius * 2f, radius * 2f);
        using (var fillBrush = new LinearGradientBrush(bounds, Color.FromArgb(0xFB, 0xE3, 0xA0), Color.FromArgb(0xB6, 0x77, 0x1C), 45f))
        {
            fillBrush.InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(0xFB, 0xE3, 0xA0), Color.FromArgb(0xE3, 0xA7, 0x43), Color.FromArgb(0xB6, 0x77, 0x1C)],
                Positions = [0f, 0.5f, 1f],
            };
            graphics.FillPolygon(fillBrush, outer);
        }

        var innerRadius = radius * 0.48f;
        var inner = new[]
        {
            new PointF(centerX, centerY - innerRadius),
            new PointF(centerX + innerRadius, centerY),
            new PointF(centerX, centerY + innerRadius),
            new PointF(centerX - innerRadius, centerY),
        };
        using (var highlight = new SolidBrush(Color.FromArgb(125, 0xFF, 0xF4, 0xCF)))
        {
            graphics.FillPolygon(highlight, inner);
        }

        using var outline = new Pen(Color.FromArgb(0xA9, 0x6C, 0x18), Math.Max(1f, Scale(0.95f, deviceDpi)))
        {
            LineJoin = LineJoin.Round,
        };
        graphics.DrawPolygon(outline, outer);
    }

    public static void DrawFocusRing(Graphics graphics, RectangleF bounds, float radius, int deviceDpi)
    {
        var stroke = Math.Max(1.5f, Scale(1.8f, deviceDpi));
        using var path = CreateRoundedRectPath(bounds, radius);
        using var pen = new Pen(Royal, stroke);
        graphics.DrawPath(pen, path);
    }

    public static RectangleF GetCardBounds(int width, int height, int deviceDpi)
    {
        var margin = Scale(CardMargin, deviceDpi);
        return new RectangleF(
            margin,
            margin,
            width - margin * 2f - 1f,
            height - margin * 2f - 1f);
    }

    public static void DrawParchmentCard(
        Graphics graphics,
        RectangleF cardRect,
        int deviceDpi,
        bool hovered,
        bool pressed,
        bool enabled = true)
    {
        var radius = Scale(CardRadius, deviceDpi);
        Color topFill;
        Color bottomFill;
        Color borderColor;

        if (!enabled)
        {
            topFill = CardDisabledSurface;
            bottomFill = CardDisabledSurfaceBottom;
            borderColor = CardBorderDisabled;
        }
        else if (pressed)
        {
            topFill = CardPressed;
            bottomFill = CardPressedBottom;
            borderColor = CardBorderHover;
        }
        else if (hovered)
        {
            topFill = CardHover;
            bottomFill = ParchmentHi;
            borderColor = CardBorderHover;
        }
        else
        {
            topFill = CardSurface;
            bottomFill = CardSurfaceBottom;
            borderColor = CardBorder;
        }

        using var cardPath = CreateRoundedRectPath(cardRect, radius);
        using (var fillBrush = new LinearGradientBrush(cardRect, topFill, bottomFill, LinearGradientMode.Vertical))
        {
            graphics.FillPath(fillBrush, cardPath);
        }

        using var borderPen = new Pen(borderColor, Math.Max(1f, Scale(CardBorderWidth, deviceDpi)));
        graphics.DrawPath(borderPen, cardPath);
    }

    public static void DrawParchmentWell(
        Graphics graphics,
        RectangleF bounds,
        int deviceDpi,
        Color fill,
        Color borderColor)
    {
        var radius = Scale(WellRadius, deviceDpi);
        using var path = CreateRoundedRectPath(bounds, radius);
        using (var fillBrush = new SolidBrush(fill))
        {
            graphics.FillPath(fillBrush, path);
        }

        using var borderPen = new Pen(borderColor, Math.Max(1f, Scale(WellBorderWidth, deviceDpi)));
        graphics.DrawPath(borderPen, path);
    }
}
