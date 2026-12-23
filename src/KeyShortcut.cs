namespace Intuos4Companion;

/// <summary>
/// Reads keyboard shortcuts as people write them, such as ⇧⌘Z, Cmd+Shift+Z or "shift cmd z".
/// </summary>
internal static class KeyShortcut
{
    private static readonly Dictionary<char, string> Symbols = new()
    {
        ['⌘'] = "Application", ['⌥'] = "Alt", ['⇧'] = "Shift", ['⌃'] = "Control",
        ['↑'] = "Up", ['↓'] = "Down", ['←'] = "Left", ['→'] = "Right", ['⇥'] = "Tab", ['↩'] = "Enter", ['⌫'] = "Backspace", ['⎋'] = "Escape",
        ['-'] = "Minus", ['='] = "Equal", ['['] = "LeftBracket", [']'] = "RightBracket", [','] = "Comma", ['.'] = "Period",
        ['/'] = "Slash", ['\\'] = "Backslash", [';'] = "Semicolon", ['\''] = "Quote", ['`'] = "Grave"
    };

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Cmd"] = "Application", ["Command"] = "Application", ["Opt"] = "Alt", ["Option"] = "Alt", ["Ctrl"] = "Control",
        ["Application"] = "Application", ["Alt"] = "Alt", ["Shift"] = "Shift", ["Control"] = "Control",
        ["Space"] = "Space", ["Tab"] = "Tab", ["Escape"] = "Escape", ["Enter"] = "Enter", ["Esc"] = "Escape", ["Return"] = "Enter", ["PgUp"] = "PageUp", ["PgDn"] = "PageDown",
        ["Backspace"] = "Backspace", ["Delete"] = "Delete", ["Home"] = "Home", ["End"] = "End", ["PageUp"] = "PageUp", ["PageDown"] = "PageDown",
        ["Up"] = "Up", ["Down"] = "Down", ["Left"] = "Left", ["Right"] = "Right", ["Slash"] = "Slash", ["Plus"] = "Plus",
        ["VolumeUp"] = "VolumeUp", ["VolumeDown"] = "VolumeDown", ["Mute"] = "Mute"
    };

    /// <summary>Returns the keys by the names used by OpenTabletDriver. Unknown ones are returned as they are.</summary>
    public static string[] Parse(string? text)
    {
        var keys = new List<string>();
        var word = string.Empty;

        void EndWord()
        {
            if (word.Length > 0)
                keys.Add(Names.GetValueOrDefault(word) ?? (word.Length == 1 ? GetCharacter(word[0]) : word));
            word = string.Empty;
        }

        text = text?.Trim() ?? string.Empty;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (Symbols.TryGetValue(c, out var name))
            {
                EndWord();
                keys.Add(name);
            }
            else if (c == '+' && i == text.Length - 1 && (i == 0 || word.Length == 0))
            {
                keys.Add("Plus"); // the key itself, as in ⌘+ or Cmd++
            }
            else if (c == '+' || char.IsWhiteSpace(c))
            {
                EndWord();
            }
            else
            {
                word += c;
            }
        }

        EndWord();
        return keys.ToArray();
    }

    private static string GetCharacter(char c) => char.IsAsciiDigit(c) ? $"D{c}" : char.ToUpperInvariant(c).ToString();
}
