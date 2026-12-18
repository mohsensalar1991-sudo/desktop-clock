using System.Windows.Forms;
using DesktopClock.App.Services;
using DesktopClock.Core.Localization;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// The tray menu follows the interface language: the existing items are
/// relabelled in place, never recreated, and the menu's reading direction
/// follows the language. No clock window is created here.
/// </summary>
[Collection(WinFormsCollection.Name)]
public sealed class TrayIconTests
{
    [Fact]
    public void TheTrayMenuFollowsTheLanguage()
    {
        RunOnSta(() =>
        {
            using var tray = new TrayIcon(DefaultSettings.Create(), Language.Persian);

            ContextMenuStrip? menu = tray.Menu;
            Assert.NotNull(menu);
            Assert.Equal(RightToLeft.Yes, menu!.RightToLeft);

            List<string> captions = [.. menu.Items.OfType<ToolStripMenuItem>().Select(item => item.Text)];
            foreach (string key in new[]
            {
                "tray.openSettings", "tray.hide", "tray.lock", "tray.alwaysOnTop", "tray.clickThrough", "tray.about", "tray.exit",
            })
            {
                Assert.Contains(Strings.Get(Language.Persian, key), captions);
            }

            // Switching back relabels the very same items in place.
            ToolStripItem[] before = [.. menu.Items.Cast<ToolStripItem>()];
            tray.SetLanguage(Language.English);
            ToolStripItem[] after = [.. menu.Items.Cast<ToolStripItem>()];

            Assert.Equal(RightToLeft.No, menu.RightToLeft);
            Assert.Equal(before.Length, after.Length);
            for (int index = 0; index < before.Length; index++)
            {
                Assert.Same(before[index], after[index]);
            }

            captions = [.. menu.Items.OfType<ToolStripMenuItem>().Select(item => item.Text)];
            Assert.Contains(Strings.Get(Language.English, "tray.openSettings"), captions);
            Assert.Contains(Strings.Get(Language.English, "tray.exit"), captions);
            Assert.DoesNotContain(Strings.Get(Language.Persian, "tray.openSettings"), captions);
        });
    }

    private static void RunOnSta(Action action)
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
            throw new Xunit.Sdk.XunitException($"The STA thread threw: {failure}");
        }
    }
}
