using System.Runtime.InteropServices;

namespace Intuos4BluetoothBridge;

/// <summary>
/// Draws button labels using CoreText in a small, thin font, on one or two lines.
/// </summary>
internal static unsafe partial class LabelRenderer
{
    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CT = "/System/Library/Frameworks/CoreText.framework/CoreText";

    // Its strokes are exactly one pixel wide at this size, without gaps or uneven spacing
    private const string FontName = "Verdana";
    private const int FontSize = 11;
    private const int MinFontSize = 8; // for labels that don't fit otherwise
    private const int Margin = 1;

    public static ButtonImage Render(string text)
    {
        var image = new ButtonImage();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
            return image;

        var pixels = new byte[ButtonImage.Width * ButtonImage.Height];
        fixed (byte* ptr = pixels)
        {
            var colorSpace = CGColorSpaceCreateDeviceGray();
            var context = CGBitmapContextCreate(ptr, ButtonImage.Width, ButtonImage.Height, 8, ButtonImage.Width, colorSpace, 0);
            CGContextSetGrayFillColor(context, 1, 1);
            CGContextSetShouldAntialias(context, false);
            CGContextSetShouldSubpixelPositionFonts(context, false);
            CGContextSetShouldSubpixelQuantizeFonts(context, false);
            Draw(context, words);
            CGContextRelease(context);
            CGColorSpaceRelease(colorSpace);
        }

        for (var y = 0; y < ButtonImage.Height; y++)
            for (var x = 0; x < ButtonImage.Width; x++)
                image[x, y] = pixels[y * ButtonImage.Width + x] >= 128;

        return image;
    }

    private static void Draw(nint context, string[] words)
    {
        var layouts = new List<string[]> { new[] { string.Join(' ', words) } };
        for (var i = 1; i < words.Length; i++)
            layouts.Add([string.Join(' ', words[..i]), string.Join(' ', words[i..])]);

        for (var size = FontSize; ; size--)
        {
            foreach (var layout in layouts)
            {
                // The smallest size is used even if it doesn't fit, cutting off the end
                if (TryDraw(context, layout, size, force: size == MinFontSize))
                    return;
            }
        }
    }

    private static bool TryDraw(nint context, string[] texts, int size, bool force)
    {
        var lines = texts.Select(t => new Line(t, size)).ToArray();
        try
        {
            var height = lines.Sum(l => l.Ascent + l.Descent);
            if (!force && (height > ButtonImage.Height || lines.Any(l => l.Width > ButtonImage.Width - 2 * Margin)))
                return false;

            // The origin is at the bottom left
            var top = (ButtonImage.Height + height) / 2;
            foreach (var line in lines)
            {
                var x = Math.Max(Margin, (ButtonImage.Width - line.Width) / 2);
                CGContextSetTextPosition(context, Math.Round(x), Math.Round(top - line.Ascent));
                CTLineDraw(line.Handle, context);
                top -= line.Ascent + line.Descent;
            }

            return true;
        }
        finally
        {
            foreach (var line in lines)
                IOKit.CFRelease(line.Handle);
        }
    }

    private readonly struct Line
    {
        public readonly nint Handle;
        public readonly double Width, Ascent, Descent;

        public Line(string text, double size)
        {
            var font = CTFontCreateWithName(Font, size, 0);
            var attributes = CFDictionaryCreateMutable(0, 0, KeyCallbacks, ValueCallbacks);
            CFDictionarySetValue(attributes, FontAttribute, font);
            CFDictionarySetValue(attributes, ColorFromContextAttribute, True);

            var cfText = CreateString(text);
            var attributed = CFAttributedStringCreate(0, cfText, attributes);

            Handle = CTLineCreateWithAttributedString(attributed);
            Width = CTLineGetTypographicBounds(Handle, out Ascent, out Descent, out _);

            IOKit.CFRelease(attributed);
            IOKit.CFRelease(cfText);
            IOKit.CFRelease(attributes);
            IOKit.CFRelease(font);
        }
    }

    private static readonly nint Font = CreateString(FontName);
    private static readonly nint KeyCallbacks = Symbol(CF, "kCFTypeDictionaryKeyCallBacks");
    private static readonly nint ValueCallbacks = Symbol(CF, "kCFTypeDictionaryValueCallBacks");
    private static readonly nint True = *(nint*)Symbol(CF, "kCFBooleanTrue");
    private static readonly nint FontAttribute = *(nint*)Symbol(CT, "kCTFontAttributeName");
    private static readonly nint ColorFromContextAttribute = *(nint*)Symbol(CT, "kCTForegroundColorFromContextAttributeName");

    private static nint CreateString(string text)
    {
        fixed (char* chars = text)
            return CFStringCreateWithCharacters(0, chars, text.Length);
    }

    private static nint Symbol(string library, string name) => NativeLibrary.GetExport(NativeLibrary.Load(library), name);

    [LibraryImport(CF)]
    private static partial nint CFStringCreateWithCharacters(nint allocator, char* chars, nint length);
    [LibraryImport(CF)]
    private static partial nint CFAttributedStringCreate(nint allocator, nint text, nint attributes);
    [LibraryImport(CF)]
    private static partial nint CFDictionaryCreateMutable(nint allocator, nint capacity, nint keyCallbacks, nint valueCallbacks);
    [LibraryImport(CF)]
    private static partial void CFDictionarySetValue(nint dictionary, nint key, nint value);
    [LibraryImport(CG)]
    private static partial nint CGColorSpaceCreateDeviceGray();
    [LibraryImport(CG)]
    private static partial void CGColorSpaceRelease(nint colorSpace);
    [LibraryImport(CG)]
    private static partial nint CGBitmapContextCreate(byte* data, nint width, nint height, nint bits, nint stride, nint colorSpace, uint info);
    [LibraryImport(CG)]
    private static partial void CGContextRelease(nint context);
    [LibraryImport(CG)]
    private static partial void CGContextSetGrayFillColor(nint context, double gray, double alpha);
    [LibraryImport(CG)]
    private static partial void CGContextSetShouldAntialias(nint context, [MarshalAs(UnmanagedType.U1)] bool value);
    [LibraryImport(CG)]
    private static partial void CGContextSetShouldSubpixelPositionFonts(nint context, [MarshalAs(UnmanagedType.U1)] bool value);
    [LibraryImport(CG)]
    private static partial void CGContextSetShouldSubpixelQuantizeFonts(nint context, [MarshalAs(UnmanagedType.U1)] bool value);
    [LibraryImport(CG)]
    private static partial void CGContextSetTextPosition(nint context, double x, double y);
    [LibraryImport(CT)]
    private static partial nint CTFontCreateWithName(nint name, double size, nint matrix);
    [LibraryImport(CT)]
    private static partial nint CTLineCreateWithAttributedString(nint text);
    [LibraryImport(CT)]
    private static partial double CTLineGetTypographicBounds(nint line, out double ascent, out double descent, out double leading);
    [LibraryImport(CT)]
    private static partial void CTLineDraw(nint line, nint context);
}
