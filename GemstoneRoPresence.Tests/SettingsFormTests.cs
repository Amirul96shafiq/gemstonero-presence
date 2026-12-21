using System.Drawing;
using System.Windows.Forms;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class SettingsFormTests
{
    [Fact]
    public void InitialToggleStatesMatchCurrentSettings()
    {
        RunOnSta(() =>
        {
            var initial = new PresenceSettings
            {
                PrivacyMode = true,
                LevelUpMoment = false,
                FlavorText = false,
                FlavorIntervalMinutes = 15,
                ShowJoinDiscordButton = false,
                JoinDiscordUrl = "https://discord.gg/example",
                PlayGemstoneUrl = "https://gemstonero.com/i/EXAMPLE",
            };

            using var form = new SettingsForm(initial, () => initial);

            Assert.True(form.PrivacyMode);
            Assert.False(form.LevelUpMoment);
            Assert.False(FindControl(form, "Level-up moment").Enabled);
            Assert.False(form.FlavorText);
            Assert.Equal(15, form.FlavorIntervalMinutes);
            Assert.False(FindIntervalControl(form).Enabled);
            Assert.False(form.ShowJoinDiscordButton);
            Assert.Equal("https://gemstonero.com/i/EXAMPLE", form.PlayGemstoneUrl);
            Assert.Null(form.Saved);
        });
    }

    [Fact]
    public void PrivacyModeDisablesLevelUpAndPreservesTheSavedPreference()
    {
        RunOnSta(() =>
        {
            var initial = PresenceSettings.CreateDefault();
            initial.PrivacyMode = false;
            initial.LevelUpMoment = true;
            using var form = new SettingsForm(initial, () => initial);
            var levelUp = FindControl(form, "Level-up moment");

            Assert.True(form.LevelUpMoment);
            Assert.True(levelUp.Enabled);

            form.PrivacyMode = true;
            Assert.True(form.PrivacyMode);
            Assert.True(form.LevelUpMoment);
            Assert.False(levelUp.Enabled);

            form.SaveChanges();

            Assert.NotNull(form.Saved);
            Assert.True(form.Saved!.PrivacyMode);
            Assert.True(form.Saved.LevelUpMoment);
        });
    }

    [Fact]
    public void TurningPrivacyModeOffRestoresTheLevelUpChoice()
    {
        RunOnSta(() =>
        {
            var initial = PresenceSettings.CreateDefault();
            initial.PrivacyMode = true;
            initial.LevelUpMoment = true;
            using var form = new SettingsForm(initial, () => initial);
            var levelUp = FindControl(form, "Level-up moment");

            Assert.True(form.PrivacyMode);
            Assert.False(levelUp.Enabled);
            Assert.True(form.LevelUpMoment);

            form.PrivacyMode = false;
            Assert.True(levelUp.Enabled);
            Assert.True(form.LevelUpMoment);

            form.SaveChanges();

            Assert.False(form.Saved!.PrivacyMode);
            Assert.True(form.Saved.LevelUpMoment);
        });
    }

    [Fact]
    public void FlavorIntervalAcceptsWholeMinutesAndKeepsTheEditWhenToggled()
    {
        RunOnSta(() =>
        {
            var initial = PresenceSettings.CreateDefault();
            var latest = new PresenceSettings { FlavorIntervalMinutes = 27, FlavorLines = ["Custom line."] };
            using var form = new SettingsForm(initial, () => latest);
            var minutes = FindIntervalControl(form);

            Assert.Equal(10, form.FlavorIntervalMinutes);
            form.FlavorIntervalMinutes = 0;
            Assert.Equal(1, form.FlavorIntervalMinutes);
            form.FlavorIntervalMinutes = 120;
            form.FlavorText = false;
            Assert.False(minutes.Enabled);
            form.FlavorText = true;
            Assert.True(minutes.Enabled);
            Assert.Equal(120, form.FlavorIntervalMinutes);
            Assert.Equal(10, initial.FlavorIntervalMinutes);

            form.SaveChanges();

            Assert.Equal(120, form.Saved!.FlavorIntervalMinutes);
            Assert.Equal("Custom line.", Assert.Single(form.Saved.FlavorLines));
        });
    }

    [Fact]
    public void SavingUpdatesTogglesAndPreservesLatestUneditedSettings()
    {
        RunOnSta(() =>
        {
            var initial = new PresenceSettings
            {
                PrivacyMode = false,
                LevelUpMoment = true,
                ShowJoinDiscordButton = true,
                JoinDiscordUrl = "https://discord.gg/initial",
                PlayGemstoneUrl = "https://gemstonero.com/i/INITIAL",
            };
            var latest = new PresenceSettings
            {
                PrivacyMode = false,
                LevelUpMoment = true,
                FlavorIntervalMinutes = 27,
                FlavorLines = ["Custom line."],
                ShowJoinDiscordButton = true,
                JoinDiscordUrl = "https://discord.gg/updated-on-disk",
                PlayGemstoneUrl = "https://gemstonero.com/i/UPDATED",
            };

            using var form = new SettingsForm(initial, () => latest);
            form.PrivacyMode = false;
            form.LevelUpMoment = false;
            Assert.True(form.FlavorText);
            form.FlavorText = false;
            form.ShowJoinDiscordButton = false;

            form.SaveChanges();

            Assert.Equal(DialogResult.OK, form.DialogResult);
            Assert.NotNull(form.Saved);
            Assert.False(form.Saved!.PrivacyMode);
            Assert.False(form.Saved.LevelUpMoment);
            Assert.False(form.Saved.FlavorText);
            Assert.Equal(27, form.Saved.FlavorIntervalMinutes);
            Assert.Equal("Custom line.", Assert.Single(form.Saved.FlavorLines));
            Assert.False(form.Saved.ShowJoinDiscordButton);
            Assert.Equal("https://discord.gg/updated-on-disk", form.Saved.JoinDiscordUrl);
            Assert.Equal("https://gemstonero.com/i/UPDATED", form.Saved.PlayGemstoneUrl);
        });
    }

    [Fact]
    public void SavingWritesAnEditedPlayInviteUrl()
    {
        RunOnSta(() =>
        {
            var initial = PresenceSettings.CreateDefault();
            using var form = new SettingsForm(initial, () => initial);

            Assert.Equal("", form.PlayGemstoneUrl);
            form.PlayGemstoneUrl = "https://gemstonero.com/i/PLAYER1";
            form.SaveChanges();

            Assert.Equal(DialogResult.OK, form.DialogResult);
            Assert.Equal("https://gemstonero.com/i/PLAYER1", form.Saved!.PlayGemstoneUrl);
        });
    }

    [Fact]
    public void InvalidPlayInviteUrlKeepsTheDialogOpen()
    {
        RunOnSta(() =>
        {
            var initial = PresenceSettings.CreateDefault();
            using var form = new SettingsForm(initial, () => initial);
            form.CreateControl();
            form.PlayGemstoneUrl = "gemstonero.com/i/not-a-url";

            form.SaveChanges();

            Assert.Null(form.Saved);
            Assert.NotEqual(DialogResult.OK, form.DialogResult);
            Assert.True(form.ClientRectangle.Contains(FindPlayUrlControl(form).Bounds));
        });
    }

    [Fact]
    public void EnabledSectionCardsShareTheSameRestBorder()
    {
        RunOnSta(() =>
        {
            var settings = new PresenceSettings
            {
                PrivacyMode = false,
                LevelUpMoment = true,
                FlavorText = true,
                FlavorIntervalMinutes = 1,
                ShowJoinDiscordButton = true,
                PlayGemstoneUrl = "https://gemstonero.com/i/EXAMPLE",
            };

            using var form = new SettingsForm(settings, () => settings);
            using var bitmap = CaptureForm(form);

            string[] sectionNames =
            [
                "Privacy mode",
                "Level-up moment",
                "Join Discord button",
                "Play Gemstone invite URL",
                "Flavor text",
            ];

            var borders = sectionNames
                .Select(name => SampleCardBorder(bitmap, FindControl(form, name)))
                .ToArray();
            var baseline = borders[0];
            foreach (var border in borders)
            {
                Assert.True(
                    ColorDistance(baseline, border) <= 12,
                    $"Section borders drifted. Baseline {FormatColor(baseline)}; sample {FormatColor(border)}.");
            }
        });
    }

    [Fact]
    public void RotationIntervalSitsInsideTheFlavorTextCard()
    {
        RunOnSta(() =>
        {
            var defaults = PresenceSettings.CreateDefault();
            using var form = new SettingsForm(defaults, () => defaults);
            form.CreateControl();

            var flavor = FindControl(form, "Flavor text");
            var interval = FindIntervalControl(form);
            Assert.Same(flavor, interval.Parent);
            Assert.True(
                flavor.ClientRectangle.Contains(interval.Bounds),
                $"Interval bounds {interval.Bounds} should sit inside flavor card {flavor.ClientRectangle}.");
            Assert.True(interval.Top > 0, "Rotation interval should sit below the flavor text header.");
        });
    }

    [Fact]
    public void DisabledIntervalStepperUsesQuieterColorsThanWhenFlavorTextIsOn()
    {
        RunOnSta(() =>
        {
            var enabledSettings = PresenceSettings.CreateDefault();
            enabledSettings.FlavorText = true;
            using var enabledForm = new SettingsForm(enabledSettings, () => enabledSettings);
            using var enabledBitmap = CaptureForm(enabledForm);
            var enabledSample = SampleStepperWell(enabledBitmap, FindIntervalControl(enabledForm));

            var disabledSettings = PresenceSettings.CreateDefault();
            disabledSettings.FlavorText = false;
            using var disabledForm = new SettingsForm(disabledSettings, () => disabledSettings);
            using var disabledBitmap = CaptureForm(disabledForm);
            var disabledSample = SampleStepperWell(disabledBitmap, FindIntervalControl(disabledForm));

            Assert.True(
                ColorDistance(enabledSample, disabledSample) > 8,
                $"Disabled interval well {FormatColor(disabledSample)} should differ from enabled {FormatColor(enabledSample)}.");
        });
    }

    [Fact]
    public void ChildControlsFitInsideClientBoundsWithoutClippingOrOverlap()
    {
        RunOnSta(() =>
        {
            var defaults = PresenceSettings.CreateDefault();
            using var form = new SettingsForm(defaults, () => defaults);
            form.CreateControl();

            var client = form.ClientRectangle;
            Assert.True(client.Width > 0 && client.Height > 0);
            var controls = form.Controls.Cast<Control>().ToArray();
            Assert.Equal(4, controls.Count(control => control.AccessibleRole == AccessibleRole.CheckButton));
            Assert.Contains(controls, control => control.AccessibleName == "Flavor text");
            Assert.Contains(EnumerateControls(form), control => control.AccessibleName == "Flavor text rotation interval in minutes");
            Assert.Contains(controls, control => control.AccessibleName == "Play Gemstone invite URL");
            Assert.DoesNotContain(controls, control => control is NumericUpDown);
            foreach (var control in controls)
            {
                Assert.True(control.Width > 0 && control.Height > 0, $"Control {control.GetType().Name} has empty size.");
                Assert.True(
                    client.Contains(control.Bounds),
                    $"Control {control.GetType().Name} bounds {control.Bounds} exceed form client bounds {client}.");
            }

            var flavor = FindControl(form, "Flavor text");
            var interval = FindIntervalControl(form);
            Assert.True(interval.Width > 0 && interval.Height > 0, "Rotation interval has empty size.");
            Assert.True(
                flavor.ClientRectangle.Contains(interval.Bounds),
                $"Interval bounds {interval.Bounds} exceed flavor card {flavor.ClientRectangle}.");

            for (var i = 0; i < controls.Length; i++)
            {
                for (var j = i + 1; j < controls.Length; j++)
                {
                    Assert.False(
                        controls[i].Bounds.IntersectsWith(controls[j].Bounds),
                        $"Controls {controls[i].GetType().Name} and {controls[j].GetType().Name} overlap.");
                }
            }

            using var bitmap = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        });
    }

    [Fact]
    public void SyphonIconCreateBitmapSupportsRequestedSizeAndMinimumClamp()
    {
        using var small = SyphonIcon.CreateBitmap(8);
        using var scaled = SyphonIcon.CreateBitmap(48);

        Assert.Equal(16, small.Width);
        Assert.Equal(16, small.Height);
        Assert.Equal(48, scaled.Width);
        Assert.Equal(48, scaled.Height);
    }

    static Bitmap CaptureForm(SettingsForm form)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-32000, -32000);
        form.Show();
        Application.DoEvents();

        var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        return bitmap;
    }

    static Control FindIntervalControl(SettingsForm form) =>
        FindControl(form, "Flavor text rotation interval in minutes");

    static Control FindPlayUrlControl(SettingsForm form) =>
        FindControl(form, "Play Gemstone invite URL");

    static Control FindControl(SettingsForm form, string accessibleName)
    {
        var matches = EnumerateControls(form)
            .Where(control => control.AccessibleName == accessibleName)
            .ToArray();
        var topLevel = matches.Where(control => control.Parent == form).ToArray();
        return topLevel.Length == 1 ? topLevel[0] : Assert.Single(matches);
    }

    static IEnumerable<Control> EnumerateControls(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var nested in EnumerateControls(child))
            {
                yield return nested;
            }
        }
    }

    static Color SampleCardBorder(Bitmap bitmap, Control control)
    {
        var origin = FormOrigin(control);
        var y = origin.Y + control.Height / 2;
        Color? darkest = null;
        var darkestScore = int.MaxValue;
        var startX = Math.Max(0, origin.X);
        var endX = Math.Min(bitmap.Width - 1, origin.X + 8);
        for (var x = startX; x <= endX; x++)
        {
            var color = bitmap.GetPixel(x, y);
            var score = color.R + color.G + color.B;
            if (score < darkestScore)
            {
                darkestScore = score;
                darkest = color;
            }
        }

        return darkest ?? bitmap.GetPixel(startX, y);
    }

    static Color SampleStepperWell(Bitmap bitmap, Control interval)
    {
        var origin = FormOrigin(interval);
        var x = Math.Clamp(origin.X + interval.Width - 70, 0, bitmap.Width - 1);
        var y = Math.Clamp(origin.Y + interval.Height / 2, 0, bitmap.Height - 1);
        return bitmap.GetPixel(x, y);
    }

    static Point FormOrigin(Control control)
    {
        var x = control.Left;
        var y = control.Top;
        for (var parent = control.Parent; parent is not null and not Form; parent = parent.Parent)
        {
            x += parent.Left;
            y += parent.Top;
        }

        return new Point(x, y);
    }

    static int ColorDistance(Color left, Color right)
    {
        var red = left.R - right.R;
        var green = left.G - right.G;
        var blue = left.B - right.B;
        return (int)Math.Sqrt(red * red + green * green + blue * blue);
    }

    static string FormatColor(Color color) => $"{color.R},{color.G},{color.B}";

    static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
