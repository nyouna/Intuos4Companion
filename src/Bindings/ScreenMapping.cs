using System.Numerics;
using System.Runtime.CompilerServices;
using OpenTabletDriver;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4Companion.Bindings;

/// <summary>
/// Temporary changes to the display area of an output mode. OpenTabletDriver creates a new output
/// mode whenever settings are applied, which restores the configured area.
/// </summary>
internal sealed class ScreenMapping
{
    private static readonly ConditionalWeakTable<AbsoluteOutputMode, ScreenMapping> Mappings = new();

    private readonly AbsoluteOutputMode _mode;
    private readonly Area _configured;
    private Area? _beforePrecision;

    private ScreenMapping(AbsoluteOutputMode mode)
    {
        _mode = mode;
        _configured = mode.Output!;
    }

    public static ScreenMapping? Get(IDriver? driver, TabletReference tablet)
    {
        var mode = (driver as Driver)?.InputDevices
            .FirstOrDefault(t => t.Properties.Name == tablet.Properties.Name)?.OutputMode;

        if (mode is AbsoluteOutputMode { Output: not null } absolute)
            return Get(absolute);

        Log.Write(CompanionTool.Name, "Precision Mode and Display Toggle require Absolute Mode.", LogLevel.Warning);
        return null;
    }

    public static ScreenMapping Get(AbsoluteOutputMode mode) => Mappings.GetValue(mode, m => new ScreenMapping(m));

    /// <summary>
    /// Cycles through all displays together, then each of them. The configured area is included as well
    /// if it is a different one.
    /// </summary>
    /// <param name="displays">The displays that are currently connected, starting with the primary one.</param>
    public void NextDisplay(IReadOnlyList<Area> displays)
    {
        if (_beforePrecision != null || displays.Count == 0)
            return;

        var areas = new List<Area>();
        foreach (var area in displays.Prepend(GetBounds(displays)).Append(_configured))
        {
            if (!areas.Any(a => IsSame(a, area)))
                areas.Add(area);
        }

        var current = areas.FindIndex(a => IsSame(a, _mode.Output!));
        _mode.Output = areas[(current + 1) % areas.Count];
        Log.Write(CompanionTool.Name, $"Display area: {_mode.Output}");
    }

    /// <summary>
    /// Gets the areas of the displays that are currently connected. OpenTabletDriver only looks for displays
    /// when it starts, but still converts positions using the primary display it found at that time.
    /// </summary>
    public static Area[] GetDisplays(IVirtualScreen screen)
    {
        var offset = screen.Displays.First().Position;
        return MacSystem.GetDisplays()
            .Select(d => new Area((float)d.Width, (float)d.Height,
                new Vector2((float)(d.X + d.Width / 2), (float)(d.Y + d.Height / 2)) + offset))
            .ToArray();
    }

    private static Area GetBounds(IReadOnlyList<Area> areas)
    {
        var min = areas.Select(a => a.Position - new Vector2(a.Width, a.Height) / 2).Aggregate(Vector2.Min);
        var max = areas.Select(a => a.Position + new Vector2(a.Width, a.Height) / 2).Aggregate(Vector2.Max);
        return new Area(max.X - min.X, max.Y - min.Y, (min + max) / 2);
    }

    /// <summary>Shrinks the area around the cursor, without moving the cursor.</summary>
    public void StartPrecision(Vector2 cursor, float scale)
    {
        if (_beforePrecision != null)
            return;

        var area = _beforePrecision = _mode.Output!;
        _mode.Output = new Area(area.Width * scale, area.Height * scale, cursor + (area.Position - cursor) * scale, area.Rotation);
    }

    public void StopPrecision()
    {
        if (_beforePrecision == null)
            return;

        _mode.Output = _beforePrecision;
        _beforePrecision = null;
    }

    private static bool IsSame(Area a, Area b)
        => Math.Abs(a.Width - b.Width) < 1 && Math.Abs(a.Height - b.Height) < 1 && Vector2.Distance(a.Position, b.Position) < 1;
}
