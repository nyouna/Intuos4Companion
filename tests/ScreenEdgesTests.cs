using System.Numerics;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;
using Xunit;

namespace Intuos4Companion.Tests;

public class ScreenEdgesTests
{
    private static readonly Area First = new(1920, 1080, new Vector2(960, 540));
    private static readonly Area Second = new(1512, 982, new Vector2(2676, 913));

    [Theory]
    [InlineData(960.25f, 540.5f, 960.25f, 540.5f)] // on a display
    [InlineData(1920, 500, 1920, 500)] // left edge of the second one
    [InlineData(960, 1080, 960, 1079)] // bottom edges
    [InlineData(2676, 1404, 2676, 1403)]
    [InlineData(3432, 1404, 3431, 1403)] // bottom right corner
    [InlineData(960, 1404, 960, 1079)] // below the first one, but above the bottom of the second one
    [InlineData(2676, 0, 2676, 422)]
    [InlineData(-10, -10, 0, 0)]
    public void Clamp_MovesToTheNearestDisplay(float x, float y, float expectedX, float expectedY)
    {
        var clamped = ScreenEdges.Clamp(new Vector2(x, y), [First, Second]);
        Assert.Equal(new Vector2(expectedX, expectedY), clamped);

        // Same result if OpenTabletDriver does it as well
        Assert.Equal(clamped, ScreenEdges.Clamp(clamped, [First, Second]));
    }

    [Fact]
    public void Clamp_WithoutDisplays_KeepsThePosition()
        => Assert.Equal(new Vector2(5000, 5000), ScreenEdges.Clamp(new Vector2(5000, 5000), []));

    [Theory]
    [InlineData(1920, 1080, 960, 540, 1079)]
    [InlineData(1512, 982, 2676, 913, 1403)]
    [InlineData(3432, 1404, 1716, 702, 1079)] // the pen is on the first display
    public void OutputMode_StaysOnTheDisplay(float width, float height, float x, float y, float expectedBottom)
    {
        var pointer = new FakePointer();
        var mode = CreateMode(pointer, new Area(width, height, new Vector2(x, y)));
        mode.Elements = [new ScreenEdges(() => [First, Second])];

        mode.Read(new Report { Position = new Vector2(10000, 25400) }); // bottom edge of the tablet
        Assert.InRange(pointer.Position.Y, expectedBottom - 0.001f, expectedBottom);
    }

    [Fact]
    public void AddTo_IsAddedOnceAfterOtherFilters()
    {
        var mode = CreateMode(new FakePointer(), First);
        var filter = new DefaultLayoutTests.BindingHandler();
        mode.Elements = [filter];

        ScreenEdges.AddTo(mode, new FakeScreen());
        ScreenEdges.AddTo(mode, new FakeScreen());
        Assert.Collection(mode.Elements, e => Assert.Same(filter, e), e => Assert.IsType<ScreenEdges>(e));
    }

    private static FakeMode CreateMode(IAbsolutePointer pointer, Area output) => new()
    {
        Pointer = pointer,
        Input = new Area(203.2f, 127, new Vector2(101.6f, 63.5f)),
        Output = output,
        AreaClipping = true,
        Tablet = new TabletReference
        {
            Properties = new TabletConfiguration
            {
                Name = "Test",
                DigitizerIdentifiers = [],
                Specifications = new TabletSpecifications
                {
                    Digitizer = new DigitizerSpecifications { Width = 203.2f, Height = 127, MaxX = 40640, MaxY = 25400 },
                    Pen = new PenSpecifications()
                }
            }
        }
    };

    private sealed class FakeMode : AbsoluteOutputMode
    {
        public override IAbsolutePointer? Pointer { get; set; }
    }

    private sealed class FakePointer : IAbsolutePointer
    {
        public Vector2 Position { get; private set; }
        public void SetPosition(Vector2 pos) => Position = pos;
    }

    private sealed class Report : IAbsolutePositionReport
    {
        public byte[] Raw { get; set; } = [];
        public Vector2 Position { get; set; }
    }

    private sealed class FakeScreen : IVirtualScreen
    {
        public IEnumerable<IDisplay> Displays => [this];
        public int Index => 0;
        public float Width => 1920;
        public float Height => 1080;
        public Vector2 Position => Vector2.Zero;
    }
}
