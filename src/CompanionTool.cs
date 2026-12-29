using Intuos4Companion.Bindings;
using OpenTabletDriver;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Components;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Devices;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Platform.Keyboard;

namespace Intuos4Companion;

[PluginName(Name), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class CompanionTool : ITool
{
    public const string Name = "Intuos4 Companion";
    // Name of the plugin up to version 1.2.0. The key is still the same, to take over from it.
    private const string PreviousName = "Intuos4BluetoothBridge";
    private const string TabletName = "Wacom PTK-540WL";
    private const string ActiveHubKey = PreviousName + ".ActiveHub";

    // OpenTabletDriver recreates every tool each time settings are applied, which includes each
    // tablet detection. The hub has to outlive the tool: reconnecting it would trigger another
    // detection, and so on forever.
    private static BluetoothTabletHub? _hub;
    private static Timer? _timer;
    private static bool _hasWarnedAboutFunctionKeys;

    [Resolved]
    public IDriver? Driver { get; set; }

    [Resolved]
    public IVirtualKeyboard? Keyboard { get; set; }

    [Resolved]
    public IVirtualScreen? Screen { get; set; }

    private const string WheelToolTip =
        "What turning the wheel does while this segment of the ring light is on.\n" +
        "Press the center button to show the modes, and again to select the next one. Those set to Off are skipped.\n" +
        WheelPresets.PhotoshopRotation + " needs a version of OpenTabletDriver that supports F13 and F14, see the README.";

    internal const string FunctionKeysWarning =
        "'" + WheelPresets.PhotoshopRotation + "' is disabled, because this version of OpenTabletDriver can't send F13 and F14. " +
        "Install a version that supports them, such as 0.6.8.1.2: https://github.com/yonote-org/Intuos4Companion#canvas-rotation-in-photoshop";

    private const string KeysPlaceholder = "Only for " + WheelPresets.Custom + ", e.g. ⌘Z or Cmd+Z";

    private const string KeysToolTip =
        "Only used if the wheel mode above is set to " + WheelPresets.Custom + ".\n" +
        "Enter a shortcut such as ⌘Z, Cmd+Z or shift cmd z. Also accepts the key names of Multi-Key Binding.";

    public static IEnumerable<string> WheelModeNames => WheelPresets.Names;

    [Property("Wheel Mode 1"), DefaultPropertyValue(WheelPresets.ScrollOrZoom), PropertyValidated(nameof(WheelModeNames)), ToolTip(WheelToolTip)]
    public string Wheel1 { get; set; } = WheelPresets.ScrollOrZoom;

    [Property("↳ Mode 1 Clockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel1Clockwise { get; set; } = string.Empty;

    [Property("↳ Mode 1 Counterclockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel1Counterclockwise { get; set; } = string.Empty;

    [Property("Wheel Mode 2"), DefaultPropertyValue(WheelPresets.Layers), PropertyValidated(nameof(WheelModeNames)), ToolTip(WheelToolTip)]
    public string Wheel2 { get; set; } = WheelPresets.Layers;

    [Property("↳ Mode 2 Clockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel2Clockwise { get; set; } = string.Empty;

    [Property("↳ Mode 2 Counterclockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel2Counterclockwise { get; set; } = string.Empty;

    [Property("Wheel Mode 3"), DefaultPropertyValue(WheelPresets.BrushSize), PropertyValidated(nameof(WheelModeNames)), ToolTip(WheelToolTip)]
    public string Wheel3 { get; set; } = WheelPresets.BrushSize;

    [Property("↳ Mode 3 Clockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel3Clockwise { get; set; } = string.Empty;

    [Property("↳ Mode 3 Counterclockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel3Counterclockwise { get; set; } = string.Empty;

    [Property("Wheel Mode 4"), DefaultPropertyValue(WheelPresets.UndoRedo), PropertyValidated(nameof(WheelModeNames)), ToolTip(WheelToolTip)]
    public string Wheel4 { get; set; } = WheelPresets.UndoRedo;

    [Property("↳ Mode 4 Clockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel4Clockwise { get; set; } = string.Empty;

    [Property("↳ Mode 4 Counterclockwise"), PropertyUnvalidatedStringPlaceholder(KeysPlaceholder), ToolTip(KeysToolTip)]
    public string Wheel4Counterclockwise { get; set; } = string.Empty;

    [SliderProperty("Show Wheel Modes For", 0f, 60f, 3f), DefaultPropertyValue(3f), Unit("seconds"),
     ToolTip("Pressing the center button shows the wheel modes on the displays above it, for this long.\n" +
             "Press it again during this time to select the next mode.\n" +
             "Set this to 0 to switch modes directly, without showing them.")]
    public float ShowWheelMode { get; set; } = 3f;

    [SliderProperty("Display Brightness", 0f, 15f, 10f), DefaultPropertyValue(10f),
     ToolTip("Brightness of the button displays, from 0 to 15.")]
    public float DisplayBrightness { get; set; } = 10f;

    [BooleanProperty("Default Layout", "Use the default layout if no action is set"), DefaultPropertyValue(true),
     ToolTip("Used for the buttons if none of them has an action in Auxiliary Settings, and for the wheel if it has none\n" +
             "in Wheel 1 Bindings. As soon as you set one there, only your own are used.\n" +
             "Buttons: Settings, Undo, Precision Mode, Display Toggle, Shift, Command, Option, Pan.")]
    public bool UseDefaultLayout { get; set; } = true;

    public bool Initialize()
    {
        Log.Debug(Name, "Displays: " + string.Join(", ", MacSystem.GetDisplays().Select(d => $"{d.Width}x{d.Height} at {d.X},{d.Y}")));

        // Settings are applied to the output mode before the tools, so its bindings are already up to date.
        // Keep the current labels while the tablet is not connected.
        var mode = (Driver as Driver)?.InputDevices.FirstOrDefault(t => t.Properties.Name == TabletName)?.OutputMode;
        if (mode != null)
        {
            if (UseDefaultLayout)
                ApplyDefaultLayout(mode);

            ScreenEdges.AddTo(mode, Screen);

            DisplaySettings.Configure(
                ButtonLabels.GetBindings(mode, DisplaySettings.Count).Select(ButtonLabels.FromBinding).ToArray(),
                (int)Math.Clamp(DisplayBrightness, 0f, 15f));
        }

        WheelModes.MenuDuration = TimeSpan.FromSeconds(Math.Clamp(ShowWheelMode, 0f, 60f));
        var hasFunctionKeys = FunctionKeys.AreSupported(Keyboard);
        WarnAboutFunctionKeys(hasFunctionKeys);
        WheelModes.Configure(
        [
            WheelPresets.Get(Wheel1, Wheel1Clockwise, Wheel1Counterclockwise, hasFunctionKeys),
            WheelPresets.Get(Wheel2, Wheel2Clockwise, Wheel2Counterclockwise, hasFunctionKeys),
            WheelPresets.Get(Wheel3, Wheel3Clockwise, Wheel3Counterclockwise, hasFunctionKeys),
            WheelPresets.Get(Wheel4, Wheel4Clockwise, Wheel4Counterclockwise, hasFunctionKeys)
        ]);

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

    /// <summary>Warns once when the mode is selected, not each time the settings are applied or the tablet is detected.</summary>
    private void WarnAboutFunctionKeys(bool hasFunctionKeys)
    {
        var isMissing = !hasFunctionKeys && new[] { Wheel1, Wheel2, Wheel3, Wheel4 }.Contains(WheelPresets.PhotoshopRotation);
        if (isMissing && !_hasWarnedAboutFunctionKeys)
            Log.WriteNotify(Name, FunctionKeysWarning, LogLevel.Warning);

        _hasWarnedAboutFunctionKeys = isMissing;
    }

    private void ApplyDefaultLayout(IOutputMode mode)
    {
        try
        {
            new DefaultLayout(Driver, Keyboard, Screen).Apply(mode);
        }
        catch (Exception ex) // relies on internals of OpenTabletDriver, which may change
        {
            Log.Write(Name, $"Unable to use the default layout: {ex.Message}", LogLevel.Warning);
        }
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
