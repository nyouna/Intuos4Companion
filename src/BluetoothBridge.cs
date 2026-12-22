using OpenTabletDriver;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.DependencyInjection;

namespace Intuos4BluetoothBridge;

[PluginName(Name), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class BluetoothBridge : ITool
{
    public const string Name = "Intuos4 Bluetooth Bridge";

    // OpenTabletDriver recreates every tool each time settings are applied, which includes each
    // tablet detection. The hub has to outlive the tool: reconnecting it would trigger another
    // detection, and so on forever.
    private static BridgeHub? _hub;
    private static Timer? _timer;

    [Resolved]
    public IDriver? Driver { get; set; }

    public bool Initialize()
    {
        if (_hub != null)
            return true;

        if (Driver is not Driver driver)
        {
            Log.Write(Name, "Unsupported OpenTabletDriver version.", LogLevel.Error);
            return false;
        }

        var hub = _hub = new BridgeHub(MacBluetoothEndpoint.Find);
        driver.CompositeDeviceHub.ConnectDeviceHub(hub);
        Log.Write(Name, "Waiting for a PTK-540WL over Bluetooth.");

        // The first check is delayed to let the settings that are currently being applied settle,
        // as finding the tablet starts another detection.
        _timer = new Timer(_ => Refresh(hub), null, 1000, 2000);

        return true;
    }

    public void Dispose()
    {
    }

    private static void Refresh(BridgeHub hub)
    {
        try
        {
            hub.Refresh();
        }
        catch (Exception ex) // would otherwise take down the whole daemon
        {
            Log.Exception(ex);
        }
    }
}
