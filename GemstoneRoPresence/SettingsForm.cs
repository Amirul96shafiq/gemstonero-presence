using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace GemstoneRoPresence;

public sealed class SettingsForm : Form
{
    const int LogicalWidth = 448;
    const int OuterCornerRadius = 8;
    const int DwmwaWindowCornerPreference = 33;
    const int DwmwcpRound = 2;
    const int CsDropshadow = 0x00020000;
    const int WmNclButtonDown = 0x00A1;
    const int HtCaption = 0x0002;

    readonly Func<PresenceSettings> _latest;
    readonly ParchmentOptionRow _hideNameRow;
    readonly ParchmentOptionRow _levelUpRow;
    readonly ParchmentOptionRow _joinRow;
    readonly SyphonPillButton _cancelButton;
    readonly SyphonPillButton _saveButton;
    readonly SyphonCloseButton _closeButton;

    Font _titleFont;
    Font _eyebrowFont;
    Bitmap _mascot;
    Rectangle _headerDragBounds;
    Rectangle _mascotMedallionBounds;
    PointF _titlePosition;
    PointF _eyebrowPosition;
    float _dividerY;
    float _footerLineY;
    int _mascotDpi;

    public SettingsForm(PresenceSettings current, Func<PresenceSettings> latest)
    {
        _latest = latest;

        Text = "Settings";
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = SyphonTheme.Parchment;

        _titleFont = SyphonTheme.CreateSerifFont(16f, FontStyle.Bold);
        _eyebrowFont = SyphonTheme.CreateUiFont(7.5f, FontStyle.Bold);
        _mascotDpi = Math.Max(96, DeviceDpi);
        _mascot = SyphonIcon.CreateBitmap(SyphonTheme.ScaleInt(30, _mascotDpi));

        _hideNameRow = new ParchmentOptionRow(
            "Hide character name",
            "Show \"Gemstone RO\" instead of your character's name in Discord.",
            current.HideCharacterName)
        {
            TabIndex = 0,
        };
        _levelUpRow = new ParchmentOptionRow(
            "Level-up moment",
            "Celebrate Base and Job level-ups in your status for 60 seconds.",
            current.LevelUpMoment)
        {
            TabIndex = 1,
        };
        _joinRow = new ParchmentOptionRow(
            "Join Discord button",
            "Display the \"Join Discord\" invite button on your Discord profile.",
            current.ShowJoinDiscordButton)
        {
            TabIndex = 2,
        };

        _cancelButton = new SyphonPillButton("Cancel", SyphonButtonVariant.Secondary)
        {
            DialogResult = DialogResult.Cancel,
            TabIndex = 3,
        };
        _saveButton = new SyphonPillButton("Save", SyphonButtonVariant.Primary)
        {
            TabIndex = 4,
        };
        _saveButton.Click += (_, _) => CommitSave();

        _closeButton = new SyphonCloseButton
        {
            DialogResult = DialogResult.Cancel,
            TabIndex = 5,
            TabStop = false,
            AccessibleName = "Close",
        };
        _closeButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.Add(_closeButton);
        Controls.Add(_hideNameRow);
        Controls.Add(_levelUpRow);
        Controls.Add(_joinRow);
        Controls.Add(_cancelButton);
        Controls.Add(_saveButton);

        AcceptButton = _saveButton;
        CancelButton = _cancelButton;

        ApplyLayout();
    }

    public PresenceSettings? Saved { get; private set; }

    public bool HideCharacterName
    {
        get => _hideNameRow.Checked;
        set => _hideNameRow.Checked = value;
    }

    public bool LevelUpMoment
    {
        get => _levelUpRow.Checked;
        set => _levelUpRow.Checked = value;
    }

    public bool ShowJoinDiscordButton
    {
        get => _joinRow.Checked;
        set => _joinRow.Checked = value;
    }

