using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Why a JPEG that the library reads can't be decoded, in the words P4.8's diagnostic gives (spec JD-01, DS-07).</summary>
public sealed class JpegDamageTests
{
    public static TheoryData<string, string> Sequential => new()
    {
        { "a factor of 5", "component 1 has sampling factors of 5 by 1, and they go from 1 to 4" },
        { "a factor of 0", "component 2 has sampling factors of 1 by 0, and they go from 1 to 4" },
        { "factors of 3 and 2", "component 2's sampling factors, 2 by 1, don't divide the largest, 3 by 1" },
        { "factors of 1 by 4 and 1 by 3", "component 3's sampling factors, 1 by 3, don't divide the largest, 1 by 4" },
        { "one id twice", "two of its components have the id 7" },
        { "quantizers of 32 bits", "its DQT segment before scan 1 is damaged" },
        { "quantizer table 4", "its DQT segment before scan 1 is damaged" },
        { "quantizers cut short", "its DQT segment before scan 2 is damaged" },
        { "Huffman table class 2", "its DHT segment before scan 1 is damaged" },
        { "Huffman table 4", "its DHT segment before scan 1 is damaged" },
        { "Huffman counts cut short", "its DHT segment before scan 1 is damaged" },
        { "Huffman symbols cut short", "its DHT segment before scan 1 is damaged" },
        { "Huffman table of 257 codes", "its DHT segment before scan 1 is damaged" },
        { "too many codes", "a Huffman table before scan 1 isn't a valid code" },
        { "a restart interval of 1 byte", "its DRI segment before scan 1 is damaged" },
        { "a scan of no component", "the header of scan 1 is damaged" },
        { "a scan of five components", "the header of scan 1 is damaged" },
        { "an empty scan header", "the header of scan 1 is damaged" },
        { "a scan header cut short", "the header of scan 1 is damaged" },
        { "a component the frame lacks", "the header of scan 1 is damaged" },
        { "a component twice in a scan", "the header of scan 1 is damaged" },
        { "no DC table", "scan 1 needs a table that isn't defined" },
        { "no AC table", "scan 1 needs a table that isn't defined" },
        { "AC table 15", "scan 1 needs a table that isn't defined" },
        { "no quantizer table", "scan 1 needs a table that isn't defined" },
        { "quantizer table 200", "scan 1 needs a table that isn't defined" },
        { "a wrong DC code", "scan 1 has a wrong Huffman code in MCU 1" },
        { "an AC symbol without a meaning", "scan 1 has a wrong Huffman code in MCU 1" },
        { "a DC difference of 12 bits", "scan 1 has a coefficient out of range in MCU 1" },
        { "a DC value over 2,047", "scan 1 has a coefficient out of range in MCU 2" },
        { "a DC value under -2,048", "scan 1 has a coefficient out of range in MCU 3" },
        { "an AC value of 11 bits", "scan 1 has a coefficient out of range in MCU 1" },
        { "a run past the block", "scan 1 has a coefficient out of range in MCU 1" },
        { "zeros past the block", "scan 1 has a coefficient out of range in MCU 1" },
        { "no data", "the data of scan 1 ends in MCU 1 of 1" },
        { "data cut in a value", "the data of scan 1 ends in MCU 1 of 1" },
        { "an interval cut short", "the data of scan 1 ends in MCU 2 of 6" },
        { "the last interval missing", "the data of scan 1 ends in MCU 5 of 6" },
        { "a restart marker out of sequence", "scan 1 has restart marker 5 before MCU 3, where 0 is due" },
        { "the ninth restart marker out of sequence", "scan 1 has restart marker 1 before MCU 10, where 0 is due" },
        { "a component sent twice", "scan 2 sends component 1 again" },
        { "a component never sent", "its scans never send component 3" },
    };

    [Theory]
    [MemberData(nameof(Sequential))]
    public void EachDamageHasItsReason(string damage, string reason)
    {
        Assert.Null(JpegDecoder.Decode(JpegImage.Read(Damaged(damage)), out var problem));

        Assert.Equal(reason, problem);
    }

