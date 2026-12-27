using Intuos4Companion.Bindings;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Keyboard;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;
using Xunit;

namespace Intuos4Companion.Tests;

public class DefaultLayoutTests
{
    private readonly FakeKeyboard _keyboard = new();

    private BindingHandler Apply(Action<BindingHandler>? configure = null)
    {
        var handler = new BindingHandler();
        for (var i = 0; i < 8; i++)
            handler.AuxButtons[i] = null; // as left by OpenTabletDriver without actions
        configure?.Invoke(handler);
        new DefaultLayout(null, _keyboard, null).Apply(new FakeMode { Elements = [handler] });
        return handler;
    }

    private static string[] GetLabels(BindingHandler handler)
        => ButtonLabels.GetBindings(new FakeMode { Elements = [handler] }, 8).Select(ButtonLabels.FromBinding).ToArray();

    [Fact]
    public void WithoutActions_UsesDefaults()
    {
        var handler = Apply();
        Assert.Equal(["Settings", "Undo", "Precision Mode", "Display Toggle", "Shift", "Command", "Option", "Pan"], GetLabels(handler));

        ((IStateBinding)handler.AuxButtons[1]!.Binding!).Press(null!, null!);
        ((IStateBinding)handler.AuxButtons[1]!.Binding!).Release(null!, null!);
        Assert.Equal(["+Application+Z", "-Application-Z"], _keyboard.Log);

        var wheel = handler.Wheels[0];
        Assert.IsType<NextWheelModeBinding>(wheel.WheelButtons[0]!.Binding);
        Assert.Equal("Clockwise", Assert.IsType<WheelActionBinding>(wheel.ClockwiseRotation!.Binding).Direction);
        Assert.Equal("Counterclockwise", Assert.IsType<WheelActionBinding>(wheel.CounterClockwiseRotation!.Binding).Direction);
        Assert.Equal((30f, false), (wheel.ClockwiseRotation.ActivationThreshold, wheel.ClockwiseRotation.IsNegativeThreshold));
        Assert.Equal((30f, true), (wheel.CounterClockwiseRotation.ActivationThreshold, wheel.CounterClockwiseRotation.IsNegativeThreshold));
    }

    [Fact]
    public void WithOwnButton_OnlyTheWheelUsesDefaults()
    {
        var handler = Apply(h => h.AuxButtons[4] = new BindingState { Binding = new ShortcutBinding(null, "Application", "S") });
        Assert.Equal(["", "", "", "", "Save", "", "", ""], GetLabels(handler));
        Assert.NotNull(handler.Wheels[0].ClockwiseRotation!.Binding);
    }

    [Fact]
    public void WithOwnRotation_OnlyTheButtonsUseDefaults()
    {
        var own = new ShortcutBinding(null, "Up");
        var handler = Apply(h => h.Wheels[0].CounterClockwiseRotation!.Binding = own);
        Assert.Equal("Undo", GetLabels(handler)[1]);
        Assert.Same(own, handler.Wheels[0].CounterClockwiseRotation!.Binding);
        Assert.Null(handler.Wheels[0].ClockwiseRotation!.Binding);
        Assert.Empty(handler.Wheels[0].WheelButtons);
    }

    // Same shape as the types of OpenTabletDriver.Desktop
    public class BindingState { public IBinding? Binding { get; set; } }

    public sealed class DeltaThresholdBindingState : BindingState
    {
        public float ActivationThreshold { get; set; }
        public bool IsNegativeThreshold { get; set; }
    }

    public sealed class WheelBindings
    {
        public Dictionary<int, BindingState?> WheelButtons { get; } = [];
        public DeltaThresholdBindingState? ClockwiseRotation { get; set; } = new() { ActivationThreshold = 5 };
        public DeltaThresholdBindingState? CounterClockwiseRotation { get; set; } = new() { ActivationThreshold = 5, IsNegativeThreshold = true };
    }

    public sealed class BindingHandler : IPositionedPipelineElement<IDeviceReport>
    {
        public Dictionary<int, BindingState?> AuxButtons { get; set; } = [];
        public Dictionary<int, WheelBindings> Wheels { get; } = new() { [0] = new WheelBindings() };
        public PipelinePosition Position => PipelinePosition.PostTransform;
        public event Action<IDeviceReport>? Emit { add { } remove { } }
        public void Consume(IDeviceReport? value) { }
    }

    private sealed class FakeMode : AbsoluteOutputMode
    {
        public override IAbsolutePointer? Pointer { get; set; }
    }

    private sealed class FakeKeyboard : IVirtualKeyboard
    {
        public List<string> Log { get; } = [];
        public IEnumerable<string> SupportedKeys => [];
        public void Press(string key) => Log.Add("+" + key);
        public void Release(string key) => Log.Add("-" + key);
        public void Press(IEnumerable<string> keys) => Log.Add(string.Concat(keys.Select(k => "+" + k)));
        public void Release(IEnumerable<string> keys) => Log.Add(string.Concat(keys.Select(k => "-" + k)));
    }
}
