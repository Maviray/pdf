using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// The CFF table on loading (P3 CFF fonts spec, CF-01; P3.24 plan, rulings 6 to 8): each part of a name-keyed and a
// CID-keyed table, each refusal, and each damaged part named.
public sealed class CffTableTests
{
    public static TheoryData<string> DamagedParts => new()
    {
        "major version", "header size", "names", "Top DICTs", "String INDEX offset size", "Global Subr INDEX first offset",
        "CharStrings missing", "CharStrings at 10.5", "CharStrings at -5", "CharStrings count", "Private missing",
        "Private past the end", "Subrs outside", "Subrs at -5", "charset format",
        "FDArray missing", "FDSelect missing", "no Font DICTs", "257 Font DICTs", "Font DICT without Private",
        "FDSelect format", "FDSelect without ranges", "FDSelect first range", "FDSelect falling range",
        "FDSelect sentinel", "FDSelect range past the glyphs", "FDSelect Font DICT in format 3",
        "FDSelect Font DICT in format 0", "charset past SID 65535", "Private not a size and offset",
        "width of two values", "CharstringType of two values", "FontMatrix of five values",
        "FontMatrix that can't be inverted", "FontBBox of three values", "Font DICT's FontMatrix of one value",
        "StdHW without a value", "BlueScale of two values in a Font DICT",
    };

    public static TheoryData<int> CharsetFormats => new() { 0, 1, 2 };

    [Fact]
    public void ReadsANameKeyedFont()
    {
        var file = new TestCffBuilder().Build();

        var cff = CffTable.Read(file.Data, 4);

        Assert.False(cff.IsCidKeyed);
        Assert.Equal(file.Data, cff.Data.ToArray());
        Assert.Equal(4, cff.CharStrings.Count);
        Assert.Equal(0, cff.GlobalSubrs.Count);
        var fontDict = Assert.Single(cff.FontDicts);
        Assert.Null(fontDict.Dict);
        Assert.Null(fontDict.LocalSubrs);
        Assert.Equal(0, fontDict.DefaultWidth);
        Assert.Equal(0, fontDict.NominalWidth);
        Assert.Same(fontDict, cff.FontDictOf(3));
        Assert.NotNull(cff.Charset);
        Assert.Equal([0, 1, 34, 35], Enumerable.Range(0, 4).Select(g => (int)cff.Charset.SidOf((ushort)g)));
        Assert.True(cff.Charset.TryGetGlyph(34, out var glyph));
        Assert.Equal(2, glyph);
        Assert.False(cff.Charset.TryGetGlyph(36, out _));
    }

    [Fact]
    public void ReadsSubroutinesAndWidths()
    {
        var file = new TestCffBuilder()
            .GlobalSubrs(TestCharString.Of("return"), TestCharString.Of("return"))
            .LocalSubrs(0, TestCharString.Of("return"), TestCharString.Of("return"), TestCharString.Of("return"))
            .Widths(0, 500, 400.5)
            .Build();

        var cff = CffTable.Read(file.Data, 4);

        Assert.Equal(2, cff.GlobalSubrs.Count);
        var fontDict = Assert.Single(cff.FontDicts);
        Assert.Equal(3, fontDict.LocalSubrs!.Count);
        Assert.Equal(500, fontDict.DefaultWidth);
        Assert.Equal(400.5, fontDict.NominalWidth);
    }

