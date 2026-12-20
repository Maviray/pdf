using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// A CFF DICT (P3 CFF fonts spec, CF-01; P3.24 plan, ruling 5): every operand form, the operators, and every damaged
// form refused.
public sealed class CffDictTests
{
    [Fact]
    public void ReadsEachIntegerForm()
    {
        byte[] operands =
        [
            139, 246, 32, 247, 0, 250, 255, 251, 0, 254, 255, 28, 0x7F, 0xFF, 28, 0x80, 0x00, 29, 0x00, 0x01, 0x86, 0xA0,
        ];

        var dict = Read([.. operands, 17]);

        var entry = Assert.Single(dict.Entries);
        Assert.Equal(17, entry.Operator);
        Assert.Equal([0, 107, -107, 108, 1131, -108, -1131, 32767, -32768, 100000], entry.Values);
        Assert.Equal(operands, entry.Operands);
    }

    [Theory]
    [InlineData(new byte[] { 0xE2, 0xA2, 0x5F }, -2.25)]
    [InlineData(new byte[] { 0x1A, 0x5C, 0x3F }, 0.0015)]
    [InlineData(new byte[] { 0x2B, 0x2F }, 200)]
    public void ReadsARealNumber(byte[] nibbles, double value)
    {
        var dict = Read([30, .. nibbles, 17]);

        Assert.Equal([value], Assert.Single(dict.Entries).Values);
    }

    [Fact]
    public void ReadsAnEscapedOperator()
    {
        var entry = Assert.Single(Read([141, 12, 6]).Entries);

        Assert.Equal(0x0C06, entry.Operator);
        Assert.Equal([2], entry.Values);
    }

    [Fact]
    public void TheLastOfARepeatedOperatorCounts()
    {
        var dict = Read([140, 17, 141, 17]);

        Assert.Equal(2, dict.Entries.Count);
        Assert.True(dict.TryGet(17, out var entry));
        Assert.Equal([2], entry.Values);
        Assert.False(dict.TryGet(18, out _));
    }

    [Theory]
    [InlineData(22)]
    [InlineData(23)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(255)]
    public void AReservedByteIsDamage(byte reserved)
    {
        var error = Assert.Throws<InvalidDataException>(() => Read([reserved, 17]));

        Assert.Equal($"The 'CFF ' table has the reserved byte {reserved} in its Top DICT.", error.Message);
    }

    [Fact]
    public void ARealThatDoesntEndIsDamage()
    {
        var error = Assert.Throws<InvalidDataException>(() => Read([30, 0x12]));

        Assert.Equal("The 'CFF ' table has a real number that doesn't end in its Top DICT.", error.Message);
    }

    [Theory]
    [InlineData(new byte[] { 0x1A, 0xA2, 0xFF })]
    [InlineData(new byte[] { 0x1D, 0xFF })]
    [InlineData(new byte[] { 0x1B, 0x99, 0x9F })]
    public void ARealThatIsntANumberIsDamage(byte[] nibbles)
    {
        var error = Assert.Throws<InvalidDataException>(() => Read([30, .. nibbles, 17]));

        Assert.Equal("The 'CFF ' table has a real number that isn't one in its Top DICT.", error.Message);
    }

    [Fact]
    public void FortyEightOperandsAreRead()
    {
        Assert.Equal(48, Assert.Single(Read([.. Enumerable.Repeat((byte)139, 48), 17]).Entries).Values.Length);

        var error = Assert.Throws<InvalidDataException>(() => Read([.. Enumerable.Repeat((byte)139, 49), 17]));

        Assert.Equal("The 'CFF ' table has more than 48 operands before an operator in its Top DICT.", error.Message);
    }

    [Fact]
    public void OperandsWithoutAnOperatorAreDamage()
    {
        var error = Assert.Throws<InvalidDataException>(() => Read([139, 17, 139]));

        Assert.Equal("The 'CFF ' table has operands without an operator at the end of its Top DICT.", error.Message);
    }

    // The table holds the number's last byte past the DICT, which the number must not read, in each form that has more
    // bytes than its first: 28, 29, 247 to 250 and 251 to 254.
    [Theory]
    [InlineData(new byte[] { 28, 1, 0 })]
    [InlineData(new byte[] { 29, 0, 0, 1, 0 })]
    [InlineData(new byte[] { 247, 0 })]
    [InlineData(new byte[] { 251, 0 })]
    public void ANumberCutShortIsDamage(byte[] number)
    {
        byte[] table = [139, 17, .. number];

        var error = Assert.Throws<InvalidDataException>(
            () => CffDict.Read(new FontTableReader(table, "CFF ", new ReadBudget(1_000)), 0, table.Length - 1, "Top DICT"));

        Assert.Equal("The 'CFF ' table has a number that runs past the end of its Top DICT.", error.Message);
    }

    [Fact]
    public void AnEscapedOperatorCutShortIsDamage()
    {
        // The table holds the escape's second byte past the DICT, which the operator must not read.
        byte[] table = [139, 12, 6];

        var error = Assert.Throws<InvalidDataException>(
            () => CffDict.Read(new FontTableReader(table, "CFF ", new ReadBudget(1_000)), 0, 2, "Top DICT"));

        Assert.Equal("The 'CFF ' table has an operator that runs past the end of its Top DICT.", error.Message);
    }

    [Fact]
    public void TheBytesAreSpent()
    {
        byte[] dict = [139, 17, 140, 18];

        CffDict.Read(new FontTableReader(dict, "CFF ", new ReadBudget(4)), 0, 4, "Top DICT");

        Assert.Throws<InvalidDataException>(() => CffDict.Read(new FontTableReader(dict, "CFF ", new ReadBudget(3)), 0, 4, "Top DICT"));
    }

    private static CffDict Read(byte[] dict) =>
        CffDict.Read(new FontTableReader(dict, "CFF ", new ReadBudget(1_000_000)), 0, dict.Length, "Top DICT");
}
