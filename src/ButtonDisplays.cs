using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Devices;

namespace Intuos4Companion;

internal readonly record struct DisplayContent(string Text, bool Inverted = false);

/// <summary>What the button displays and the ring light should show.</summary>
internal static class DisplaySettings
{
    public const int Count = 8;

    private static readonly Timer MenuTimer = new(_ => CloseMenu());

    private static IReadOnlyList<string> _labels = Enumerable.Repeat(string.Empty, Count).ToArray();
    private static IReadOnlyList<string>? _overrides;
    private static IReadOnlyList<DisplayContent>? _menu;
    private static TimeSpan _menuDuration;
    private static int _ringLight;
    private static int _tablets;

    public static event Action? Changed;

    public static int Brightness { get; private set; } = 10;

    /// <summary>Whether there is a tablet that displays the content.</summary>
    public static bool IsConnected => _tablets > 0;

    public static bool IsMenuOpen => _menu != null;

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

    public static void Configure(IReadOnlyList<string> labels, int brightness)
    {
        _labels = labels;
        Brightness = brightness;
        Changed?.Invoke();
    }

    /// <summary>Labels to show instead of the names of the actions, see <see cref="ButtonLabels.Get"/>.</summary>
    public static void SetOverrides(IReadOnlyList<string>? overrides)
    {
        _overrides = overrides;
        Changed?.Invoke();
    }

    public static void AddTablet(int count) => Interlocked.Add(ref _tablets, count);

    /// <summary>Temporarily shows other content on the displays, starting from the first.</summary>
    public static void ShowMenu(IReadOnlyList<DisplayContent> menu, TimeSpan duration)
    {
        _menuDuration = duration;
        _menu = menu;
        RestartMenuTimer();
        Changed?.Invoke();
    }

    public static void CloseMenu()
    {
        if (_menu == null)
            return;

        _menu = null;
        Changed?.Invoke();
    }

    /// <summary>Waits for the full duration again, once the menu is visible.</summary>
    public static void RestartMenuTimer()
    {
        if (_menu != null)
            MenuTimer.Change(_menuDuration, Timeout.InfiniteTimeSpan);
    }

    public static DisplayContent[] GetContent()
    {
        var menu = _menu;
        var overrides = _overrides;
        return _labels
            .Select((label, i) => i < menu?.Count ? menu[i] : new DisplayContent(ButtonLabels.Get(overrides?[i], label)))
            .ToArray();
    }
}

/// <summary>
/// Keeps the button displays of a connected tablet up to date with <see cref="DisplaySettings"/>.
/// </summary>
internal sealed class ButtonDisplays(IDeviceEndpointStream bluetooth) : IDisposable
{
    private const byte LuminanceReport = 0x20;
    private const byte TransferReport = 0x21;
    private const byte ImageReport = 0x26;
    private const int ChunkCount = 4;
    private const int ChunkLength = ButtonImage.EncodedLength / ChunkCount;

    private readonly object _sync = new();
    private readonly DisplayContent?[] _shown = new DisplayContent?[DisplaySettings.Count];
    private (int Brightness, int RingLight)? _lights;
    private string? _logged;
    private bool _started;
    private volatile bool _disposed;

    public void Start()
    {
        if (_started)
            return;

        _started = true;
        DisplaySettings.AddTablet(1);
        DisplaySettings.Changed += Update;
        Update();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_started)
            DisplaySettings.AddTablet(-1);
        DisplaySettings.Changed -= Update;
    }

    // Takes a while, and must not delay the detection of the tablet. Several changes are often made at
    // once while settings are applied, so wait for them instead of showing each one.
    private void Update() => Task.Run(async () =>
    {
        await Task.Delay(50);

        lock (_sync)
        {
            try
            {
                Send();
            }
            catch (Exception) when (_disposed)
            {
                // Disconnected while sending
            }
            catch (Exception ex)
            {
                Log.Write(CompanionTool.Name, $"Unable to update the button displays: {ex.Message}", LogLevel.Warning);
            }
        }
    });

    private void Send()
    {
        // Leave the tablet alone until there is something to show
        if (_lights == null && DisplaySettings.RingLight == 0 && DisplaySettings.GetContent().All(c => string.IsNullOrWhiteSpace(c.Text)))
            return;

        var updated = false;
        while (!_disposed)
        {
            var lights = (DisplaySettings.Brightness, DisplaySettings.RingLight);
            if (_lights != lights)
            {
                // The ring light uses the default luminance of the Linux driver
                bluetooth.SetFeature([LuminanceReport, (byte)(0x04 | lights.RingLight), 10, 20, (byte)lights.Brightness, 0, 0, 0, 0]);
                _lights = lights;
            }

            // Sending an image takes about 0.2 s. Get the latest content each time, and start with the selected one.
            var content = DisplaySettings.GetContent();
            var button = Array.FindIndex(content, c => c.Inverted);
            if (button < 0 || _shown[button] == content[button])
                button = Enumerable.Range(0, content.Length).FirstOrDefault(i => _shown[i] != content[i], -1);
            if (button < 0)
                break;

            var image = LabelRenderer.Render(content[button].Text);
            SendImage(button, (content[button].Inverted ? image.Invert() : image).Encode());
            _shown[button] = content[button];
            updated = true;
        }

        if (!updated)
            return;

        DisplaySettings.RestartMenuTimer();

        var labels = string.Join(" | ", _shown.Select(c => c?.Text));
        if (labels != _logged && !DisplaySettings.IsMenuOpen)
            Log.Write(CompanionTool.Name, $"Button displays: {_logged = labels}");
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
