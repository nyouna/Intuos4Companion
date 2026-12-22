using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Devices;

namespace Intuos4BluetoothBridge;

/// <summary>
/// Presents the tablet's Bluetooth endpoint as its USB counterpart, so that the tablet
/// configuration and report parser built into OpenTabletDriver can be used as is.
/// </summary>
internal sealed class BridgeEndpoint(IDeviceEndpoint bluetooth) : IDeviceEndpoint
{
    public const int WacomVendorID = 0x056A;
    public const int UsbProductID = 0x00BC;
    public const int BluetoothProductID = 0x00BD;

    public int VendorID => WacomVendorID;
    public int ProductID => UsbProductID;
    public int InputReportLength => BluetoothPacket.ReportLength;
    public int OutputReportLength => bluetooth.OutputReportLength;
    public int FeatureReportLength => bluetooth.FeatureReportLength;

    public string? Manufacturer => bluetooth.Manufacturer;
    public string? ProductName => bluetooth.ProductName;
    public string? FriendlyName => $"{bluetooth.FriendlyName} (Bluetooth)";
    public string? SerialNumber => bluetooth.SerialNumber;

    // Has to differ from the wrapped endpoint, OpenTabletDriver compares endpoints by path
    public string DevicePath { get; } = bluetooth.DevicePath + "#Intuos4BluetoothBridge";
    public bool CanOpen => bluetooth.CanOpen;
    public IDictionary<string, string> DeviceAttributes => bluetooth.DeviceAttributes;

    public IDeviceEndpointStream Open() => new BridgeStream(bluetooth.Open());
    public string? GetDeviceString(byte index) => bluetooth.GetDeviceString(index);

    public void OpenAndSendFeatureInit(byte[] initData)
    {
        using var stream = Open();
        stream.SetFeature(initData);
    }

    public void OpenAndSendOutputInit(byte[] initData) => bluetooth.OpenAndSendOutputInit(initData);
}

internal sealed class BridgeStream(IDeviceEndpointStream bluetooth) : IDeviceEndpointStream
{
    private const int LowBattery = 15;

    private readonly ButtonDisplays _displays = new(bluetooth);
    private readonly Queue<byte[]> _pending = new();
    private BatteryState? _battery;
    private bool _loggedUnknown;

    public byte[] Read()
    {
        while (true)
        {
            if (_pending.TryDequeue(out var report))
                return report;

            var packet = bluetooth.Read();
            if (BluetoothPacket.TryUnpack(packet, out var reports, out var battery))
            {
                foreach (var item in reports)
                    _pending.Enqueue(item);
                UpdateBattery(battery);
            }
            else if (!_loggedUnknown)
            {
                _loggedUnknown = true;
                Log.Write(BluetoothBridge.Name, $"Ignoring unknown packet: {BitConverter.ToString(packet)}", LogLevel.Warning);
            }
        }
    }

    public void Write(byte[] buffer) => bluetooth.Write(buffer);
    public void GetFeature(byte[] buffer) => bluetooth.GetFeature(buffer);

    public void SetFeature(byte[] buffer)
    {
        // USB "enable tablet mode" (02 02) -> Bluetooth "enable high speed tablet reports" (03 00)
        if (buffer is [0x02, 0x02])
        {
            bluetooth.SetFeature([0x03, 0x00]);
            _displays.Start();
        }
        else
        {
            bluetooth.SetFeature(buffer);
        }
    }

    public void Dispose()
    {
        _displays.Dispose();
        bluetooth.Dispose();
    }

    private void UpdateBattery(BatteryState battery)
    {
        if (battery == _battery)
            return;

        _battery = battery;
        Log.Write(BluetoothBridge.Name, $"Battery: {battery.Level}%{(battery.PluggedIn ? " (plugged in)" : "")}");

        if (battery.Level <= LowBattery && !battery.PluggedIn)
            Log.WriteNotify(BluetoothBridge.Name, $"Tablet battery is low ({battery.Level}%)", LogLevel.Warning);
    }
}
