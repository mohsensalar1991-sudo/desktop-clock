using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.Tests;

/// <summary>
/// The identity a second launch and the running copy must agree on.
/// </summary>
/// <remarks>
/// These tests cover the half of the v1.0.0 start-up failure that is testable
/// without Windows: a stable, per-installation key. The other half — that the
/// widget window is created without a custom class name and keeps its extended
/// styles — needs a real window station and is covered by
/// <c>src/DesktopClock.App.UiTests</c>, which only runs on a Windows runner.
/// </remarks>
public sealed class InstanceIdentityTests
{
    private const string AliDataDirectory = @"C:\Users\ali\AppData\Local\DesktopClock";

    [Fact]
    public void TheSameDataDirectoryAlwaysGivesTheSameKey()
    {
        // Two processes must derive the same mutex name, unlike string.GetHashCode
        // which is randomised per process. Deriving twice stands in for that.
        string first = InstanceIdentity.Derive(AliDataDirectory);
        string second = InstanceIdentity.Derive(AliDataDirectory);

        Assert.Equal(first, second);
    }

    [Fact]
    public void AKeyIsPredictableFromTheAlgorithm()
    {
        // Pins the arithmetic, so a future refactor to "just use GetHashCode" — which
        // would differ between processes and let two clocks run — fails here. The
        // expected value is the one the Linux CI runner measured, and it must be the
        // same value on Windows, which is what makes the key a property of the path
        // rather than of the host.
        Assert.Equal("DesktopClock.8EE7FCDA", InstanceIdentity.Derive(AliDataDirectory));
        Assert.Equal(
            "DesktopClock." + Fnv1aHex(@"c:\users\ali\appdata\local\desktopclock"),
            InstanceIdentity.Derive(AliDataDirectory));
    }

    [Fact]
    public void TrailingSeparatorsDoNotDependOnTheHostOperatingSystem()
    {
        // Path.DirectorySeparatorChar is '/' off Windows, so trimming through it left
        // a trailing backslash in place and gave a different key on Linux — caught by
        // the Linux CI runner. Only the *trailing* separator is normalised.
        string plain = InstanceIdentity.Derive(@"C:\Users\ali\AppData\Local\DesktopClock");

        Assert.Equal(plain, InstanceIdentity.Derive(@"C:\Users\ali\AppData\Local\DesktopClock\"));
        Assert.Equal(plain, InstanceIdentity.Derive(@"C:\Users\ali\AppData\Local\DesktopClock/"));
        Assert.Equal(
            InstanceIdentity.Derive(@"C:\Clock"),
            InstanceIdentity.Derive(@"C:\Clock\/"));
    }

    [Fact]
    public void LetterCaseAndATrailingSeparatorDoNotChangeTheKey()
    {
        string plain = InstanceIdentity.Derive(@"C:\Users\Ali\AppData\Local\DesktopClock");

        Assert.Equal(plain, InstanceIdentity.Derive(@"c:\users\ali\appdata\local\desktopclock"));
        Assert.Equal(plain, InstanceIdentity.Derive(@"C:\Users\Ali\AppData\Local\DesktopClock\"));
    }

    [Fact]
    public void DifferentInstallationsGetDifferentKeys()
    {
        string installed = InstanceIdentity.Derive(AliDataDirectory);
        string portable = InstanceIdentity.Derive(@"E:\Tools\DesktopClock");

        Assert.NotEqual(installed, portable);
    }

    [Fact]
    public void DifferentUsersGetDifferentKeys()
    {
        string ali = InstanceIdentity.Derive(AliDataDirectory);
        string sara = InstanceIdentity.Derive(@"C:\Users\sara\AppData\Local\DesktopClock");

        Assert.NotEqual(ali, sara);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\\")]
    [InlineData("//")]
    public void AMissingOrSeparatorOnlyDataDirectoryStillYieldsAUsableKey(string? directory)
    {
        string key = InstanceIdentity.Derive(directory);

        Assert.False(string.IsNullOrWhiteSpace(key));
        Assert.Equal(key, InstanceIdentity.Derive(directory));
        Assert.DoesNotContain('\\', key);
        Assert.DoesNotContain('/', key);
    }

    [Theory]
    [InlineData(AliDataDirectory)]
    [InlineData(@"E:\Tools\DesktopClock")]
    [InlineData(null)]
    public void AKeyIsSafeAsAMutexName(string? directory)
    {
        string key = InstanceIdentity.Derive(directory);

        // A backslash or slash would be read as a namespace separator, and an
        // over-long name would make the Mutex constructor throw.
        Assert.DoesNotContain('\\', key);
        Assert.DoesNotContain('/', key);
        Assert.InRange(key.Length, 1, 200);
    }

    /// <summary>Reference FNV-1a, 32 bit, written independently of the implementation.</summary>
    private static string Fnv1aHex(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash ^= c;
            hash *= 16777619;
        }

        return hash.ToString("X8");
    }
}
