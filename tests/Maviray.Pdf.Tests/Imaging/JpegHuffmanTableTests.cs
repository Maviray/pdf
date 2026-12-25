using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>A JPEG's Huffman tables (T.81, Annex C), as <see cref="JpegHuffmanTable"/> reads them.</summary>
public sealed class JpegHuffmanTableTests
{
    // T.81, Table K.3: the luminance DC differences' codes, by category.
    private static readonly string[] LuminanceDc = ["00", "010", "011", "100", "101", "110", "1110", "11110", "111110", "1111110", "11111110", "111111110"];

    [Fact]
    public void TheLuminanceDcTableDecodes()
    {
        var table = JpegHuffmanTable.Create([0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0], [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]);

        Assert.NotNull(table);
        for (var category = 0; category < LuminanceDc.Length; category++)
        {
            AssertDecodes(table, LuminanceDc[category], category);
        }
    }

    // Codes of 1 to 16 bits: 0, 10, 110 and so on, past any lookup of the first bits.
    [Fact]
    public void ACodeOfEachLengthDecodes()
    {
        var table = JpegHuffmanTable.Create([.. Enumerable.Repeat((byte)1, 16)], [.. Enumerable.Range(100, 16).Select(i => (byte)i)]);

        Assert.NotNull(table);
        for (var length = 1; length <= 16; length++)
        {
            AssertDecodes(table, new string('1', length - 1) + "0", 99 + length);
        }

        Assert.Equal(-1, table.Find(0xFFFF, out _));
    }

    [Fact]
    public void BitsThatAreNoCodeFindNothing()
    {
        var table = JpegHuffmanTable.Create([0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [7]);

        Assert.NotNull(table);
        AssertDecodes(table, "00", 7);
        Assert.Equal(-1, table.Find(0x4000, out _));
        Assert.Equal(-1, table.Find(0x8000, out _));
    }

    [Theory]
    [InlineData(3, 0, 0)] // three codes of 1 bit
    [InlineData(2, 0, 0)] // 0 and 1, and 1 is all ones
    [InlineData(1, 2, 0)] // 0, 10 and 11
    [InlineData(0, 3, 3)] // 00, 01, 10, 110, 111 and one more
    [InlineData(0, 3, 2)] // the same up to 111
    public void ACodeThatIsntValidIsRefused(byte ones, byte twos, byte threes)
    {
        byte[] counts = [ones, twos, threes, .. new byte[13]];

        Assert.Null(JpegHuffmanTable.Create(counts, new byte[ones + twos + threes]));
    }

    private static void AssertDecodes(JpegHuffmanTable table, string code, int symbol)
    {
        // The bits after the code don't matter.
        foreach (var next in new[] { '0', '1' })
        {
            Assert.Equal(symbol, table.Find(Convert.ToInt32(code.PadRight(16, next), 2), out var length));
            Assert.Equal(code.Length, length);
        }
    }
}