    // A Private DICT without defaultWidthX and nominalWidthX has both at 0, the CFF specification's defaults.
    [Fact]
    public void WidthsLeftOutAreZero()
    {
        var cff = CffTable.Read(new TestCffBuilder().Widths(0, 500, 400).WithoutWidths(0).Build().Data, 4);

        var fontDict = Assert.Single(cff.FontDicts);
        Assert.Equal(0, fontDict.DefaultWidth);
        Assert.Equal(0, fontDict.NominalWidth);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void ReadsACidKeyedFont(int fdSelectFormat)
    {
        var file = CidFont().FdSelectFormat(fdSelectFormat).Build();

        var cff = CffTable.Read(file.Data, 4);

        Assert.True(cff.IsCidKeyed);
        Assert.Null(cff.Charset);
        Assert.Equal(3, cff.FontDicts.Count);
        Assert.All(cff.FontDicts, fontDict => Assert.NotNull(fontDict.Dict));
        Assert.Equal([0, 2, 1, 2], Enumerable.Range(0, 4).Select(g => IndexOf(cff, cff.FontDictOf((ushort)g))));
        Assert.Equal(1, cff.FontDicts[0].LocalSubrs!.Count);
        Assert.Null(cff.FontDicts[1].LocalSubrs);
        Assert.Equal(2, cff.FontDicts[2].LocalSubrs!.Count);
        Assert.Equal([500, 1000, 300], cff.FontDicts.Select(fontDict => fontDict.DefaultWidth));
        Assert.Equal([0, 0, 50], cff.FontDicts.Select(fontDict => fontDict.NominalWidth));
    }

    [Theory]
    [MemberData(nameof(CharsetFormats))]
    public void ReadsEachCharsetFormat(int format)
    {
        var cff = CffTable.Read(new TestCffBuilder().CharsetFormat(format).Build().Data, 4);

        Assert.Equal([0, 1, 34, 35], Enumerable.Range(0, 4).Select(g => (int)cff.Charset!.SidOf((ushort)g)));
    }

    // A format 1 range's count is one byte: the next range's first SID, 290, starts with a 1, which a two-byte count
    // would take as its own.
    [Fact]
    public void AFormat1RangesCountIsOneByte()
    {
        var cff = CffTable.Read(new TestCffBuilder().Charset([1, 0, 1, 0, 1, 34, 1]).Build().Data, 4);

        Assert.Equal([0, 1, 290, 291], Enumerable.Range(0, 4).Select(g => (int)cff.Charset!.SidOf((ushort)g)));
    }

    [Fact]
    public void ACharsetRangePastTheGlyphsIsCut()
    {
        var cff = CffTable.Read(new TestCffBuilder().Charset([1, 0, 1, 10]).Build().Data, 4);

        Assert.Equal([0, 1, 2, 3], Enumerable.Range(0, 4).Select(g => (int)cff.Charset!.SidOf((ushort)g)));
    }

    [Fact]
    public void ThePredefinedIsoAdobeCharsetIsTheIdentity()
    {
        var cff = CffTable.Read(Glyphs(229).PredefinedCharset(0).Build().Data, 229);

        Assert.All(Enumerable.Range(0, 229), g => Assert.Equal(g, cff.Charset!.SidOf((ushort)g)));

        var error = Assert.Throws<InvalidDataException>(() => CffTable.Read(Glyphs(230).PredefinedCharset(0).Build().Data, 230));
        Assert.Equal("The 'CFF ' table has the predefined ISOAdobe charset and 230 glyphs, more than its 229.", error.Message);
    }

    // A Top DICT without a charset entry has the predefined ISOAdobe charset, offset 0.
    [Fact]
    public void ACharsetLeftOutIsIsoAdobe()
    {
        var cff = CffTable.Read(new TestCffBuilder().Without(15).Build().Data, 4);

        Assert.Equal([0, 1, 2, 3], Enumerable.Range(0, 4).Select(g => (int)cff.Charset!.SidOf((ushort)g)));
    }

    // The Name INDEX starts at the header's size, which may be more than the header's four bytes.
    [Fact]
    public void ALongerHeaderIsSkipped()
    {
        var cff = CffTable.Read(new TestCffBuilder().Header(1, 6).Build().Data, 4);

        Assert.Equal(4, cff.CharStrings.Count);
        Assert.Equal([0, 1, 34, 35], Enumerable.Range(0, 4).Select(g => (int)cff.Charset!.SidOf((ushort)g)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TheExpertCharsetsFindNoGlyph(int offset)
    {
        var cff = CffTable.Read(new TestCffBuilder().PredefinedCharset(offset).Build().Data, 4);

        Assert.False(cff.Charset!.TryGetGlyph(34, out _));

        // Not even a glyph by its own number, as the ISOAdobe charset's identity would, and every SID is 0.
        Assert.False(cff.Charset.TryGetGlyph(2, out _));
        Assert.Equal(0, cff.Charset.SidOf(2));
    }

    // A range in format 3 gives its Font DICT to every glyph up to the next range's first.
    [Fact]
    public void AnFdSelectRangeCoversItsGlyphs()
    {
        var cff = CffTable.Read(new TestCffBuilder().CidKeyed(2).FdSelect([3, 0, 2, 0, 0, 1, 0, 2, 0, 0, 4]).Build().Data, 4);

        Assert.Equal([1, 1, 0, 0], Enumerable.Range(0, 4).Select(g => IndexOf(cff, cff.FontDictOf((ushort)g))));
    }

    // The charset spends its glyph count, and the FDSelect its glyph count in format 0 and its range count in format 3.
    [Theory]
    [InlineData("charset", 4)]
    [InlineData("FDSelect in format 0", 4)]
    [InlineData("FDSelect in format 3", 1)]
    public void EachPartsCountIsSpent(string part, int count)
    {
        var table = PartOfFourGlyphs(part);

        ReadPart(part, table, new ReadBudget(count));
        var error = Assert.Throws<InvalidDataException>(() => ReadPart(part, table, new ReadBudget(count - 1)));

        Assert.Equal(
            $"The 'CFF ' table reads more than {count - 1} entries from its {table.Length} bytes, so its parts must overlap or repeat.",
            error.Message);
    }

    [Fact]
    public void ACharstringTypeOtherThanTwoIsRefused()
    {
        var file = new TestCffBuilder().TopDict(0x0C06, TestCffBuilder.Operands(1)).Build();

        var error = Assert.Throws<NotSupportedException>(() => CffTable.Read(file.Data, 4));

        Assert.Equal("The 'CFF ' table has CharstringType 1; only Type 2 programs are supported.", error.Message);
    }

    [Fact]
    public void ASyntheticBaseIsRefused()
    {
        var file = new TestCffBuilder().TopDict(0x0C14, TestCffBuilder.Operands(0)).Build();

        var error = Assert.Throws<NotSupportedException>(() => CffTable.Read(file.Data, 4));

        Assert.Equal("The 'CFF ' table has a SyntheticBase, which isn't supported.", error.Message);
    }

    [Theory]
    [MemberData(nameof(DamagedParts))]
    public void EachDamagedPartThrowsNamingIt(string part)
    {
        var (data, glyphs, problem) = Damaged(part);

        var error = Assert.Throws<InvalidDataException>(() => CffTable.Read(data, glyphs));

        Assert.Equal($"The 'CFF ' table {problem}.", error.Message);
    }

    [Fact]
    public void OverlappingPartsRunOutTheBudget()
    {
        var builder = new TestCffBuilder().CidKeyed(256).SharePrivate();
        for (var i = 0; i < 2000; i++)
        {
            builder.PrivateEntry(0, 10, TestCffBuilder.Operands(0));
        }

        var data = builder.Build().Data;

        var error = Assert.Throws<InvalidDataException>(() => CffTable.Read(data, 4));

        Assert.Equal(
            $"The 'CFF ' table reads more than {(4L * data.Length) + 4096} entries from its {data.Length} bytes, so its parts must overlap or repeat.",
            error.Message);
    }

    private static (byte[] Data, int Glyphs, string Problem) Damaged(string part) => part switch
    {
        "major version" => (new TestCffBuilder().Header(2, 4).Build().Data, 4, "has major version 2, not 1"),
        "header size" => (new TestCffBuilder().Header(1, 3).Build().Data, 4, "has a header size of 3, less than 4"),
        "names" => (new TestCffBuilder().Names("A", "B").Build().Data, 4, "has 2 names in its Name INDEX, not 1"),
        "Top DICTs" => (Patch(new TestCffBuilder().Build(), "Top DICT INDEX", 0, 0, 0), 4, "has 0 DICTs in its Top DICT INDEX, not 1"),
        "String INDEX offset size" => (
            Patch(new TestCffBuilder().CidKeyed(1).Build(), "String INDEX", 2, 5), 4, "has a String INDEX whose offset size is 5, not 1 to 4"),
        "Global Subr INDEX first offset" => (
            Patch(new TestCffBuilder().CidKeyed(1).GlobalSubrs([11], [11]).Build(), "Global Subr INDEX", 3, 2), 4,
            "has a Global Subr INDEX whose first offset is 2, not 1"),
        "CharStrings missing" => (new TestCffBuilder().Without(17).Build().Data, 4, "has no CharStrings in its Top DICT"),
        "CharStrings at 10.5" => (
            new TestCffBuilder().TopDict(17, TestCffBuilder.Real(10.5)).Build().Data, 4,
            "gives the CharStrings offset 10.5 in its Top DICT, which isn't an offset in the table"),
        "CharStrings at -5" => (
            new TestCffBuilder().TopDict(17, TestCffBuilder.Operands(-5)).Build().Data, 4,
            "gives the CharStrings offset -5 in its Top DICT, which isn't an offset in the table"),
        "CharStrings count" => (
            new TestCffBuilder().ClearGlyphs().Glyph(TestCharString.Of("endchar")).Glyph(TestCharString.Of("endchar"), 1)
                .Glyph(TestCharString.Of("endchar"), 34).Build().Data, 4,
            "has 3 programs in its CharStrings INDEX, and 'maxp' gives 4 glyphs"),
        "Private missing" => (new TestCffBuilder().Without(18).Build().Data, 4, "has no Private DICT in its Top DICT"),
        "Private past the end" => (
            new TestCffBuilder().TopDict(18, TestCffBuilder.Operands(40, 900)).Build().Data, 4,
            "gives the Private DICT 40 bytes at 900 in its Top DICT, which run past the table's end"),
        "Subrs outside" => (
            new TestCffBuilder().PrivateEntry(0, 19, TestCffBuilder.Operands(5000)).Build().Data, 4,
            "gives the Subrs offset 5000 in its Private DICT, which isn't an offset in the table"),
        "Subrs at -5" => (
            new TestCffBuilder().PrivateEntry(0, 19, TestCffBuilder.Operands(-5)).Build().Data, 4,
            "gives the Subrs offset -5 in its Private DICT, which isn't an offset in the table"),
        "charset format" => (new TestCffBuilder().CharsetFormat(3).Build().Data, 4, "has a charset in format 3, not 0 to 2"),
        "FDArray missing" => (new TestCffBuilder().CidKeyed(1).Without(0x0C24).Build().Data, 4, "has no FDArray in its Top DICT"),
        "FDSelect missing" => (new TestCffBuilder().CidKeyed(1).Without(0x0C25).Build().Data, 4, "has no FDSelect in its Top DICT"),
        "no Font DICTs" => (Patch(new TestCffBuilder().CidKeyed(1).Build(), "FDArray", 0, 0, 0), 4, "has 0 Font DICTs in its FDArray, not 1 to 256"),
        "257 Font DICTs" => (new TestCffBuilder().CidKeyed(257).Build().Data, 4, "has 257 Font DICTs in its FDArray, not 1 to 256"),
        "Font DICT without Private" => (
            new TestCffBuilder().CidKeyed(2).WithoutPrivate(1).Build().Data, 4, "has no Private DICT in its Font DICT 1"),
        "FDSelect format" => (new TestCffBuilder().CidKeyed(1).FdSelectFormat(2).Build().Data, 4, "has an FDSelect in format 2, not 0 or 3"),
        "FDSelect without ranges" => (
            new TestCffBuilder().CidKeyed(1).FdSelect([3, 0, 0, 0, 4]).Build().Data, 4, "has an FDSelect with no ranges"),
        "FDSelect first range" => (
            new TestCffBuilder().CidKeyed(1).FdSelect([3, 0, 1, 0, 1, 0, 0, 4]).Build().Data, 4,
            "has an FDSelect whose first range starts at glyph 1, not 0"),
        "FDSelect falling range" => (
            new TestCffBuilder().CidKeyed(1).FdSelect([3, 0, 3, 0, 0, 0, 0, 2, 0, 0, 1, 0, 0, 4]).Build().Data, 4,
            "has an FDSelect whose range 3 starts at glyph 1, not after the one before"),
        "FDSelect sentinel" => (
            new TestCffBuilder().CidKeyed(1).FdSelect([3, 0, 1, 0, 0, 0, 0, 5]).Build().Data, 4,
            "has an FDSelect whose sentinel is 5, not the glyph count 4"),
        "FDSelect range past the glyphs" => (
            new TestCffBuilder().CidKeyed(1).FdSelect([3, 0, 2, 0, 0, 0, 0, 4, 0, 0, 4]).Build().Data, 4,
            "has an FDSelect whose range 2 starts at glyph 4, past its last glyph"),
        "FDSelect Font DICT in format 3" => (
            new TestCffBuilder().CidKeyed(3).FdSelect([3, 0, 2, 0, 0, 0, 0, 2, 3, 0, 4]).Build().Data, 4,
            "has an FDSelect that gives glyph 2 Font DICT 3, and the FDArray has 3"),
        "FDSelect Font DICT in format 0" => (
            new TestCffBuilder().CidKeyed(3).FdSelect([0, 0, 0, 3, 0]).Build().Data, 4,
            "has an FDSelect that gives glyph 2 Font DICT 3, and the FDArray has 3"),
        "charset past SID 65535" => (
            new TestCffBuilder().Charset([1, 0xFF, 0xF0, 0x20]).Build().Data, 4,
            "has a charset range from SID 65520 that runs past SID 65535"),
        "Private not a size and offset" => (
            new TestCffBuilder().TopDict(18, TestCffBuilder.Operands(1.5, 100)).Build().Data, 4,
            "gives the Private DICT 1.5 100 in its Top DICT, which aren't a size and an offset in the table"),
        "width of two values" => (
            new TestCffBuilder().PrivateEntry(0, 20, TestCffBuilder.Operands(1, 2)).Build().Data, 4,
            "gives defaultWidthX 2 values in its Private DICT, not 1"),
        "CharstringType of two values" => (
            new TestCffBuilder().TopDict(0x0C06, TestCffBuilder.Operands(2, 2)).Build().Data, 4,
            "gives CharstringType 2 values in its Top DICT, not 1"),
        "FontMatrix of five values" => (
            new TestCffBuilder().TopDict(0x0C07, TestCffBuilder.Operands(0.001, 0, 0, 0.001, 0)).Build().Data, 4,
            "gives FontMatrix 5 values in its Top DICT, not 6"),
        "FontMatrix that can't be inverted" => (
            new TestCffBuilder().TopDict(0x0C07, TestCffBuilder.Operands(0.5, 1, 1, 2, 0, 0)).Build().Data, 4,
            "gives the FontMatrix 0.5 1 1 2 0 0 in its Top DICT, which can't be inverted"),
        "FontBBox of three values" => (
            new TestCffBuilder().TopDict(5, TestCffBuilder.Operands(1, 2, 3)).Build().Data, 4,
            "gives FontBBox 3 values in its Top DICT, not 4"),
        "Font DICT's FontMatrix of one value" => (
            new TestCffBuilder().CidKeyed(2).FontDictEntry(1, 0x0C07, TestCffBuilder.Operands(0.001)).Build().Data, 4,
            "gives FontMatrix 1 value in its Font DICT 1, not 6"),
        "StdHW without a value" => (
            new TestCffBuilder().PrivateEntry(0, 10, []).Build().Data, 4,
            "gives StdHW 0 values in its Private DICT, not 1"),
        "BlueScale of two values in a Font DICT" => (
            new TestCffBuilder().CidKeyed(2).PrivateEntry(1, 0x0C09, TestCffBuilder.Operands(0.039625, 1)).Build().Data, 4,
            "gives BlueScale 2 values in its Font DICT 1's Private DICT, not 1"),
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "Not a damaged part."),
    };

    private static TestCffBuilder CidFont() => new TestCffBuilder()
        .CidKeyed(3)
        .ClearGlyphs()
        .Glyph(TestCharString.Of("endchar"), fontDict: 0)
        .Glyph(TestCharString.Of("endchar"), fontDict: 2)
        .Glyph(TestCharString.Of("endchar"), fontDict: 1)
        .Glyph(TestCharString.Of("endchar"), fontDict: 2)
        .LocalSubrs(0, TestCharString.Of("return"))
        .LocalSubrs(2, TestCharString.Of("return"), TestCharString.Of("return"))
        .Widths(0, 500, 0)
        .Widths(1, 1000, 0)
        .Widths(2, 300, 50);

    // The part at byte 3, past the predefined charsets' offsets, for four glyphs and one Font DICT.
    private static byte[] PartOfFourGlyphs(string part) => part switch
    {
        "charset" => [9, 9, 9, 0, 0, 34, 0, 35, 0, 36],
        "FDSelect in format 0" => [9, 9, 9, 0, 0, 0, 0, 0],
        _ => [9, 9, 9, 3, 0, 1, 0, 0, 0, 0, 4],
    };

    private static void ReadPart(string part, byte[] table, ReadBudget budget)
    {
        var reader = new FontTableReader(table, "CFF ", budget);
        if (part == "charset")
        {
            CffCharset.Read(reader, 3, 4);
        }
        else
        {
            CffFdSelect.Read(reader, 3, 4, 1);
        }
    }

    private static TestCffBuilder Glyphs(int count)
    {
        var builder = new TestCffBuilder().ClearGlyphs();
        for (var g = 0; g < count; g++)
        {
            builder.Glyph(TestCharString.Of("endchar"), (ushort)g);
        }

        return builder;
    }

    private static int IndexOf(CffTable cff, CffFontDict fontDict)
    {
        for (var i = 0; i < cff.FontDicts.Count; i++)
        {
            if (ReferenceEquals(cff.FontDicts[i], fontDict))
            {
                return i;
            }
        }

        return -1;
    }

    private static byte[] Patch(TestCffFile file, string part, int delta, params byte[] bytes)
    {
        var data = (byte[])file.Data.Clone();
        bytes.CopyTo(data, file.Offsets[part] + delta);
        return data;
    }
}
