using System.Numerics;
using System.Runtime.CompilerServices;
using OpenTabletDriver;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Display;
using OpenTabletDriver.Plugin.Tablet;

namespace Intuos4BluetoothBridge.Bindings;

/// <summary>
/// Temporary changes to the display area of an output mode. OpenTabletDriver creates a new output
/// mode whenever settings are applied, which restores the configured area.
/// </summary>
internal sealed class ScreenMapping
{
    private static readonly ConditionalWeakTable<AbsoluteOutputMode, ScreenMapping> Mappings = new();

    private readonly AbsoluteOutputMode _mode;
    private readonly Area _configured;
    private int _index;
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

        Log.Write(BluetoothBridge.Name, "Precision Mode and Display Toggle require Absolute Mode.", LogLevel.Warning);
        return null;
    }

    public static ScreenMapping Get(AbsoluteOutputMode mode) => Mappings.GetValue(mode, m => new ScreenMapping(m));

    /// <summary>Cycles through the configured area and each display.</summary>
    public void NextDisplay(IEnumerable<IDisplay> displays)
    {
        if (_beforePrecision != null)
            return;

        var areas = displays
            .Select(d => new Area(d.Width, d.Height, d.Position + new Vector2(d.Width, d.Height) / 2))
            .Where(a => !IsSame(a, _configured))
            .Prepend(_configured)
            .ToArray();

        _index = (_index + 1) % areas.Length;
        _mode.Output = areas[_index];
        Log.Write(BluetoothBridge.Name, $"Display area: {_mode.Output}");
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
