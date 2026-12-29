using System.Diagnostics;
using System.Numerics;
using Intuos4Companion.Bindings;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4Companion;

/// <summary>
/// Keeps the cursor on a display. The right and bottom edges of a display are not part of it, but OpenTabletDriver
/// 0.6.8.1 moves the cursor there, or further away while displays with different sizes are mapped together. macOS then
/// does not reveal a hidden Dock. Versions of OpenTabletDriver that already do this are not affected, as positions on a
/// display are not changed.
/// </summary>
internal sealed class ScreenEdges(Func<IReadOnlyList<Area>> getDisplays) : IPositionedPipelineElement<IDeviceReport>
{
    // Displays can be connected or rearranged at any time, but looking them up for each report would be slow
    private const int RefreshInterval = 1000;

    private readonly Stopwatch _age = new();
    private IReadOnlyList<Area> _displays = [];

    public PipelinePosition Position => PipelinePosition.PostTransform;

    public event Action<IDeviceReport>? Emit;

    /// <summary>Adds it to the running output mode, after all filters. The settings of OpenTabletDriver are not changed.</summary>
    public static void AddTo(IOutputMode mode, IVirtualScreen? screen)
    {
        // Positions are only those of the screen in Absolute Mode
        if (mode is not AbsoluteOutputMode absolute || screen == null)
            return;

        // By name, as a previous version of the plugin may still be loaded after an update
        var elements = absolute.Elements ?? [];
        if (elements.All(e => e.GetType().FullName != typeof(ScreenEdges).FullName))
            absolute.Elements = [.. elements, new ScreenEdges(() => ScreenMapping.GetDisplays(screen))];
    }

    public void Consume(IDeviceReport? report)
    {
        if (report == null)
            return;

        if (report is IAbsolutePositionReport positionReport)
            positionReport.Position = Clamp(positionReport.Position, GetDisplays());

        Emit?.Invoke(report);
    }

    /// <summary>Gets the closest position that is on one of the displays.</summary>
    public static Vector2 Clamp(Vector2 position, IReadOnlyList<Area> displays)
    {
        var nearest = position;
        var nearestDistance = float.PositiveInfinity;
        foreach (var display in displays)
        {
            var size = new Vector2(display.Width, display.Height);
            var min = display.Position - size / 2;
            var clamped = Vector2.Clamp(position, min, min + size - Vector2.One);
            var distance = Vector2.DistanceSquared(position, clamped);
            if (distance < nearestDistance)
                (nearest, nearestDistance) = (clamped, distance);
        }

        return nearest;
    }

    private IReadOnlyList<Area> GetDisplays()
    {
        if (!_age.IsRunning || _age.ElapsedMilliseconds >= RefreshInterval)
        {
            _displays = getDisplays();
            _age.Restart();
        }

        return _displays;
    }
}
