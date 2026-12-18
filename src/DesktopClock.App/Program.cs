using System.Diagnostics;
using System.Windows.Forms;
using DesktopClock.App.Services;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;

namespace DesktopClock.App;

/// <summary>
/// Process entry point: single instance, configuration load, logging, then the
/// message loop.
/// </summary>
/// <remarks>
/// The order matters. The mutex comes first (a second launch must not touch the
/// configuration), the log second (so a failure anywhere after it is recorded),
/// the configuration third. Any exception after that point is written to the log
/// and shown once, rather than leaving the user with a process that vanished.
/// </remarks>
internal static class Program
{
    private const string MutexKeyPrefix = "DesktopClock";

    [STAThread]
    private static int Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

        var environment = new AppEnvironment();
        Directory.CreateDirectory(environment.DataDirectory);
        var log = new FileLog(environment.DataDirectory);

        log.Info($"Desktop Clock {environment.ApplicationVersion} starting " +
                 $"({(environment.IsPortable ? "portable" : "installed")} mode, data in {environment.DataDirectory}).");

        using var instance = new SingleInstanceGuard(InstanceKey(environment));

        if (!instance.IsFirstInstance)
        {
            HandOverToRunningInstance(environment, log);
            return 0;
        }

        var store = new SettingsStore(environment, log);
        AppSettings settings;

        try
        {
            var loaded = store.Load();
            settings = loaded.Settings;

            foreach (string note in loaded.Notes)
            {
                log.Warn(note);
            }

            if (loaded.RecoveredFromError)
            {
                log.Warn("Started with default settings after a configuration problem.");
            }
        }
        catch (Exception ex)
        {
            log.Error("Loading the configuration failed catastrophically; using defaults.", ex);
            settings = DefaultSettings.Create();
        }

        ClockApplicationContext context;
        try
        {
            context = new ClockApplicationContext(settings, store, environment, log);
        }
        catch (Exception ex)
        {
            log.Error("The application could not start.", ex);
            string details = log is FileLog file ? file.CurrentFile : environment.DataDirectory;
            MessageBox.Show(
                $"Desktop Clock could not start.\n\n{ex.Message}\n\nDetails were written to:\n{details}",
                "Desktop Clock",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }

        Application.ThreadException += (_, e) =>
        {
            log.Error("Unhandled UI exception.", e.Exception);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            log.Error("Unhandled domain exception.", e.ExceptionObject as Exception);
        };

        try
        {
            Application.Run(context);
        }
        catch (Exception ex)
        {
            log.Error("The message loop ended with an exception.", ex);
            return 1;
        }
        finally
        {
            context.Dispose();
        }

        return 0;
    }

    /// <summary>
    /// A second launch must not create a second clock: it asks the running one to
    /// show itself, then exits. If the first instance is still starting up, give
    /// it a moment before giving up.
    /// </summary>
    private static void HandOverToRunningInstance(AppEnvironment environment, ILog log)
    {
        log.Info("Another instance is already running; handing over.");

        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                environment.SignalExistingInstance();
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                log.Warn($"Could not signal the running instance: {ex.Message}");
                break;
            }

            Thread.Sleep(150);
        }
    }

    /// <summary>
    /// Mutex key: stable per installation, so two copies in different folders (or
    /// two users) can each run one instance.
    /// </summary>
    private static string InstanceKey(AppEnvironment environment)
    {
        string path = environment.DataDirectory.TrimEnd(Path.DirectorySeparatorChar).ToLowerInvariant();

        // FNV-1a: a stable name across process restarts, unlike string.GetHashCode
        // which is randomised per process in .NET Core.
        uint hash = 2166136261;
        foreach (char c in path)
        {
            hash ^= c;
            hash *= 16777619;
        }

        return $"{MutexKeyPrefix}.{hash:X8}";
    }
}