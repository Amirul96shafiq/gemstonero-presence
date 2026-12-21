using System.Diagnostics;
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
    readonly ParchmentOptionRow _privacyRow;
    readonly ParchmentOptionRow _levelUpRow;
    readonly ParchmentOptionRow _joinRow;
    readonly ParchmentUrlRow _playUrlRow;
    readonly ParchmentFlavorRow _flavorRow;
    readonly int _initialIntervalMinutes;
    readonly string _initialPlayUrl;
    readonly SyphonPillButton _cancelButton;
    readonly SyphonPillButton _saveButton;
    readonly SyphonCloseButton _closeButton;
    bool _levelUpPreference;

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

        _privacyRow = new ParchmentOptionRow(
            "Privacy mode",
            "Hide character name, job, level, and job badge on Discord.",
            current.PrivacyMode)
        {
            TabIndex = 0,
        };
        _levelUpPreference = current.LevelUpMoment;
        _levelUpRow = new ParchmentOptionRow(
            "Level-up moment",
            "Celebrate Base and Job level-ups in your status for 60 seconds.",
            current.PrivacyMode ? false : current.LevelUpMoment)
        {
            TabIndex = 1,
        };
        _privacyRow.CheckedChanged += (_, _) => OnPrivacyModeChanged();
        _levelUpRow.CheckedChanged += (_, _) =>
        {
            if (_levelUpRow.Enabled)
            {
                _levelUpPreference = _levelUpRow.Checked;
            }
        };
        ApplyPrivacyMode();
        _joinRow = new ParchmentOptionRow(
            "Join Discord button",
            "Display the \"Join Discord\" invite button on your Discord profile.",
            current.ShowJoinDiscordButton)
        {
            TabIndex = 2,
        };
        _initialPlayUrl = string.IsNullOrWhiteSpace(current.PlayGemstoneUrl)
            ? ""
            : current.PlayGemstoneUrl.Trim();
        _playUrlRow = new ParchmentUrlRow(
            "Play Gemstone invite",
            "Log in and go to ",
            PresenceSettings.ReferralPageUrl,
            " to copy the link.",
            _initialPlayUrl,
            PresenceSettings.PlayUrlPlaceholder)
        {
            TabIndex = 3,
        };
        _playUrlRow.ErrorChanged += (_, _) => ApplyLayout();
        _initialIntervalMinutes = Math.Max(1, current.FlavorIntervalMinutes);
        _flavorRow = new ParchmentFlavorRow(
            "Flavor text",
            "Show a rotating line when someone hovers over the SG logo in Discord.",
            current.FlavorText,
            "Rotation interval",
            "Minutes between flavor line changes.",
            _initialIntervalMinutes)
        {
            TabIndex = 4,
        };

        _cancelButton = new SyphonPillButton("Cancel", SyphonButtonVariant.Secondary)
        {
            DialogResult = DialogResult.Cancel,
            TabIndex = 6,
        };
        _saveButton = new SyphonPillButton("Save", SyphonButtonVariant.Primary)
        {
            TabIndex = 7,
        };
        _saveButton.Click += (_, _) => CommitSave();

        _closeButton = new SyphonCloseButton
        {
            DialogResult = DialogResult.Cancel,
            TabIndex = 9,
            TabStop = false,
            AccessibleName = "Close",
        };
        _closeButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.Add(_closeButton);
        Controls.Add(_privacyRow);
        Controls.Add(_levelUpRow);
        Controls.Add(_joinRow);
        Controls.Add(_playUrlRow);
        Controls.Add(_flavorRow);
        Controls.Add(_cancelButton);
        Controls.Add(_saveButton);

        AcceptButton = _saveButton;
        CancelButton = _cancelButton;

        ApplyLayout();
    }

    public PresenceSettings? Saved { get; private set; }

    public bool PrivacyMode
    {
        get => _privacyRow.Checked;
        set => _privacyRow.Checked = value;
    }

    public bool LevelUpMoment
    {
        get => _privacyRow.Checked ? _levelUpPreference : _levelUpRow.Checked;
        set
        {
            _levelUpPreference = value;
            if (!_privacyRow.Checked)
            {
                _levelUpRow.Checked = value;
            }
        }
    }

    public bool ShowJoinDiscordButton
    {
        get => _joinRow.Checked;
        set => _joinRow.Checked = value;
    }

    public string PlayGemstoneUrl
    {
        get => _playUrlRow.Url;
        set => _playUrlRow.Url = value;
    }

    public bool FlavorText
    {
        get => _flavorRow.Checked;
        set => _flavorRow.Checked = value;
    }

    public int FlavorIntervalMinutes
    {
        get
        {
            _flavorRow.CommitPendingEdit();
            return _flavorRow.IntervalMinutes;
        }
        set => _flavorRow.IntervalMinutes = Math.Max(1, value);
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
        if (!_playUrlRow.TryValidate(out var playUrl))
        {
            return;
        }

        var source = _latest();
        var interval = FlavorIntervalMinutes;
        Saved = new PresenceSettings
        {
            PrivacyMode = _privacyRow.Checked,
            LevelUpMoment = _privacyRow.Checked ? _levelUpPreference : _levelUpRow.Checked,
            FlavorText = _flavorRow.Checked,
            FlavorIntervalMinutes = interval == _initialIntervalMinutes ? source.FlavorIntervalMinutes : interval,
            FlavorLines = new(source.FlavorLines),
            JoinDiscordUrl = source.JoinDiscordUrl,
            PlayGemstoneUrl = string.Equals(playUrl, _initialPlayUrl, StringComparison.Ordinal)
                ? source.PlayGemstoneUrl
                : playUrl,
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
        ParchmentOptionRow[] leadingRows = [_privacyRow, _levelUpRow, _joinRow];
        foreach (var row in leadingRows)
        {
            row.UpdateDpiMetrics(dpi);
            var rowHeight = row.MeasurePreferredHeight(contentWidth);
            row.Bounds = new Rectangle(padX, cursorY, contentWidth, rowHeight);
            cursorY += rowHeight + rowGap;
        }

        _playUrlRow.UpdateDpiMetrics(dpi);
        var playUrlHeight = _playUrlRow.MeasurePreferredHeight(contentWidth);
        _playUrlRow.Bounds = new Rectangle(padX, cursorY, contentWidth, playUrlHeight);
        cursorY += playUrlHeight + rowGap;

        _flavorRow.UpdateDpiMetrics(dpi);
        var flavorHeight = _flavorRow.MeasurePreferredHeight(contentWidth);
        _flavorRow.Bounds = new Rectangle(padX, cursorY, contentWidth, flavorHeight);
        _footerLineY = _flavorRow.Bottom + SyphonTheme.ScaleInt(14, dpi);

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

    void OnPrivacyModeChanged()
    {
        if (_privacyRow.Checked)
        {
            _levelUpPreference = _levelUpRow.Checked;
        }

        ApplyPrivacyMode();
    }

    void ApplyPrivacyMode()
    {
        if (_privacyRow.Checked)
        {
            _levelUpRow.Enabled = false;
            _levelUpRow.Checked = false;
            return;
        }

        _levelUpRow.Enabled = true;
        _levelUpRow.Checked = _levelUpPreference;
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

    public event EventHandler? CheckedChanged;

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
            CheckedChanged?.Invoke(this, EventArgs.Empty);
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

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        TabStop = Enabled;
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        if (!Enabled)
        {
            _hovered = false;
            _pressed = false;
        }

        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (!Enabled)
        {
            return;
        }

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
        if (!Enabled || e.Button != MouseButtons.Left)
        {
            return;
        }

        Focus();
        _pressed = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!Enabled || e.Button != MouseButtons.Left || !_pressed)
        {
            return;
        }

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

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled || e.KeyCode != Keys.Space)
        {
            return;
        }

        e.Handled = true;
        e.SuppressKeyPress = true;
        Toggle();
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

        var cardRect = SyphonTheme.GetCardBounds(Width, Height, dpi);
        var radius = SyphonTheme.Scale(SyphonTheme.CardRadius, dpi);
        SyphonTheme.DrawParchmentCard(graphics, cardRect, dpi, _hovered && Enabled, _pressed, Enabled);

        if (Focused && ShowFocusCues && Enabled)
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
        var titleColor = !Enabled ? SyphonTheme.InkMuted : _hovered ? SyphonTheme.Royal : SyphonTheme.Ink;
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
        if (!Enabled)
        {
            return;
        }

        Checked = !Checked;
    }

    void DrawToggleSwitch(Graphics graphics, RectangleF trackRect, int dpi)
    {
        var trackRadius = trackRect.Height / 2f;
        using (var trackPath = SyphonTheme.CreateRoundedRectPath(trackRect, trackRadius))
        {
            if (!Enabled)
            {
                using var disabledBrush = new SolidBrush(SyphonTheme.ToggleOffBottom);
                graphics.FillPath(disabledBrush, trackPath);

                using var disabledPen = new Pen(SyphonTheme.WellFrameDisabled, Math.Max(1.2f, SyphonTheme.Scale(1.3f, dpi)));
                graphics.DrawPath(disabledPen, trackPath);
            }
            else if (_checked)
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

sealed class ParchmentFlavorRow : Control
{
    readonly string _title;
    readonly string _description;
    readonly ParchmentIntervalRow _intervalRow;
    Font _titleFont;
    Font _descriptionFont;
    bool _checked;
    bool _hovered;
    bool _pressed;
    int _dpi = 96;
    int _headerHeight;

    public ParchmentFlavorRow(
        string title,
        string description,
        bool initialValue,
        string intervalTitle,
        string intervalDescription,
        int initialIntervalMinutes)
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

        _intervalRow = new ParchmentIntervalRow(intervalTitle, intervalDescription, initialIntervalMinutes, embedded: true)
        {
            Enabled = initialValue,
            TabIndex = 0,
        };
        _intervalRow.GotFocus += (_, _) => Invalidate();
        _intervalRow.LostFocus += (_, _) => Invalidate();
        _intervalRow.MouseEnter += (_, _) =>
        {
            _hovered = true;
            Invalidate();
        };
        _intervalRow.MouseLeave += (_, _) =>
        {
            if (!ClientRectangle.Contains(PointToClient(MousePosition)))
            {
                _hovered = false;
                _pressed = false;
                Invalidate();
            }
        };
        Controls.Add(_intervalRow);
    }

    public event EventHandler? CheckedChanged;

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
            _intervalRow.Enabled = _checked;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public int IntervalMinutes
    {
        get => _intervalRow.Value;
        set => _intervalRow.Value = Math.Max(1, value);
    }

    public void CommitPendingEdit() => _intervalRow.CommitPendingEdit();

    public void UpdateDpiMetrics(int dpi)
    {
        _dpi = Math.Max(96, dpi);
        _intervalRow.UpdateDpiMetrics(_dpi);
        LayoutInterval();
    }

    public int MeasurePreferredHeight(int width)
    {
        _headerHeight = MeasureHeaderHeight(width);
        return _headerHeight + _intervalRow.MeasurePreferredHeight(width);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutInterval();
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
        if (!ClientRectangle.Contains(PointToClient(MousePosition)))
        {
            _hovered = false;
            _pressed = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = e.Y < _headerHeight ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && e.Y < _headerHeight)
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
            if (ClientRectangle.Contains(e.Location) && e.Y < _headerHeight)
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
        LayoutInterval();

        var cardRect = SyphonTheme.GetCardBounds(Width, Height, dpi);
        var radius = SyphonTheme.Scale(SyphonTheme.CardRadius, dpi);
        SyphonTheme.DrawParchmentCard(graphics, cardRect, dpi, _hovered, _pressed);

        if ((Focused || _intervalRow.Focused) && ShowFocusCues)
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
            padY + Math.Max(0, (_headerHeight - padY * 2 - toggleHeight) / 2f),
            toggleWidth,
            toggleHeight);
        DrawToggleSwitch(graphics, toggleRect, dpi);

        var textWidth = Math.Max(60, (int)toggleRect.Left - columnGap - padX);
        var titleRect = new Rectangle(padX, padY, textWidth, Math.Max(1, _headerHeight - padY));
        var titleFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
        var titleSize = TextRenderer.MeasureText(graphics, _title, _titleFont, titleRect.Size, titleFlags);
        var titleColor = _hovered ? SyphonTheme.Royal : SyphonTheme.Ink;
        TextRenderer.DrawText(graphics, _title, _titleFont, titleRect, titleColor, titleFlags);

        var descriptionRect = new Rectangle(
            padX,
            padY + titleSize.Height + textGap,
            textWidth,
            Math.Max(1, _headerHeight - padY - titleSize.Height - textGap));
        TextRenderer.DrawText(
            graphics,
            _description,
            _descriptionFont,
            descriptionRect,
            SyphonTheme.InkMuted,
            titleFlags);

        var dividerY = Math.Max(padY, _headerHeight - SyphonTheme.Scale(1f, dpi));
        using var dividerPen = new Pen(SyphonTheme.OnParchmentLine, Math.Max(1f, SyphonTheme.Scale(1f, dpi)));
        graphics.DrawLine(dividerPen, padX, dividerY, Width - padX, dividerY);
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

    int MeasureHeaderHeight(int width)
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

    void LayoutInterval()
    {
        if (Width <= 0)
        {
            return;
        }

        _headerHeight = MeasureHeaderHeight(Width);
        var intervalHeight = Math.Max(1, Height - _headerHeight);
        _intervalRow.Bounds = new Rectangle(0, _headerHeight, Width, intervalHeight);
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

sealed class ParchmentUrlRow : Control
{
    const string InvalidUrlMessage = "Enter a full http or https link.";

    readonly string _title;
    readonly string _descriptionPrefix;
    readonly string _descriptionLink;
    readonly string _descriptionSuffix;
    readonly string _description;
    readonly TextBox _urlBox;
    Font _titleFont;
    Font _descriptionFont;
    Font _linkFont;
    Font _urlFont;
    Font _errorFont;
    string? _error;
    bool _hovered;
    bool _linkHovered;
    int _dpi = 96;
    Rectangle _wellBounds;
    Rectangle _linkBounds;

    public ParchmentUrlRow(
        string title,
        string descriptionPrefix,
        string descriptionLink,
        string descriptionSuffix,
        string initialUrl,
        string placeholder)
    {
        _title = title;
        _descriptionPrefix = descriptionPrefix;
        _descriptionLink = descriptionLink;
        _descriptionSuffix = descriptionSuffix;
        _description = descriptionPrefix + descriptionLink + descriptionSuffix;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable
            | ControlStyles.SupportsTransparentBackColor,
            true);

        BackColor = Color.Transparent;
        TabStop = false;
        AccessibleName = "Play Gemstone invite URL";
        AccessibleDescription = _description;
        AccessibleRole = AccessibleRole.Text;

        _titleFont = SyphonTheme.CreateSerifFont(10.5f, FontStyle.Bold);
        _descriptionFont = SyphonTheme.CreateUiFont(8.75f, FontStyle.Regular);
        _linkFont = SyphonTheme.CreateUiFont(8.75f, FontStyle.Underline);
        _urlFont = SyphonTheme.CreateUiFont(9f, FontStyle.Regular);
        _errorFont = SyphonTheme.CreateUiFont(8.25f, FontStyle.Regular);

        _urlBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = SyphonTheme.ParchmentHi,
            ForeColor = SyphonTheme.Ink,
            Font = _urlFont,
            MaxLength = ActivityComposer.MaxButtonUrlLength,
            PlaceholderText = placeholder,
            Text = initialUrl,
            TabStop = true,
            AccessibleName = "Play Gemstone invite URL",
            AccessibleDescription = _description,
        };
        _urlBox.TextChanged += (_, _) => ClearError();
        _urlBox.GotFocus += (_, _) => Invalidate();
        _urlBox.LostFocus += (_, _) => Invalidate();
        _urlBox.MouseEnter += (_, _) =>
        {
            _hovered = true;
            Invalidate();
        };
        _urlBox.MouseLeave += (_, _) =>
        {
            if (!ClientRectangle.Contains(PointToClient(MousePosition)))
            {
                _hovered = false;
                Invalidate();
            }
        };
        Controls.Add(_urlBox);
    }

    public event EventHandler? ErrorChanged;

    public string Url
    {
        get => _urlBox.Text;
        set => _urlBox.Text = value ?? "";
    }

    public void UpdateDpiMetrics(int dpi)
    {
        _dpi = Math.Max(96, dpi);
        LayoutUrlBox();
    }

    public int MeasurePreferredHeight(int width)
    {
        var padX = SyphonTheme.ScaleInt(14, _dpi);
        var padY = SyphonTheme.ScaleInt(11, _dpi);
        var textGap = SyphonTheme.ScaleInt(3, _dpi);
        var wellGap = SyphonTheme.ScaleInt(8, _dpi);
        var wellHeight = SyphonTheme.ScaleInt(28, _dpi);
        var textWidth = Math.Max(80, width - padX * 2);

        var titleSize = TextRenderer.MeasureText(
            _title,
            _titleFont,
            new Size(textWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        var descriptionHeight = MeasureDescriptionHeight(textWidth);

        var height = padY * 2 + titleSize.Height + textGap + descriptionHeight + wellGap + wellHeight;
        if (!string.IsNullOrEmpty(_error))
        {
            var errorSize = TextRenderer.MeasureText(
                _error,
                _errorFont,
                new Size(textWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            height += SyphonTheme.ScaleInt(6, _dpi) + errorSize.Height;
        }

        return height;
    }

    public bool TryValidate(out string url)
    {
        url = _urlBox.Text.Trim();
        if (url.Length == 0 || ActivityComposer.IsButtonUrl(url))
        {
            ClearError();
            return true;
        }

        ShowError(InvalidUrlMessage);
        _urlBox.Focus();
        return false;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutUrlBox();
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
        if (!ClientRectangle.Contains(PointToClient(MousePosition)))
        {
            _hovered = false;
            _linkHovered = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var overLink = _linkBounds.Contains(e.Location);
        if (_linkHovered != overLink)
        {
            _linkHovered = overLink;
            Invalidate();
        }

        Cursor = overLink ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        if (_linkBounds.Contains(e.Location))
        {
            OpenReferralPage();
            return;
        }

        _urlBox.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var dpi = Math.Max(96, DeviceDpi);
        _dpi = dpi;
        LayoutUrlBox();

        var cardRect = SyphonTheme.GetCardBounds(Width, Height, dpi);
        var radius = SyphonTheme.Scale(SyphonTheme.CardRadius, dpi);
        SyphonTheme.DrawParchmentCard(graphics, cardRect, dpi, _hovered, pressed: false);

        if (_urlBox.Focused && ShowFocusCues)
        {
            SyphonTheme.DrawFocusRing(graphics, cardRect, radius, dpi);
        }

        var padX = SyphonTheme.ScaleInt(14, dpi);
        var padY = SyphonTheme.ScaleInt(11, dpi);
        var textGap = SyphonTheme.ScaleInt(3, dpi);
        var textWidth = Math.Max(60, Width - padX * 2);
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
        DrawDescription(graphics, descriptionRect);

        DrawUrlWell(graphics, dpi);

        if (!string.IsNullOrEmpty(_error))
        {
            var errorRect = new Rectangle(
                padX,
                _wellBounds.Bottom + SyphonTheme.ScaleInt(6, dpi),
                textWidth,
                Math.Max(1, Height - padY - (_wellBounds.Bottom + SyphonTheme.ScaleInt(6, dpi))));
            TextRenderer.DrawText(
                graphics,
                _error,
                _errorFont,
                errorRect,
                SyphonTheme.GoldBrown,
                titleFlags);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _descriptionFont.Dispose();
            _linkFont.Dispose();
            _urlFont.Dispose();
            _errorFont.Dispose();
        }

        base.Dispose(disposing);
    }

    void ShowError(string message)
    {
        if (string.Equals(_error, message, StringComparison.Ordinal))
        {
            Invalidate();
            return;
        }

        _error = message;
        Invalidate();
        ErrorChanged?.Invoke(this, EventArgs.Empty);
    }

    void ClearError()
    {
        if (_error is null)
        {
            return;
        }

        _error = null;
        Invalidate();
        ErrorChanged?.Invoke(this, EventArgs.Empty);
    }

    void LayoutUrlBox()
    {
        UpdateWellBounds();
        var insetX = SyphonTheme.ScaleInt(8, _dpi);
        var insetY = SyphonTheme.ScaleInt(5, _dpi);
        _urlBox.Bounds = new Rectangle(
            _wellBounds.X + insetX,
            _wellBounds.Y + insetY,
            Math.Max(1, _wellBounds.Width - insetX * 2),
            Math.Max(1, _wellBounds.Height - insetY * 2));
    }

    void UpdateWellBounds()
    {
        var padX = SyphonTheme.ScaleInt(14, _dpi);
        var padY = SyphonTheme.ScaleInt(11, _dpi);
        var textGap = SyphonTheme.ScaleInt(3, _dpi);
        var wellGap = SyphonTheme.ScaleInt(8, _dpi);
        var wellHeight = SyphonTheme.ScaleInt(28, _dpi);
        var textWidth = Math.Max(60, Width - padX * 2);

        var titleSize = TextRenderer.MeasureText(
            _title,
            _titleFont,
            new Size(textWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        var descriptionHeight = MeasureDescriptionHeight(textWidth);

        var wellTop = padY + titleSize.Height + textGap + descriptionHeight + wellGap;
        _wellBounds = new Rectangle(padX, wellTop, textWidth, wellHeight);
    }

    int MeasureDescriptionHeight(int textWidth) =>
        LayoutDescription(new Rectangle(0, 0, textWidth, int.MaxValue), graphics: null).Height;

    void DrawDescription(Graphics graphics, Rectangle bounds) =>
        LayoutDescription(bounds, graphics);

    Rectangle LayoutDescription(Rectangle bounds, Graphics? graphics)
    {
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        var lineHeight = Math.Max(
            TextRenderer.MeasureText("Ag", _descriptionFont, Size.Empty, flags).Height,
            TextRenderer.MeasureText("Ag", _linkFont, Size.Empty, flags).Height);
        var x = bounds.X;
        var y = bounds.Y;
        _linkBounds = Rectangle.Empty;

        void Place(string text, Font font, Color color, bool link)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var size = TextRenderer.MeasureText(text, font, Size.Empty, flags);
            if (x > bounds.X && x + size.Width > bounds.Right)
            {
                x = bounds.X;
                y += lineHeight;
            }

            if (graphics is not null)
            {
                TextRenderer.DrawText(graphics, text, font, new Point(x, y), color, flags);
            }

            if (link)
            {
                _linkBounds = new Rectangle(x, y, size.Width, size.Height);
            }

            x += size.Width;
        }

        Place(_descriptionPrefix, _descriptionFont, SyphonTheme.InkMuted, link: false);
        Place(
            _descriptionLink,
            _linkFont,
            _linkHovered ? SyphonTheme.RoyalHover : SyphonTheme.Royal,
            link: true);

        foreach (var part in SplitKeepingSpaces(_descriptionSuffix))
        {
            Place(part, _descriptionFont, SyphonTheme.InkMuted, link: false);
        }

        return new Rectangle(bounds.X, bounds.Y, bounds.Width, Math.Max(lineHeight, y + lineHeight - bounds.Y));
    }

    static IEnumerable<string> SplitKeepingSpaces(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            yield break;
        }

        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != ' ')
            {
                continue;
            }

            if (i > start)
            {
                yield return text[start..i];
            }

            yield return " ";
            start = i + 1;
        }

        if (start < text.Length)
        {
            yield return text[start..];
        }
    }

    void OpenReferralPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _descriptionLink,
                UseShellExecute = true,
            });
        }
        catch (Exception)
        {
            // Opening a browser is optional. The URL is still visible to copy.
        }
    }

    void DrawUrlWell(Graphics graphics, int dpi)
    {
        var rect = new RectangleF(
            _wellBounds.X + 0.5f,
            _wellBounds.Y + 0.5f,
            _wellBounds.Width - 1.5f,
            _wellBounds.Height - 1.5f);
        var focused = _urlBox.Focused || !string.IsNullOrEmpty(_error);
        SyphonTheme.DrawParchmentWell(
            graphics,
            rect,
            dpi,
            SyphonTheme.ParchmentHi,
            focused ? SyphonTheme.WellFrame : SyphonTheme.GoldLine);
    }
}