    /// <summary>
    /// The file with its last scan's data replaced by <paramref name="bits"/>, spaces apart, and ones to the end of the
    /// last byte. The encoder's codes make them readable: 4 bits for a DC size, and 8 for an AC symbol below 254, the
    /// symbol itself.
    /// </summary>
    internal static byte[] WithScanData(byte[] file, string bits)
    {
        var scan = file.AsSpan().LastIndexOf((ReadOnlySpan<byte>)[0xFF, 0xDA]);
        var data = scan + 2 + ((file[scan + 2] << 8) | file[scan + 3]);
        return [.. file[..data], .. Packed(bits), 0xFF, 0xD9];
    }

    /// <summary>A scan's data: the digits of <paramref name="bits"/>, filled with ones, and a 0 stuffed after each FF.</summary>
    internal static byte[] Packed(string bits)
    {
        var digits = bits.Replace(" ", "", StringComparison.Ordinal);
        digits = digits.PadRight((digits.Length + 7) / 8 * 8, '1');
        var bytes = new List<byte>();
        for (var at = 0; at < digits.Length; at += 8)
        {
            bytes.Add(Convert.ToByte(digits.Substring(at, 8), 2));
            if (bytes[^1] == 0xFF)
            {
                bytes.Add(0x00);
            }
        }

        return [.. bytes];
    }

    // The file with one byte of the payload of its first segment of a marker changed.
    private static byte[] Patched(byte[] file, byte marker, int offset, byte value)
    {
        var at = 2;
        while (file[at + 1] != marker)
        {
            at += 2 + ((file[at + 2] << 8) | file[at + 3]);
        }

        file[at + 4 + offset] = value;
        return file;
    }

