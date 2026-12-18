using DesktopClock.Core.Settings;

namespace DesktopClock.App.Services;

/// <summary>
/// A named system mutex that enforces one instance per installation, per session.
/// </summary>
/// <remarks>
/// <para>
/// The name comes from <see cref="InstanceIdentity.Derive"/>, so two different
/// logged-in users (different <c>%LOCALAPPDATA%</c>) and a portable copy on a stick
/// do not block each other, while two launches of the same installation do.
/// </para>
/// <para>
/// The mutex is created <b>unowned</b> and then acquired with a bounded
/// <see cref="WaitOne(TimeSpan)"/>. Creating it pre-owned, as the first version did,
/// leaves a window: the second process is told it is a duplicate before it knows
/// whether the first one finished starting and kept the mutex, and an abandoned
/// mutex is only discovered on a wait. Waiting once up front makes both cases
/// deterministic.
/// </para>
/// </remarks>
public sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexPrefix = @"Local\";

    /// <summary>How long a second launch waits for a first one that is still starting.</summary>
    private static readonly TimeSpan FirstInstanceTimeout = TimeSpan.FromSeconds(2);

    private readonly Mutex _mutex;
    private readonly int _ownerThreadId;
    private bool _owned;

    public SingleInstanceGuard(string instanceKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceKey);

        _ownerThreadId = Environment.CurrentManagedThreadId;
        _mutex = new Mutex(initiallyOwned: false, MutexPrefix + instanceKey, out _);

        try
        {
            // As the creator or as a late arrival, this single wait settles it: we
            // own the mutex and are the one instance, or the running copy does and we
            // are not. AbandonedMutexException means the previous owner died without
            // releasing — the wait still granted ownership, so this process takes over
            // rather than leaving the user with a program that refuses to start.
            _owned = _mutex.WaitOne(FirstInstanceTimeout);
        }
        catch (AbandonedMutexException)
        {
            _owned = true;
        }

        IsFirstInstance = _owned;
    }

    /// <summary>True when this process is the one that should run.</summary>
    public bool IsFirstInstance { get; }

    public void Dispose()
    {
        if (_owned)
        {
            // A Win32 mutex is owned by a thread, not by a process, and only its
            // owner may release it. In the product the guard is created and disposed
            // on the same thread, so this always holds; if it ever does not, leaving
            // the mutex alone is still correct, because the kernel releases it when
            // the process exits.
            if (Environment.CurrentManagedThreadId == _ownerThreadId)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // Never actually taken; nothing to release.
                }
            }

            _owned = false;
        }

        _mutex.Dispose();
    }
}
