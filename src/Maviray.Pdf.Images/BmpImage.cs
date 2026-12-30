using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A BMP file, read at the call (spec BP-01): its headers, palette and pixels are checked, and what the PDF needs is kept: the
/// palette, the pixels as they are stored, and the colour profile. It is written as a palette image at its own bit depth, or
/// as RGB at 8 bits, with a soft mask where an alpha means something.
/// </summary>
internal sealed class BmpImage : DecodedImage
{
    private readonly BmpHeader _header;
    private readonly byte[] _data;

    private BmpImage(
        string digest, BmpHeader header, SampleLayout layout, byte[] data, (IccProfile? Profile, string? Reason) profile)
        : base(digest, header.Width, header.Height, 1, header.HorizontalResolution, header.VerticalResolution, profile.Profile, profile.Reason)
    {
        _header = header;
        _data = data;
        Layout = layout;
    }

    public override string Format => "BMP";

    public override SampleLayout Layout { get; }

    /// <summary>Reads <paramref name="file"/>, which must start with BMP's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file is of a kind the library doesn't read, or takes more than 256 MiB
    /// decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static new BmpImage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var header = BmpHeader.Read(file);
        var layout = header.Bits <= 8
            ? new SampleLayout(header.Width, header.Height, 1, header.Bits, 0, default)
            : new SampleLayout(header.Width, header.Height, 3, 8, header.Masks[3] == 0 ? 0 : 8, default);
        CheckSize("BMP", layout.Size);

        var palette = ReadPalette(file, header);
        var data = ReadPixels(file, header);
        if (header.Bits <= 8)
        {
            layout = layout with { Palette = palette };
        }
        else if (!HasTransparency(data, header))
        {
            layout = layout with { MaskBits = 0 };
        }

