using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// A CFF DICT as the embedded program writes it (P3 CFF fonts spec, CF-03; P3.25 plan, ruling 5): integers in their
// shortest form, offsets always in five bytes, copied operands as they are, and one- and two-byte operators.
public sealed class CffDictWriterTests
{
    [Theory]
    [InlineData(0, "8b")]
    [InlineData(107, "f6")]
    [InlineData(-107, "20")]
    [InlineData(108, "f700")]
    [InlineData(1131, "faff")]
    [InlineData(-108, "fb00")]
    [InlineData(-1131, "feff")]
    [InlineData(1132, "1c046c")]
    [InlineData(-1132, "1cfb94")]
    [InlineData(32767, "1c7fff")]
    [InlineData(-32768, "1c8000")]
    [InlineData(32768, "1d00008000")]
    [InlineData(-32769, "1dffff7fff")]
    public void WritesEachIntegerInItsShortestForm(int value, string hex)
    {
        var dict = new CffDictWriter().Integer(value);

        Assert.Equal(hex, Convert.ToHexStringLower(dict.ToArray()));
        Assert.Equal(hex.Length / 2, dict.Length);
        Assert.Equal(value, Read([.. dict.ToArray(), 0x11]).Entries[0].Values[0]);
    }

    [Fact]
    public void AnOffsetIsAlwaysFiveBytes()
    {
        Assert.Equal("1d00000000", Convert.ToHexStringLower(new CffDictWriter().Offset(0).ToArray()));
        Assert.Equal("1d0000012c", Convert.ToHexStringLower(new CffDictWriter().Offset(300).ToArray()));
    }

    [Fact]
    public void OperatorsAreOneOrTwoBytes()
    {
        Assert.Equal([0x11], new CffDictWriter().Operator(17).ToArray());
        Assert.Equal([0x0C, 0x1E], new CffDictWriter().Operator(0x0C1E).ToArray());
    }

    [Fact]
    public void CopiedOperandsKeepTheirBytes()
    {
        var bytes = new CffDictWriter().Operands([0x1E, 0x1C, 0x3F]).Operator(0x0C07).ToArray();

        Assert.Equal([0x1E, 0x1C, 0x3F, 0x0C, 0x07], bytes);
        var entry = Read(bytes).Entries[0];
        Assert.Equal(0x0C07, entry.Operator);
        Assert.Equal([0.001], entry.Values);
    }

    private static CffDict Read(byte[] dict) =>
        CffDict.Read(new FontTableReader(dict, "CFF ", new ReadBudget(1_000)), 0, dict.Length, "Top DICT");
}
