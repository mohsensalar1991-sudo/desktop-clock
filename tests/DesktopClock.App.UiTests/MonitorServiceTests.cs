using System.Drawing;
using DesktopClock.App.Native;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// Monitor selection and positioning: the v1.0.2 fix for the clock jumping
/// back to the primary display when it was dragged towards a second one, and
/// for a display that is unplugged and plugged back in.
/// </summary>
public sealed class MonitorServiceTests
{
    private static MonitorInfo Display(string device, int x, int y, int width, int height, bool primary = false, uint dpi = 96)
    {
        var bounds = new Rectangle(x, y, width, height);
        return new MonitorInfo(device, device, bounds, bounds, dpi, primary, 1);
    }

    private static List<MonitorInfo> TwoDisplays() =>
    [
        Display(@"\\.\DISPLAY1", -1920, 0, 1920, 1080, primary: true, dpi: 96),
        Display(@"\\.\DISPLAY2", 0, 0, 2560, 1440, dpi: 144),
    ];

    [Fact]
    public void APointInsideADisplayGetsThatDisplay()
    {
        var monitors = TwoDisplays();

        Assert.Equal(@"\\.\DISPLAY1", MonitorService.GetMonitorAt(monitors, -100, 100).DeviceName);
        Assert.Equal(@"\\.\DISPLAY2", MonitorService.GetMonitorAt(monitors, 100, 100).DeviceName);
    }

    /// <summary>
    /// A pointer on the edge of a rotated or smaller display is in no display
    /// at all; it must get the nearest one, never the primary by default.
    /// </summary>
    [Fact]
    public void APointInTheGapGetsTheNearestDisplayNotThePrimary()
    {
        var monitors = TwoDisplays();

        // Above the right-hand display (the primary is further away than it).
        Assert.Equal(@"\\.\DISPLAY2", MonitorService.GetMonitorAt(monitors, 100, -40).DeviceName);

        // Right of both (the right-hand one is nearest, even though the
        // primary is the left-hand one).
        Assert.Equal(@"\\.\DISPLAY2", MonitorService.GetMonitorAt(monitors, 2600, 700).DeviceName);

        // Left of both is nearest the primary.
        Assert.Equal(@"\\.\DISPLAY1", MonitorService.GetMonitorAt(monitors, -2000, 500).DeviceName);
    }

    [Fact]
    public void ADisplayStackedAboveAnotherIsFoundByItsOwnCoordinates()
    {
        var lower = Display(@"\\.\DISPLAY1", 0, 0, 1920, 1080, primary: true);
        var upper = Display(@"\\.\DISPLAY2", 0, -1440, 2560, 1440);
        var monitors = new List<MonitorInfo> { upper, lower };

        // Negative Y coordinates are ordinary physical pixels.
        Assert.Equal(@"\\.\DISPLAY2", MonitorService.GetMonitorAt(monitors, 500, -100).DeviceName);
        Assert.Equal(@"\\.\DISPLAY1", MonitorService.GetMonitorAt(monitors, 500, 100).DeviceName);
    }

    [Fact]
    public void TheRememberedDisplayWinsOverTheRememberedPosition()
    {
        var monitors = TwoDisplays();

        // The remembered display is still connected: it is used even though
        // the remembered position lies on the other one.
        var resolved = MonitorService.ResolveMonitor(monitors, @"\\.\DISPLAY2", new Rectangle(-500, 100, 200, 50));

        Assert.Equal(@"\\.\DISPLAY2", resolved.Monitor.DeviceName);
        Assert.True(resolved.PreferredMonitorAvailable);
    }

    [Fact]
    public void AMissingDisplayFallsBackToTheDisplayAtTheRememberedPosition()
    {
        var monitors = TwoDisplays();

        // The remembered display is gone, but the remembered position lies on
        // the remaining display: the clock stays there, and the caller is told
        // the preferred display is missing so the remembered name is kept.
        var resolved = MonitorService.ResolveMonitor(monitors, @"\\.\DISPLAY9", new Rectangle(-400, 200, 300, 100));

        Assert.Equal(@"\\.\DISPLAY1", resolved.Monitor.DeviceName);
        Assert.False(resolved.PreferredMonitorAvailable);
    }