        return new BmpImage(Convert.ToHexStringLower(SHA256.HashData(file)), header, layout, data, ReadProfile(file, header));
    }

    /// <summary>The error for a damaged file, with what is wrong with it.</summary>
    internal static InvalidDataException Damaged(string problem) => new($"The BMP is damaged: {problem}.");

    /// <summary>The error for a pixel whose colour the palette doesn't have.</summary>
    internal static InvalidDataException PastThePalette(int index, int colours) =>
        Damaged($"it has colour {index} of a palette of {colours}");

    public override (byte[] Colour, byte[]? Mask) Decode()
    {
        var rowBytes = (int)Layout.RowBytes;
        var colour = new byte[rowBytes * PixelHeight];
        if (_header.RunLengths)
        {
            _ = BmpRunLengths.Read(_data, 0, _header, colour, rowBytes);
            return (colour, null);
        }

        var mask = HasSoftMask ? new byte[PixelWidth * PixelHeight] : null;
        for (var y = 0; y < PixelHeight; y++)
        {
            var stored = StoredRow(_data, _header, _header.TopDown ? y : PixelHeight - 1 - y);
            var row = colour.AsSpan(y * rowBytes, rowBytes);
            if (_header.Bits <= 8)
            {
                // Packed as PDF packs them, but for the bits after the last pixel, which are 0 in the PDF.
                stored.CopyTo(row);
                row[^1] &= (byte)(0xFF << (int)((8L * rowBytes) - ((long)PixelWidth * _header.Bits)));
            }
            else
            {
                Separate(stored, row, mask is null ? [] : mask.AsSpan(y * PixelWidth, PixelWidth));
            }
        }

        if (mask is not null)
        {
            HiddenColours.Spread(mask, PixelWidth, colour);
        }

        return (colour, mask);
    }

    // The colours the pixels can use, as RGB.
    private static byte[] ReadPalette(ReadOnlySpan<byte> file, BmpHeader header)
    {
        if (header.ColourLength * header.Colours > file.Length - header.PaletteStart)
        {
            throw Damaged("its palette runs past the end of the file");
        }

        var palette = new byte[3 * header.Colours];
        for (var i = 0; i < header.Colours; i++)
        {
            var colour = file.Slice(header.PaletteStart + (header.ColourLength * i), 3);
            (palette[3 * i], palette[(3 * i) + 1], palette[(3 * i) + 2]) = (colour[2], colour[1], colour[0]);
        }

        return palette;
    }

    // The pixels as they are stored: whole rows but for the padding of the last, which many files leave out, or run lengths.
    private static byte[] ReadPixels(ReadOnlySpan<byte> file, BmpHeader header)
    {
        var length = header.RunLengths ? 0 : (Stride(header) * (header.Height - 1)) + RowLength(header);
        if (header.PixelStart + length > file.Length)
        {
            throw Damaged("its pixels run past the end of the file");
        }

        var start = (int)header.PixelStart;
        if (header.RunLengths)
        {
            return file[start..BmpRunLengths.Read(file, start, header, null, 0)].ToArray();
        }

        var data = file.Slice(start, (int)length).ToArray();
        if (header.Bits <= 8 && header.Colours < 1 << header.Bits)
        {
            CheckIndices(data, header);
        }

        return data;
    }

    private static void CheckIndices(ReadOnlySpan<byte> data, BmpHeader header)
    {
        for (var stored = 0; stored < header.Height; stored++)
        {
            var row = StoredRow(data, header, stored);
            if (header.Bits == 8 && !row.ContainsAnyInRange((byte)header.Colours, byte.MaxValue))
            {
                continue;
            }

            for (var x = 0; x < header.Width; x++)
            {
                var bit = (long)x * header.Bits;
                var index = (row[(int)(bit / 8)] >> (8 - header.Bits - (int)(bit % 8))) & ((1 << header.Bits) - 1);
                if (index >= header.Colours)
                {
                    throw PastThePalette(index, header.Colours);
                }
            }
        }
    }

    // Whether an alpha hides something: not all of them are full, and not all are 0, as programs leave them that write the
    // mask without using it.
    private static bool HasTransparency(ReadOnlySpan<byte> data, BmpHeader header)
    {
        var alpha = header.Masks[3];
        if (alpha == 0)
        {
            return false;
        }

        var (any, all) = (0u, alpha);
        for (var stored = 0; stored < header.Height; stored++)
        {
            var row = StoredRow(data, header, stored);
            for (var at = 0; at < row.Length; at += header.Bits / 8)
            {
                var pixel = Pixel(row[at..], header.Bits);
                any |= pixel & alpha;
                all &= pixel;
            }
        }

        return any != 0 && all != alpha;
    }

    // The profile embedded in the file. A linked one, or calibrated colours, are ignored (BP-01). One that can't be used gives
    // the reason, and the image is drawn without it.
    private static (IccProfile? Profile, string? Reason) ReadProfile(ReadOnlySpan<byte> file, BmpHeader header)
    {
        if (header.Profile is not { } place)
        {
            return (null, null);
        }

        if (place.Start + place.Length > file.Length)
        {
            return (null, "the profile is damaged: it runs past the end of the file");
        }

        var profile = IccProfile.Check(file.Slice((int)place.Start, (int)place.Length).ToArray(), 3, out var problem);
        return (profile, problem);
    }

    // A row's pixels taken apart: their colours to 8 bits each, and their alphas where the image has a mask.
    private void Separate(ReadOnlySpan<byte> stored, Span<byte> colours, Span<byte> alphas)
    {
        var masks = _header.Masks;
        var (red, green, blue, alpha) = (new Channel(masks[0]), new Channel(masks[1]), new Channel(masks[2]), new Channel(masks[3]));
        for (var x = 0; x < PixelWidth; x++)
        {
            var pixel = Pixel(stored[(x * (_header.Bits / 8))..], _header.Bits);
            colours[3 * x] = red.Of(pixel);
            colours[(3 * x) + 1] = green.Of(pixel);
            colours[(3 * x) + 2] = blue.Of(pixel);
            if (!alphas.IsEmpty)
            {
                alphas[x] = alpha.Of(pixel);
            }
        }
    }

    // A pixel of 2, 3 or 4 bytes, the lowest first.
    private static uint Pixel(ReadOnlySpan<byte> bytes, int bits) => bits switch
    {
        16 => BinaryPrimitives.ReadUInt16LittleEndian(bytes),
        24 => bytes[0] | ((uint)bytes[1] << 8) | ((uint)bytes[2] << 16),
        _ => BinaryPrimitives.ReadUInt32LittleEndian(bytes),
    };

    private static ReadOnlySpan<byte> StoredRow(ReadOnlySpan<byte> data, BmpHeader header, int stored) =>
        data.Slice((int)(Stride(header) * stored), (int)RowLength(header));

    // A row's bytes, and those with its padding to four.
    private static long RowLength(BmpHeader header) => (((long)header.Width * header.Bits) + 7) / 8;

    private static long Stride(BmpHeader header) => (RowLength(header) + 3) / 4 * 4;

    // One of a pixel's colours, or its alpha: the bits of a mask, scaled to 8 and rounded to the nearest.
    private readonly struct Channel(uint mask)
    {
        private readonly int _shift = mask == 0 ? 0 : BitOperations.TrailingZeroCount(mask);
        private readonly ulong _top = mask == 0 ? 0 : mask >> BitOperations.TrailingZeroCount(mask);

        public byte Of(uint pixel)
        {
            var value = (ulong)((pixel & mask) >> _shift);
            return _top is 0 or 255 ? (byte)value : (byte)(((510 * value) + _top) / (2 * _top));
        }
    }
}
