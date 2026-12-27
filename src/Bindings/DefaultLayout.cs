using System.Collections;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Platform.Keyboard;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4Companion.Bindings;

/// <summary>Holds a keyboard shortcut while the button is pressed. Only used by the default layout.</summary>
internal sealed class ShortcutBinding(IVirtualKeyboard? keyboard, params string[] keys) : IStateBinding
{
    public string Keys => string.Join('+', keys);

    public void Press(TabletReference tablet, IDeviceReport report) => keyboard?.Press(keys);

    public void Release(TabletReference tablet, IDeviceReport report) => keyboard?.Release(keys);

    public override string ToString() => Keys;
}

/// <summary>
/// Actions for the buttons and the wheel, close to the defaults of Wacom's driver. They are added to the running
/// output mode only, the settings of OpenTabletDriver are not changed. The types involved are part of
/// OpenTabletDriver.Desktop, which is not available as a package, so they are accessed through reflection.
/// </summary>
internal sealed class DefaultLayout(IDriver? driver, IVirtualKeyboard? keyboard, IVirtualScreen? screen)
{
    private const float WheelThreshold = 30f;

    /// <summary>
    /// Sets the buttons if none of them has an action, and the wheel if neither its button nor its rotations have one.
    /// </summary>
    public void Apply(IOutputMode mode)
    {
        var handler = mode.Elements?.FirstOrDefault(e => Get(e, "AuxButtons") is IDictionary);
        if (handler == null)
            return;

        if (Get(handler, "AuxButtons") is IDictionary buttons && IsEmpty(buttons))
            SetButtons(handler, "AuxButtons", buttons, GetButtons());

        if (Get(handler, "Wheels") is IDictionary wheels && wheels.Contains(0) && wheels[0] is { } wheel
            && Get(wheel, "WheelButtons") is IDictionary wheelButtons && IsEmpty(wheelButtons)
            && GetBinding(Get(wheel, "ClockwiseRotation")) == null && GetBinding(Get(wheel, "CounterClockwiseRotation")) == null)
        {
            var pointer = (mode as AbsoluteOutputMode)?.Pointer as IMouseScrollHandler
                          ?? (mode as RelativeOutputMode)?.Pointer as IMouseScrollHandler;

            Fill(wheelButtons, [new NextWheelModeBinding()]);
            SetRotation(wheel, "ClockwiseRotation", WheelActionBinding.Clockwise, false, pointer);
            SetRotation(wheel, "CounterClockwiseRotation", WheelActionBinding.Counterclockwise, true, pointer);
        }
    }

    private IBinding[] GetButtons() =>
    [
        new ShowSettingsBinding(),
        new ShortcutBinding(keyboard, "Application", "Z"),
        new PrecisionModeBinding { Driver = driver, Screen = screen },
        new DisplayToggleBinding { Driver = driver, Screen = screen },
        new ShortcutBinding(keyboard, "Shift"),
        new ShortcutBinding(keyboard, "Application"),
        new ShortcutBinding(keyboard, "Alt"),
        new ShortcutBinding(keyboard, "Space")
    ];

    private void SetRotation(object wheel, string property, string direction, bool negative, IMouseScrollHandler? pointer)
    {
        var state = Activator.CreateInstance(wheel.GetType().GetProperty(property)!.PropertyType)!;
        Set(state, "ActivationThreshold", WheelThreshold);
        Set(state, "IsNegativeThreshold", negative);
        Set(state, "Binding", new WheelActionBinding { Keyboard = keyboard, Pointer = pointer, Direction = direction });
        Set(wheel, property, state);
    }

    // The tablet may be in use, so replace the dictionary instead of changing it
    private static void SetButtons(object target, string property, IDictionary current, IBinding[] bindings)
    {
        var buttons = (IDictionary)Activator.CreateInstance(current.GetType())!;
        Fill(buttons, bindings);
        Set(target, property, buttons);
    }

    private static void Fill(IDictionary buttons, IBinding[] bindings)
    {
        var stateType = buttons.GetType().GetGenericArguments()[1];
        for (var i = 0; i < bindings.Length; i++)
        {
            var state = Activator.CreateInstance(stateType)!;
            Set(state, "Binding", bindings[i]);
            buttons[i] = state;
        }
    }

    private static bool IsEmpty(IDictionary states) => states.Values.Cast<object?>().All(s => GetBinding(s) == null);

    private static object? GetBinding(object? state) => state == null ? null : Get(state, "Binding");

    private static object? Get(object target, string property) => target.GetType().GetProperty(property)?.GetValue(target);

    private static void Set(object target, string property, object value) => target.GetType().GetProperty(property)!.SetValue(target, value);
}
