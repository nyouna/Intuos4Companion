using System.Numerics;
using Intuos4Companion.Bindings;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Platform.Keyboard;
using OpenTabletDriver.Plugin.Platform.Pointer;
using Xunit;

namespace Intuos4Companion.Tests;

public class BindingTests
{
    private static readonly Area First = new(1920, 1080, new Vector2(960, 540));
    private static readonly Area Second = new(1512, 982, new Vector2(2676, 913));

    private static string Describe(Area? a) => $"{a!.Width}x{a.Height}@{a.Position.X},{a.Position.Y}";

    private static string[] Toggle(Area configured, int count, params Area[] displays)
    {
        var mode = new FakeMode { Output = configured };
        return Enumerable.Range(0, count).Select(_ =>
        {
            ScreenMapping.Get(mode).NextDisplay(displays);
            return Describe(mode.Output);
        }).ToArray();
    }

    [Fact]
    public void DisplayToggle_CyclesThroughAllAndEachDisplay()
    {
        const string all = "3432x1404@1716,702", first = "1920x1080@960,540", second = "1512x982@2676,913";
        Assert.Equal([first, second, all, first], Toggle(new Area(3432, 1404, new Vector2(1716, 702)), 4, First, Second));

        // Continues from the configured one
        Assert.Equal([second, all, first], Toggle(new Area(1920, 1080, new Vector2(960, 540)), 3, First, Second));

        // Includes a custom area
        Assert.Equal([all, first, second, "800x600@400,300", all], Toggle(new Area(800, 600, new Vector2(400, 300)), 5, First, Second));

        // Nothing to switch to
        Assert.Equal([first, first], Toggle(new Area(1920, 1080, new Vector2(960, 540)), 2, First));
    }

    [Fact]
    public void DisplayToggle_FollowsDisplaysConnectedLater()
    {
        // OpenTabletDriver was started with the laptop display only
        var mode = new FakeMode { Output = new Area(1512, 982, new Vector2(756, 491)) };
        var mapping = ScreenMapping.Get(mode);
        mapping.NextDisplay([new Area(1512, 982, new Vector2(756, 491))]);
        Assert.Equal("1512x982@756,491", Describe(mode.Output));

        mode.Output = new Area(3432, 1404, new Vector2(1716, 702));
        mapping.NextDisplay([First, Second]);
        Assert.Equal("1920x1080@960,540", Describe(mode.Output));
        mapping.NextDisplay([First, Second]);
        Assert.Equal("1512x982@2676,913", Describe(mode.Output));
    }

    [Fact]
    public void PrecisionMode_KeepsCursorInPlaceAndRestores()
    {
        var mode = new FakeMode { Output = new Area(2000, 1000, new Vector2(1000, 500)) };
        var mapping = ScreenMapping.Get(mode);

        // The pen is at 75% / 20% of the tablet
        Vector2 CursorAt(float x, float y) => mode.Output!.Position + new Vector2((x - 0.5f) * mode.Output.Width, (y - 0.5f) * mode.Output.Height);
        var cursor = CursorAt(0.75f, 0.2f);

        mapping.StartPrecision(cursor, 0.25f);
        Assert.Equal(cursor, CursorAt(0.75f, 0.2f));
        Assert.Equal(500, mode.Output!.Width);

        mapping.NextDisplay([First, Second]); // ignored while active
        Assert.Equal(500, mode.Output!.Width);

        mapping.StopPrecision();
        Assert.Equal("2000x1000@1000,500", Describe(mode.Output));
    }

    [Fact]
    public void Wheel_FollowsTheSelectedMode()
    {
        var input = new FakeInput();
        var app = "Safari";
        WheelActionBinding Create(string direction) => new() { Keyboard = input, Pointer = input, Direction = direction, GetFrontApplication = () => app };
        var clockwise = Create("Clockwise");
        var counterclockwise = Create("Counterclockwise");
        var next = new NextWheelModeBinding();

        string[] Turn()
        {
            input.Log.Clear();
            clockwise.Press(null!, null!);
            counterclockwise.Press(null!, null!);
            return input.Log.ToArray();
        }

        // Uses the default settings
        new CompanionTool().Initialize();
        while (WheelModes.Index != 0)
            WheelModes.Next();
        Assert.Equal(["scroll -120", "scroll 120"], Turn());
        app = "Adobe Photoshop 2026";
        Assert.Equal(["+Application+Equal", "-Equal-Application", "+Application+Minus", "-Minus-Application"], Turn());
        next.Press(null!, null!);
        Assert.Equal(["+Alt+RightBracket", "-RightBracket-Alt", "+Alt+LeftBracket", "-LeftBracket-Alt"], Turn());
        next.Press(null!, null!);
        Assert.Equal(["+RightBracket", "-RightBracket", "+LeftBracket", "-LeftBracket"], Turn());
        Assert.Equal(2, DisplaySettings.RingLight);
        next.Press(null!, null!);
        Assert.Equal(["+Shift+Application+Z", "-Z-Application-Shift", "+Application+Z", "-Z-Application"], Turn());
        Assert.Equal(3, DisplaySettings.RingLight);
        next.Press(null!, null!);
        Assert.Equal(0, WheelModes.Index);
        Assert.Equal(0, DisplaySettings.RingLight);

        // Custom modes: the first is disabled while selected, the fourth is enabled
        WheelModes.Configure([new("None", ""), new("scroll up", "Scroll Down"), new("", "none"), new("cmd equal", "Nonsense+Minus")]);
        Assert.Equal(1, WheelModes.Index);
        Assert.Equal(["scroll 120", "scroll -120"], Turn());
        next.Press(null!, null!);
        Assert.Equal(3, DisplaySettings.RingLight);
        Assert.Equal(["+Application+Equal", "-Equal-Application"], Turn()); // unknown keys are ignored
        next.Press(null!, null!);
        Assert.Equal(1, WheelModes.Index);

        WheelModes.Configure([]);
        Assert.Empty(Turn());
        DisplaySettings.RingLight = 0;
    }