    [Fact]
    public void AMissingDisplayWithNoPositionNearAnyDisplayUsesThePrimary()
    {
        var monitors = TwoDisplays();

        var resolved = MonitorService.ResolveMonitor(monitors, @"\\.\DISPLAY9", new Rectangle(-9000, -5000, 100, 100));

        Assert.Equal(@"\\.\DISPLAY1", resolved.Monitor.DeviceName);
        Assert.False(resolved.PreferredMonitorAvailable);
    }

    [Fact]
    public void PinningToThePrimaryIgnoresARememberedDevice()
    {
        var monitors = TwoDisplays();

        var resolved = MonitorService.ResolveMonitor(monitors, @"\\.\DISPLAY2", new Rectangle(100, 100, 300, 100), preferPrimary: true);

        Assert.Equal(@"\\.\DISPLAY1", resolved.Monitor.DeviceName);
        Assert.False(resolved.PreferredMonitorAvailable);

        // Pinned to the primary while the primary is also the remembered one.
        var same = MonitorService.ResolveMonitor(monitors, @"\\.\DISPLAY1", null, preferPrimary: true);
        Assert.True(same.PreferredMonitorAvailable);
    }

    [Fact]
    public void AnEmptyMonitorListIsRejectedRatherThanGuessing()
    {
        Assert.Throws<ArgumentException>(() => MonitorService.GetMonitorAt([], 0, 0));
        Assert.Throws<ArgumentException>(() => MonitorService.ResolveMonitor([], @"\\.\DISPLAY1"));
    }

    [Fact]
    public void AClippedPositionStaysInsideTheNegativeWorkArea()
    {
        var left = Display(@"\\.\DISPLAY1", -1920, -200, 1920, 1080, primary: true);

        var clamped = MonitorService.EnsureVisible(new Rectangle(-2500, -400, 400, 200), left);

        Assert.Equal(-1920, clamped.X);
        Assert.Equal(-200, clamped.Y);
        Assert.Equal(400, clamped.Width);
        Assert.Equal(200, clamped.Height);
        Assert.True(clamped.Right <= left.WorkArea.Right);
        Assert.True(clamped.Bottom <= left.WorkArea.Bottom);
    }

    [Fact]
    public void AClippedPositionOnTheRightHandDisplayStaysOnIt()
    {
        var right = Display(@"\\.\DISPLAY2", 1920, 0, 2560, 1440);

        var clamped = MonitorService.EnsureVisible(new Rectangle(4400, 1400, 300, 100), right);

        Assert.Equal(1920 + 2560 - 300, clamped.X);
        Assert.Equal(1440 - 100, clamped.Y);
        Assert.Equal(300, clamped.Width);
        Assert.Equal(100, clamped.Height);
    }

    [Fact]
    public void TheDefaultCornerOnALeftHandDisplayIsInsideIt()
    {
        var left = Display(@"\\.\DISPLAY1", -1920, 0, 1920, 1080, primary: true);

        Point corner = MonitorService.GetDefaultPosition(left, 300, 120, 48, 48);

        Assert.Equal(-1920 + 1920 - 300 - 48, corner.X);
        Assert.Equal(48, corner.Y);
    }

    [Fact]
    public void ThePrimaryIsFoundAmongManyDisplays()
    {
        var monitors = new List<MonitorInfo>
        {
            Display(@"\\.\DISPLAY1", -1920, 0, 1920, 1080),
            Display(@"\\.\DISPLAY2", 0, 0, 2560, 1440, dpi: 144),
            Display(@"\\.\DISPLAY3", 0, -1080, 1920, 1080, primary: true),
        };

        Assert.Equal(@"\\.\DISPLAY3", MonitorService.GetPrimary(monitors).DeviceName);
    }
}
