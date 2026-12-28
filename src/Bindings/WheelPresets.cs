namespace Intuos4Companion.Bindings;

/// <summary>The choices for each mode of the wheel, as shown in the settings.</summary>
internal static class WheelPresets
{
    public const string ScrollOrZoom = "Scroll, or zoom in graphics apps";
    public const string Layers = "Layers (Photoshop)";
    public const string BrushSize = "Brush size";
    public const string UndoRedo = "Undo and redo";
    public const string PhotoshopRotation = "Canvas rotation (Photoshop)";
    public const string Custom = "Custom keys";
    public const string Off = "Off";

    private static readonly (string Name, WheelMode Mode)[] Presets =
    [
        (ScrollOrZoom, new(WheelMode.ScrollOrZoom, WheelMode.ScrollOrZoom, "Scroll / Zoom")),
        ("Scroll", new(WheelMode.ScrollDown, WheelMode.ScrollUp, "Scroll")),
        ("Zoom", new("Application+Equal", "Application+Minus", "Zoom")),
        (BrushSize, new("RightBracket", "LeftBracket", "Brush Size")),
        ("Brush hardness (Photoshop)", new("Shift+RightBracket", "Shift+LeftBracket", "Brush Hardness")),
        (Layers, new("Alt+RightBracket", "Alt+LeftBracket", "Layers")),
        ("Canvas rotation (Krita)", new("D6", "D4", "Canvas Rotation")),
        (PhotoshopRotation, new("Alt+F13", "Alt+F14", "Canvas Rotation")), // 5° each, the keys used by Wacom's driver
        (UndoRedo, new("Shift+Application+Z", "Application+Z", "Undo / Redo")),
        ("Switch tabs", new("Control+Tab", "Control+Shift+Tab", "Switch Tabs")),
        ("Volume", new("VolumeUp", "VolumeDown", "Volume"))
    ];

    public static IEnumerable<string> Names => [.. Presets.Select(p => p.Name), Custom, Off];

    /// <param name="name">The name of the preset.</param>
    /// <param name="clockwise">Keys entered for this mode, used by <see cref="Custom"/> only.</param>
    /// <param name="counterclockwise">Keys entered for this mode, used by <see cref="Custom"/> only.</param>
    /// <param name="hasFunctionKeys">Whether F13 and F14 can be sent. The modes that need them are disabled otherwise.</param>
    public static WheelMode Get(string? name, string? clockwise, string? counterclockwise, bool hasFunctionKeys = true)
    {
        if (name == PhotoshopRotation && !hasFunctionKeys)
            name = Off;

        if (name == Custom)
            return new WheelMode(clockwise ?? string.Empty, counterclockwise ?? string.Empty, GetLabel(clockwise, counterclockwise));

        return Presets.FirstOrDefault(p => p.Name == name).Mode ?? new WheelMode(WheelMode.None, WheelMode.None, Off);
    }

    private static string GetLabel(string? clockwise, string? counterclockwise)
    {
        // Keys that do the same as a preset get its name, whichever direction they are assigned to: always
        // Undo / Redo, for example, and not Redo / Undo.
        var names = GetNames(clockwise, counterclockwise);
        var preset = Presets.FirstOrDefault(p => names.Length == 2 && names.ToHashSet().SetEquals(GetNames(p.Mode.Clockwise, p.Mode.Counterclockwise))).Mode;
        return preset?.Label ?? string.Join(" / ", names);
    }

    private static string[] GetNames(params string?[] actions)
        => actions.Where(a => !WheelMode.IsNone(a)).Select(a => ButtonLabels.FromKeys(string.Join('+', KeyShortcut.Parse(a)))).ToArray();
}
