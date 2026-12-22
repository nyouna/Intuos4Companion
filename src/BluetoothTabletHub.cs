using OpenTabletDriver.Plugin.Devices;

namespace Intuos4BluetoothBridge;

/// <summary>
/// Exposes a bridge for every Bluetooth tablet returned by <paramref name="find"/>.
/// </summary>
internal sealed class BluetoothTabletHub(Func<IEnumerable<IDeviceEndpoint>> find) : IDeviceHub
{
    private readonly object _sync = new();
    private IDeviceEndpoint[] _endpoints = [];

    public event EventHandler<DevicesChangedEventArgs>? DevicesChanged;

    public IEnumerable<IDeviceEndpoint> GetDevices() => _endpoints;

    /// <summary>
    /// Looks for the tablet, raising <see cref="DevicesChanged"/> if it appeared or disappeared.
    /// </summary>
    public void Refresh()
    {
        lock (_sync)
        {
            var current = find().Select(IDeviceEndpoint (e) => new BridgeEndpoint(e)).ToArray();
            var changes = new DevicesChangedEventArgs(_endpoints, current);
            if (!changes.Changes.Any())
                return;

            _endpoints = current;
            DevicesChanged?.Invoke(this, changes);
        }
    }
}
