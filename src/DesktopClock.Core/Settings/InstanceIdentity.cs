namespace DesktopClock.Core.Settings;

/// <summary>
/// Derives the per-installation identity used to name the single-instance mutex
/// and to register the private message a second launch uses to reach the first.
/// </summary>
/// <remarks>
/// <para>
/// The key is stable across process restarts — unlike <c>string.GetHashCode</c>,
/// which is randomised per process in .NET Core — so the mutex name of one run
/// matches the next, and a second launch finds the running instance.
/// </para>
/// <para>
/// It is derived from the data directory rather than the executable path, so a
/// portable copy on a USB stick and an installed copy can each run one instance,
/// and two different logged-in users (different <c>%LOCALAPPDATA%</c>) never
/// block each other. Windows additionally isolates both the <c>Local\</c> mutex
/// namespace and window-message broadcasts per session, which gives the same
/// isolation a second time.
/// </para>
/// </remarks>
public static class InstanceIdentity
{
    /// <summary>Stable key for an installation whose data lives in <paramref name="dataDirectory"/>.</summary>
    public static string Derive(string? dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            return "DesktopClock.default";
        }

        // Trailing separator and letter case must not change the identity: the
        // same folder written two ways is still the same installation.
        //
        // Both separators are listed literally rather than via Path.DirectorySeparatorChar,
        // because that property is '/’ on a non-Windows host: the same Windows path
        // would then hash differently depending on which OS computed it, and the
        // identity has to be a property of the path, not of the machine that reads it.
        string normalised = dataDirectory
            .TrimEnd('\\', '/')
            .ToLowerInvariant();

        // FNV-1a, 32 bit: tiny, deterministic and dependency-free. A collision
        // between two installations would only mean they share one instance,
        // never a crash, so a cryptographic hash is not warranted.
        uint hash = 2166136261;
        foreach (char c in normalised)
        {
            hash ^= c;
            hash *= 16777619;
        }

        return $"DesktopClock.{hash:X8}";
    }
}
