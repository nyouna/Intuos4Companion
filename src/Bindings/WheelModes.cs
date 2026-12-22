using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Platform.Keyboard;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4BluetoothBridge.Bindings;

internal enum WheelMode
{
    ScrollOrZoom,
    Layers,
    BrushSize
}

[PluginName("Intuos4: Next Wheel Mode"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class NextWheelModeBinding : IStateBinding
{
    internal static WheelMode Current { get; private set; }

    public void Press(TabletReference tablet, IDeviceReport report)
    {
        Current = (WheelMode)(((int)Current + 1) % Enum.GetValues<WheelMode>().Length);
        DisplaySettings.RingLight = (int)Current;
        Log.Write(BluetoothBridge.Name, $"Wheel mode: {Current}");
    }

    public void Release(TabletReference tablet, IDeviceReport report)
    {
    }

    public override string ToString() => "Next Wheel Mode";
}

[PluginName("Intuos4: Wheel Action"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class WheelActionBinding : IStateBinding
{
    private const string Clockwise = "Clockwise";
    private const string Counterclockwise = "Counterclockwise";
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
        var clockwise = Direction != Counterclockwise;

        switch (NextWheelModeBinding.Current)
        {
            case WheelMode.ScrollOrZoom when IsGraphicsApplication(GetFrontApplication()):
                Send("Application", clockwise ? "Equal" : "Minus");
                break;
            case WheelMode.ScrollOrZoom:
                Pointer?.ScrollVertically(clockwise ? -ScrollAmount : ScrollAmount);
                (Pointer as ISynchronousPointer)?.Flush();
                break;
            case WheelMode.Layers:
                Send("Alt", clockwise ? "RightBracket" : "LeftBracket");
                break;
            case WheelMode.BrushSize:
                Send(clockwise ? "RightBracket" : "LeftBracket");
                break;
        }
    }

    public void Release(TabletReference tablet, IDeviceReport report)
    {
    }

    internal static bool IsGraphicsApplication(string? name)
        => name != null && GraphicsApplications.Any(a => name.StartsWith(a, StringComparison.OrdinalIgnoreCase));

    private void Send(params string[] keys)
    {
        Keyboard?.Press(keys);
        Keyboard?.Release(keys.Reverse());
    }

    public override string ToString() => $"Wheel Action: {Direction}";
}
