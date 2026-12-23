namespace Intuos4Companion;

/// <summary>
/// A black and white image for one of the button displays.
/// </summary>
internal sealed class ButtonImage
{
    public const int Width = 64;
    public const int Height = 32;
    public const int EncodedLength = Width * Height / 8;

    private readonly bool[] _pixels = new bool[Width * Height];

    public bool this[int x, int y]
    {
        get => _pixels[y * Width + x];
        set => _pixels[y * Width + x] = value;
    }

    public ButtonImage Invert()
    {
        var inverted = new ButtonImage();
        for (var i = 0; i < _pixels.Length; i++)
            inverted._pixels[i] = !_pixels[i];
        return inverted;
    }

    /// <summary>
    /// Encodes the image in the format used by the tablet over Bluetooth. Every two lines are sent
    /// as 16 bytes, from right to left. Each byte covers 4 columns, with 2 bits per column: the
    /// pixel of the first line, then the one below it, starting from the lowest bits.
    /// </summary>
    /// <remarks>
    /// Determined from what a real PTK-540WL displays. It differs from the bit order given for
    /// button_rawimg in Documentation/ABI/testing/sysfs-driver-wacom of the Linux kernel.
    /// </remarks>
    public byte[] Encode()
    {
        var data = new byte[EncodedLength];

        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (!this[x, y])
                    continue;

                var column = Width - 1 - x;
                var index = y / 2 * (Width / 4) + column / 4;
                data[index] |= (byte)(1 << (column % 4 * 2 + y % 2));
            }
        }

        return data;
    }
}
