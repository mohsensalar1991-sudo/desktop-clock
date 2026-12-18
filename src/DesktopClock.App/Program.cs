using System.Diagnostics;
using System.Windows.Forms;
using DesktopClock.App.Services;
using DesktopClock.App.SettingsUi;
using DesktopClock.Core.Localization;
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

        // The environment logs the hand-over, so it is rebuilt with the log once the
        // log exists — the log itself lives in the data folder the first one resolved.
        environment = new AppEnvironment(log: log);

        log.Info($"Desktop Clock {environment.ApplicationVersion} starting " +
                 $"({(environment.IsPortable ? "portable" : "installed")} mode, data in {environment.DataDirectory}).");

        using var instance = new SingleInstanceGuard(InstanceIdentity.Derive(environment.DataDirectory));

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
            Language language = ReadInterfaceLanguage(environment.DataDirectory);
            MessageBox.Show(
                Strings.Format(language, "startup.failed.text", ex.Message, details),
                Strings.Get(language, "app.name"),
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
        _ = environment;

        log.Info("Another instance is already running; handing over.");

        for (int attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                if (InstanceChannel.SignalRunningInstance(AppEnvironment.WidgetWindowTitle, log))
                {
                    log.Info("The running instance was asked to show itself.");
                    return;
                }
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or DllNotFoundException)
            {
                log.Warn($"Could not signal the running instance: {ex.Message}");
                return;
            }

            // The first instance may still be creating its window.
            Thread.Sleep(150);
        }

        log.Warn("The running instance never became reachable; this launch did nothing.");
    }

    /// <summary>
    /// The interface language saved for the window, so even a failure dialog
    /// is shown in it; English when the state file is missing, invalid or
    /// unreadable.
    /// </summary>
    private static Language ReadInterfaceLanguage(string dataDirectory)
    {
        try
        {
            return new UiStateStore(dataDirectory).Load().UiLanguage ?? Language.English;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Language.English;
        }
    }
}