sealed class ParchmentIntervalRow : Control
{
    const int MinimumMinutes = 1;
    const int MaximumEditDigits = 10;

    readonly string _title;
    readonly string _description;
    readonly bool _embedded;
    Font _titleFont;
    Font _descriptionFont;
    Font _valueFont;
    int _value;
    string _editText = "";
    bool _editing;
    bool _replaceOnType;
    bool _hovered;
    int _dpi = 96;
    int _pressedStep;
    Rectangle _minusBounds;
    Rectangle _plusBounds;
    Rectangle _valueBounds;

    public ParchmentIntervalRow(string title, string description, int initialValue, bool embedded = false)
    {
        _title = title;
        _description = description;
        _embedded = embedded;
        _value = Math.Max(MinimumMinutes, initialValue);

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
        AccessibleName = "Flavor text rotation interval in minutes";
        AccessibleDescription = description;
        AccessibleRole = AccessibleRole.SpinButton;

        _titleFont = SyphonTheme.CreateSerifFont(10.5f, FontStyle.Bold);
        _descriptionFont = SyphonTheme.CreateUiFont(8.75f, FontStyle.Regular);
        _valueFont = SyphonTheme.CreateSerifFont(11f, FontStyle.Bold);
    }

    public int Minimum => MinimumMinutes;

    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Max(MinimumMinutes, value);
            if (_value == clamped && !_editing)
            {
                return;
            }

