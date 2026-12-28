using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// What a WebP's lossless data says before its pixels (RFC 9649, section 3.4): the image's size, and whether its writer used
/// alphas under 255, which is only a hint.
/// </summary>
internal readonly record struct Vp8lHeader(int Width, int Height, bool HasAlpha)
{
    /// <summary>The header's length in bytes.</summary>
    public const int Length = 5;

    private const byte Signature = 0x2F;

    /// <summary>Reads the header that <paramref name="data"/> starts with.</summary>
    /// <exception cref="NotSupportedException">The data is of another version than 0, the only one there is.</exception>
    /// <exception cref="InvalidDataException">The data doesn't start with a header.</exception>
    public static Vp8lHeader Read(ReadOnlySpan<byte> data)
    {
        if (!data.IsEmpty && data[0] != Signature)
        {
            throw WebPFile.Damaged($"its image data starts with 0x{data[0]:X2}, not 0x{Signature:X2}");
        }

        if (data.Length < Length)
        {
            throw WebPFile.EndsEarly();
        }

        // From the lowest bit: 14 bits of the width less 1, 14 of the height less 1, the alpha bit and 3 of the version.
        var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[1..]);
        var version = bits >> 29;
        return version == 0
            ? new Vp8lHeader((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1, (bits & (1 << 28)) != 0)
            : throw new NotSupportedException($"The WebP has version {version} of the lossless format, which the library doesn't read.");
    }
}
