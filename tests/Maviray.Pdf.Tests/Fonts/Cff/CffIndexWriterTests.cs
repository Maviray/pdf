using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// A CFF INDEX as the embedded program writes it (P3 CFF fonts spec, CF-03; P3.25 plan, ruling 4): the count, the
// smallest offset size that holds the last offset, the offsets from 1, then the items.
public sealed class CffIndexWriterTests
{
    [Fact]
    public void AnEmptyIndexIsTwoBytes() => Assert.Equal([0x00, 0x00], CffIndexWriter.Write([]));

    [Fact]
    public void WritesEachItemAfterItsOffsets() =>
        Assert.Equal(
            [0x00, 0x03, 0x01, 0x01, 0x02, 0x04, 0x04, 0x61, 0x62, 0x63],
            CffIndexWriter.Write([[(byte)'a'], [(byte)'b', (byte)'c'], []]));

    [Fact]
    public void WritesIntoASpanAsIntoAnArray()
    {
        byte[][] items = [[(byte)'a'], [(byte)'b', (byte)'c'], []];
        var buffer = new byte[20];
        buffer.AsSpan().Fill(0xEE);

        var length = CffIndexWriter.Write(items, buffer.AsSpan(4));

        Assert.Equal(10, length);
        Assert.Equal(CffIndexWriter.Write(items), buffer[4..14]);
        Assert.All(buffer[..4].Concat(buffer[14..]), value => Assert.Equal(0xEE, value));
        Assert.Equal(2, CffIndexWriter.Write([], buffer.AsSpan(18)));
        Assert.Equal([0x00, 0x00], buffer[18..]);
    }

    [Theory]
    [InlineData(255, 1)]
    [InlineData(256, 2)]
    [InlineData(65_535, 2)]
    [InlineData(65_536, 3)]
    [InlineData(16_777_215, 3)]
    [InlineData(16_777_216, 4)]
    public void TheOffsetSizeIsTheSmallestThatHolds(int lastOffset, int offSize)
    {
        var item = new byte[lastOffset - 1];
        item[^1] = 0x5A;

        var index = CffIndexWriter.Write([item]);

        Assert.Equal(offSize, index[2]);
        Assert.Equal(3 + (2 * offSize) + item.Length, index.Length);
        var read = CffIndex.Read(new FontTableReader(index, "CFF ", new ReadBudget(10)), 0, "CharStrings");
        Assert.Equal((3 + (2 * offSize), item.Length), read.RangeOf(0));
        Assert.Equal(index.Length, read.End);
    }
}
