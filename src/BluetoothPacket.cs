namespace Intuos4BluetoothBridge;

/// <summary>
/// Bluetooth framing of the Intuos4 Wireless (PTK-540WL), as documented by the Linux
/// kernel driver (wacom_intuos_bt_irq in drivers/hid/wacom_wac.c):
///   0x03: [id] [10 byte report] x2 [power]
///   0x04: [id] [10 byte report] x3 [power]
/// Each 10 byte report is identical to a report sent over USB, including its own report ID.
/// </summary>
internal static class BluetoothPacket
{
    public const int ReportLength = 10;

    private static readonly int[] BatteryLevels = { 1, 15, 30, 45, 60, 70, 85, 100 };

    public static bool TryUnpack(byte[] packet, out List<byte[]> reports, out BatteryState battery)
    {
        reports = new List<byte[]>(3);
        battery = default;

        if (packet.Length == 0)
            return false;

        var count = packet[0] switch
        {
            0x03 => 2,
            0x04 => 3,
            _ => 0
        };

        var powerIndex = 1 + count * ReportLength;
        if (count == 0 || packet.Length <= powerIndex)
            return false;

        for (var i = 0; i < count; i++)
        {
            var start = 1 + i * ReportLength;
            if (packet[start] != 0) // unused slot
                reports.Add(packet[start..(start + ReportLength)]);
        }

        var power = packet[powerIndex];
        // Bit 3 indicates charging, but it keeps toggling while the tablet is plugged in
        battery = new BatteryState(BatteryLevels[power & 0x07], (power & 0x10) != 0);
        return true;
    }
}

internal readonly record struct BatteryState(int Level, bool PluggedIn);