    public void SaveChanges() => CommitSave();

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (!IsWindows11OrNewer())
            {
                cp.ClassStyle |= CsDropshadow;
            }

            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (IsWindows11OrNewer())
        {
            var preference = DwmwcpRound;
            _ = DwmSetWindowAttribute(Handle, DwmwaWindowCornerPreference, ref preference, sizeof(int));
        }
        else
        {
            UpdateLegacyWindowRegion();
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyLayout();
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && _headerDragBounds.Contains(e.Location))
        {
            ReleaseCapture();
            SendMessage(Handle, WmNclButtonDown, HtCaption, IntPtr.Zero);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var dpi = Math.Max(96, DeviceDpi);
        var radius = SyphonTheme.Scale(OuterCornerRadius, dpi);
        SyphonTheme.DrawParchmentSurface(graphics, ClientRectangle, radius, dpi);

        DrawHeader(graphics, dpi);

        var padX = SyphonTheme.Scale(22f, dpi);
        SyphonTheme.DrawGoldDiamondRule(graphics, padX, ClientSize.Width - padX, _dividerY, dpi);

        using var footerPen = new Pen(SyphonTheme.OnParchmentLine, Math.Max(1f, SyphonTheme.Scale(1f, dpi)));
        graphics.DrawLine(footerPen, padX, _footerLineY, ClientSize.Width - padX, _footerLineY);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _eyebrowFont.Dispose();
            _mascot.Dispose();
        }

        base.Dispose(disposing);
    }

    void CommitSave()
    {
        var source = _latest();
        Saved = new PresenceSettings
        {
            HideCharacterName = _hideNameRow.Checked,
            LevelUpMoment = _levelUpRow.Checked,
            JoinDiscordUrl = source.JoinDiscordUrl,
            ShowJoinDiscordButton = _joinRow.Checked,
        };
        DialogResult = DialogResult.OK;
        Close();
    }

    void DrawHeader(Graphics graphics, int dpi)
    {
        using (var medallionBrush = new LinearGradientBrush(
            _mascotMedallionBounds,
            SyphonTheme.ParchmentHi,
            SyphonTheme.SecondaryBottom,
            LinearGradientMode.Vertical))
        {
            graphics.FillEllipse(medallionBrush, _mascotMedallionBounds);
        }

        using (var rimPen = new Pen(SyphonTheme.GoldLine, Math.Max(1.2f, SyphonTheme.Scale(1.4f, dpi))))
        {
            graphics.DrawEllipse(rimPen, _mascotMedallionBounds);
        }

        var mascotX = _mascotMedallionBounds.X + (_mascotMedallionBounds.Width - _mascot.Width) / 2;
        var mascotY = _mascotMedallionBounds.Y + (_mascotMedallionBounds.Height - _mascot.Height) / 2;
        graphics.DrawImage(_mascot, mascotX, mascotY, _mascot.Width, _mascot.Height);

        using (var glowBrush = new SolidBrush(Color.FromArgb(190, SyphonTheme.ParchmentHi)))
        {
            graphics.DrawString("Settings", _titleFont, glowBrush, _titlePosition.X, _titlePosition.Y + SyphonTheme.Scale(1f, dpi));
        }

        using (var titleBrush = new SolidBrush(SyphonTheme.Royal))
        {
            graphics.DrawString("Settings", _titleFont, titleBrush, _titlePosition);
        }

        using (var eyebrowBrush = new SolidBrush(SyphonTheme.GoldBrown))
        {
            graphics.DrawString("DISCORD RICH PRESENCE", _eyebrowFont, eyebrowBrush, _eyebrowPosition);
        }
    }

    void ApplyLayout()
    {
        var dpi = Math.Max(96, DeviceDpi);
        if (_mascotDpi != dpi)
        {
            _mascot.Dispose();
            _mascot = SyphonIcon.CreateBitmap(SyphonTheme.ScaleInt(30, dpi));
            _mascotDpi = dpi;
        }

        var width = SyphonTheme.ScaleInt(LogicalWidth, dpi);
        var padX = SyphonTheme.ScaleInt(22, dpi);
        var padTop = SyphonTheme.ScaleInt(18, dpi);
        var padBottom = SyphonTheme.ScaleInt(18, dpi);
        var contentWidth = width - padX * 2;

        var medallionSize = SyphonTheme.ScaleInt(40, dpi);
        _mascotMedallionBounds = new Rectangle(padX, padTop, medallionSize, medallionSize);

        var titleSize = TextRenderer.MeasureText("Settings", _titleFont, new Size(contentWidth, 0), TextFormatFlags.NoPadding);
        var eyebrowSize = TextRenderer.MeasureText("DISCORD RICH PRESENCE", _eyebrowFont, new Size(contentWidth, 0), TextFormatFlags.NoPadding);
        var textGap = SyphonTheme.ScaleInt(2, dpi);
        var textBlockHeight = titleSize.Height + textGap + eyebrowSize.Height;
        var headerHeight = Math.Max(medallionSize, textBlockHeight);

        var textX = _mascotMedallionBounds.Right + SyphonTheme.ScaleInt(12, dpi);
        var textStartY = padTop + Math.Max(0, (headerHeight - textBlockHeight) / 2);
        _titlePosition = new PointF(textX, textStartY);
        _eyebrowPosition = new PointF(textX + SyphonTheme.Scale(1f, dpi), textStartY + titleSize.Height + textGap);

        var closeSize = SyphonTheme.ScaleInt(30, dpi);
        _closeButton.Bounds = new Rectangle(
            width - padX - closeSize,
            padTop + Math.Max(0, (headerHeight - closeSize) / 2),
            closeSize,
            closeSize);

        _dividerY = padTop + headerHeight + SyphonTheme.ScaleInt(14, dpi);
        _headerDragBounds = new Rectangle(0, 0, width, (int)_dividerY);

        var cursorY = (int)_dividerY + SyphonTheme.ScaleInt(14, dpi);
        var rowGap = SyphonTheme.ScaleInt(10, dpi);
        ParchmentOptionRow[] rows = [_hideNameRow, _levelUpRow, _joinRow];
        foreach (var row in rows)
        {
            row.UpdateDpiMetrics(dpi);
            var rowHeight = row.MeasurePreferredHeight(contentWidth);
            row.Bounds = new Rectangle(padX, cursorY, contentWidth, rowHeight);
            cursorY += rowHeight + rowGap;
        }

        _footerLineY = cursorY - rowGap + SyphonTheme.ScaleInt(14, dpi);

        var buttonHeight = SyphonTheme.ScaleInt(38, dpi);
        var buttonGap = SyphonTheme.ScaleInt(10, dpi);
        var saveWidth = _saveButton.MeasurePreferredWidth(SyphonTheme.ScaleInt(108, dpi), dpi);
        var cancelWidth = _cancelButton.MeasurePreferredWidth(SyphonTheme.ScaleInt(96, dpi), dpi);
        var buttonY = (int)_footerLineY + SyphonTheme.ScaleInt(14, dpi);

        _saveButton.Bounds = new Rectangle(width - padX - saveWidth, buttonY, saveWidth, buttonHeight);
        _cancelButton.Bounds = new Rectangle(_saveButton.Left - buttonGap - cancelWidth, buttonY, cancelWidth, buttonHeight);

        var totalHeight = _saveButton.Bottom + padBottom;
        ClientSize = new Size(width, totalHeight);

        if (IsHandleCreated && !IsWindows11OrNewer())
        {
            UpdateLegacyWindowRegion();
        }
    }

    void UpdateLegacyWindowRegion()
    {
        var dpi = Math.Max(96, DeviceDpi);
        var radius = SyphonTheme.Scale(OuterCornerRadius, dpi);
        using var path = SyphonTheme.CreateRoundedRectPath(
            new RectangleF(0, 0, ClientSize.Width, ClientSize.Height),
            radius);
        var previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }

    static bool IsWindows11OrNewer() =>
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int msg, int wParam, IntPtr lParam);
}

