namespace HyprWin.Core;

/// <summary>Turns "SUPER SHIFT" and "RETURN" into modifiers and Win32 virtual-key codes.</summary>
public static class Keys
{
    private static readonly Dictionary<string, Modifiers> ModifierNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SUPER"] = Modifiers.Super, ["WIN"] = Modifiers.Super, ["ALT"] = Modifiers.Alt,
        ["CTRL"] = Modifiers.Ctrl, ["CONTROL"] = Modifiers.Ctrl, ["SHIFT"] = Modifiers.Shift,
    };

    private static readonly Dictionary<string, int> KeyCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RETURN"] = 0x0D, ["ENTER"] = 0x0D, ["ESCAPE"] = 0x1B, ["ESC"] = 0x1B, ["TAB"] = 0x09, ["SPACE"] = 0x20,
        ["BACKSPACE"] = 0x08, ["INSERT"] = 0x2D, ["DELETE"] = 0x2E, ["HOME"] = 0x24, ["END"] = 0x23,
        ["PAGEUP"] = 0x21, ["PAGEDOWN"] = 0x22, ["LEFT"] = 0x25, ["UP"] = 0x26, ["RIGHT"] = 0x27, ["DOWN"] = 0x28,
        ["PRINT"] = 0x2C, ["PAUSE"] = 0x13,
        // Punctuation, named after the US layout like Windows does.
        [";"] = 0xBA, ["="] = 0xBB, [","] = 0xBC, ["-"] = 0xBD, ["."] = 0xBE, ["/"] = 0xBF, ["`"] = 0xC0,
        ["["] = 0xDB, ["\\"] = 0xDC, ["]"] = 0xDD, ["'"] = 0xDE,
        ["VOLUMEMUTE"] = 0xAD, ["VOLUMEDOWN"] = 0xAE, ["VOLUMEUP"] = 0xAF,
        ["MEDIANEXT"] = 0xB0, ["MEDIAPREV"] = 0xB1, ["MEDIASTOP"] = 0xB2, ["MEDIAPLAY"] = 0xB3,
    };

    public static bool TryParseModifiers(string text, out Modifiers modifiers)
    {
        modifiers = Modifiers.None;
        foreach (string name in text.Split([' ', '+'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!ModifierNames.TryGetValue(name, out var modifier)) return false;
            modifiers |= modifier;
        }
        return true;
    }

    public static bool TryParseKey(string text, out int key)
    {
        if (text.Length == 1 && char.IsAsciiLetterOrDigit(text[0]))
        {
            key = char.ToUpperInvariant(text[0]); // letters and digits are their own key code
            return true;
        }
        if (text.Length > 1 && text[0] is 'F' or 'f' && int.TryParse(text.AsSpan(1), out int f) && f is >= 1 and <= 24)
        {
            key = 0x70 + f - 1;
            return true;
        }
        return KeyCodes.TryGetValue(text, out key);
    }
}
