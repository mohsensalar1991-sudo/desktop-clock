namespace DesktopClock.Core.Logging;

/// <summary>Minimal logging seam so the core can report without knowing about files.</summary>
public interface ILog
{
    void Info(string message);

    void Warn(string message);

    void Error(string message, Exception? exception = null);
}

/// <summary>Log sink that discards everything; used by tests and by the settings designer.</summary>
public sealed class NullLog : ILog
{
    public static readonly NullLog Instance = new();

    public void Info(string message)
    {
    }

    public void Warn(string message)
    {
    }

    public void Error(string message, Exception? exception = null)
    {
    }
}

/// <summary>
/// Rolling text log: one file per day, deleted after <see cref="RetentionDays"/>.
/// </summary>
/// <remarks>
/// A clock that runs for weeks needs a bounded log. Writes are appended and
/// flushed per entry (the volume is a few lines per start-up and per error, not
/// a hot path), and every failure inside the logger is swallowed on purpose:
/// logging must never be the reason the application stops working.
/// </remarks>
public sealed class FileLog : ILog
{
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string _prefix;
    private readonly int _retentionDays;
    private bool _cleanupDone;

    public FileLog(string directory, string prefix = "desktopclock", int retentionDays = 7)
    {
        _directory = directory;
        _prefix = prefix;
        _retentionDays = retentionDays;

        try
        {
            Directory.CreateDirectory(directory);
        }
        catch (IOException)
        {
            // DirectoryCreation is retried on each write attempt.
        }
    }

    public string CurrentFile => Path.Combine(_directory, $"{_prefix}-{DateTime.Now:yyyyMMdd}.log");

    public void Info(string message) => Write("INFO ", message, null);

    public void Warn(string message) => Write("WARN ", message, null);

    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(_directory);
                CleanupOldFilesIfNeeded();

                string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {message}";
                if (exception is not null)
                {
                    line += Environment.NewLine + "    " + exception.GetType().Name + ": " + exception.Message;
                    if (exception.StackTrace is { Length: > 0 } stack)
                    {
                        line += Environment.NewLine + "    " + stack.Replace(Environment.NewLine, Environment.NewLine + "    ", StringComparison.Ordinal);
                    }
                }

                File.AppendAllText(CurrentFile, line + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nowhere left to report to; drop the entry rather than throw.
            }
        }
    }

    private void CleanupOldFilesIfNeeded()
    {
        if (_cleanupDone || _retentionDays <= 0)
        {
            return;
        }

        _cleanupDone = true;
        DateTime cutoff = DateTime.Now.AddDays(-_retentionDays);

        foreach (string file in Directory.EnumerateFiles(_directory, $"{_prefix}-*.log"))
        {
            try
            {
                if (File.GetLastWriteTime(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Another process may hold it; try again tomorrow.
            }
        }
    }
}