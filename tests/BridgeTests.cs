using Intuos4Companion.Bindings;
using System.Collections.Concurrent;
using OpenTabletDriver;
using OpenTabletDriver.Configurations;
using OpenTabletDriver.Devices;
using OpenTabletDriver.Plugin.Components;
using OpenTabletDriver.Plugin.Devices;
using OpenTabletDriver.Plugin.Tablet;
using Xunit;

namespace Intuos4Companion.Tests;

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
        var hub = new BluetoothTabletHub(() => [device]);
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
        var hub = new BluetoothTabletHub(() => connected);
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

        IDeviceEndpointStream stream;
        try
        {
            stream = new BridgeEndpoint(tablet).Open();
        }
        catch (IOException ex) when (ex.Message.Contains("Input Monitoring"))
        {
            return; // the terminal running the tests has no permission
        }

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

    [Theory]
    [InlineData(63, 0, 0, 0x01)] // right to left
    [InlineData(63, 1, 0, 0x02)] // the line below is the next bit
    [InlineData(62, 0, 0, 0x04)]
    [InlineData(60, 1, 0, 0x80)]
    [InlineData(59, 0, 1, 0x01)] // 4 columns per byte
    [InlineData(0, 0, 15, 0x40)]
    [InlineData(63, 2, 16, 0x01)] // 16 bytes per two lines
    [InlineData(0, 31, 255, 0x80)]
    public void ButtonImage_UsesTheLayoutOfTheTablet(int x, int y, int index, byte value)
    {
        var expected = new byte[ButtonImage.EncodedLength];
        expected[index] = value;
        Assert.Equal(expected, new ButtonImage { [x, y] = true }.Encode());
    }

    [Fact]
    public async Task ButtonDisplays_SendLabelsAndOnlyUpdateChanges()
    {
        var device = new FakeEndpoint();
        string[] labels = ["Undo", "", "", "", "", "", "", ""];
        try
        {
            DisplaySettings.Configure(labels, 7);
            using var stream = new BridgeEndpoint(device).Open();
            stream.SetFeature([0x02, 0x02]);
            await Task.Delay(1000);

            var sent = device.Stream.Features.ToArray();
            Assert.Equal(2 + 8 * 6, sent.Length); // mode, brightness, 8 x (start, 4 chunks, stop)
            Assert.Equal([0x03, 0x00], sent[0]);
            Assert.Equal([0x20, 0x04, 10, 20, 7, 0, 0, 0, 0], sent[1]);
            Assert.Equal([0x21, 1], sent[2]);
            Assert.All(sent[3..7], (f, i) => Assert.True(f.Length == 67 && f[0] == 0x26 && f[1] == 0 && f[2] == i));
            Assert.Contains(sent[3..7], f => f[3..].Any(b => b != 0));
            Assert.Equal([0x21, 0], sent[7]);

            DisplaySettings.Configure(["Undo", "", "", "Brush", "", "", "", ""], 7);
            await Task.Delay(500);
            var update = device.Stream.Features.Skip(sent.Length).ToArray();
            Assert.Equal(6, update.Length);
            Assert.Equal(3, update[1][1]);
            var brush = update[1..5].SelectMany(f => f[3..]).ToArray();

            // The menu temporarily replaces the first labels, with the selected one first and in inverted colors
            var before = device.Stream.Features.Count;
            WheelModes.Configure([new("Up", "Down", "Brush"), new("Up", "Down", "Zoom"), new("", ""), new("Up", "Down", "Scroll")]);
            WheelModes.MenuDuration = TimeSpan.FromSeconds(1);
            WheelModes.PressButton();
            Assert.Equal(0, WheelModes.Index); // the first press only opens it
            await Task.Delay(400);
            var menu = device.Stream.Features.Skip(before).ToArray();
            Assert.Equal([0, 1, 3], menu.Where(f => f[0] == 0x26 && f[2] == 0).Select(f => (int)f[1]));
            Assert.Equal(brush.Select(b => (byte)~b), menu[1..5].SelectMany(f => f[3..]));

            // Each press within the time selects the next mode and starts over
            for (var expected = 1; expected <= 3; expected += 2)
            {
                await Task.Delay(500);
                WheelModes.PressButton();
                Assert.Equal(expected, WheelModes.Index);
                Assert.Equal(expected, Array.FindIndex(DisplaySettings.GetContent(), c => c.Inverted));
            }

            await Task.Delay(700);
            Assert.True(DisplaySettings.IsMenuOpen);
            await Task.Delay(900);
            Assert.False(DisplaySettings.IsMenuOpen);
            Assert.Equal(["Undo", "", "", "Brush", "", "", "", ""], DisplaySettings.GetContent().Select(c => c.Text));

            WheelModes.PressButton(); // opens it again
            Assert.Equal(3, WheelModes.Index);
            WheelModes.Configure([]);
            Assert.False(DisplaySettings.IsMenuOpen);
            WheelModes.MenuDuration = TimeSpan.Zero;
            DisplaySettings.RingLight = 0;
            await Task.Delay(400);

            // Applying settings disposes the tools and creates them again: nothing should flicker
            using var overrides = new LabelOverridesTool { Label1 = "Oops", Label4 = "-" };
            overrides.Initialize();
            await Task.Delay(400);
            before = device.Stream.Features.Count;
            overrides.Dispose();
            overrides.Initialize();
            await Task.Delay(400);
            Assert.Equal(before, device.Stream.Features.Count);
            Assert.Equal(["Oops", "", "", "", "", "", "", ""], DisplaySettings.GetContent().Select(c => c.Text));
        }
        finally
        {
            DisplaySettings.Configure(Enumerable.Repeat("", 8).ToArray(), 10);
        }
    }

    [Theory]
    [InlineData("Undo")]
    [InlineData("Zoom in")]
    [InlineData("⌘Z")]
    [InlineData("⌃⌥⇧⌘K")]
    [InlineData("Brush size up")]
    [InlineData("Transformation")]
    public void Label_IsRenderedInsideTheDisplay(string text)
    {
        var image = LabelRenderer.Render(text);
        var output = new System.Text.StringBuilder(text + "\n");
        var lit = 0;
        for (var y = 0; y < ButtonImage.Height; y++, output.AppendLine())
            for (var x = 0; x < ButtonImage.Width; x++)
            {
                output.Append(image[x, y] ? '#' : '.');
                lit += image[x, y] ? 1 : 0;
            }
        Console.WriteLine(output);
        Assert.InRange(lit, 25, ButtonImage.Width * ButtonImage.Height / 2);
    }

    /// <summary>Updating the plugin in a running OpenTabletDriver leaves the previous version loaded.</summary>
    [Fact]
    public async Task LiveUpdate_OnlyKeepsTheLatestHub()
    {
        using var driver = CreateDriver(new FakeHub());
        var root = driver.CompositeDeviceHub;
        Type? latest = null;

        for (var i = 0; i < 3; i++)
        {
            var context = new System.Runtime.Loader.AssemblyLoadContext($"Version {i}");
            latest = context.LoadFromAssemblyPath(typeof(CompanionTool).Assembly.Location).GetType(typeof(CompanionTool).FullName!)!;
            var tool = Activator.CreateInstance(latest)!;
            latest.GetProperty(nameof(CompanionTool.Driver))!.SetValue(tool, driver);
            Assert.True((bool)latest.GetMethod(nameof(CompanionTool.Initialize))!.Invoke(tool, null)!);
            await Task.Delay(1500);
        }

        await Task.Delay(4500); // several rounds of all timers
        var hub = Assert.Single(root.DeviceHubs, h => h is not FakeHub);
        Assert.Equal(latest!.Assembly, hub.GetType().Assembly);
    }

    [Fact]
    public void ShortPacket_HasTwoReports()
    {
        Assert.True(BluetoothPacket.TryUnpack([0x03, .. Pen, .. Aux, 0x9B], out var reports, out var battery));
        Assert.Equal([Pen, Aux], reports);
        Assert.Equal(new BatteryState(45, true), battery);
    }

    [Fact]
    public void Battery_IgnoresTogglingChargingBit()
    {
        // Alternating values sent by the real tablet while plugged in
        Assert.True(BluetoothPacket.TryUnpack([0x04, .. Pen, .. Pen, .. Pen, 0x94], out _, out var first));
        Assert.True(BluetoothPacket.TryUnpack([0x04, .. Pen, .. Pen, .. Pen, 0x9C], out _, out var second));
        Assert.Equal(new BatteryState(60, true), first);
        Assert.Equal(first, second);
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
