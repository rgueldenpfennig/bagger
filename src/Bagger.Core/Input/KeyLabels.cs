using Bagger.Core.Localization;

namespace Bagger.Core.Input;

/// <summary>
/// Friendly names of keys (<c>KeyboardEvent.code</c>) for players: <c>KeyW</c> → "W", <c>Digit1</c> → "1",
/// <c>ArrowUp</c> → "↑". Keys with a word on them (<c>Space</c>, <c>Escape</c>, …) are translated, e.g. "Space" /
/// "Leertaste". Codes name physical keys of a US layout, so a letter is the one printed there. Unknown codes (e.g.
/// <c>F3</c>, already readable) are shown as they are.
/// </summary>
public static class KeyLabels
{
    private static readonly Dictionary<string, string> Named = new(StringComparer.Ordinal)
    {
        ["Space"] = TextKeys.KeySpace,
        ["Escape"] = TextKeys.KeyEscape,
        ["Enter"] = TextKeys.KeyEnter,
        ["NumpadEnter"] = TextKeys.KeyEnter,
        ["Tab"] = TextKeys.KeyTab,
        ["Backspace"] = TextKeys.KeyBackspace,
        ["Delete"] = TextKeys.KeyDelete,
        ["ShiftLeft"] = TextKeys.KeyShift,
        ["ShiftRight"] = TextKeys.KeyShift,
        ["ControlLeft"] = TextKeys.KeyControl,
        ["ControlRight"] = TextKeys.KeyControl,
        ["AltLeft"] = TextKeys.KeyAlt,
        ["AltRight"] = TextKeys.KeyAlt,
    };

    private static readonly Dictionary<string, string> Symbols = new(StringComparer.Ordinal)
    {
        ["ArrowUp"] = "↑",
        ["ArrowDown"] = "↓",
        ["ArrowLeft"] = "←",
        ["ArrowRight"] = "→",
        ["Minus"] = "-",
        ["Equal"] = "=",
        ["BracketLeft"] = "[",
        ["BracketRight"] = "]",
        ["Semicolon"] = ";",
        ["Quote"] = "'",
        ["Backquote"] = "`",
        ["Backslash"] = "\\",
        ["Comma"] = ",",
        ["Period"] = ".",
        ["Slash"] = "/",
    };

    /// <summary>The name of key <paramref name="code"/> in the language of <paramref name="text"/>.</summary>
    public static string For(string code, Translations text)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        ArgumentNullException.ThrowIfNull(text);
        if (Named.TryGetValue(code, out var key))
        {
            return text[key];
        }

        if (Symbols.TryGetValue(code, out var symbol))
        {
            return symbol;
        }

        if (code.Length == 4 && code.StartsWith("Key", StringComparison.Ordinal) && char.IsAsciiLetterUpper(code[3]))
        {
            return code[3..];
        }

        if (code.Length == 6 && code.StartsWith("Digit", StringComparison.Ordinal) && char.IsAsciiDigit(code[5]))
        {
            return code[5..];
        }

        return code;
    }
}