    [Fact]
    public void WheelPresets_AreValidChoicesWithSupportedKeys()
    {
        // Names used by the macOS keyboard of OpenTabletDriver
        string[] keys = ["Application", "Alt", "Control", "Shift", "Equal", "Minus", "LeftBracket", "RightBracket", "D4", "D6", "F13", "F14", "Tab", "Z", "VolumeUp", "VolumeDown"];
        string[] special = [WheelMode.ScrollOrZoom, WheelMode.ScrollUp, WheelMode.ScrollDown];
        var tool = new CompanionTool();
        Assert.All([tool.Wheel1, tool.Wheel2, tool.Wheel3, tool.Wheel4], name => Assert.Contains(name, CompanionTool.WheelModeNames));

        foreach (var name in CompanionTool.WheelModeNames.Except([WheelPresets.Custom, WheelPresets.Off]))
        {
            var mode = WheelPresets.Get(name, "Ignored", "Ignored");
            foreach (var action in new[] { mode.Clockwise, mode.Counterclockwise }.Except(special))
                Assert.All(action.Split('+'), key => Assert.Contains(key, keys));
        }

        Assert.False(WheelPresets.Get(WheelPresets.Off, "Ignored", "Ignored").IsEnabled);
        Assert.False(WheelPresets.Get(null, "Ignored", "Ignored").IsEnabled);
        Assert.False(WheelPresets.Get(WheelPresets.Custom, "", null).IsEnabled);
    }

    [Fact]
    public void PhotoshopRotation_NeedsFunctionKeys()
    {
        var input = new FakeInput();
        Assert.False(FunctionKeys.AreSupported(input));
        Assert.False(FunctionKeys.AreSupported(null)); // OpenTabletDriver.Desktop is not loaded in the tests
        Assert.False(WheelPresets.Get(WheelPresets.PhotoshopRotation, null, null, false).IsEnabled);
        Assert.True(WheelPresets.Get("Canvas rotation (Krita)", null, null, false).IsEnabled);

        var warnings = new List<string>();
        void OnOutput(object? sender, OpenTabletDriver.Plugin.Logging.LogMessage message)
        {
            if (message.Message == CompanionTool.FunctionKeysWarning && message.Notification)
                warnings.Add(message.Message);
        }

        Log.Output += OnOutput;
        try
        {
            void Apply(string mode) => new CompanionTool { Wheel1 = mode, Wheel2 = "Volume", Wheel3 = WheelPresets.Off, Wheel4 = WheelPresets.Off, Keyboard = input }.Initialize();

            // Disabled with a single warning, however often the settings are applied
            Apply(WheelPresets.PhotoshopRotation);
            Apply(WheelPresets.PhotoshopRotation);
            Assert.Single(warnings);
            Assert.Equal("Volume", WheelModes.Current!.Label);
            WheelModes.Next();
            Assert.Equal("Volume", WheelModes.Current!.Label);

            // Warns again when it is selected again
            Apply("Zoom");
            Apply(WheelPresets.PhotoshopRotation);
            Assert.Equal(2, warnings.Count);

            // Works if OpenTabletDriver has the keys
            input.ExtraKeys = ["F13", "F14"];
            Assert.True(FunctionKeys.AreSupported(input));
            Apply(WheelPresets.PhotoshopRotation);
            Assert.Equal(2, warnings.Count);
            while (WheelModes.Index != 0)
                WheelModes.Next();
            Assert.Equal("Canvas Rotation", WheelModes.Current!.Label);
            foreach (var direction in WheelActionBinding.Directions)
                new WheelActionBinding { Keyboard = input, Pointer = input, Direction = direction }.Press(null!, null!);
            Assert.Equal(["+Alt+F13", "-F13-Alt", "+Alt+F14", "-F14-Alt"], input.Log);
        }
        finally
        {
            Log.Output -= OnOutput;
            WheelModes.Configure([]);
            DisplaySettings.RingLight = 0;
            new CompanionTool().Initialize();
            while (WheelModes.Index != 0)
                WheelModes.Next();
        }
    }

