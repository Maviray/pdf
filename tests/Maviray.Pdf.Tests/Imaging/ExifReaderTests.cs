using System.Buffers.Binary;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class ExifReaderTests
{
    public static TheoryData<int, bool, int> Orientations()
    {
        var data = new TheoryData<int, bool, int>();
        foreach (var bigEndian in new[] { false, true })
        {
            for (var orientation = 0; orientation <= 9; orientation++)
            {
                data.Add(orientation, bigEndian, orientation is >= 1 and <= 8 ? orientation : 1);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void ItReadsTheOrientation(int orientation, bool bigEndian, int expected)
    {
        var exif = ExifReader.Read(TestJpegBuilder.ExifPayload((ushort)orientation, bigEndian: bigEndian));

        Assert.Equal(new ExifData(expected, null, null), exif);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItReadsTheResolution(bool bigEndian)
    {
        Assert.Equal(new ExifData(1, 300, 150), ExifReader.Read(TestJpegBuilder.ExifPayload(null, (300, 1), (150, 1), 2, bigEndian)));
        Assert.Equal(new ExifData(1, 300, 150), ExifReader.Read(TestJpegBuilder.ExifPayload(null, (600, 2), (150, 1), null, bigEndian)));
        Assert.Equal(new ExifData(6, 254, 127), ExifReader.Read(TestJpegBuilder.ExifPayload(6, (100, 1), (50, 1), 3, bigEndian)));

        // Unit 1 is "no absolute unit", so the values give only an aspect ratio, which isn't a resolution.
        Assert.Equal(new ExifData(1, null, null), ExifReader.Read(TestJpegBuilder.ExifPayload(null, (300, 1), (300, 1), 1, bigEndian)));

        // One axis alone isn't a resolution either.
        Assert.Equal(new ExifData(1, null, null), ExifReader.Read(TestJpegBuilder.ExifPayload(null, (300, 1), null, 2, bigEndian)));
    }

    public static TheoryData<string> Damages => new()
    {
        "IFD0 offset past the end",
        "entry count of 65535",
        "IFD0 at its own header",
        "block cut mid-entry",
        "no Exif header",
        "no TIFF byte order",
    };

    [Theory]
    [MemberData(nameof(Damages))]
    public void ADamagedBlockIsIgnored(string damage)
    {
        var payload = TestJpegBuilder.ExifPayload(6, (300, 1), (300, 1), 2);
        var tiff = payload.AsSpan(6);
        switch (damage)
        {
            case "IFD0 offset past the end":
                BinaryPrimitives.WriteUInt32LittleEndian(tiff[4..], (uint)tiff.Length + 10);
                break;
            case "entry count of 65535":
                BinaryPrimitives.WriteUInt16LittleEndian(tiff[8..], 65535);
                break;
            case "IFD0 at its own header":
                BinaryPrimitives.WriteUInt32LittleEndian(tiff[4..], 0);
                break;
            case "block cut mid-entry":
                payload = payload[..(6 + 10 + 18)];
                break;
            case "no Exif header":
                payload[0] = (byte)'X';
                break;
            case "no TIFF byte order":
                tiff[0] = (byte)'X';
                break;
        }

        Assert.Equal(new ExifData(1, null, null), ExifReader.Read(payload));
    }

    // A value that means nothing, such as a resolution of 0/0, gives no resolution, but the block's structure is whole,
    // so its orientation still counts, as browsers and Pillow read it (P2.11 review).
    [Theory]
    [InlineData("rational with denominator 0")]
    [InlineData("rational past the end")]
    public void ABadResolutionKeepsTheOrientation(string damage)
    {
        var payload = TestJpegBuilder.ExifPayload(6, (300, 1), (300, 1), 2);
        var tiff = payload.AsSpan(6);
        if (damage == "rational with denominator 0")
        {
            BinaryPrimitives.WriteUInt32LittleEndian(tiff[^4..], 0);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(tiff[(10 + 12 + 8)..], uint.MaxValue - 3);
        }

        Assert.Equal(new ExifData(6, null, null), ExifReader.Read(payload));
    }

    // As a WebP holds it, without Exif\0\0 before it (P4.11 plan, Task 1).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTiffStructureIsReadAlone(bool bigEndian)
    {
        byte[][] payloads =
        [
            TestJpegBuilder.ExifPayload(6, bigEndian: bigEndian),
            TestJpegBuilder.ExifPayload(6, (300, 1), (150, 1), 2, bigEndian),
            TestJpegBuilder.ExifPayload(null, (100, 1), (50, 1), 3, bigEndian),
            TestJpegBuilder.ExifPayload(9, (300, 0), (300, 1), 1, bigEndian),
        ];

        Assert.All(payloads, payload => Assert.Equal(ExifReader.Read(payload), ExifReader.ReadTiff(payload.AsSpan(6))));
        Assert.Equal(new ExifData(6, 300, 150), ExifReader.ReadTiff(payloads[1].AsSpan(6)));

        // The structure starts at once, and a block cut short is ignored.
        Assert.Equal(new ExifData(1, null, null), ExifReader.ReadTiff(payloads[1]));
        Assert.Equal(new ExifData(1, null, null), ExifReader.ReadTiff(payloads[1].AsSpan(6, 7)));
    }

    [Fact]
    public void EveryTruncationIsReadWithoutThrowing()
    {
        // The Exif header, the TIFF header, IFD0's count and its four entries: past them, the orientation is whole.
        const int entriesEnd = 6 + 8 + 2 + (4 * 12);
        var payload = TestJpegBuilder.ExifPayload(6, (300, 1), (300, 1), 2, bigEndian: true);
        for (var length = 0; length < payload.Length; length++)
        {
            var expected = length >= entriesEnd ? new ExifData(6, null, null) : new ExifData(1, null, null);
            Assert.Equal(expected, ExifReader.Read(payload.AsSpan(0, length)));
        }

        Assert.Equal(new ExifData(6, 300, 300), ExifReader.Read(payload));
    }
}
