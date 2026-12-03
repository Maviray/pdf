using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Decodes a PNG that PDF can't read as it is (spec IM-06) into its colour samples and its soft mask. The colour keeps
/// its colour type and bit depth, without alpha, in rows padded to the byte with 0 bits. The mask is the alpha channel
/// at its bit depth, or <c>tRNS</c> at 8 bits: 0 where a pixel matches the key, or its palette entry's alpha.
/// </summary>
internal static class PngDecoder
{
    public static (byte[] Colour, byte[]? Mask, int MaskBits) Decode(PngImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var header = image.Header;
        var depth = header.BitDepth;
        var channels = header.Channels;
        var colourChannels = header.HasAlpha ? channels - 1 : channels;
        var colourRowBytes = checked((int)((((long)header.Width * colourChannels * depth) + 7) / 8));
        var colour = new byte[checked(colourRowBytes * header.Height)];
        var transparency = image.Transparency.Span.ToArray();
        var sampleBytes = depth / 8;
        byte[]? mask = header.HasAlpha
            ? new byte[checked(header.Width * header.Height * sampleBytes)]
            : transparency.Length > 0 ? new byte[checked(header.Width * header.Height)] : null;

        // Each pass's width, worked out once, not once a row.
        var widths = new int[Adam7.Passes];
        for (var pass = 0; pass < Adam7.Passes; pass++)
        {
            widths[pass] = header.Interlaced ? Adam7.PassSize(pass, header.Width, header.Height).Width : header.Width;
        }

        PngRows.Read(header, image.ImageData, (pass, row, data) =>
        {
            var width = widths[pass];
            var (y, first, step) = header.Interlaced
                ? (Adam7.FirstRow(pass) + (row * Adam7.RowStep(pass)), Adam7.FirstColumn(pass), Adam7.ColumnStep(pass))
                : (row, 0, 1);
            for (var i = 0; i < width; i++)
            {
                var x = first + (i * step);
                var pixel = (y * header.Width) + x;
                if (depth >= 8)
                {
                    // Whole bytes: the colour channels to the colour, and alpha, last, to the mask.
                    var source = data.Slice(i * channels * sampleBytes, channels * sampleBytes);
                    source[..(colourChannels * sampleBytes)].CopyTo(colour.AsSpan((y * colourRowBytes) + (x * colourChannels * sampleBytes)));
                    if (header.HasAlpha)
                    {
                        source[(colourChannels * sampleBytes)..].CopyTo(mask.AsSpan(pixel * sampleBytes));
                    }
                    else if (mask is not null)
                    {
                        mask[pixel] = Alpha(header, transparency, source, sampleBytes);
                    }
                }
                else
                {
                    // One channel of 1, 2 or 4 bits: unpacked from the pass's row, packed again at x.
                    var bit = i * depth;
                    var value = (data[bit / 8] >> (8 - depth - (bit % 8))) & ((1 << depth) - 1);
                    var at = x * depth;
                    colour[(y * colourRowBytes) + (at / 8)] |= (byte)(value << (8 - depth - (at % 8)));
                    if (mask is not null)
                    {
                        mask[pixel] = header.ColourType == 3
                            ? value < transparency.Length ? transparency[value] : (byte)255
                            : value == BinaryPrimitives.ReadUInt16BigEndian(transparency) ? (byte)0 : (byte)255;
                    }
                }
            }
        });

        return (colour, mask, header.HasAlpha ? depth : 8);
    }

    // A whole-byte pixel's tRNS alpha: its palette entry's, or 0 where grey or RGB matches the key at the bit depth.
    private static byte Alpha(PngHeader header, byte[] transparency, ReadOnlySpan<byte> pixel, int sampleBytes)
    {
        if (header.ColourType == 3)
        {
            return pixel[0] < transparency.Length ? transparency[pixel[0]] : (byte)255;
        }

        for (var channel = 0; channel < header.Channels; channel++)
        {
            var sample = sampleBytes == 2 ? BinaryPrimitives.ReadUInt16BigEndian(pixel[(channel * 2)..]) : pixel[channel];
            if (sample != BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(channel * 2)))
            {
                return 255;
            }
        }

        return 0;
    }
}
