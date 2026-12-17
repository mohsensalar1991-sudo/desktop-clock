namespace DesktopClock.App.Services;

/// <summary>
/// A named system mutex plus a "show yourself" message, giving the application
/// reliable single-instance behaviour.
/// </summary>
/// <remarks>
/// The mutex name includes the user's SID-equivalent data folder, so two
/// different logged-in users (or a portable copy on a stick) do not block each
/// other, while two launches of the same installation do.
/// </remarks>
public sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexPrefix = @"Local\DesktopClock.SingleInstance.";
    private readonly Mutex _mutex;
    private bool _owned;

    public SingleInstanceGuard(string instanceKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceKey);

        string name = MutexPrefix + instanceKey;
        _mutex = new Mutex(initiallyOwned: true, name, out bool createdNew);
        IsFirstInstance = createdNew;
        _owned = createdNew;
    }

    /// <summary>True when this process is the one that should run.</summary>
    public bool IsFirstInstance { get; }

    /// <summary>
    /// Waits briefly for the mutex so a second launch can hand over to the first
    /// one (which may still be starting up) instead of exiting silently.
    /// </summary>
    public bool WaitForPreviousInstance(TimeSpan timeout)
    {
        if (IsFirstInstance)
        {
            return false;
        }

        try
        {
            // The first instance owns the mutex for its whole life, so this only
            // succeeds if it exited between our creation attempt and now.
            _owned = _mutex.WaitOne(timeout);
            return !_owned;
        }
        catch (AbandonedMutexException)
        {
            // The previous instance died without releasing; take ownership.
            _owned = true;
            return false;
        }
    }

    public void Dispose()
    {
        if (_owned)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Released on a different thread or never taken; nothing to do.
            }

            _owned = false;
        }

        _mutex.Dispose();
    }
}