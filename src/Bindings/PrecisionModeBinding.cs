using System.Numerics;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4BluetoothBridge.Bindings;

[PluginName("Intuos4: Precision Mode"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class PrecisionModeBinding : IStateBinding
{
    private ScreenMapping? _active;

    [Resolved]
    public IDriver? Driver { get; set; }

    [Resolved]
    public IVirtualScreen? Screen { get; set; }

    [SliderProperty("Speed", 5f, 100f, 25f), DefaultPropertyValue(25f), Unit("%"),
     ToolTip("Speed of the cursor while the button is held, compared to its normal speed.")]
    public float Speed { get; set; } = 25f;

    public void Press(TabletReference tablet, IDeviceReport report)
    {
        if (Screen?.Displays.FirstOrDefault() is not { } primary || ScreenMapping.Get(Driver, tablet) is not { } mapping)
            return;

        // macOS positions are relative to the primary display, OpenTabletDriver's to the top left one
        var (x, y) = MacSystem.GetCursorPosition();
        mapping.StartPrecision(new Vector2((float)x, (float)y) + primary.Position, Math.Clamp(Speed, 5f, 100f) / 100f);
        _active = mapping;
    }

    public void Release(TabletReference tablet, IDeviceReport report)
    {
        _active?.StopPrecision();
        _active = null;
    }

    public override string ToString() => $"Precision Mode: {Speed}%";
}
