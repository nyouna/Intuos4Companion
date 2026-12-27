using System.Collections;
using System.Reflection;
using Intuos4Companion.Bindings;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Output;

namespace Intuos4Companion;

/// <summary>
/// Names the buttons of the tablet after the actions they are bound to.
/// </summary>
internal static class ButtonLabels
{
    private const string Blank = "-";

    // Common shortcuts, with modifiers in the order used by macOS
    private static readonly Dictionary<string, string> Shortcuts = new()
    {
        ["⌘Z"] = "Undo", ["⇧⌘Z"] = "Redo", ["⌘Y"] = "Redo",
        ["⌘C"] = "Copy", ["⌘X"] = "Cut", ["⌘V"] = "Paste", ["⌘A"] = "Select All",
        ["⌘S"] = "Save", ["⇧⌘S"] = "Save As", ["⌘N"] = "New", ["⌘O"] = "Open", ["⌘P"] = "Print",
        ["⌘W"] = "Close", ["⌘Q"] = "Quit", ["⌘F"] = "Find",
        ["⌘="] = "Zoom In", ["⌘+"] = "Zoom In", ["⌘-"] = "Zoom Out",
        ["⌘Tab"] = "Switch App", ["⌃Tab"] = "Next Tab", ["⌃⇧Tab"] = "Previous Tab",
        ["["] = "Smaller Brush", ["]"] = "Larger Brush",
        ["Space"] = "Pan"
    };

    private static readonly (string Key, string Symbol, string Name)[] Modifiers =
    [
        ("Control", "⌃", "Control"), ("Alt", "⌥", "Option"), ("Shift", "⇧", "Shift"), ("Application", "⌘", "Command")
    ];

    private static readonly Dictionary<string, string> KeyNames = new()
    {
        ["Minus"] = "-", ["Equal"] = "=", ["Plus"] = "+", ["Add"] = "+", ["KeypadEqual"] = "=", ["Multiply"] = "*",
        ["Divide"] = "/", ["Slash"] = "/", ["ForwardSlash"] = "/", ["Backslash"] = "\\", ["Decimal"] = ".", ["Period"] = ".",
        ["Comma"] = ",", ["Semicolon"] = ";", ["Quote"] = "'", ["Grave"] = "`", ["LeftBracket"] = "[", ["RightBracket"] = "]",
        ["Up"] = "↑", ["Down"] = "↓", ["Left"] = "←", ["Right"] = "→", ["PageUp"] = "Page Up", ["PageDown"] = "Page Down",
        ["Escape"] = "Esc", ["Backspace"] = "Delete", ["Delete"] = "Fwd Delete", ["CapsLock"] = "Caps Lock",
        ["VolumeUp"] = "Volume Up", ["VolumeDown"] = "Volume Down"
    };

    /// <summary>Uses the entered label if there is one, or the name of the action otherwise.</summary>
    public static string Get(string? entered, string automatic)
    {
        entered = entered?.Trim();
        return entered == Blank ? string.Empty : string.IsNullOrEmpty(entered) ? automatic : entered;
    }

    /// <summary>
    /// Finds what the buttons are bound to. The types involved are part of OpenTabletDriver.Desktop, which is
    /// not available as a package, so they are accessed through reflection.
    /// </summary>
    public static object?[] GetBindings(IOutputMode? mode, int count)
    {
        var bindings = new object?[count];
        var states = mode?.Elements?
            .Select(e => GetValue(e, "AuxButtons"))
            .OfType<IDictionary>()
            .FirstOrDefault();

        if (states != null)
        {
            for (var i = 0; i < count; i++)
                bindings[i] = states.Contains(i) && states[i] is { } state ? GetValue(state, "Binding") : null;
        }

        return bindings;
    }

    public static string FromBinding(object? binding)
    {
        if (binding == null)
            return string.Empty;

        string Text(string property) => GetValue(binding, property)?.ToString() ?? string.Empty;

        return binding.GetType().Name switch
        {
            "KeyBinding" => FromKeys(Text("Key")),
            "MultiKeyBinding" or nameof(ShortcutBinding) => FromKeys(Text("Keys")),
            "MouseBinding" => $"{Text("Button")} Click",
            "MouseScrollBinding" => FromScroll(binding),
            "PresetBinding" => Text("Preset"),
            "AdaptiveBinding" => $"Pen {Text("Binding")}",
            _ => FromName(binding.GetType())
        };
    }

    public static string FromKeys(string shortcut)
    {
        var keys = shortcut.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(k => k != "None")
            .ToList();

        var modifiers = Modifiers
            .Where(m => keys.RemoveAll(k => k == m.Key || k == "Left" + m.Key || k == "Right" + m.Key) > 0)
            .ToArray();

        if (keys.Count == 0 && modifiers.Length == 1)
            return modifiers[0].Name;

        var text = string.Concat(modifiers.Select(m => m.Symbol)) + string.Join(' ', keys.Select(GetKeyName));
        return Shortcuts.GetValueOrDefault(text, text);
    }

    private static string GetKeyName(string key)
    {
        if (KeyNames.TryGetValue(key, out var name))
            return name;
        if (key.StartsWith("Keypad", StringComparison.Ordinal))
            return key["Keypad".Length..];
        return key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1]) ? key[1..] : key;
    }

    private static string FromScroll(object binding)
    {
        var positive = GetValue(binding, "Amount") is int and > 0;
        var forward = positive != GetValue(binding, "Invert") is true;
        return GetValue(binding, "Direction")?.ToString() == "Horizontal"
            ? forward ? "Scroll Right" : "Scroll Left"
            : forward ? "Scroll Down" : "Scroll Up";
    }

    private static string FromName(Type type)
    {
        var name = type.GetCustomAttribute<PluginNameAttribute>()?.Name ?? type.Name;
        name = name[(name.IndexOf(": ", StringComparison.Ordinal) is var i and >= 0 ? i + 2 : 0)..];
        return name switch
        {
            "Show Settings" => "Settings",
            "Next Wheel Mode" => "Wheel Mode",
            _ => name.EndsWith(" Binding", StringComparison.Ordinal) ? name[..^" Binding".Length] : name
        };
    }

    private static object? GetValue(object target, string property) => target.GetType().GetProperty(property)?.GetValue(target);
}
