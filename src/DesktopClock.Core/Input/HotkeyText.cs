namespace DesktopClock.Core.Input;

/// <summary>
/// Human-readable names for the virtual-key codes a user can bind, plus
/// formatting of a modifier + key pair as "Ctrl+Alt+H".
/// </summary>
/// <remarks>
/// A hand-picked table rather than a call into <c>System.Windows.Forms.Keys</c>
/// so the core stays UI-free and so the same string appears in the settings
/// window, the tray menu and the log.
/// </remarks>
public static class HotkeyText
{
    public const int ModAlt = 0x1;
    public const int ModControl = 0x2;
    public const int ModShift = 0x4;
    public const int ModWin = 0x8;

    private static readonly Dictionary<int, string> SpecialKeys = new()
    {
        [0x08] = "Backspace",
        [0x09] = "Tab",
        [0x0D] = "Enter",
        [0x13] = "Pause",
        [0x14] = "CapsLock",
        [0x1B] = "Esc",
        [0x20] = "Space",
        [0x21] = "PageUp",
        [0x22] = "PageDown",
        [0x23] = "End",
        [0x24] = "Home",
        [0x25] = "Left",
        [0x26] = "Up",
        [0x27] = "Right",
        [0x28] = "Down",
        [0x2C] = "PrintScreen",
        [0x2D] = "Insert",
        [0x2E] = "Delete",
        [0x5B] = "Win",
        [0x5C] = "Win",
        [0x5D] = "Menu",
        [0x60] = "Num0",
        [0x61] = "Num1",
        [0x62] = "Num2",
        [0x63] = "Num3",
        [0x64] = "Num4",
        [0x65] = "Num5",
        [0x66] = "Num6",
        [0x67] = "Num7",
        [0x68] = "Num8",
        [0x69] = "Num9",
        [0x6A] = "Num*",
        [0x6B] = "Num+",
        [0x6D] = "Num-",
        [0x6E] = "Num.",
        [0x6F] = "Num/",
        [0x90] = "NumLock",
        [0x91] = "ScrollLock",
        [0xBA] = ";",
        [0xBB] = "=",
        [0xBC] = ",",
        [0xBD] = "-",
        [0xBE] = ".",
        [0xBF] = "/",
        [0xC0] = "`",
        [0xDB] = "[",
        [0xDC] = "\\",
        [0xDD] = "]",
        [0xDE] = "'",
    };

    /// <summary>Renders "Ctrl+Alt+H" for a modifier mask and virtual-key code.</summary>
    public static string Format(int modifiers, int virtualKey)
    {
        if (virtualKey == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>(4);
        if ((modifiers & ModControl) != 0)
        {
            parts.Add("Ctrl");
        }

        if ((modifiers & ModAlt) != 0)
        {
            parts.Add("Alt");
        }

        if ((modifiers & ModShift) != 0)
        {
            parts.Add("Shift");
        }

        if ((modifiers & ModWin) != 0)
        {
            parts.Add("Win");
        }

        parts.Add(KeyName(virtualKey));
        return string.Join('+', parts);
    }

    /// <summary>Name of a single virtual key.</summary>
    public static string KeyName(int virtualKey)
    {
        if (SpecialKeys.TryGetValue(virtualKey, out string? name))
        {
            return name;
        }

        if (virtualKey is >= 0x30 and <= 0x39)
        {
            return ((char)virtualKey).ToString();
        }

        if (virtualKey is >= 0x41 and <= 0x5A)
        {
            return ((char)virtualKey).ToString();
        }

        if (virtualKey is >= 0x70 and <= 0x87)
        {
            return "F" + (virtualKey - 0x6F);
        }

        return $"0x{virtualKey:X2}";
    }

    /// <summary>Virtual keys that cannot be bound as the key of a global shortcut.</summary>
    private static readonly HashSet<int> ReservedKeys =
    [
        0x03, // Cancel
        0x0C, // Clear
        0x0D, // Enter
        0x10, 0x11, 0x12, // Shift, Control, Alt
        0x13, // Pause
        0x14, // CapsLock
        0x1B, // Escape
        0x2D, // Insert
        0x2E, // Delete
        0x5B, 0x5C, 0x5D, // Windows, Windows, Apps
        0x5F, // Sleep
        0x90, 0x91, // NumLock, ScrollLock
    ];

    /// <summary>
    /// True when the code is one the recorder accepts as a hotkey: a real key, not
    /// a modifier, a navigation key, a lock key or a system gesture.
    /// </summary>
    public static bool IsBindableKey(int virtualKey) =>
        virtualKey is >= 0x08 and <= 0xFF && !ReservedKeys.Contains(virtualKey);

    /// <summary>
    /// True when the combination is one worth offering. A bare key is rejected
    /// because RegisterHotKey would then swallow that key in every application,
    /// and Alt alone is reserved by the shell for menus.
    /// </summary>
    public static bool IsUsableCombination(int modifiers, int virtualKey)
    {
        if (!IsBindableKey(virtualKey) || (modifiers & 0x0F) == 0)
        {
            return false;
        }

        // Alt on its own is the shell's menu gesture; a real modifier must be present.
        return (modifiers & (ModControl | ModShift | ModWin)) != 0;
    }
}