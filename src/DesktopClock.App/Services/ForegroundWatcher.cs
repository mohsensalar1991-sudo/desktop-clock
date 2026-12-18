using System.Diagnostics;
using DesktopClock.Core.Input;

namespace DesktopClock.App.Services;

/// <summary>
/// Watches the foreground window and tells the application when a listed
/// programme becomes, or stops being, active.
/// </summary>
/// <remarks>
/// <para>
/// A WinEvent hook (EVENT_SYSTEM_FOREGROUND) is used rather than a timer: it
/// costs nothing while the user does nothing, which is essential for an
/// always-running widget. The hook is out-of-context, so the callback arrives on
/// this thread's message loop and the work stays on the UI thread with no
/// marshalling and no locks.
/// </para>
/// <para>
/// The process name is looked up once per process id and cached; the cache is
/// bounded because the background thread is not the only thing that can spawn
/// processes during a long session.
/// </para>
/// </remarks>
public sealed class ForegroundWatcher : IDisposable
{
    private readonly Dictionary<uint, string> _nameCache = new();
    private readonly Native.NativeMethods.WinEventDelegate _callback;
    private IntPtr _hook;
    private HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public ForegroundWatcher()
    {
        // Keep the delegate in a field: a collected delegate crashes the process
        // inside user32 the next time the event fires.
        _callback = OnForegroundChanged;
    }

    /// <summary>Raised with the foreground process name (without ".exe") whenever it changes.</summary>
    public event Action<string>? ForegroundChanged;

    /// <summary>Lowest-case process names the user asked to hide the clock for.</summary>
    public void SetWatchedProcesses(IEnumerable<string> processNames)
    {
        _names = new HashSet<string>(
            processNames.Select(NormalizeName).Where(name => name.Length > 0),
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>True when the given process name is one the clock should hide for.</summary>
    public bool ShouldHideFor(string processName) => _names.Count > 0 && _names.Contains(NormalizeName(processName));

    public void Start()
    {
        if (_hook != IntPtr.Zero)
        {
            return;
        }

        _hook = Native.WindowManager.HookForegroundChanges(_callback);
    }

    /// <summary>Name of the process owning the current foreground window, or empty.</summary>
    public string GetForegroundProcessName()
    {
        uint processId = Native.WindowManager.GetForegroundProcessId();
        return processId == 0 ? string.Empty : GetProcessName(processId);
    }

    private void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (_disposed)
        {
            return;
        }

        string name = GetForegroundProcessName();
        if (name.Length > 0)
        {
            ForegroundChanged?.Invoke(name);
        }
    }

    private string GetProcessName(uint processId)
    {
        if (_nameCache.TryGetValue(processId, out string? cached))
        {
            return cached;
        }

        string name = string.Empty;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            name = NormalizeName(process.ProcessName);
        }
        catch (ArgumentException)
        {
            // The process ended between the hook firing and this lookup.
        }
        catch (InvalidOperationException)
        {
        }

        if (_nameCache.Count > 512)
        {
            _nameCache.Clear();
        }

        _nameCache[processId] = name;
        return name;
    }

    private static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string trimmed = name.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }

        // Users paste full paths from Task Manager's "Open file location".
        int separator = trimmed.LastIndexOfAny(['\\', '/']);
        if (separator >= 0 && separator < trimmed.Length - 1)
        {
            trimmed = trimmed[(separator + 1)..];
        }

        return trimmed.ToLowerInvariant();
    }

    /// <summary>Human-readable name for a running process, used when adding entries.</summary>
    public static string DescribeProcess(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return $"{process.ProcessName} — {process.MainWindowTitle}";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return $"Process {processId}";
        }
    }

    /// <summary>Formats a hotkey for the tooltip, used by the tray menu.</summary>
    public static string DescribeHotkey(bool enabled, int modifiers, int virtualKey) =>
        enabled && virtualKey != 0 ? HotkeyText.Format(modifiers, virtualKey) : "not set";

    public void Stop()
    {
        if (_hook != IntPtr.Zero)
        {
            Native.WindowManager.Unhook(_hook);
            _hook = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }
}