sealed class ParchmentOptionRow : Control
{
    readonly string _title;
    readonly string _description;
    Font _titleFont;
    Font _descriptionFont;
    bool _checked;
    bool _hovered;
    bool _pressed;
    int _dpi = 96;

    public ParchmentOptionRow(string title, string description, bool initialValue)
    {
        _title = title;
        _description = description;
        _checked = initialValue;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable
            | ControlStyles.SupportsTransparentBackColor,
            true);

        BackColor = Color.Transparent;
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleName = title;
        AccessibleDescription = description;
        AccessibleRole = AccessibleRole.CheckButton;

        _titleFont = SyphonTheme.CreateSerifFont(10.5f, FontStyle.Bold);
        _descriptionFont = SyphonTheme.CreateUiFont(8.75f, FontStyle.Regular);
    }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
            {
                return;
            }

            _checked = value;
            Invalidate();
        }
    }

    public void UpdateDpiMetrics(int dpi)
    {
        _dpi = Math.Max(96, dpi);
    }

    public int MeasurePreferredHeight(int width)
    {
        var padX = SyphonTheme.ScaleInt(14, _dpi);
        var padY = SyphonTheme.ScaleInt(11, _dpi);
        var toggleWidth = SyphonTheme.ScaleInt(46, _dpi);
        var columnGap = SyphonTheme.ScaleInt(14, _dpi);
        var textGap = SyphonTheme.ScaleInt(3, _dpi);
        var textWidth = Math.Max(80, width - padX * 2 - toggleWidth - columnGap);

        var titleSize = TextRenderer.MeasureText(
            _title,
            _titleFont,
            new Size(textWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        var descriptionSize = TextRenderer.MeasureText(
            _description,
            _descriptionFont,
            new Size(textWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

        var textHeight = titleSize.Height + textGap + descriptionSize.Height;
        var toggleHeight = SyphonTheme.ScaleInt(24, _dpi);
        return padY * 2 + Math.Max(textHeight, toggleHeight);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && _pressed)
        {
            _pressed = false;
            if (ClientRectangle.Contains(e.Location))
            {
                Toggle();
            }
            else
            {
                Invalidate();
            }
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            Toggle();
        }
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var dpi = Math.Max(96, DeviceDpi);
        _dpi = dpi;

        var margin = SyphonTheme.Scale(1.5f, dpi);
        var cardRect = new RectangleF(
            margin,
            margin,
            Width - margin * 2f - 1f,
            Height - margin * 2f - 1f);
        var radius = SyphonTheme.Scale(10f, dpi);

        var topFill = _pressed
            ? SyphonTheme.CardPressed
            : _hovered
                ? SyphonTheme.CardHover
                : SyphonTheme.CardSurface;
        var bottomFill = _pressed
            ? Color.FromArgb(0xF0, 0xDF, 0xBB)
            : _hovered
                ? SyphonTheme.ParchmentHi
                : Color.FromArgb(0xF9, 0xEE, 0xD6);

        using (var cardPath = SyphonTheme.CreateRoundedRectPath(cardRect, radius))
        {
            using (var fillBrush = new LinearGradientBrush(cardRect, topFill, bottomFill, LinearGradientMode.Vertical))
            {
                graphics.FillPath(fillBrush, cardPath);
            }

            var borderColor = _hovered || _checked ? SyphonTheme.CardBorderHover : SyphonTheme.CardBorder;
            using (var borderPen = new Pen(borderColor, Math.Max(1f, SyphonTheme.Scale(1.15f, dpi))))
            {
                graphics.DrawPath(borderPen, cardPath);
            }
        }

        if (Focused && ShowFocusCues)
        {
            SyphonTheme.DrawFocusRing(graphics, cardRect, radius, dpi);
        }

        var padX = SyphonTheme.ScaleInt(14, dpi);
        var padY = SyphonTheme.ScaleInt(11, dpi);
        var toggleWidth = SyphonTheme.ScaleInt(46, dpi);
        var toggleHeight = SyphonTheme.ScaleInt(24, dpi);
        var columnGap = SyphonTheme.ScaleInt(14, dpi);
        var textGap = SyphonTheme.ScaleInt(3, dpi);

        var toggleRect = new RectangleF(
            Width - padX - toggleWidth,
            (Height - toggleHeight) / 2f,
            toggleWidth,
            toggleHeight);
        DrawToggleSwitch(graphics, toggleRect, dpi);

        var textWidth = Math.Max(60, (int)toggleRect.Left - columnGap - padX);
        var titleRect = new Rectangle(padX, padY, textWidth, Height - padY * 2);
        var titleFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
        var titleSize = TextRenderer.MeasureText(graphics, _title, _titleFont, titleRect.Size, titleFlags);
        var titleColor = _hovered ? SyphonTheme.Royal : SyphonTheme.Ink;
        TextRenderer.DrawText(graphics, _title, _titleFont, titleRect, titleColor, titleFlags);

        var descriptionRect = new Rectangle(
            padX,
            padY + titleSize.Height + textGap,
            textWidth,
            Math.Max(1, Height - padY * 2 - titleSize.Height - textGap));
        TextRenderer.DrawText(
            graphics,
            _description,
            _descriptionFont,
            descriptionRect,
            SyphonTheme.InkMuted,
            titleFlags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _descriptionFont.Dispose();
        }

        base.Dispose(disposing);
    }

    void Toggle()
    {
        Checked = !Checked;
    }

    void DrawToggleSwitch(Graphics graphics, RectangleF trackRect, int dpi)
    {
        var trackRadius = trackRect.Height / 2f;
        using (var trackPath = SyphonTheme.CreateRoundedRectPath(trackRect, trackRadius))
        {
            if (_checked)
            {
                using var onBrush = new LinearGradientBrush(trackRect, SyphonTheme.GreenHi, SyphonTheme.GreenLo, LinearGradientMode.Vertical);
                onBrush.InterpolationColors = new ColorBlend
                {
                    Colors = [SyphonTheme.GreenHi, SyphonTheme.Green, SyphonTheme.GreenMid, SyphonTheme.GreenLo],
                    Positions = [0f, 0.25f, 0.65f, 1f],
                };
                graphics.FillPath(onBrush, trackPath);

                using var borderPen = new Pen(SyphonTheme.GreenEdge, Math.Max(1.2f, SyphonTheme.Scale(1.3f, dpi)));
                graphics.DrawPath(borderPen, trackPath);
            }
            else
            {
                using var offBrush = new LinearGradientBrush(trackRect, SyphonTheme.ToggleOffTop, SyphonTheme.ToggleOffBottom, LinearGradientMode.Vertical);
                graphics.FillPath(offBrush, trackPath);

                using var borderPen = new Pen(SyphonTheme.WellFrame, Math.Max(1.2f, SyphonTheme.Scale(1.3f, dpi)));
                graphics.DrawPath(borderPen, trackPath);
            }
        }

        var thumbInset = SyphonTheme.Scale(3f, dpi);
        var thumbSize = trackRect.Height - thumbInset * 2f;
        var thumbX = _checked
            ? trackRect.Right - thumbInset - thumbSize
            : trackRect.Left + thumbInset;
        var thumbRect = new RectangleF(thumbX, trackRect.Top + thumbInset, thumbSize, thumbSize);

        var shadowRect = new RectangleF(thumbRect.X, thumbRect.Y + SyphonTheme.Scale(1f, dpi), thumbRect.Width, thumbRect.Height);
        using (var shadowBrush = new SolidBrush(Color.FromArgb(65, 0x3D, 0x26, 0x0A)))
        {
            graphics.FillEllipse(shadowBrush, shadowRect);
        }

        using (var thumbBrush = new LinearGradientBrush(thumbRect, SyphonTheme.OnGreen, SyphonTheme.SecondaryBottom, LinearGradientMode.Vertical))
        {
            graphics.FillEllipse(thumbBrush, thumbRect);
        }

        var thumbBorder = _checked ? SyphonTheme.GoldLine : SyphonTheme.WellFrame;
        using (var thumbPen = new Pen(thumbBorder, Math.Max(1f, SyphonTheme.Scale(1f, dpi))))
        {
            graphics.DrawEllipse(thumbPen, thumbRect);
        }
    }
}

enum SyphonButtonVariant
{
    Primary,
    Secondary,
}

sealed class SyphonPillButton : Control, IButtonControl
{
    readonly SyphonButtonVariant _variant;
    Font _labelFont;
    bool _hovered;
    bool _pressed;
    bool _isDefault;

    public SyphonPillButton(string text, SyphonButtonVariant variant)
    {
        Text = text;
        _variant = variant;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable
            | ControlStyles.SupportsTransparentBackColor,
            true);

        BackColor = Color.Transparent;
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleName = text;
        AccessibleRole = AccessibleRole.PushButton;

        _labelFont = SyphonTheme.CreateSerifFont(10f, FontStyle.Bold);
    }

    public DialogResult DialogResult { get; set; }

    public void NotifyDefault(bool value)
    {
        if (_isDefault == value)
        {
            return;
        }

        _isDefault = value;
        Invalidate();
    }

    public void PerformClick()
    {
        if (CanSelect)
        {
            TriggerClick();
        }
    }

    public int MeasurePreferredWidth(int minimumWidth, int dpi)
    {
        var textSize = TextRenderer.MeasureText(Text, _labelFont, Size.Empty, TextFormatFlags.NoPadding);
        var horizontalPadding = SyphonTheme.ScaleInt(36, dpi);
        return Math.Max(minimumWidth, textSize.Width + horizontalPadding);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && _pressed)
        {
            _pressed = false;
            Invalidate();
            if (ClientRectangle.Contains(e.Location))
            {
                TriggerClick();
            }
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            TriggerClick();
        }
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var dpi = Math.Max(96, DeviceDpi);
        var inset = SyphonTheme.Scale(2f, dpi);
        var liftOffset = _pressed ? SyphonTheme.Scale(1f, dpi) : 0f;
        var pillRect = new RectangleF(
            inset,
            inset + liftOffset,
            Width - inset * 2f - 1f,
            Height - inset * 2f - SyphonTheme.Scale(2f, dpi));
        var radius = pillRect.Height / 2f;

        if (_variant == SyphonButtonVariant.Primary)
        {
            PaintPrimary(graphics, pillRect, radius, dpi);
        }
        else
        {
            PaintSecondary(graphics, pillRect, radius, dpi);
        }

        if (Focused && ShowFocusCues)
        {
            var focusRect = new RectangleF(
                inset * 0.5f,
                inset * 0.5f,
                Width - inset - 1f,
                Height - inset - 1f);
            SyphonTheme.DrawFocusRing(graphics, focusRect, focusRect.Height / 2f, dpi);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _labelFont.Dispose();
        }

        base.Dispose(disposing);
    }

    void TriggerClick()
    {
        if (DialogResult != DialogResult.None && FindForm() is Form form)
        {
            form.DialogResult = DialogResult;
        }

        OnClick(EventArgs.Empty);
    }

    void PaintPrimary(Graphics graphics, RectangleF pillRect, float radius, int dpi)
    {
        if (!_pressed)
        {
            var lipRect = new RectangleF(pillRect.X, pillRect.Y + SyphonTheme.Scale(1.8f, dpi), pillRect.Width, pillRect.Height);
            using var lipPath = SyphonTheme.CreateRoundedRectPath(lipRect, radius);
            using var lipBrush = new SolidBrush(SyphonTheme.GoldShadow);
            graphics.FillPath(lipBrush, lipPath);
        }

        using (var pillPath = SyphonTheme.CreateRoundedRectPath(pillRect, radius))
        {
            var top = _pressed ? Color.FromArgb(0x3B, 0xA3, 0x3D) : _hovered ? Color.FromArgb(0x5E, 0xD0, 0x5F) : SyphonTheme.GreenHi;
            var upperMid = _pressed ? Color.FromArgb(0x16, 0x7A, 0x25) : _hovered ? Color.FromArgb(0x22, 0x9C, 0x33) : SyphonTheme.GreenTop;
            var mid = _pressed ? Color.FromArgb(0x0C, 0x67, 0x1E) : _hovered ? Color.FromArgb(0x15, 0x89, 0x2B) : SyphonTheme.GreenMid;
            var low = _pressed ? Color.FromArgb(0x04, 0x53, 0x17) : _hovered ? Color.FromArgb(0x08, 0x71, 0x20) : SyphonTheme.GreenLo;

            using (var fillBrush = new LinearGradientBrush(pillRect, top, low, LinearGradientMode.Vertical))
            {
                fillBrush.InterpolationColors = new ColorBlend
                {
                    Colors = [top, upperMid, mid, low, Color.FromArgb(0x0B, 0x73, 0x1F)],
                    Positions = [0f, 0.18f, 0.5f, 0.84f, 1f],
                };
                graphics.FillPath(fillBrush, pillPath);
            }

            // Specular highlight across the top quarter matching syphongo.com's .btn-download sheen.
            var sheenRect = new RectangleF(
                pillRect.X + SyphonTheme.Scale(3f, dpi),
                pillRect.Y + SyphonTheme.Scale(1.5f, dpi),
                pillRect.Width - SyphonTheme.Scale(6f, dpi),
                pillRect.Height * 0.34f);
            using (var sheenPath = SyphonTheme.CreateRoundedRectPath(sheenRect, sheenRect.Height / 2f))
            using (var sheenBrush = new LinearGradientBrush(
                sheenRect,
                Color.FromArgb(86, 0xEB, 0xFF, 0xE1),
                Color.FromArgb(0, 0xEB, 0xFF, 0xE1),
                LinearGradientMode.Vertical))
            {
                graphics.FillPath(sheenBrush, sheenPath);
            }

            using (var innerRim = new Pen(Color.FromArgb(190, SyphonTheme.GreenEdge), Math.Max(1f, SyphonTheme.Scale(1.2f, dpi))))
            {
                var innerRect = RectangleF.Inflate(pillRect, -SyphonTheme.Scale(1.4f, dpi), -SyphonTheme.Scale(1.4f, dpi));
                using var innerPath = SyphonTheme.CreateRoundedRectPath(innerRect, innerRect.Height / 2f);
                graphics.DrawPath(innerRim, innerPath);
            }

            using (var goldBrush = SyphonTheme.CreateGoldTrimBrush(pillRect))
            using (var goldPen = new Pen(goldBrush, Math.Max(1.6f, SyphonTheme.Scale(1.9f, dpi))))
            {
                graphics.DrawPath(goldPen, pillPath);
            }
        }

        var textBounds = Rectangle.Round(pillRect);
        var shadowBounds = new Rectangle(textBounds.X, textBounds.Y + SyphonTheme.ScaleInt(1, dpi), textBounds.Width, textBounds.Height);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(graphics, Text, _labelFont, shadowBounds, SyphonTheme.GreenTextShadow, flags);
        TextRenderer.DrawText(graphics, Text, _labelFont, textBounds, _hovered ? Color.White : SyphonTheme.OnGreen, flags);
    }

    void PaintSecondary(Graphics graphics, RectangleF pillRect, float radius, int dpi)
    {
        if (!_pressed)
        {
            var shadowRect = new RectangleF(pillRect.X, pillRect.Y + SyphonTheme.Scale(1.5f, dpi), pillRect.Width, pillRect.Height);
            using var shadowPath = SyphonTheme.CreateRoundedRectPath(shadowRect, radius);
            using var shadowBrush = new SolidBrush(Color.FromArgb(55, 0x9B, 0x6A, 0x1E));
            graphics.FillPath(shadowBrush, shadowPath);
        }

        using (var pillPath = SyphonTheme.CreateRoundedRectPath(pillRect, radius))
        {
            var top = _pressed ? SyphonTheme.CardPressed : _hovered ? SyphonTheme.CardHover : SyphonTheme.ParchmentHi;
            var bottom = _pressed ? Color.FromArgb(0xED, 0xDB, 0xB5) : _hovered ? SyphonTheme.SecondaryHoverBottom : SyphonTheme.SecondaryBottom;
            using (var fillBrush = new LinearGradientBrush(pillRect, top, bottom, LinearGradientMode.Vertical))
            {
                graphics.FillPath(fillBrush, pillPath);
            }

            var borderColor = _hovered ? SyphonTheme.WellFrame : SyphonTheme.GoldLine;
            using (var borderPen = new Pen(borderColor, Math.Max(1.1f, SyphonTheme.Scale(1.25f, dpi))))
            {
                graphics.DrawPath(borderPen, pillPath);
            }
        }

        var textBounds = Rectangle.Round(pillRect);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        var textColor = _hovered ? SyphonTheme.RoyalHover : SyphonTheme.Royal;
        TextRenderer.DrawText(graphics, Text, _labelFont, textBounds, textColor, flags);
    }
}

