using System.Collections.Concurrent;
using OpenTabletDriver;
using OpenTabletDriver.Configurations;
using OpenTabletDriver.Devices;
using OpenTabletDriver.Plugin.Components;
using OpenTabletDriver.Plugin.Devices;
using OpenTabletDriver.Plugin.Tablet;
using Xunit;

namespace Intuos4BluetoothBridge.Tests;

public class BridgeTests
{
    // Pen in range, X = 0x1234 << 1, Y = 0x0567 << 1
    private static readonly byte[] Pen = [0x02, 0xE0, 0x12, 0x34, 0x05, 0x67, 0x40, 0x20, 0x20, 0x00];
    private static readonly byte[] Pen2 = [0x02, 0xE0, 0x12, 0x35, 0x05, 0x67, 0x40, 0x20, 0x20, 0x00];
    private static readonly byte[] Aux = [0x0C, 0x85, 0x01, 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];

    private static Driver CreateDriver(FakeHub hub) =>
        new(new RootHub(new HubsProvider(hub)), new ReportParserProvider(), new DeviceConfigurationProvider());

    [Fact]
    public void WithoutBridge_BluetoothTabletIsNotDetected()
    {
        using var driver = CreateDriver(new FakeHub(new FakeEndpoint()));
        Assert.False(driver.Detect());
    }

    [Fact]
    public void AlreadyConnectedTablet_IsDetectedAndStreamsEveryReport()
    {
        var device = new FakeEndpoint();
        using var driver = CreateDriver(new FakeHub());
        var hub = new BridgeHub(() => [device]);
        driver.CompositeDeviceHub.ConnectDeviceHub(hub);
        hub.Refresh();
        Thread.Sleep(100);

        Assert.True(driver.Detect());
        var tree = Assert.Single(driver.InputDevices);
        Assert.Equal("Wacom PTK-540WL", tree.Properties.Name);
        Assert.Equal(new byte[] { 0x03, 0x00 }, Assert.Single(device.Stream.Features));

        var reports = new BlockingCollection<IDeviceReport>();
        tree.InputDevices[0].Report += (_, r) => reports.Add(r);
        device.Stream.Packets.Add([0x01, 0, 0, 0]); // mouse mode report, ignored
        device.Stream.Packets.Add([0x04, .. Pen, .. Pen2, .. Aux, 0x07]);

        IDeviceReport Next() => reports.TryTake(out var r, 5000) ? r : throw new TimeoutException();
        var first = Assert.IsAssignableFrom<ITabletReport>(Next());
        Assert.Equal(0x1234 << 1, first.Position.X);
        Assert.Equal(0x0567 << 1, first.Position.Y);
        Assert.Equal(0x1235 << 1, Assert.IsAssignableFrom<ITabletReport>(Next()).Position.X);
        var aux = Assert.IsAssignableFrom<IAuxReport>(Next());
        Assert.True(aux.AuxButtons[0] && aux.AuxButtons[1] && !aux.AuxButtons[2]);
    }

    [Fact]
    public async Task HotPlug_AddsAndRemovesASingleEndpoint()
    {
        IDeviceEndpoint[] connected = [];
        using var driver = CreateDriver(new FakeHub());
        var root = driver.CompositeDeviceHub;
        var hub = new BridgeHub(() => connected);
        root.ConnectDeviceHub(hub);
        hub.Refresh();
        var additions = 0;
        root.DevicesChanged += (_, e) => additions += e.Additions.Count(d => d.ProductID == 0xBC);

        connected = [new FakeEndpoint()];
        hub.Refresh();
        hub.Refresh();
        await Task.Delay(200);
        Assert.Single(root.GetDevices(), d => d.ProductID == 0xBC);
        Assert.Equal(1, additions);
        Assert.True(driver.Detect());

        connected = [];
        hub.Refresh();
        await Task.Delay(200);
        Assert.Empty(root.GetDevices());
    }

    /// <summary>Runs against the real tablet when it is connected over Bluetooth.</summary>
    [Fact]
    public async Task RealTablet_CanBeOpenedAndClosed()
    {
        if (!OperatingSystem.IsMacOS() || MacBluetoothEndpoint.Find().FirstOrDefault() is not { } tablet)
            return;

        var stream = new BridgeEndpoint(tablet).Open();
        stream.SetFeature([0x02, 0x02]);
        var read = Task.Run(stream.Read);

        // Only receives a report if the pen is on the tablet
        if (await Task.WhenAny(read, Task.Delay(1000)) == read)
        {
            Assert.Equal(BluetoothPacket.ReportLength, (await read).Length);
            stream.Dispose();
        }
        else
        {
            stream.Dispose();
            await Assert.ThrowsAsync<ObjectDisposedException>(() => read);
        }
    }

    [Fact]
    public void ShortPacket_HasTwoReports()
    {
        Assert.True(BluetoothPacket.TryUnpack([0x03, .. Pen, .. Aux, 0x0B], out var reports, out var battery));
        Assert.Equal([Pen, Aux], reports);
        Assert.Equal(new BatteryState(45, true), battery);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0x03, 0x02 })]
    [InlineData(new byte[] { 0x01, 0x00, 0x00 })]
    public void MalformedPacket_IsRejected(byte[] packet)
        => Assert.False(BluetoothPacket.TryUnpack(packet, out _, out _));

    private sealed class HubsProvider(params IDeviceHub[] hubs) : IDeviceHubsProvider
    {
        public IEnumerable<IDeviceHub> DeviceHubs => hubs;
    }

    private sealed class FakeHub(params IDeviceEndpoint[] devices) : IDeviceHub
    {
        public event EventHandler<DevicesChangedEventArgs>? DevicesChanged { add { } remove { } }
        public IEnumerable<IDeviceEndpoint> GetDevices() => devices;
    }

    private sealed class FakeEndpoint : IDeviceEndpoint
    {
        public FakeStream Stream { get; } = new();
        public int VendorID => 0x56A;
        public int ProductID => 0xBD;
        public int InputReportLength => 32;
        public int OutputReportLength => 0;
        public int FeatureReportLength => 2;
        public string? Manufacturer => null;
        public string? ProductName => "PTK-540WL";
        public string? FriendlyName => "PTK-540WL";
        public string? SerialNumber => null;
        public string DevicePath => "fake";
        public bool CanOpen => true;
        public IDictionary<string, string> DeviceAttributes { get; } = new Dictionary<string, string>();
        public IDeviceEndpointStream Open() => Stream;
        public string? GetDeviceString(byte index) => null;
        public void OpenAndSendFeatureInit(byte[] initData) => Stream.SetFeature(initData);
        public void OpenAndSendOutputInit(byte[] initData) => Stream.Write(initData);
    }

    private sealed class FakeStream : IDeviceEndpointStream
    {
        public BlockingCollection<byte[]> Packets { get; } = new();
        public List<byte[]> Features { get; } = [];
        private readonly CancellationTokenSource _closed = new();

        public byte[] Read()
        {
            try { return Packets.Take(_closed.Token); }
            catch (OperationCanceledException) { throw new ObjectDisposedException(nameof(FakeStream)); }
        }

        public void Write(byte[] buffer) { }
        public void GetFeature(byte[] buffer) { }
        public void SetFeature(byte[] buffer) => Features.Add(buffer);
        public void Dispose() => _closed.Cancel();
    }
}
