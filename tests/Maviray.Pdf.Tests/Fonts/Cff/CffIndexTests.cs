using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// A CFF INDEX (P3 CFF fonts spec, CF-01; P3.24 plan, ruling 4): each item's place in the table, and every damaged form
// refused.
public sealed class CffIndexTests
{
    [Fact]
    public void ReadsEachItem()
    {
        byte[] table = [0, 0, 0, 0, 3, 1, 1, 2, 4, 4, (byte)'a', (byte)'b', (byte)'c'];

        var index = Read(table, 3);

        Assert.Equal(3, index.Count);
        Assert.Equal((10, 1), index.RangeOf(0));
        Assert.Equal((11, 2), index.RangeOf(1));
        Assert.Equal((13, 0), index.RangeOf(2));
        Assert.Equal(13, index.End);
    }

    [Fact]
    public void AnEmptyIndexIsTwoBytes()
    {
        var index = Read([9, 9, 9, 9, 9, 0, 0, 9], 5);

        Assert.Equal(0, index.Count);
        Assert.Equal(7, index.End);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EachOffsetSizeIsRead(int offSize)
    {
        var table = new List<byte> { 0, 3, (byte)offSize };
        foreach (var offset in new[] { 1, 2, 4, 4 })
        {
            for (var b = offSize - 1; b >= 0; b--)
            {
                table.Add((byte)(offset >> (8 * b)));
            }
        }

        table.AddRange("abc"u8.ToArray());

        var index = Read([.. table], 0);

        var data = 3 + (4 * offSize);
        Assert.Equal((data, 1), index.RangeOf(0));
        Assert.Equal((data + 1, 2), index.RangeOf(1));
        Assert.Equal((data + 3, 0), index.RangeOf(2));
        Assert.Equal(data + 3, index.End);
    }

    // One item of 256^(offSize - 1) bytes ends at offset 1 + 256^(offSize - 1), whose first and last bytes are both 1, so
    // every byte of the offset counts.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EachByteOfAnOffsetCounts(int offSize)
    {
        var length = 1 << (8 * (offSize - 1));
        var table = new byte[3 + (2 * offSize) + length];
        table[1] = 1;
        table[2] = (byte)offSize;
        table[2 + offSize] = 1;
        table[3 + offSize] = 1;
        table[2 + (2 * offSize)] = 1;

        var index = Read(table, 0);

        Assert.Equal((3 + (2 * offSize), length), index.RangeOf(0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void AnOffsetSizeOutsideOneToFourIsDamage(byte offSize)
    {
        var error = Assert.Throws<InvalidDataException>(() => Read([0, 1, offSize, 1, 2, 0, 0, 0, 0, 0], 0));

        Assert.Equal($"The 'CFF ' table has a Name INDEX whose offset size is {offSize}, not 1 to 4.", error.Message);
    }

    [Fact]
    public void AFirstOffsetOtherThanOneIsDamage()
    {
        var error = Assert.Throws<InvalidDataException>(() => Read([0, 1, 1, 2, 3, 0, 0], 0));

        Assert.Equal("The 'CFF ' table has a Name INDEX whose first offset is 2, not 1.", error.Message);
    }

    [Fact]
    public void FallingOffsetsAreDamage()
    {
        var error = Assert.Throws<InvalidDataException>(() => Read([0, 2, 1, 1, 3, 2, 0, 0, 0], 0));

        Assert.Equal("The 'CFF ' table has a Name INDEX whose offset 2 (2) is less than the one before (3).", error.Message);
    }

    [Fact]
    public void DataPastTheTableIsDamage()
    {
        // The data starts at 5 and holds 2 bytes; an end offset of 4 ends it at 8, one past the table.
        var error = Assert.Throws<InvalidDataException>(() => Read([0, 1, 1, 1, 4, 0, 0], 0));

        Assert.Equal("The 'CFF ' table has a Name INDEX whose data runs past the table's end.", error.Message);
    }

    [Fact]
    public void TheCountIsSpent()
    {
        var table = TestCffBuilder.Index([.. Enumerable.Range(0, 10).Select(i => new[] { (byte)i })]);

        Read(table, 0, new ReadBudget(11));
        var error = Assert.Throws<InvalidDataException>(() => Read(table, 0, new ReadBudget(10)));

        Assert.Equal(
            $"The 'CFF ' table reads more than 10 entries from its {table.Length} bytes, so its parts must overlap or repeat.",
            error.Message);
    }

    private static CffIndex Read(byte[] table, int offset, ReadBudget? budget = null) =>
        CffIndex.Read(new FontTableReader(table, "CFF ", budget ?? new ReadBudget(1_000_000)), offset, "Name");
}