    private static byte[] Damaged(string damage)
    {
        static TestJpegEncoder Grey(int width = 8, int height = 8) => new(width, height, (1, 1, 1));
        static TestJpegEncoder Three() => new(8, 8, (1, 1, 1), (2, 1, 1), (3, 1, 1));
        static byte[] Data(string bits, int width = 8) => WithScanData(Grey(width).Build(), bits);
        byte[] noCodes = new byte[16];
        return damage switch
        {
            "a factor of 5" => new TestJpegEncoder(8, 8, (1, 5, 1)).Build(),
            "a factor of 0" => Patched(Three().Build(), 0xC0, 10, 0x10),
            "factors of 3 and 2" => new TestJpegEncoder(8, 8, (1, 3, 1), (2, 2, 1), (3, 1, 1)).Build(),
            "factors of 1 by 4 and 1 by 3" => new TestJpegEncoder(8, 8, (1, 1, 4), (2, 1, 1), (3, 1, 3)).Build(),
            "one id twice" => new TestJpegEncoder(8, 8, (7, 1, 1), (2, 1, 1), (7, 1, 1)).Build(),
            "quantizers of 32 bits" => Patched(Grey().Build(), 0xDB, 0, 0x20),
            "quantizer table 4" => Patched(Grey().Build(), 0xDB, 0, 0x04),
            "quantizers cut short" => Three().Scan([0]).Segment(0xDB, 0x00, 1, 2, 3).Scan([1, 2]).Build(),
            "Huffman table class 2" => Grey().Segment(0xC4, [0x20, .. noCodes]).Scan([0]).Build(),
            "Huffman table 4" => Grey().Segment(0xC4, [0x04, .. noCodes]).Scan([0]).Build(),
            "Huffman counts cut short" => Grey().Segment(0xC4, 0x00, 1, 0, 0).Scan([0]).Build(),
            "Huffman symbols cut short" => Grey().Segment(0xC4, [0x00, 0, 0, 3, .. new byte[13], 1, 2]).Scan([0]).Build(),
            "Huffman table of 257 codes" => Grey().Segment(0xC4, [0x00, .. new byte[8], 128, 129, .. new byte[6], .. new byte[257]]).Scan([0]).Build(),
            "too many codes" => Grey().Segment(0xC4, [0x00, 3, .. new byte[15], 1, 2, 3]).Scan([0]).Build(),
            "a restart interval of 1 byte" => Grey().Segment(0xDD, 1).Scan([0]).Build(),
            "a scan of no component" => Patched(Grey().Build(), 0xDA, 0, 0),
            "a scan of five components" => Patched(Three().Build(), 0xDA, 0, 5),
            "an empty scan header" => Grey().Segment(0xDA).Scan([0]).Build(),
            "a scan header cut short" => Grey().Segment(0xDA, 1, 1, 0, 0, 63).Scan([0]).Build(),
            "a component the frame lacks" => Patched(Grey().Build(), 0xDA, 1, 9),
            "a component twice in a scan" => Patched(Three().Build(), 0xDA, 3, 1),
            "no DC table" => Patched(Grey().Build(), 0xDA, 2, 0x10),
            "no AC table" => Patched(Grey().Build(), 0xDA, 2, 0x01),
            "AC table 15" => Patched(Grey().Build(), 0xDA, 2, 0x0F),
            "no quantizer table" => Patched(Grey().Build(), 0xC0, 8, 3),
            "quantizer table 200" => Patched(Grey().Build(), 0xC0, 8, 200),
            "a wrong DC code" => Data("1100 00000000 00000000"),
            "an AC symbol without a meaning" => Data("0000 00100000 00000000"),
            "a DC difference of 12 bits" => WithScanData(Grey().Segment(0xC4, [0x00, 1, .. new byte[15], 12]).Scan([0]).Build(), "0 011111111111 00000000"), // -2,048
            "a DC value over 2,047" => Data("1011 11111111111 00000000 0001 1 00000000", 16),
            "a DC value under -2,048" => Data("1011 00000000000 00000000 0001 0 00000000 0001 0 00000000", 24),
            "an AC value of 11 bits" => Data("0000 00001011 11111111111 00000000"),
            "a run past the block" => Data("0000 11110000 11110000 11110000 11110001 1"),
            "zeros past the block" => Data("0000 11110000 11110000 11110000 11110000"),
            "no data" => Data(""),
            "data cut in a value" => Data("1011 1111"),
            "an interval cut short" => CutBefore(Grey(24, 16).Empty().RestartInterval(2).Build(), 0xD0, 1),
            "the last interval missing" => Without(Grey(24, 16).RestartInterval(2).Build(), 0xD1),
            "a restart marker out of sequence" => Renumbered(Grey(24, 16).RestartInterval(2).Build(), 0xD0, 1, 0xD5),
            "the ninth restart marker out of sequence" => Renumbered(Grey(96, 8).RestartInterval(1).Build(), 0xD0, 2, 0xD1),
            "a component sent twice" => Grey().Scan([0]).Scan([0]).Build(),
            _ => Three().Scan([0]).Scan([1]).Build(),
        };
    }

    // The place of the nth restart marker of a number after the scan's header.
    private static int RestartMarker(byte[] file, byte marker, int nth)
    {
        var at = file.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xFF, 0xDA]) + 2;
        for (; nth > 0; nth--)
        {
            at += file.AsSpan(at).IndexOf((ReadOnlySpan<byte>)[0xFF, marker]) + 2;
        }

        return at - 2;
    }

    // Takes bytes away just before a restart marker.
    private static byte[] CutBefore(byte[] file, byte marker, int bytes)
    {
        var at = RestartMarker(file, marker, 1);
        return [.. file[..(at - bytes)], .. file[at..]];
    }

    // Takes a restart marker away, and the data after it.
    private static byte[] Without(byte[] file, byte marker) => [.. file[..RestartMarker(file, marker, 1)], 0xFF, 0xD9];

    private static byte[] Renumbered(byte[] file, byte marker, int nth, byte to)
    {
        file[RestartMarker(file, marker, nth) + 1] = to;
        return file;
    }
}
