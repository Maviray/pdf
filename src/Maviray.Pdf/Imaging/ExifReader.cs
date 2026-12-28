using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Reads the orientation and the resolution from an Exif <c>APP1</c> block (spec IM-02, IM-03): the TIFF structure after
/// <c>Exif\0\0</c>, which a WebP has alone, and only its IFD0. The block is metadata of an image that is whole without
/// it, so it never throws: a block whose structure is damaged, its header, IFD0's offset or its entry count, gives
/// orientation 1 and no resolution (P2.11 plan, ruling 8). A value that means nothing, such as a resolution of 0/0 or one outside the block,
/// gives only no resolution, so an intact orientation still counts, as browsers read it (P2.11 review).
/// </summary>
internal static class ExifReader
{
    private const ushort OrientationTag = 0x0112;
    private const ushort XResolutionTag = 0x011A;
    private const ushort YResolutionTag = 0x011B;
    private const ushort ResolutionUnitTag = 0x0128;
    private const ushort Short = 3;
    private const ushort Rational = 5;

    private static readonly ExifData None = new(1, null, null);

    /// <summary>What <paramref name="app1Payload"/>, an <c>APP1</c> segment's payload, says.</summary>
    public static ExifData Read(ReadOnlySpan<byte> app1Payload) =>
        app1Payload.StartsWith("Exif\0\0"u8) ? ReadTiff(app1Payload[6..]) : None;

    /// <summary>What <paramref name="tiff"/>, the TIFF structure without <c>Exif\0\0</c> before it, says.</summary>
    public static ExifData ReadTiff(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8)
        {
            return None;
        }

        bool bigEndian;
        if (tiff[0] == 'I' && tiff[1] == 'I')
        {
            bigEndian = false;
        }
        else if (tiff[0] == 'M' && tiff[1] == 'M')
        {
            bigEndian = true;
        }
        else
        {
            return None;
        }

        // IFD0 starts after the header, and its count and entries lie inside the block.
        var ifd = UInt32(tiff, 4, bigEndian);
        if (UInt16(tiff, 2, bigEndian) != 42 || ifd < 8 || ifd > tiff.Length - 2)
        {
            return None;
        }

        var count = UInt16(tiff, (int)ifd, bigEndian);
        if (ifd + 2 + (count * 12L) > tiff.Length)
        {
            return None;
        }

        var orientation = 1;
        double? x = null;
        double? y = null;
        var unit = 2;
        for (var i = 0; i < count; i++)
        {
            var entry = (int)ifd + 2 + (i * 12);
            var tag = UInt16(tiff, entry, bigEndian);
            var type = UInt16(tiff, entry + 2, bigEndian);
            if (UInt32(tiff, entry + 4, bigEndian) == 0)
            {
                continue;
            }

            switch (tag)
            {
                case OrientationTag when type == Short:
                    var value = UInt16(tiff, entry + 8, bigEndian);
                    orientation = value is >= 1 and <= 8 ? value : 1;
                    break;
                case XResolutionTag or YResolutionTag when type == Rational:
                    var offset = UInt32(tiff, entry + 8, bigEndian);
                    if (offset > tiff.Length - 8L)
                    {
                        continue;
                    }

                    var denominator = UInt32(tiff, (int)offset + 4, bigEndian);
                    if (denominator == 0)
                    {
                        continue;
                    }

                    var resolution = (double)UInt32(tiff, (int)offset, bigEndian) / denominator;
                    if (tag == XResolutionTag)
                    {
                        x = resolution;
                    }
                    else
                    {
                        y = resolution;
                    }

                    break;
                case ResolutionUnitTag when type == Short:
                    unit = UInt16(tiff, entry + 8, bigEndian);
                    break;
            }
        }

        // Unit 2 is the inch and 3 the centimetre. Unit 1 has no absolute unit, so its values are only an aspect ratio.
        return x > 0 && y > 0 && unit is 2 or 3
            ? new ExifData(orientation, x * (unit == 3 ? 2.54 : 1), y * (unit == 3 ? 2.54 : 1))
            : new ExifData(orientation, null, null);
    }

    private static ushort UInt16(ReadOnlySpan<byte> data, int offset, bool bigEndian) => bigEndian
        ? BinaryPrimitives.ReadUInt16BigEndian(data[offset..])
        : BinaryPrimitives.ReadUInt16LittleEndian(data[offset..]);

    private static uint UInt32(ReadOnlySpan<byte> data, int offset, bool bigEndian) => bigEndian
        ? BinaryPrimitives.ReadUInt32BigEndian(data[offset..])
        : BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
}
