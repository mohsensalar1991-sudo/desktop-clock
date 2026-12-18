using System.Windows.Forms;

namespace DesktopClock.App.Native;

/// <summary>
/// Routes <c>WM_HOTKEY</c> to the application.
/// </summary>
/// <remarks>
/// <para>
/// <c>RegisterHotKey</c> posts <c>WM_HOTKEY</c> to the thread's message queue when
/// it is given a window handle: Windows delivers it to the message-only window the
/// form's thread owns, not to the form itself. Overriding <c>WndProc</c> on the
/// widget therefore never sees it (the previous build registered the hotkeys but
/// handled them on the form's own <c>WndProc</c>, so no shortcut could ever fire).
/// </para>
/// <para>
/// An <see cref="IMessageFilter"/> is installed on the UI thread before the message
/// loop starts, which is exactly the hook WinForms provides for messages that are
/// not addressed to one of its controls.
/// </para>
/// </remarks>
public sealed class HotkeyMessageFilter : IMessageFilter
{
    private const int WmHotkey = NativeMethods.WM_HOTKEY;

    private readonly HotkeyManager _hotkeys;

    public HotkeyMessageFilter(HotkeyManager hotkeys)
    {
        ArgumentNullException.ThrowIfNull(hotkeys);
        _hotkeys = hotkeys;
    }

    /// <summary>True when the message belonged to one of our hotkeys and was handled.</summary>
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WmHotkey)
        {
            return false;
        }

        return _hotkeys.HandleMessage(m.WParam.ToInt32());
    }
}
