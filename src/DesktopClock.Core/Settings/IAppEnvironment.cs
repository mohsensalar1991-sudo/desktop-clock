namespace DesktopClock.Core.Settings;

/// <summary>An abstract sink for the handful of files and side effects settings need.</summary>
/// <remarks>
/// The core must not reference <c>System.Windows.Forms</c> or touch the
/// registry, so startup registration and the process-wait fallback are reached
/// through this interface. The application supplies the Win32 implementation;
/// the tests supply a fake.
/// </remarks>
public interface IAppEnvironment
{
    /// <summary>Folder that holds the configuration, logs and presets.</summary>
    string DataDirectory { get; }

    /// <summary>Portable mode puts everything next to the executable.</summary>
    bool IsPortable { get; }

    /// <summary>Reads and writes the "run at login" registration (HKCU Run key).</summary>
    bool RunAtLoginSupported { get; }

    bool GetRunAtLogin();

    void SetRunAtLogin(bool enabled, string executablePath, string arguments);

    /// <summary>Blocks briefly, without a message loop, when another instance holds the mutex.</summary>
    void WaitForOtherInstance(int milliseconds);

    /// <summary>Asks the running instance's window to show itself.</summary>
    void SignalExistingInstance();

    string ExecutablePath { get; }

    /// <summary>Version shown in the About page.</summary>
    string ApplicationVersion { get; }
}