using System.Numerics;
using Intuos4BluetoothBridge.Bindings;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Platform.Keyboard;
using OpenTabletDriver.Plugin.Platform.Pointer;
using Xunit;

namespace Intuos4BluetoothBridge.Tests;

public class BindingTests
{
    private static readonly Display First = new(0, 1920, 1080, new Vector2(0, 0));
    private static readonly Display Second = new(1, 1512, 982, new Vector2(1920, 422));

    private static string Describe(Area? a) => $"{a!.Width}x{a.Height}@{a.Position.X},{a.Position.Y}";

    [Fact]
    public void DisplayToggle_CyclesThroughConfiguredAreaAndDisplays()
    {
        var mode = new FakeMode { Output = new Area(3432, 1404, new Vector2(1716, 702)) };
        var mapping = ScreenMapping.Get(mode);
        var seen = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            mapping.NextDisplay([First, Second]);
            seen.Add(Describe(mode.Output));
        }

        Assert.Equal(["1920x1080@960,540", "1512x982@2676,913", "3432x1404@1716,702", "1920x1080@960,540"], seen);
    }

    [Fact]
    public void DisplayToggle_SkipsDisplayThatIsAlreadyConfigured()
    {
        var mode = new FakeMode { Output = new Area(1920, 1080, new Vector2(960, 540)) };
        ScreenMapping.Get(mode).NextDisplay([First, Second]);
        Assert.Equal("1512x982@2676,913", Describe(mode.Output));
        ScreenMapping.Get(mode).NextDisplay([First, Second]);
        Assert.Equal("1920x1080@960,540", Describe(mode.Output));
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

        Assert.Equal(["scroll -120", "scroll 120"], Turn());
        app = "Adobe Photoshop 2026";
        Assert.Equal(["+Application+Equal", "-Equal-Application", "+Application+Minus", "-Minus-Application"], Turn());
        next.Press(null!, null!);
        Assert.Equal(["+Alt+RightBracket", "-RightBracket-Alt", "+Alt+LeftBracket", "-LeftBracket-Alt"], Turn());
        next.Press(null!, null!);
        Assert.Equal(["+RightBracket", "-RightBracket", "+LeftBracket", "-LeftBracket"], Turn());
        Assert.Equal(2, DisplaySettings.RingLight);
        next.Press(null!, null!);
        Assert.Equal(WheelMode.ScrollOrZoom, NextWheelModeBinding.Current);
        Assert.Equal(0, DisplaySettings.RingLight);
    }

    [Fact]
    public void MacSystem_ReadsCursorAndFrontApplication()
    {
        var (x, y) = MacSystem.GetCursorPosition();
        Console.WriteLine($"SYSTEM cursor {x},{y} front '{MacSystem.GetFrontApplication()}'");
        Assert.True(double.IsFinite(x) && double.IsFinite(y));
    }

    private sealed record Display(int Index, float Width, float Height, Vector2 Position) : IDisplay;

    private sealed class FakeMode : AbsoluteOutputMode
    {
        public override IAbsolutePointer? Pointer { get; set; }
    }

    private sealed class FakeInput : IVirtualKeyboard, IMouseScrollHandler
    {
        public List<string> Log { get; } = [];
        public IEnumerable<string> SupportedKeys => [];
        public void Press(string key) => Log.Add("+" + key);
        public void Release(string key) => Log.Add("-" + key);
        public void Press(IEnumerable<string> keys) => Log.Add(string.Concat(keys.Select(k => "+" + k)));
        public void Release(IEnumerable<string> keys) => Log.Add(string.Concat(keys.Select(k => "-" + k)));
        public void ScrollVertically(int amount) => Log.Add($"scroll {amount}");
        public void ScrollHorizontally(int amount) => Log.Add($"hscroll {amount}");
    }
}