sealed class SyphonCloseButton : Control
{
    bool _hovered;
    bool _pressed;

    public SyphonCloseButton()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.SupportsTransparentBackColor,
            true);

        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
    }

    public DialogResult DialogResult { get; set; }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && _pressed)
        {
            _pressed = false;
            Invalidate();
            if (ClientRectangle.Contains(e.Location))
            {
                OnClick(EventArgs.Empty);
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var dpi = Math.Max(96, DeviceDpi);
        var circleRect = new RectangleF(1f, 1f, Width - 3f, Height - 3f);
        if (_hovered || _pressed)
        {
            var fill = _pressed ? SyphonTheme.CardPressed : Color.FromArgb(220, SyphonTheme.SecondaryBottom);
            using var fillBrush = new SolidBrush(fill);
            graphics.FillEllipse(fillBrush, circleRect);

            using var ringPen = new Pen(SyphonTheme.GoldLine, Math.Max(1f, SyphonTheme.Scale(1.1f, dpi)));
            graphics.DrawEllipse(ringPen, circleRect);
        }

        var half = Width * 0.19f;
        var centerX = Width / 2f;
        var centerY = Height / 2f;
        var glyphColor = _hovered ? SyphonTheme.Royal : SyphonTheme.GoldBrown;
        using var glyphPen = new Pen(glyphColor, Math.Max(1.6f, SyphonTheme.Scale(1.75f, dpi)))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        graphics.DrawLine(glyphPen, centerX - half, centerY - half, centerX + half, centerY + half);
        graphics.DrawLine(glyphPen, centerX + half, centerY - half, centerX - half, centerY + half);
    }
}
