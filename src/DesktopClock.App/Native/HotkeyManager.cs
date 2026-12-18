using DesktopClock.Core.Input;

namespace DesktopClock.App.Native;

/// <summary>
/// Registers the user's global hotkeys on the widget's message-only window and
/// reports failures precisely enough to be shown in the settings window.
/// </summary>
/// <remarks>
/// <see cref="NativeMethods.RegisterHotKey"/> fails with
/// ERROR_HOTKEY_ALREADY_REGISTERED (1409) when another application owns the
/// combination, which is a condition the user can act on; anything else is
/// reported verbatim rather than swallowed.
/// </remarks>
public sealed class HotkeyManager : IDisposable
{
    public const int HotkeyShowHide = 9001;
    public const int HotkeyClickThrough = 9002;
    public const int HotkeyOpenSettings = 9003;

    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private readonly IntPtr _handle;
    private readonly HashSet<int> _registered = [];
    private bool _disposed;

    public HotkeyManager(IntPtr handle)
    {
        _handle = handle;
    }

    /// <summary>Raised with the identifier of a hotkey that was pressed.</summary>
    public event Action<int>? Pressed;

    /// <summary>Combinations Windows refused, with the reason, keyed by identifier.</summary>
    public IReadOnlyDictionary<int, string> Failures => _failures;

    private readonly Dictionary<int, string> _failures = new();

    /// <summary>Unregisters everything, then registers the enabled hotkeys.</summary>
    public void Apply(Core.Settings.HotkeyBindings hotkeys)
    {
        ArgumentNullException.ThrowIfNull(hotkeys);
        UnregisterAll();
        _failures.Clear();

        Register(HotkeyShowHide, hotkeys.ShowHide);
        Register(HotkeyClickThrough, hotkeys.ToggleClickThrough);
        Register(HotkeyOpenSettings, hotkeys.OpenSettings);
    }

    /// <summary>True when the pressed identifier belongs to a hotkey we own.</summary>
    public bool HandleMessage(int identifier)
    {
        if (!_registered.Contains(identifier))
        {
            return false;
        }

        Pressed?.Invoke(identifier);
        return true;
    }

    /// <summary>Checks whether a combination could be registered, by trying it.</summary>
    public static bool IsCombinationAvailable(int modifiers, int virtualKey)
    {
        // A throwaway registration on a private window: RegisterHotKey is the only
        // authoritative answer to "is this taken?".
        using var probe = new ProbeWindow();
        return NativeMethods.RegisterHotKey(probe.Handle, 1, modifiers, virtualKey);
    }

    private void Register(int identifier, Core.Settings.HotkeySettings hotkey)
    {
        if (!hotkey.Enabled || hotkey.IsEmpty)
        {
            return;
        }

        if (!HotkeyText.IsUsableCombination(hotkey.Modifiers, hotkey.VirtualKey))
        {
            _failures[identifier] = "The shortcut needs at least one modifier (Ctrl, Alt, Shift or Win).";
            return;
        }

        if (NativeMethods.RegisterHotKey(_handle, identifier, hotkey.Modifiers, hotkey.VirtualKey))
        {
            _registered.Add(identifier);
            return;
        }

        int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        _failures[identifier] = error == ErrorHotkeyAlreadyRegistered
            ? $"{HotkeyText.Format(hotkey.Modifiers, hotkey.VirtualKey)} is already used by another application."
            : $"Windows refused the shortcut {HotkeyText.Format(hotkey.Modifiers, hotkey.VirtualKey)} (error {error}).";
    }

    private void UnregisterAll()
    {
        foreach (int identifier in _registered)
        {
            _ = NativeMethods.UnregisterHotKey(_handle, identifier);
        }

        _registered.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        UnregisterAll();
        _disposed = true;
    }

    /// <summary>Hidden native window used only to probe a hotkey combination.</summary>
    private sealed class ProbeWindow : System.Windows.Forms.NativeWindow, IDisposable
    {
        public ProbeWindow()
        {
            CreateHandle(new System.Windows.Forms.CreateParams
            {
                Caption = "DesktopClock.HotkeyProbe",
            });
        }

        public void Dispose()
        {
            _ = NativeMethods.UnregisterHotKey(Handle, 1);
            DestroyHandle();
        }
    }
}