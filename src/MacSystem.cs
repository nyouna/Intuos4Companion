using System.Runtime.InteropServices;

namespace Intuos4Companion;

internal static unsafe partial class MacSystem
{
    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    private const uint OnScreenOnly = 1, ExcludeDesktop = 16;
    private const uint Utf8 = 0x08000100;
    private const nint SInt32Type = 3;

    private static readonly nint LayerKey = CFStringCreateWithCString(0, "kCGWindowLayer", Utf8);
    private static readonly nint OwnerKey = CFStringCreateWithCString(0, "kCGWindowOwnerName", Utf8);

    /// <summary>Position of the cursor, relative to the top left of the primary display.</summary>
    public static (double X, double Y) GetCursorPosition()
    {
        var cursorEvent = CGEventCreate(0);
        var point = CGEventGetLocation(cursorEvent);
        IOKit.CFRelease(cursorEvent);
        return (point.X, point.Y);
    }

    /// <summary>Bounds of the active displays, starting with the primary one, which is at 0,0.</summary>
    public static (double X, double Y, double Width, double Height)[] GetDisplays()
    {
        const int max = 16;
        var ids = stackalloc uint[max];
        if (CGGetActiveDisplayList(max, ids, out var count) != 0)
            return [];

        var displays = new (double, double, double, double)[count];
        for (var i = 0; i < count; i++)
        {
            var bounds = CGDisplayBounds(ids[i]);
            displays[i] = (bounds.X, bounds.Y, bounds.Width, bounds.Height);
        }

        return displays;
    }

    /// <summary>Name of the application that owns the frontmost regular window.</summary>
    public static string? GetFrontApplication()
    {
        var windows = CGWindowListCopyWindowInfo(OnScreenOnly | ExcludeDesktop, 0);
        if (windows == 0)
            return null;

        try
        {
            // Ordered from front to back
            for (nint i = 0; i < CFArrayGetCount(windows); i++)
            {
                var window = CFArrayGetValueAtIndex(windows, i);
                var layer = CFDictionaryGetValue(window, LayerKey);
                if (layer == 0 || !CFNumberGetValue(layer, SInt32Type, out var value) || value != 0)
                    continue; // menu bar, Dock, overlays

                var owner = CFDictionaryGetValue(window, OwnerKey);
                var buffer = stackalloc byte[512];
                return owner != 0 && CFStringGetCString(owner, buffer, 512, Utf8) ? Marshal.PtrToStringUTF8((nint)buffer) : null;
            }

            return null;
        }
        finally
        {
            IOKit.CFRelease(windows);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public double X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public double X, Y, Width, Height;
    }

    [LibraryImport(CG)]
    private static partial int CGGetActiveDisplayList(uint max, uint* displays, out uint count);
    [LibraryImport(CG)]
    private static partial Rect CGDisplayBounds(uint display);
    [LibraryImport(CG)]
    private static partial nint CGEventCreate(nint source);
    [LibraryImport(CG)]
    private static partial Point CGEventGetLocation(nint cgEvent);
    [LibraryImport(CG)]
    private static partial nint CGWindowListCopyWindowInfo(uint options, uint relativeTo);
    [LibraryImport(CF)]
    private static partial nint CFArrayGetCount(nint array);
    [LibraryImport(CF)]
    private static partial nint CFArrayGetValueAtIndex(nint array, nint index);
    [LibraryImport(CF)]
    private static partial nint CFDictionaryGetValue(nint dictionary, nint key);
    [LibraryImport(CF)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool CFNumberGetValue(nint number, nint type, out int value);
    [LibraryImport(CF, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint CFStringCreateWithCString(nint allocator, string value, uint encoding);
    [LibraryImport(CF)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool CFStringGetCString(nint text, byte* buffer, nint length, uint encoding);
}
