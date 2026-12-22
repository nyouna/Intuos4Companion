using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Devices;

namespace Intuos4BluetoothBridge;

internal sealed record DisplaySettings(IReadOnlyList<string> Labels, int Brightness)
{
    public const int Count = 8;

    private static DisplaySettings _current = new(Enumerable.Repeat(string.Empty, Count).ToArray(), 10);

    private static int _ringLight;

    public static event Action? Changed;

    /// <summary>The segment of the ring light that is on, from 0 to 3.</summary>
    public static int RingLight
    {
        get => _ringLight;
        set
        {
            _ringLight = value;
            Changed?.Invoke();
        }
    }

    public static DisplaySettings Current
    {
        get => _current;
        set
        {
            _current = value;
            Changed?.Invoke();
        }
    }
}

/// <summary>
/// Keeps the button displays of a connected tablet up to date with <see cref="DisplaySettings.Current"/>.
/// </summary>
internal sealed class ButtonDisplays(IDeviceEndpointStream bluetooth) : IDisposable
{
    private const byte LuminanceReport = 0x20;
    private const byte TransferReport = 0x21;
    private const byte ImageReport = 0x26;
    private const int ChunkCount = 4;
    private const int ChunkLength = ButtonImage.EncodedLength / ChunkCount;

    private readonly object _sync = new();
    private readonly string?[] _shown = new string?[DisplaySettings.Count];
    private (int Brightness, int RingLight)? _lights;
    private bool _started;
    private volatile bool _disposed;

    public void Start()
    {
        if (_started)
            return;

        _started = true;
        DisplaySettings.Changed += Update;
        Update();
    }

    public void Dispose()
    {
        _disposed = true;
        DisplaySettings.Changed -= Update;
    }

    // Takes a while, and must not delay the detection of the tablet
    private void Update() => Task.Run(() =>
    {
        lock (_sync)
        {
            try
            {
                Send(DisplaySettings.Current);
            }
            catch (Exception) when (_disposed)
            {
                // Disconnected while sending
            }
            catch (Exception ex)
            {
                Log.Write(BluetoothBridge.Name, $"Unable to update the button displays: {ex.Message}", LogLevel.Warning);
            }
        }
    });

    private void Send(DisplaySettings settings)
    {
        var lights = (settings.Brightness, DisplaySettings.RingLight);

        // Leave the tablet alone until a label is set or the ring light is used
        if (_lights == null && lights.RingLight == 0 && settings.Labels.All(string.IsNullOrWhiteSpace))
            return;

        if (_lights != lights)
        {
            // The ring light uses the default luminance of the Linux driver
            bluetooth.SetFeature([LuminanceReport, (byte)(0x04 | lights.RingLight), 10, 20, (byte)lights.Brightness, 0, 0, 0, 0]);
            _lights = lights;
        }

        var updated = 0;
        for (var button = 0; button < DisplaySettings.Count && !_disposed; button++)
        {
            var label = settings.Labels[button];
            if (_shown[button] == label)
                continue;

            SendImage(button, LabelRenderer.Render(label).Encode());
            _shown[button] = label;
            updated++;
        }

        if (updated > 0)
            Log.Write(BluetoothBridge.Name, $"Updated {updated} button displays.");
    }

    private void SendImage(int button, byte[] image)
    {
        bluetooth.SetFeature([TransferReport, 1]);
        try
        {
            for (var chunk = 0; chunk < ChunkCount; chunk++)
                bluetooth.SetFeature([ImageReport, (byte)button, (byte)chunk, .. image.AsSpan(chunk * ChunkLength, ChunkLength)]);
        }
        finally
        {
            bluetooth.SetFeature([TransferReport, 0]);
        }
    }
}
