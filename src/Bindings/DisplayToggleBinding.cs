using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4Companion.Bindings;

[PluginName("Intuos4: Display Toggle"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class DisplayToggleBinding : IStateBinding
{
    [Resolved]
    public IDriver? Driver { get; set; }

    [Resolved]
    public IVirtualScreen? Screen { get; set; }

    public void Press(TabletReference tablet, IDeviceReport report)
    {
        if (Screen != null)
            ScreenMapping.Get(Driver, tablet)?.NextDisplay(ScreenMapping.GetDisplays(Screen));
    }

    public void Release(TabletReference tablet, IDeviceReport report)
    {
    }

    public override string ToString() => "Display Toggle";
}
