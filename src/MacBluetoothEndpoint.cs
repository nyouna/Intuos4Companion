using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using OpenTabletDriver.Plugin.Devices;

namespace Intuos4BluetoothBridge;

/// <summary>
/// The tablet's raw Bluetooth HID device, accessed through IOKit.
/// </summary>
internal sealed class MacBluetoothEndpoint(ulong registryId) : IDeviceEndpoint
{
    public static IEnumerable<IDeviceEndpoint> Find()
        => IOKit.FindDevices(BridgeEndpoint.WacomVendorID, BridgeEndpoint.BluetoothProductID)
            .Select(id => new MacBluetoothEndpoint(id));

    public int VendorID => BridgeEndpoint.WacomVendorID;
    public int ProductID => BridgeEndpoint.BluetoothProductID;
    public int InputReportLength => 32;
    public int OutputReportLength => 0;
    public int FeatureReportLength => 67;
    public string? Manufacturer => "Wacom";
    public string? ProductName => "PTK-540WL";
    public string? FriendlyName => ProductName;
    public string? SerialNumber => null;
    public string DevicePath { get; } = $"IOHIDDevice:{registryId:x}";
    public bool CanOpen => true;
    public IDictionary<string, string> DeviceAttributes { get; } = new Dictionary<string, string>();

    public IDeviceEndpointStream Open() => new MacHidStream(registryId);
    public string? GetDeviceString(byte index) => null;

    public void OpenAndSendFeatureInit(byte[] initData)
    {
        using var stream = Open();
        stream.SetFeature(initData);
    }

    public void OpenAndSendOutputInit(byte[] initData)
    {
        using var stream = Open();
        stream.Write(initData);
    }
}

internal sealed unsafe class MacHidStream : IDeviceEndpointStream
{
    private const int BufferLength = 256;

    private readonly BlockingCollection<byte[]> _reports = new(512);
    private readonly Thread _thread;
    private readonly object _sync = new();
    private nint _device;
    private volatile bool _disposed;
    private volatile bool _removed;

    public MacHidStream(ulong registryId)
    {
        _device = IOKit.CreateDevice(registryId);
        if (_device == 0)
            throw new IOException("The tablet is no longer connected.");

        var result = IOKit.IOHIDDeviceOpen(_device, 0);
        if (result != 0)
        {
            IOKit.CFRelease(_device);
            throw new IOException(result == IOKit.NotPermitted
                ? "macOS denied access to the tablet. Allow OpenTabletDriver in System Settings > Privacy & Security > Input Monitoring."
                : $"Unable to open the tablet (0x{result:X8}).");
        }

        _thread = new Thread(Run) { IsBackground = true, Name = "Intuos4 Bluetooth reader" };
        _thread.Start();
    }

    public byte[] Read()
    {
        try
        {
            return _reports.Take();
        }
        catch (InvalidOperationException) // completed
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MacHidStream));
            throw new IOException("I/O disconnected."); // message recognized by OpenTabletDriver
        }
    }

    public void Write(byte[] buffer) => SetReport(IOKit.OutputReport, buffer);
    public void SetFeature(byte[] buffer) => SetReport(IOKit.FeatureReport, buffer);

    public void GetFeature(byte[] buffer)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            nint length = buffer.Length;
            fixed (byte* ptr = buffer)
                Check(IOKit.IOHIDDeviceGetReport(_device, IOKit.FeatureReport, buffer[0], ptr, ref length));
        }
    }

    private void SetReport(int type, byte[] buffer)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            fixed (byte* ptr = buffer)
                Check(IOKit.IOHIDDeviceSetReport(_device, type, buffer[0], ptr, buffer.Length));
        }
    }

    private static void Check(int result)
    {
        if (result != 0)
            throw new IOException($"HID request failed (0x{result:X8}).");
    }

    private void Run()
    {
        var self = GCHandle.Alloc(this);
        var buffer = (byte*)NativeMemory.AllocZeroed(BufferLength);
        var loop = IOKit.CFRunLoopGetCurrent();

        IOKit.IOHIDDeviceRegisterInputReportCallback(_device, buffer, BufferLength, &OnReport, GCHandle.ToIntPtr(self));
        IOKit.IOHIDDeviceRegisterRemovalCallback(_device, &OnRemoved, GCHandle.ToIntPtr(self));
        IOKit.IOHIDDeviceScheduleWithRunLoop(_device, loop, IOKit.DefaultMode);

        while (!_disposed && !_removed)
            IOKit.CFRunLoopRunInMode(IOKit.DefaultMode, 0.25, false);

        IOKit.IOHIDDeviceUnscheduleFromRunLoop(_device, loop, IOKit.DefaultMode);
        _reports.CompleteAdding();

        lock (_sync)
        {
            _disposed |= !_removed;
            IOKit.IOHIDDeviceClose(_device, 0);
            // A removed device may still be used by a pending request, keep it until disposal
            if (_disposed)
                ReleaseDevice();
        }

        NativeMemory.Free(buffer);
        self.Free();
    }

    private void ReleaseDevice()
    {
        if (_device != 0)
            IOKit.CFRelease(_device);
        _device = 0;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
        }

        if (Thread.CurrentThread != _thread)
            _thread.Join();

        lock (_sync)
            ReleaseDevice();
    }

    [UnmanagedCallersOnly]
    private static void OnReport(nint context, int result, nint sender, int type, uint id, byte* report, nint length)
    {
        if (result == 0 && length > 0 && GCHandle.FromIntPtr(context).Target is MacHidStream stream)
            stream._reports.TryAdd(new ReadOnlySpan<byte>(report, (int)length).ToArray());
    }

    [UnmanagedCallersOnly]
    private static void OnRemoved(nint context, int result, nint sender)
    {
        if (GCHandle.FromIntPtr(context).Target is MacHidStream stream)
            stream._removed = true;
    }
}