            _value = clamped;
            _editing = false;
            _editText = "";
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
        var padTop = ContentPadTop(_dpi);
        var padBottom = ContentPadBottom(_dpi);
        var stepperWidth = MeasureStepperWidth(_dpi);
        var columnGap = SyphonTheme.ScaleInt(14, _dpi);
        var textGap = SyphonTheme.ScaleInt(3, _dpi);
        var textWidth = Math.Max(80, width - padX * 2 - stepperWidth - columnGap);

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
        var stepperHeight = SyphonTheme.ScaleInt(28, _dpi);
        return padTop + padBottom + Math.Max(textHeight, stepperHeight);
    }

    public void CommitPendingEdit()
    {
        if (!_editing)
        {
            return;
        }

        if (int.TryParse(_editText, out var parsed))
        {
            Value = parsed < MinimumMinutes ? MinimumMinutes : parsed;
            return;
        }

        _editing = false;
        _editText = "";
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (!Enabled)
        {
            CommitPendingEdit();
            _pressedStep = 0;
        }

        Invalidate();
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
        _pressedStep = 0;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        UpdateStepperBounds();
        if (!Enabled)
        {
            Cursor = Cursors.Default;
            return;
        }

        if (_minusBounds.Contains(e.Location) || _plusBounds.Contains(e.Location))
        {
            Cursor = Cursors.Hand;
            return;
        }

        Cursor = _valueBounds.Contains(e.Location) ? Cursors.IBeam : Cursors.Default;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Enabled || e.Button != MouseButtons.Left)
        {
            return;
        }

        Focus();
        UpdateStepperBounds();
        if (_minusBounds.Contains(e.Location))
        {
            CommitPendingEdit();
            _pressedStep = -1;
            Invalidate();
            return;
        }

        if (_plusBounds.Contains(e.Location))
        {
            CommitPendingEdit();
            _pressedStep = 1;
            Invalidate();
            return;
        }

        if (_valueBounds.Contains(e.Location))
        {
            BeginEdit(selectAll: true);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || _pressedStep == 0)
        {
            return;
        }

        var step = _pressedStep;
        _pressedStep = 0;
        Invalidate();
        if (!Enabled)
        {
            return;
        }

        UpdateStepperBounds();
        var hit = step < 0 ? _minusBounds : _plusBounds;
        if (hit.Contains(e.Location))
        {
            AdjustValue(step);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Enabled || !Focused)
        {
            return;
        }

        CommitPendingEdit();
        AdjustValue(e.Delta > 0 ? 1 : -1);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled)
        {
            return;
        }

        if (e.KeyCode is Keys.Up or Keys.Add)
        {
            CommitPendingEdit();
            AdjustValue(1);
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode is Keys.Down or Keys.Subtract)
        {
            CommitPendingEdit();
            AdjustValue(-1);
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode == Keys.Enter)
        {
            CommitPendingEdit();
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode == Keys.Escape && _editing)
        {
            _editing = false;
            _editText = "";
            Invalidate();
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode == Keys.Back && _editing)
        {
            if (_editText.Length > 0)
            {
                _editText = _editText[..^1];
                Invalidate();
            }

            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (!Enabled || !char.IsDigit(e.KeyChar))
        {
            return;
        }

        if (!_editing || _replaceOnType)
        {
            BeginEdit(selectAll: false);
            _editText = "";
            _replaceOnType = false;
        }

        if (_editText.Length < MaximumEditDigits)
        {
            _editText += e.KeyChar;
            Invalidate();
        }

        e.Handled = true;
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        CommitPendingEdit();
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
        UpdateStepperBounds();

        var active = Enabled;
        if (!_embedded)
        {
            var cardRect = SyphonTheme.GetCardBounds(Width, Height, dpi);
            var radius = SyphonTheme.Scale(SyphonTheme.CardRadius, dpi);
            SyphonTheme.DrawParchmentCard(
                graphics,
                cardRect,
                dpi,
                _hovered && active,
                pressed: false,
                active);

            if (Focused && ShowFocusCues && active)
            {
                SyphonTheme.DrawFocusRing(graphics, cardRect, radius, dpi);
            }
        }

        var padX = SyphonTheme.ScaleInt(14, dpi);
        var padTop = ContentPadTop(dpi);
        var padBottom = ContentPadBottom(dpi);
        var columnGap = SyphonTheme.ScaleInt(14, dpi);
        var textGap = SyphonTheme.ScaleInt(3, dpi);
        var textWidth = Math.Max(60, _minusBounds.Left - columnGap - padX);
        var titleRect = new Rectangle(padX, padTop, textWidth, Math.Max(1, Height - padTop - padBottom));
        var titleFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
        var titleSize = TextRenderer.MeasureText(graphics, _title, _titleFont, titleRect.Size, titleFlags);
        var titleColor = !active ? SyphonTheme.InkMuted : _hovered ? SyphonTheme.Royal : SyphonTheme.Ink;
        TextRenderer.DrawText(graphics, _title, _titleFont, titleRect, titleColor, titleFlags);

        var descriptionRect = new Rectangle(
            padX,
            padTop + titleSize.Height + textGap,
            textWidth,
            Math.Max(1, Height - padTop - padBottom - titleSize.Height - textGap));
        TextRenderer.DrawText(
            graphics,
            _description,
            _descriptionFont,
            descriptionRect,
            SyphonTheme.InkMuted,
            titleFlags);

        DrawStepButton(graphics, _minusBounds, plus: false, _pressedStep < 0, dpi, active);
        DrawValueWell(graphics, dpi, active);
        DrawStepButton(graphics, _plusBounds, plus: true, _pressedStep > 0, dpi, active);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _descriptionFont.Dispose();
            _valueFont.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
    }

    void BeginEdit(bool selectAll)
    {
        _editing = true;
        _replaceOnType = selectAll;
        _editText = selectAll ? _value.ToString() : _editText;
        Invalidate();
    }

    void AdjustValue(int delta)
    {
        if (delta > 0 && _value == int.MaxValue)
        {
            return;
        }

        Value = _value + delta;
    }

    void UpdateStepperBounds()
    {
        var dpi = Math.Max(96, DeviceDpi);
        var padX = SyphonTheme.ScaleInt(14, dpi);
        var buttonSize = SyphonTheme.ScaleInt(28, dpi);
        var valueWidth = SyphonTheme.ScaleInt(56, dpi);
        var gap = SyphonTheme.ScaleInt(4, dpi);
        var padTop = ContentPadTop(dpi);
        var padBottom = ContentPadBottom(dpi);
        var contentHeight = Math.Max(buttonSize, Height - padTop - padBottom);
        var top = padTop + Math.Max(0, (contentHeight - buttonSize) / 2);
        var plusLeft = Width - padX - buttonSize;
        _plusBounds = new Rectangle(plusLeft, top, buttonSize, buttonSize);
        _valueBounds = new Rectangle(_plusBounds.Left - gap - valueWidth, top, valueWidth, buttonSize);
        _minusBounds = new Rectangle(_valueBounds.Left - gap - buttonSize, top, buttonSize, buttonSize);
    }

    int ContentPadTop(int dpi) =>
        SyphonTheme.ScaleInt(_embedded ? 10 : 11, dpi);

    int ContentPadBottom(int dpi) =>
        SyphonTheme.ScaleInt(11, dpi);

    static int MeasureStepperWidth(int dpi)
    {
        var buttonSize = SyphonTheme.ScaleInt(28, dpi);
        var valueWidth = SyphonTheme.ScaleInt(56, dpi);
        var gap = SyphonTheme.ScaleInt(4, dpi);
        return buttonSize * 2 + valueWidth + gap * 2;
    }

    void DrawStepButton(Graphics graphics, Rectangle bounds, bool plus, bool pressed, int dpi, bool active)
    {
        var rect = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1.5f, bounds.Height - 1.5f);
        var radius = SyphonTheme.Scale(SyphonTheme.WellRadius, dpi);
        var top = !active
            ? SyphonTheme.ParchmentLo
            : pressed
                ? SyphonTheme.CardPressed
                : _hovered
                    ? SyphonTheme.CardHover
                    : SyphonTheme.ParchmentHi;
        var bottom = !active
            ? Color.FromArgb(0xF0, 0xE0, 0xBE)
            : pressed
                ? Color.FromArgb(0xED, 0xDB, 0xB5)
                : SyphonTheme.SecondaryBottom;

        using (var path = SyphonTheme.CreateRoundedRectPath(rect, radius))
        {
            using (var fillBrush = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical))
            {
                graphics.FillPath(fillBrush, path);
            }

            var borderColor = !active ? SyphonTheme.WellBorderDisabled : SyphonTheme.GoldLine;
            using (var borderPen = new Pen(borderColor, Math.Max(1f, SyphonTheme.Scale(SyphonTheme.CardBorderWidth, dpi))))
            {
                graphics.DrawPath(borderPen, path);
            }
        }

        var glyphColor = !active ? SyphonTheme.InkMuted : SyphonTheme.GoldBrown;
        var arm = bounds.Width * 0.22f;
        var centerX = bounds.Left + bounds.Width / 2f;
        var centerY = bounds.Top + bounds.Height / 2f;
        using var glyphPen = new Pen(glyphColor, Math.Max(1.6f, SyphonTheme.Scale(1.7f, dpi)))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        graphics.DrawLine(glyphPen, centerX - arm, centerY, centerX + arm, centerY);
        if (plus)
        {
            graphics.DrawLine(glyphPen, centerX, centerY - arm, centerX, centerY + arm);
        }
    }

    void DrawValueWell(Graphics graphics, int dpi, bool active)
    {
        var rect = new RectangleF(
            _valueBounds.X + 0.5f,
            _valueBounds.Y + 0.5f,
            _valueBounds.Width - 1.5f,
            _valueBounds.Height - 1.5f);
        var fill = !active ? SyphonTheme.ParchmentLo : SyphonTheme.ParchmentHi;
        var borderColor = !active
            ? SyphonTheme.WellFrameDisabled
            : _editing || Focused
                ? SyphonTheme.WellFrame
                : SyphonTheme.GoldLine;
        SyphonTheme.DrawParchmentWell(graphics, rect, dpi, fill, borderColor);

        var display = _editing ? _editText : _value.ToString();
        var textColor = !active ? SyphonTheme.InkMuted : SyphonTheme.Ink;
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(graphics, display, _valueFont, _valueBounds, textColor, flags);

        if (_editing && Focused && active)
        {
            var textSize = TextRenderer.MeasureText(graphics, display.Length == 0 ? "0" : display, _valueFont, _valueBounds.Size, flags);
            var caretX = _valueBounds.Left + (_valueBounds.Width + textSize.Width) / 2 + SyphonTheme.ScaleInt(1, dpi);
            if (display.Length == 0)
            {
                caretX = _valueBounds.Left + _valueBounds.Width / 2;
            }

            var caretTop = _valueBounds.Top + SyphonTheme.ScaleInt(6, dpi);
            var caretBottom = _valueBounds.Bottom - SyphonTheme.ScaleInt(6, dpi);
            using var caretPen = new Pen(SyphonTheme.Royal, Math.Max(1f, SyphonTheme.Scale(1.2f, dpi)));
            graphics.DrawLine(caretPen, caretX, caretTop, caretX, caretBottom);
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