    [Theory]
    [InlineData("⌘Z", "Application+Z")]
    [InlineData("⇧⌘z", "Shift+Application+Z")]
    [InlineData("Cmd+Shift+Z", "Application+Shift+Z")]
    [InlineData("shift cmd z", "Shift+Application+Z")]
    [InlineData("Application + RightBracket", "Application+RightBracket")]
    [InlineData("⌥]", "Alt+RightBracket")]
    [InlineData("cmd+=", "Application+Equal")]
    [InlineData("cmd -", "Application+Minus")]
    [InlineData("⌘+", "Application+Plus")]
    [InlineData("Cmd++", "Application+Plus")]
    [InlineData("+", "Plus")]
    [InlineData("ctrl+opt+5", "Control+Alt+D5")]
    [InlineData("F5", "F5")]
    [InlineData("⌃←", "Control+Left")]
    [InlineData("esc", "Escape")]
    [InlineData("delete", "Delete")]
    [InlineData("backspace", "Backspace")]
    [InlineData("cmd backspace", "Application+Backspace")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Shortcuts_CanBeWrittenNaturally(string? text, string keys) => Assert.Equal(keys, string.Join('+', KeyShortcut.Parse(text)));

    [Theory]
    [InlineData("Cmd+Shift+Z", "Cmd+Z", "Undo / Redo")]
    [InlineData("⌘Z", "⇧⌘Z", "Undo / Redo")]
    [InlineData("cmd =", "cmd -", "Zoom")]
    [InlineData("[", "]", "Brush Size")]
    [InlineData("cmd c", "cmd v", "Copy / Paste")]
    [InlineData("cmd z", "", "Undo")]
    [InlineData("cmd z", "cmd z", "Undo / Undo")]
    public void CustomKeys_AreNamedLikeTheMatchingPreset(string clockwise, string counterclockwise, string label)
        => Assert.Equal(label, WheelPresets.Get(WheelPresets.Custom, clockwise, counterclockwise).Label);

    [Fact]
    public void Wheel_HasDifferentCustomKeysInEachMode()
    {
        new CompanionTool
        {
            Wheel1 = WheelPresets.Custom, Wheel1Clockwise = "Shift+Application+Z", Wheel1Counterclockwise = "Application+Z",
            Wheel2 = WheelPresets.Custom, Wheel2Clockwise = "Up", Wheel2Counterclockwise = "",
            Wheel3 = WheelPresets.Off, Wheel3Clockwise = "Ignored",
            Wheel4 = "Volume", Wheel4Clockwise = "Ignored"
        }.Initialize();

        while (WheelModes.Index != 0)
            WheelModes.Next();
        Assert.Equal(new WheelMode("Shift+Application+Z", "Application+Z", "Undo / Redo"), WheelModes.Current);
        WheelModes.Next();
        Assert.Equal(new WheelMode("Up", "", "↑"), WheelModes.Current);
        WheelModes.Next();
        Assert.Equal(3, WheelModes.Index);
        Assert.Equal("Volume", WheelModes.Current!.Label);

        WheelModes.Configure([]);
        DisplaySettings.RingLight = 0;
        new CompanionTool().Initialize();
        while (WheelModes.Index != 0)
            WheelModes.Next();
    }

    [Fact]
    public void MacSystem_ReadsCursorAndFrontApplication()
    {
        var (x, y) = MacSystem.GetCursorPosition();
        Console.WriteLine($"SYSTEM cursor {x},{y} front '{MacSystem.GetFrontApplication()}' displays {string.Join(", ", MacSystem.GetDisplays())}");
        Assert.True(double.IsFinite(x) && double.IsFinite(y));
        Assert.All(MacSystem.GetDisplays(), d => Assert.True(d.Width > 0 && d.Height > 0));
    }

    private sealed class FakeMode : AbsoluteOutputMode
    {
        public override IAbsolutePointer? Pointer { get; set; }
    }

    private sealed class FakeInput : IVirtualKeyboard, IMouseScrollHandler
    {
        public List<string> Log { get; } = [];
        public string[] ExtraKeys { get; set; } = [];
        public IEnumerable<string> SupportedKeys => ["Application", "Alt", "Equal", "Minus", "LeftBracket", "RightBracket", "Shift", "Z", .. ExtraKeys];
        public void Press(string key) => Log.Add("+" + key);
        public void Release(string key) => Log.Add("-" + key);
        public void Press(IEnumerable<string> keys) => Log.Add(string.Concat(keys.Select(k => "+" + k)));
        public void Release(IEnumerable<string> keys) => Log.Add(string.Concat(keys.Select(k => "-" + k)));
        public void ScrollVertically(int amount) => Log.Add($"scroll {amount}");
        public void ScrollHorizontally(int amount) => Log.Add($"hscroll {amount}");
    }
}
