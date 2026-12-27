using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Platform.Keyboard;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4Companion.Bindings;

/// <summary>What the wheel does in one of its modes: one of the constants, or keys such as Application+Equal.</summary>
internal sealed record WheelMode(string Clockwise, string Counterclockwise, string Label = "")
{
    public const string ScrollOrZoom = "Scroll/Zoom";
    public const string ScrollUp = "Scroll Up";
    public const string ScrollDown = "Scroll Down";
    public const string None = "None";

    public bool IsEnabled => !IsNone(Clockwise) || !IsNone(Counterclockwise);

    public static bool IsNone(string? action)
        => string.IsNullOrWhiteSpace(action) || action.Trim().Equals(None, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Label;
}

/// <summary>The modes of the wheel, one for each segment of the ring light.</summary>
internal static class WheelModes
{
    private static IReadOnlyList<WheelMode> _modes = [];
    private static int _index;

    public static WheelMode? Current => _index < _modes.Count ? _modes[_index] : null;

    public static int Index => _index;

    /// <summary>How long the menu stays open after the last press of the button.</summary>
    public static TimeSpan MenuDuration { get; set; }

    public static void Configure(IReadOnlyList<WheelMode> modes)
    {
        _modes = modes;
        DisplaySettings.CloseMenu();
        if (Current is not { IsEnabled: true })
            Next();
    }

    /// <summary>
    /// Opens a menu with the modes on the displays above the wheel, one for each segment of the ring light.
    /// Selects the next mode if it is already open, or if it can't be shown.
    /// </summary>
    public static void PressButton()
    {
        var hasMenu = MenuDuration > TimeSpan.Zero && DisplaySettings.IsConnected;
        if (!hasMenu || DisplaySettings.IsMenuOpen)
        {
            Next();
            Log.Write(CompanionTool.Name, $"Wheel mode {Index + 1}: {Current}");
        }

        if (hasMenu)
        {
            DisplaySettings.ShowMenu(
                _modes.Select((m, i) => m.IsEnabled ? new DisplayContent(m.Label, i == _index) : new DisplayContent(string.Empty)).ToArray(),
                MenuDuration);
        }
    }

    /// <summary>Selects the next mode that isn't empty.</summary>
    public static void Next()
    {
        for (var i = 1; i <= _modes.Count; i++)
        {
            var index = (_index + i) % _modes.Count;
            if (!_modes[index].IsEnabled)
                continue;

            _index = index;
            DisplaySettings.RingLight = index;
            return;
        }
    }
}

[PluginName("Intuos4: Next Wheel Mode"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class NextWheelModeBinding : IStateBinding
{
    public void Press(TabletReference tablet, IDeviceReport report)
    {
        WheelModes.PressButton();
    }

    public void Release(TabletReference tablet, IDeviceReport report)
    {
    }

    public override string ToString() => "Next Wheel Mode";
}

[PluginName("Intuos4: Wheel Action"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class WheelActionBinding : IStateBinding
{
    internal const string Clockwise = "Clockwise";
    internal const string Counterclockwise = "Counterclockwise";
    private const int ScrollAmount = 120;

    // Applications in which the wheel zooms instead of scrolling, matched by the start of their name
    private static readonly string[] GraphicsApplications =
    [
        "Adobe Photoshop", "Adobe Illustrator", "Adobe InDesign", "Adobe Lightroom", "Adobe Fresco", "Affinity",
        "ArtRage", "Blender", "Clip Studio", "Corel", "Figma", "FireAlpaca", "GIMP", "Inkscape", "Krita",
        "MediBang", "Pixelmator", "Rebelle", "Sketch"
    ];

    [Resolved]
    public IVirtualKeyboard? Keyboard { get; set; }

    [Resolved]
    public IMouseScrollHandler? Pointer { get; set; }

    [Property("Direction"), DefaultPropertyValue(Clockwise), PropertyValidated(nameof(Directions)),
     ToolTip("Set this to the direction this binding is assigned to.")]
    public string Direction { get; set; } = Clockwise;

    public static IEnumerable<string> Directions => [Clockwise, Counterclockwise];

    internal Func<string?> GetFrontApplication { get; set; } = MacSystem.GetFrontApplication;

    public void Press(TabletReference tablet, IDeviceReport report)
    {
        if (WheelModes.Current is not { } mode)
            return;

        var clockwise = Direction != Counterclockwise;
        var action = (clockwise ? mode.Clockwise : mode.Counterclockwise)?.Trim();

        if (WheelMode.IsNone(action))
            return;

        if (Is(action, WheelMode.ScrollDown))
            Scroll(-ScrollAmount);
        else if (Is(action, WheelMode.ScrollUp))
            Scroll(ScrollAmount);
        else if (!Is(action, WheelMode.ScrollOrZoom))
            Send(action!);
        else if (IsGraphicsApplication(GetFrontApplication()))
            Send(clockwise ? "Application+Equal" : "Application+Minus");
        else
            Scroll(clockwise ? -ScrollAmount : ScrollAmount);
    }

    public void Release(TabletReference tablet, IDeviceReport report)
    {
    }

    internal static bool IsGraphicsApplication(string? name)
        => name != null && GraphicsApplications.Any(a => name.StartsWith(a, StringComparison.OrdinalIgnoreCase));

    private static bool Is(string? action, string name) => string.Equals(action, name, StringComparison.OrdinalIgnoreCase);

    private void Scroll(int amount)
    {
        Pointer?.ScrollVertically(amount);
        (Pointer as ISynchronousPointer)?.Flush();
    }

    private void Send(string shortcut)
    {
        if (Keyboard == null)
            return;

        var keys = KeyShortcut.Parse(shortcut)
            .Select(k => Keyboard.SupportedKeys.FirstOrDefault(s => s.Equals(k, StringComparison.OrdinalIgnoreCase)) ?? k)
            .ToArray();

        if (keys.FirstOrDefault(k => !Keyboard.SupportedKeys.Contains(k)) is { } unknown)
        {
            Log.Write(CompanionTool.Name, $"Unknown key '{unknown}' in wheel action '{shortcut}'.", LogLevel.Warning);
            return;
        }

        Keyboard.Press(keys);
        Keyboard.Release(keys.Reverse());
    }

    public override string ToString() => $"Wheel Action: {Direction}";
}
