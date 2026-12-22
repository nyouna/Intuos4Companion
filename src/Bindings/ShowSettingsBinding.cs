using System.Diagnostics;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4BluetoothBridge.Bindings;

[PluginName("Intuos4: Show Settings"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class ShowSettingsBinding : IStateBinding
{
    public void Press(TabletReference tablet, IDeviceReport report)
    {
        try
        {
            using var process = Process.Start("/usr/bin/open", ["-b", "net.opentabletdriver"]);
        }
        catch (Exception ex)
        {
            Log.Exception(ex);
        }
    }

    public void Release(TabletReference tablet, IDeviceReport report)
    {
    }

    public override string ToString() => "Show Settings";
}
