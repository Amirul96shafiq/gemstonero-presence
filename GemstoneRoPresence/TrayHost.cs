using System.Drawing;
using System.Runtime.InteropServices;

namespace GemstoneRoPresence;

sealed class TrayHost : ApplicationContext
{
    readonly NotifyIcon _icon;
    readonly LogWindow _log;
    readonly SettingsStore _settings;
    readonly Action _requestExit;
    int _exitPosted;
    bool _cleaned;

    public TrayHost(SettingsStore settings, string windowTitle, Action requestExit)
    {
        _settings = settings;
        _requestExit = requestExit;
        var icon = SyphonIcon.Create();
        _log = new LogWindow(windowTitle, (Icon)icon.Clone());
        _ = _log.Handle;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Show console", null, (_, _) => ShowLog());
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add("Exit", null, (_, _) =>
        {
            _requestExit();
            BeginExit();
        });

        _icon = new NotifyIcon
        {
            Icon = icon,
            Visible = true,
            Text = "Waiting for game",
            ContextMenuStrip = menu,
        };
        _icon.DoubleClick += (_, _) => ShowLog();
    }

    public void SetCharacter(string? name)
    {
        Post(() =>
        {
            if (_cleaned)
            {
                return;
            }

            var text = string.IsNullOrWhiteSpace(name) ? "Waiting for game" : name.Trim();
            if (text.Length > 127)
            {
                text = text[..127];
            }

            _icon.Text = text;
        });
    }

    public void AppendLog(string line)
    {
        Post(() => _log.Append(line));
    }

    public void BeginExit()
    {
        if (Interlocked.Exchange(ref _exitPosted, 1) == 1)
        {
            return;
        }

        Post(ExitThread);
    }

    protected override void ExitThreadCore()
    {
        Cleanup();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Cleanup();
        }

        base.Dispose(disposing);
    }

    void ShowLog()
    {
        _log.ShowInTaskbar = true;
        _log.TopMost = true;
        if (!_log.Visible)
        {
            _log.Show();
        }

        if (_log.WindowState == FormWindowState.Minimized)
        {
            _log.WindowState = FormWindowState.Normal;
        }

        _log.Activate();
        SetForegroundWindow(_log.Handle);
        _log.TopMost = false;
    }

    void ShowSettings()
    {
        using var form = new SettingsForm(_settings.Current, () => _settings.Current);
        if (form.ShowDialog() != DialogResult.OK || form.Saved is null)
        {
            return;
        }

        try
        {
            _settings.Save(form.Saved);
        }
        catch (IOException)
        {
            MessageBox.Show(
                "Could not save settings.",
                "Settings",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    void Post(Action action)
    {
        if (_log.IsDisposed)
        {
            return;
        }

        try
        {
            if (_log.InvokeRequired)
            {
                _log.BeginInvoke(action);
                return;
            }

            action();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            // The log window is already closing.
        }
    }

    void Cleanup()
    {
        if (_cleaned)
        {
            return;
        }

        _cleaned = true;
        _log.AllowClose();
        _icon.Visible = false;
        _icon.Dispose();
        if (!_log.IsDisposed)
        {
            _log.Dispose();
        }
    }

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr window);
}

sealed class LogWindow : Form
{
    readonly TextBox _text = new();
    bool _allowClose;

    public LogWindow(string title, Icon icon)
    {
        Text = title;
        Icon = icon;
        ClientSize = new Size(720, 420);
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        _text.Multiline = true;
        _text.ReadOnly = true;
        _text.ScrollBars = ScrollBars.Both;
        _text.Dock = DockStyle.Fill;
        _text.Font = new Font(FontFamily.GenericMonospace, 9f);
        _text.WordWrap = false;
        Controls.Add(_text);
    }

    public void AllowClose() => _allowClose = true;

    public void Append(string line)
    {
        if (IsDisposed)
        {
            return;
        }

        _text.AppendText(line + Environment.NewLine);
        if (_text.TextLength > 200_000)
        {
            _text.Text = _text.Text[^100_000..];
            _text.SelectionStart = _text.TextLength;
            _text.ScrollToCaret();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs eventArgs)
    {
        if (!_allowClose && eventArgs.CloseReason == CloseReason.UserClosing)
        {
            eventArgs.Cancel = true;
            ShowInTaskbar = false;
            Hide();
        }

        base.OnFormClosing(eventArgs);
    }
}

sealed class SettingsForm : Form
{
    readonly CheckBox _hideName = new() { Text = "Hide character name", AutoSize = true };
    readonly CheckBox _levelUp = new() { Text = "Level-up moment", AutoSize = true };
    readonly CheckBox _join = new() { Text = "Join Discord button", AutoSize = true };

    public SettingsForm(PresenceSettings current, Func<PresenceSettings> latest)
    {
        Text = "Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        _hideName.Checked = current.HideCharacterName;
        _levelUp.Checked = current.LevelUpMoment;
        _join.Checked = current.ShowJoinDiscordButton;

        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Padding = new Padding(4),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var row = 0;
        void AddCheck(CheckBox box)
        {
            box.Margin = new Padding(0, 4, 0, 4);
            layout.Controls.Add(box, 0, row);
            layout.SetColumnSpan(box, 2);
            row++;
        }

        AddCheck(_hideName);
        AddCheck(_levelUp);
        AddCheck(_join);

        var save = new Button { Text = "Save", AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        save.Click += (_, _) =>
        {
            var source = latest();
            Saved = new PresenceSettings
            {
                HideCharacterName = _hideName.Checked,
                LevelUpMoment = _levelUp.Checked,
                JoinDiscordUrl = source.JoinDiscordUrl,
                ShowJoinDiscordButton = _join.Checked,
            };
            DialogResult = DialogResult.OK;
        };

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 12, 0, 0),
            Anchor = AnchorStyles.Right,
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(save);
        layout.Controls.Add(buttons, 0, row);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public PresenceSettings? Saved { get; private set; }
}
