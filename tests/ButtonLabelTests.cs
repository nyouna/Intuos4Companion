using Intuos4Companion.Bindings;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;
using Xunit;

namespace Intuos4Companion.Tests;

public class ButtonLabelTests
{
    [Theory]
    [InlineData("Application+Z", "Undo")]
    [InlineData("Shift+Application+Z", "Redo")]
    [InlineData("LeftApplication+LeftShift+Z", "Redo")]
    [InlineData("Shift", "Shift")]
    [InlineData("Application", "Command")]
    [InlineData("RightAlt", "Option")]
    [InlineData("Shift+Alt", "⌥⇧")]
    [InlineData("Space", "Pan")]
    [InlineData("LeftBracket", "Smaller Brush")]
    [InlineData("Control+Application+K", "⌃⌘K")]
    [InlineData("Application+D0", "⌘0")]
    [InlineData("Keypad7", "7")]
    [InlineData("B", "B")]
    [InlineData("F5", "F5")]
    [InlineData("Left", "←")]
    [InlineData("None", "")]
    [InlineData("", "")]
    public void Keys_AreNamed(string keys, string label) => Assert.Equal(label, ButtonLabels.FromKeys(keys));

    [Fact]
    public void Bindings_AreNamed()
    {
        Assert.Equal("", ButtonLabels.FromBinding(null));
        Assert.Equal("Undo", ButtonLabels.FromBinding(new MultiKeyBinding { Keys = "Application+Z" }));
        Assert.Equal("Scroll Down", ButtonLabels.FromBinding(new MouseScrollBinding { Direction = "Vertical", Amount = 120 }));
        Assert.Equal("Scroll Up", ButtonLabels.FromBinding(new MouseScrollBinding { Direction = "Vertical", Amount = 120, Invert = true }));
        Assert.Equal("Scroll Left", ButtonLabels.FromBinding(new MouseScrollBinding { Direction = "Horizontal", Amount = -120 }));
        Assert.Equal("Settings", ButtonLabels.FromBinding(new ShowSettingsBinding()));
        Assert.Equal("Precision Mode", ButtonLabels.FromBinding(new PrecisionModeBinding()));
        Assert.Equal("Display Toggle", ButtonLabels.FromBinding(new DisplayToggleBinding()));
        Assert.Equal("Something Else", ButtonLabels.FromBinding(new OtherPluginBinding()));
    }

    [Fact]
    public void EnteredLabel_ReplacesTheAutomaticOne()
    {
        Assert.Equal("Undo", ButtonLabels.Get("", "Undo"));
        Assert.Equal("Undo", ButtonLabels.Get(null, "Undo"));
        Assert.Equal("Oops", ButtonLabels.Get("Oops", "Undo"));
        Assert.Equal("", ButtonLabels.Get("-", "Undo"));
    }

    [Fact]
    public void Bindings_AreFoundInTheOutputMode()
    {
        var handler = new BindingHandler { AuxButtons = { [0] = new State { Binding = new MultiKeyBinding { Keys = "Shift" } }, [2] = null, [3] = new State() } };
        var bindings = ButtonLabels.GetBindings(new FakeMode { Elements = [handler] }, 4);
        Assert.Equal(["Shift", "", "", ""], bindings.Select(ButtonLabels.FromBinding));
        Assert.Equal(new object?[2], ButtonLabels.GetBindings(null, 2));
    }

    // Same shape as the types of OpenTabletDriver.Desktop
    private sealed class MultiKeyBinding { public string? Keys { get; set; } }

    private sealed class MouseScrollBinding
    {
        public string Direction { get; set; } = "";
        public int Amount { get; set; }
        public bool Invert { get; set; }
    }

    [PluginName("Something Else Binding")]
    private sealed class OtherPluginBinding;

    private sealed class State { public object? Binding { get; set; } }

    private sealed class BindingHandler : IPositionedPipelineElement<IDeviceReport>
    {
        public Dictionary<int, State?> AuxButtons { get; } = [];
        public PipelinePosition Position => PipelinePosition.None;
        public event Action<IDeviceReport>? Emit { add { } remove { } }
        public void Consume(IDeviceReport? value) { }
    }

    private sealed class FakeMode : AbsoluteOutputMode
    {
        public override IAbsolutePointer? Pointer { get; set; }
    }
}
