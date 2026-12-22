using System.Runtime.InteropServices;

namespace Intuos4BluetoothBridge;

internal static unsafe partial class IOKit
{
    private const string Kit = "/System/Library/Frameworks/IOKit.framework/IOKit";
    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    private const uint Utf8 = 0x08000100;
    private const nint SInt32Type = 3;

    public const int NotPermitted = unchecked((int)0xE00002E2);
    public const int FeatureReport = 2;
    public const int OutputReport = 1;

    [LibraryImport(Kit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint IOServiceMatching(string name);
    [LibraryImport(Kit)]
    private static partial nint IORegistryEntryIDMatching(ulong id);
    [LibraryImport(Kit)]
    private static partial int IOServiceGetMatchingServices(uint port, nint matching, out uint iterator);
    [LibraryImport(Kit)]
    private static partial uint IOServiceGetMatchingService(uint port, nint matching);
    [LibraryImport(Kit)]
    private static partial uint IOIteratorNext(uint iterator);
    [LibraryImport(Kit)]
    private static partial int IOObjectRelease(uint obj);
    [LibraryImport(Kit)]
    private static partial int IORegistryEntryGetRegistryEntryID(uint entry, out ulong id);
    [LibraryImport(Kit)]
    private static partial nint IOHIDDeviceCreate(nint allocator, uint service);
    [LibraryImport(Kit)]
    public static partial int IOHIDDeviceOpen(nint device, uint options);
    [LibraryImport(Kit)]
    public static partial int IOHIDDeviceClose(nint device, uint options);
    [LibraryImport(Kit)]
    public static partial int IOHIDDeviceSetReport(nint device, int type, nint id, byte* report, nint length);
    [LibraryImport(Kit)]
    public static partial int IOHIDDeviceGetReport(nint device, int type, nint id, byte* report, ref nint length);
    [LibraryImport(Kit)]
    public static partial void IOHIDDeviceRegisterInputReportCallback(nint device, byte* buffer, nint length,
        delegate* unmanaged<nint, int, nint, int, uint, byte*, nint, void> callback, nint context);
    [LibraryImport(Kit)]
    public static partial void IOHIDDeviceRegisterRemovalCallback(nint device,
        delegate* unmanaged<nint, int, nint, void> callback, nint context);
    [LibraryImport(Kit)]
    public static partial void IOHIDDeviceScheduleWithRunLoop(nint device, nint loop, nint mode);
    [LibraryImport(Kit)]
    public static partial void IOHIDDeviceUnscheduleFromRunLoop(nint device, nint loop, nint mode);

    [LibraryImport(CF)]
    public static partial nint CFRunLoopGetCurrent();
    [LibraryImport(CF)]
    public static partial int CFRunLoopRunInMode(nint mode, double seconds, [MarshalAs(UnmanagedType.U1)] bool returnAfterSourceHandled);
    [LibraryImport(CF)]
    public static partial void CFRelease(nint obj);
    [LibraryImport(CF, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint CFStringCreateWithCString(nint allocator, string value, uint encoding);
    [LibraryImport(CF)]
    private static partial nint CFNumberCreate(nint allocator, nint type, int* value);
    [LibraryImport(CF)]
    private static partial void CFDictionarySetValue(nint dictionary, nint key, nint value);

    // Never released, lives as long as the process
    public static readonly nint DefaultMode = CFStringCreateWithCString(0, "kCFRunLoopDefaultMode", Utf8);

    /// <summary>
    /// Finds HID devices by registry ID. HidSharp uses registry paths instead, which are the same for
    /// every Bluetooth device on current versions of macOS, and so it is unable to see any of them.
    /// </summary>
    public static List<ulong> FindDevices(int vendorId, int productId)
    {
        var ids = new List<ulong>();
        var matching = IOServiceMatching("IOHIDDevice");
        SetNumber(matching, "VendorID", vendorId);
        SetNumber(matching, "ProductID", productId);

        // Consumes the dictionary
        if (IOServiceGetMatchingServices(0, matching, out var iterator) != 0)
            return ids;

        for (uint service; (service = IOIteratorNext(iterator)) != 0; IOObjectRelease(service))
        {
            if (IORegistryEntryGetRegistryEntryID(service, out var id) == 0)
                ids.Add(id);
        }

        IOObjectRelease(iterator);
        return ids;
    }

    public static nint CreateDevice(ulong id)
    {
        var service = IOServiceGetMatchingService(0, IORegistryEntryIDMatching(id));
        if (service == 0)
            return 0;

        var device = IOHIDDeviceCreate(0, service);
        IOObjectRelease(service);
        return device;
    }

    private static void SetNumber(nint dictionary, string key, int value)
    {
        var cfKey = CFStringCreateWithCString(0, key, Utf8);
        var cfValue = CFNumberCreate(0, SInt32Type, &value);
        CFDictionarySetValue(dictionary, cfKey, cfValue);
        CFRelease(cfKey);
        CFRelease(cfValue);
    }
}
