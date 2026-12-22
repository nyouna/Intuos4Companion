using OpenTabletDriver;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Components;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Devices;

namespace Intuos4Companion;

[PluginName(Name), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class CompanionTool : ITool
{
    public const string Name = "Intuos4 Companion";
    // Name of the plugin up to version 1.2.0. The key is still the same, to take over from it.
    private const string PreviousName = "Intuos4BluetoothBridge";
    private const string ActiveHubKey = PreviousName + ".ActiveHub";

    // OpenTabletDriver recreates every tool each time settings are applied, which includes each
    // tablet detection. The hub has to outlive the tool: reconnecting it would trigger another
    // detection, and so on forever.
    private static BluetoothTabletHub? _hub;
    private static Timer? _timer;

    [Resolved]
    public IDriver? Driver { get; set; }

    private const string LabelToolTip =
        "Text shown on the display next to this button, counted from the top.\n" +
        "Long labels are split into two lines. Only updated over Bluetooth.";

    [Property("Button 1 Label"), ToolTip(LabelToolTip)]
    public string Label1 { get; set; } = string.Empty;

    [Property("Button 2 Label"), ToolTip(LabelToolTip)]
    public string Label2 { get; set; } = string.Empty;

    [Property("Button 3 Label"), ToolTip(LabelToolTip)]
    public string Label3 { get; set; } = string.Empty;

    [Property("Button 4 Label"), ToolTip(LabelToolTip)]
    public string Label4 { get; set; } = string.Empty;

    [Property("Button 5 Label"), ToolTip(LabelToolTip)]
    public string Label5 { get; set; } = string.Empty;

    [Property("Button 6 Label"), ToolTip(LabelToolTip)]
    public string Label6 { get; set; } = string.Empty;

    [Property("Button 7 Label"), ToolTip(LabelToolTip)]
    public string Label7 { get; set; } = string.Empty;

    [Property("Button 8 Label"), ToolTip(LabelToolTip)]
    public string Label8 { get; set; } = string.Empty;

    [SliderProperty("Display Brightness", 0f, 15f, 10f), DefaultPropertyValue(10f),
     ToolTip("Brightness of the button displays, from 0 to 15.")]
    public float DisplayBrightness { get; set; } = 10f;

    public bool Initialize()
    {
        DisplaySettings.Current = new DisplaySettings(
            [Label1 ?? "", Label2 ?? "", Label3 ?? "", Label4 ?? "", Label5 ?? "", Label6 ?? "", Label7 ?? "", Label8 ?? ""],
            (int)Math.Clamp(DisplayBrightness, 0f, 15f));

        if (_hub != null)
            return true;

        if (Driver is not Driver driver)
        {
            Log.Write(Name, "Unsupported OpenTabletDriver version.", LogLevel.Error);
            return false;
        }

        var hub = _hub = new BluetoothTabletHub(MacBluetoothEndpoint.Find);
        AppDomain.CurrentDomain.SetData(ActiveHubKey, hub);
        driver.CompositeDeviceHub.ConnectDeviceHub(hub);
        Log.Write(Name, "Waiting for a PTK-540WL over Bluetooth.");

        // The first check is delayed to let the settings that are currently being applied settle,
        // as finding the tablet starts another detection.
        _timer = new Timer(_ => Refresh(driver.CompositeDeviceHub, hub), null, 1000, 2000);

        return true;
    }

    public void Dispose()
    {
    }

    private static void Refresh(ICompositeDeviceHub root, BluetoothTabletHub hub)
    {
        // When the plugin is updated while OpenTabletDriver is running, the previous version stays
        // loaded. The latest one takes over, by removing the previous hub.
        if (AppDomain.CurrentDomain.GetData(ActiveHubKey) != hub)
        {
            _timer?.Dispose();
            return;
        }

        try
        {
            foreach (var previous in root.DeviceHubs.Where(h => h != hub && IsFromThisPlugin(h)).ToArray())
                root.DisconnectDeviceHub(previous);

            hub.Refresh();
        }
        catch (Exception ex) // would otherwise take down the whole daemon
        {
            Log.Exception(ex);
        }
    }

    private static bool IsFromThisPlugin(IDeviceHub hub)
        => hub.GetType().Assembly.GetName().Name is var name
            && (name == typeof(CompanionTool).Assembly.GetName().Name || name == PreviousName);
}
