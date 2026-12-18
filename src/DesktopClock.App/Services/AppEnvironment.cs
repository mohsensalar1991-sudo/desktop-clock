using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;

namespace DesktopClock.App.Services;

/// <summary>
/// The Win32 side of <see cref="IAppEnvironment"/>: where data lives, the
/// Windows startup registration, and how a second launch is folded into the
/// running instance.
/// </summary>
/// <remarks>
/// <para>
/// Normal mode stores everything in
/// <c>%LOCALAPPDATA%\DesktopClock</c> (no admin rights, survives reinstalls, and
/// is per user). Portable mode — an empty <c>portable.txt</c> beside the
/// executable, or <c>--portable</c> — keeps the same files beside the EXE so the
/// whole application fits on a USB stick.
/// </para>
/// <para>
/// Startup uses the per-user <c>HKCU\...\Run</c> key rather than a scheduled task
/// or the Startup folder: it needs no elevation, is the mechanism Task Manager's
/// Startup tab understands, is easy for the user to remove, and can be
/// registered and unregistered at will.
/// </para>
/// </remarks>
public sealed class AppEnvironment : IAppEnvironment
{
    public const string RegistryRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string RegistryValueName = "DesktopClock";
    public const string PortableMarker = "portable.txt";

    /// <summary>Caption of the widget window, used to find the running instance.</summary>
    /// <remarks>
    /// A window caption, deliberately not a window class: the widget keeps the class
    /// WinForms registers for it. See <see cref="InstanceChannel"/> for why assigning
    /// a custom class name was both the start-up crash and a broken hand-over.
    /// </remarks>
    public const string WidgetWindowTitle = "Desktop Clock";

    private readonly bool _portable;
    private readonly ILog? _log;

    public AppEnvironment(bool? forcePortable = null, ILog? log = null)
    {
        _log = log;
        ExecutablePath = ResolveExecutablePath();
        string appFolder = Path.GetDirectoryName(ExecutablePath) ?? AppContext.BaseDirectory;
        _portable = forcePortable ??
                    File.Exists(Path.Combine(appFolder, PortableMarker)) ||
                    Environment.GetCommandLineArgs().Any(arg =>
                        string.Equals(arg, "--portable", StringComparison.OrdinalIgnoreCase));

        IsPortable = _portable;
        DataDirectory = _portable
            ? appFolder
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DesktopClock");
    }

    public string DataDirectory { get; }

    public bool IsPortable { get; }

    public bool RunAtLoginSupported => !_portable && OperatingSystem.IsWindows();

    public string ExecutablePath { get; }

    public string ApplicationVersion =>
        Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(AppEnvironment).Assembly.GetName().Version?.ToString()
        ?? "1.0.0";

    /// <summary>
    /// Path of the real .exe. In a single-file publish
    /// <c>Assembly.Location</c> is an empty string and <c>AppContext.BaseDirectory</c>
    /// points at the extraction folder, so the process image path is the only
    /// correct answer for a startup registration; the base directory is kept only
    /// as a fallback for a non-single-file build launched by a host that does
    /// not set the process path.
    /// </summary>
    public static string ResolveExecutablePath()
    {
        string? processPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(processPath) && processPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }

        return Path.Combine(AppContext.BaseDirectory, "DesktopClock.exe");
    }

    public bool GetRunAtLogin()
    {
        if (!RunAtLoginSupported)
        {
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: false);
            string? value = key?.GetValue(RegistryValueName) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return false;
        }
    }

    public void SetRunAtLogin(bool enabled, string executablePath, string arguments)
    {
        if (!RunAtLoginSupported)
        {
            throw new PlatformNotSupportedException("Startup registration is unavailable in portable mode.");
        }

        using var key = Registry.CurrentUser.CreateSubKey(RegistryRunKey, writable: true)
                        ?? throw new InvalidOperationException("The Windows startup key could not be opened.");

        if (enabled)
        {
            string command = string.IsNullOrWhiteSpace(arguments)
                ? $"\"{executablePath}\""
                : $"\"{executablePath}\" {arguments}";
            key.SetValue(RegistryValueName, command, RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(RegistryValueName, throwOnMissingValue: false);
        }
    }

    public void WaitForOtherInstance(int milliseconds)
    {
        // Runs before any window exists, so the second instance may only block.
        Thread.Sleep(Math.Clamp(milliseconds, 0, 5000));
    }

    /// <summary>
    /// Asks the running instance to show its clock and open its settings.
    /// </summary>
    /// <remarks>
    /// Publishing uses the <see cref="InstanceChannel"/>: a message the OS registered
    /// by name, posted to the widget found by caption. The old implementation looked
    /// the widget up by a window class it never managed to register, so it silently
    /// found nothing.
    /// </remarks>
    public void SignalExistingInstance()
    {
        _ = InstanceChannel.SignalRunningInstance(WidgetWindowTitle, _log);
    }

    /// <summary>Opens a folder in File Explorer, for the About page's log button.</summary>
    public void OpenInExplorer(string path)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Nothing to do: the button simply has no effect.
        }
    }
}