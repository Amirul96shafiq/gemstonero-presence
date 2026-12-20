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
                HideCharacterName = true,
                LevelUpMoment = false,
                FlavorText = false,
                FlavorIntervalMinutes = 15,
                ShowJoinDiscordButton = false,
                JoinDiscordUrl = "https://discord.gg/example",
                PlayGemstoneUrl = "https://gemstonero.com/i/EXAMPLE",
            };

            using var form = new SettingsForm(initial, () => initial);

            Assert.True(form.HideCharacterName);
            Assert.False(form.LevelUpMoment);
            Assert.False(form.FlavorText);
            Assert.Equal(15, form.FlavorIntervalMinutes);
            Assert.False(FindIntervalControl(form).Enabled);
            Assert.False(form.ShowJoinDiscordButton);
            Assert.Equal("https://gemstonero.com/i/EXAMPLE", form.PlayGemstoneUrl);
            Assert.Null(form.Saved);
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
                HideCharacterName = false,
                LevelUpMoment = true,
                ShowJoinDiscordButton = true,
                JoinDiscordUrl = "https://discord.gg/initial",
                PlayGemstoneUrl = "https://gemstonero.com/i/INITIAL",
            };
            var latest = new PresenceSettings
            {
                HideCharacterName = false,
                LevelUpMoment = true,
                FlavorIntervalMinutes = 27,
                FlavorLines = ["Custom line."],
                ShowJoinDiscordButton = true,
                JoinDiscordUrl = "https://discord.gg/updated-on-disk",
                PlayGemstoneUrl = "https://gemstonero.com/i/UPDATED",
            };

            using var form = new SettingsForm(initial, () => latest);
            form.HideCharacterName = true;
            form.LevelUpMoment = false;
            Assert.True(form.FlavorText);
            form.FlavorText = false;
            form.ShowJoinDiscordButton = false;

            form.SaveChanges();

            Assert.Equal(DialogResult.OK, form.DialogResult);
            Assert.NotNull(form.Saved);
            Assert.True(form.Saved!.HideCharacterName);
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
            Assert.Contains(controls, control => control.AccessibleName == "Flavor text rotation interval in minutes");
            Assert.Contains(controls, control => control.AccessibleName == "Play Gemstone invite URL");
            Assert.DoesNotContain(controls, control => control is NumericUpDown);
            foreach (var control in controls)
            {
                Assert.True(control.Width > 0 && control.Height > 0, $"Control {control.GetType().Name} has empty size.");
                Assert.True(
                    client.Contains(control.Bounds),
                    $"Control {control.GetType().Name} bounds {control.Bounds} exceed form client bounds {client}.");
            }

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

    static Control FindIntervalControl(SettingsForm form) =>
        Assert.Single(form.Controls.Cast<Control>(), control =>
            control.AccessibleName == "Flavor text rotation interval in minutes");

    static Control FindPlayUrlControl(SettingsForm form) =>
        Assert.Single(form.Controls.Cast<Control>(), control =>
            control.AccessibleName == "Play Gemstone invite URL");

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
