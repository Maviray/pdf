using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// The CID-keyed CFF program a document embeds (P3 CFF fonts spec, CF-03; P3.25 plan, rulings 6 to 9): its parts in
// order, each glyph's program at its CID, the Font DICTs the glyphs use in the order of their first glyph, their
// Private DICTs without subroutines, the matrices as the source has them, and the whole font's glyphs after the CIDs'.
public sealed class CffFontProgramTests
{
    private const string Name = "ABCDEF+Cff-Test";
    private const int Ros = 0x0C1E;
    private const int CidCount = 0x0C22;
    private const int FontBBox = 5;
    private const int FontMatrix = 0x0C07;
    private const int Charset = 15;
    private const int FdSelect = 0x0C25;
    private const int CharStrings = 17;
    private const int FdArray = 0x0C24;
    private const int Private = 18;
    private const int Subrs = 19;
    private const int FontName = 0x0C26;

    private static readonly ushort[] Glyphs = [0, 2, 3, 1];
    private static readonly byte[] HalfScale = TestCffBuilder.Operands(0.0005, 0, 0, 0.0005, 0, 0);

    [Fact]
    public void WritesEachPartInOrder()
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder()), Glyphs, Name);

        var at = 0;
        Assert.Equal([0x01, 0x00, 0x04, 0x04], Part(program, ref at, 4));
        Assert.Equal([0x00, 0x01, 0x01, 0x01, (byte)(Name.Length + 1), .. Encoding.ASCII.GetBytes(Name)], Part(program, ref at, 5 + Name.Length));
        var topIndex = Index(program, at);
        Assert.Equal(1, topIndex.Count);
        var (topStart, topLength) = topIndex.RangeOf(0);
        Assert.Equal([0x00, 0x01, 0x01, 0x01, (byte)(topLength + 1)], program[at..topStart]);
        at = topIndex.End;
        Assert.Equal(
            [0x00, 0x02, 0x01, 0x01, 0x06, 0x0E, .. Encoding.ASCII.GetBytes("Adobe"), .. Encoding.ASCII.GetBytes("Identity")],
            Part(program, ref at, 19));
        Assert.Equal([0x00, 0x00], Part(program, ref at, 2));

        var top = Read(program, 4).TopDict.Entries;
        Assert.Equal([Ros, CidCount, FontMatrix, Charset, FdSelect, CharStrings, FdArray], top.Select(entry => entry.Operator));
        Assert.Equal([0xF8, 0x1B, 0xF8, 0x1C, 0x8B], top[0].Operands);
        Assert.Equal([0x8F], top[1].Operands);
        Assert.Equal([0x1E, 0x1C, 0x3F, 0x8B, 0x8B, 0x1E, 0x1C, 0x3F, 0x8B, 0x8B], top[2].Operands);
        Assert.All(top.Skip(3), entry => Assert.Equal(5, entry.Operands.Length));
        Assert.All(top.Skip(3), entry => Assert.Equal(0x1D, entry.Operands[0]));
        Assert.Equal([0xF8, 0x1B, 0xF8, 0x1C, 0x8B, 0x0C, 0x1E], program[topStart..(topStart + 7)]);

        // Each part starts where the one before it ends, and the Private DICT ends the program.
        Assert.Equal(at, Offset(top, Charset));
        Assert.Equal(at + 5, Offset(top, FdSelect));
        Assert.Equal(at + 5 + 8, Offset(top, CharStrings));
        var charStrings = Index(program, Offset(top, CharStrings));
        Assert.Equal(charStrings.End, Offset(top, FdArray));
        var fdArray = Index(program, Offset(top, FdArray));
        var privateEntry = FontDictEntries(program, fdArray, 0).Single(entry => entry.Operator == Private);
        Assert.Equal(fdArray.End, (int)privateEntry.Values[1]);
        Assert.Equal(program.Length, (int)(privateEntry.Values[0] + privateEntry.Values[1]));
    }

    [Fact]
    public void ItReadsBackAsACidKeyedFont()
    {
        var table = Read(CffFontProgram.Build(Font(new TestCffBuilder()), Glyphs, Name), 4);

        Assert.True(table.IsCidKeyed);
        Assert.Equal(4, table.CharStrings.Count);
        Assert.Equal(0, table.GlobalSubrs.Count);
        var fontDict = Assert.Single(table.FontDicts);
        Assert.Null(fontDict.LocalSubrs);
        Assert.All(Enumerable.Range(0, 4), g => Assert.Same(fontDict, table.FontDictOf((ushort)g)));
    }

    [Fact]
    public void EachCidHoldsItsGlyphsProgram()
    {
        var font = Font(new TestCffBuilder());
        var expected = font.GetCffPrograms(Glyphs);

        var program = CffFontProgram.Build(font, Glyphs, Name);

        var table = Read(program, 4);
        for (var cid = 0; cid < 4; cid++)
        {
            var (start, length) = table.CharStrings.RangeOf(cid);
            Assert.Equal(expected[cid], program[start..(start + length)]);
        }
    }

    [Fact]
    public void TheCharsetIsOneRangeInFormatTwo()
    {
        var font = Font(new TestCffBuilder());

        var program = CffFontProgram.Build(font, Glyphs, Name);
        var notdef = CffFontProgram.Build(font, [0], Name);

        var charset = Offset(Read(program, 4).TopDict.Entries, Charset);
        Assert.Equal([0x02, 0x00, 0x01, 0x00, 0x02], program[charset..(charset + 5)]);
        var top = Read(notdef, 1).TopDict.Entries;
        Assert.Equal(Offset(top, Charset) + 1, Offset(top, FdSelect));
        Assert.Equal(0x02, notdef[Offset(top, Charset)]);
    }

    [Fact]
    public void TheFdSelectIsInFormatThree()
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder()), Glyphs, Name);

        var fdSelect = Offset(Read(program, 4).TopDict.Entries, FdSelect);
        Assert.Equal([0x03, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x04], program[fdSelect..(fdSelect + 8)]);
    }

    [Fact]
    public void ANameKeyedSourceHasOneFontDictWithTheIdentityMatrix()
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder()), Glyphs, Name);

        var fdArray = Index(program, Offset(Read(program, 4).TopDict.Entries, FdArray));
        Assert.Equal(1, fdArray.Count);
        var (start, length) = fdArray.RangeOf(0);
        var privateAt = fdArray.End;
        Assert.Equal(
            [0x8C, 0x8B, 0x8B, 0x8C, 0x8B, 0x8B, 0x0C, 0x07, 0x8F, 0x1D, 0x00, 0x00, (byte)(privateAt >> 8), (byte)privateAt, 0x12],
            program[start..(start + length)]);
    }

    [Fact]
    public void ANameKeyedSourcesOwnMatrixIsCopied()
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder().TopDict(FontMatrix, HalfScale)), Glyphs, Name);

        Assert.Equal(HalfScale, Entry(Read(program, 4).TopDict.Entries, FontMatrix).Operands);
    }

    [Fact]
    public void TheFontBBoxIsCopiedAsWritten()
    {
        var bbox = TestCffBuilder.Operands(-10, -20.5, 1000, 900);

        var program = CffFontProgram.Build(Font(new TestCffBuilder().TopDict(FontBBox, bbox)), Glyphs, Name);
        var without = CffFontProgram.Build(Font(new TestCffBuilder()), Glyphs, Name);

        var top = Read(program, 4).TopDict.Entries;
        Assert.Equal([Ros, CidCount, FontBBox, FontMatrix], top.Take(4).Select(entry => entry.Operator));
        Assert.Equal(bbox, top[2].Operands);
        Assert.DoesNotContain(Read(without, 4).TopDict.Entries, entry => entry.Operator == FontBBox);
    }

    [Fact]
    public void ThePrivateDictIsCopiedWithoutSubrs()
    {
        var cff = new TestCffBuilder()
            .Widths(0, 500, 400.5)
            .PrivateEntry(0, 6, TestCffBuilder.Operands(-15, 15, 500, 15))
            .LocalSubrs(0, TestCharString.Of("0 0 rlineto return"));
        var font = Font(cff);

        var table = Read(CffFontProgram.Build(font, Glyphs, Name), 4);

        var source = font.Cff!.FontDicts[0].Private.Entries;
        Assert.Equal([20, 21, 6, Subrs], source.Select(entry => entry.Operator));
        var fontDict = Assert.Single(table.FontDicts);
        Assert.Equal([20, 21, 6], fontDict.Private.Entries.Select(entry => entry.Operator));
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(source[i].Operands, fontDict.Private.Entries[i].Operands);
        }

        Assert.Equal((500, 400.5), (fontDict.DefaultWidth, fontDict.NominalWidth));
        Assert.Null(fontDict.LocalSubrs);
    }

    // Font DICTs of the source that share one Private DICT get a copy each (P3.25 plan, ruling 6; the review's minor 2).
    [Fact]
    public void FontDictsThatShareAPrivateDictGetACopyEach()
    {
        var font = Font(ThreeFontDicts().PrivateEntry(0, 6, TestCffBuilder.Operands(-15, 15, 500, 15)).SharePrivate());

        var program = CffFontProgram.Build(font, Glyphs, Name);

        var table = Read(program, 4);
        var fdArray = Index(program, Offset(table.TopDict.Entries, FdArray));
        Assert.Equal(3, fdArray.Count);
        var privates = Enumerable.Range(0, 3)
            .Select(k => Entry(FontDictEntries(program, fdArray, k), Private).Values.Select(value => (int)value).ToArray())
            .ToList();
        var (size, first) = (privates[0][0], privates[0][1]);
        Assert.Equal([(size, first), (size, first + size), (size, first + (2 * size))], privates.Select(p => (p[0], p[1])));
        Assert.Equal(program.Length, first + (3 * size));
        var copy = program[first..(first + size)];
        Assert.Equal(copy, program[(first + size)..(first + (2 * size))]);
        Assert.Equal(copy, program[(first + (2 * size))..]);
        Assert.All(table.FontDicts, fd => Assert.Equal([20, 21, 6], fd.Private.Entries.Select(entry => entry.Operator)));
        Assert.All(table.FontDicts, fd => Assert.Equal((500.0, 0.0), (fd.DefaultWidth, fd.NominalWidth)));
    }

    [Fact]
    public void UsedFontDictsKeepTheOrderOfTheirFirstGlyph()
    {
        var font = Font(ThreeFontDicts());

        var program = CffFontProgram.Build(font, [0, 3, 2, 1], Name);

        var table = Read(program, 4);
        Assert.Equal([(500.0, 0.0), (300.0, 50.0), (1000.0, 0.0)], table.FontDicts.Select(fd => (fd.DefaultWidth, fd.NominalWidth)));
        var fdSelect = Offset(table.TopDict.Entries, FdSelect);
        Assert.Equal(
            [0x03, 0x00, 0x04, 0x00, 0x00, 0x00, 0x00, 0x01, 0x01, 0x00, 0x02, 0x02, 0x00, 0x03, 0x01, 0x00, 0x04],
            program[fdSelect..(fdSelect + 17)]);
        Assert.Equal(2, Read(CffFontProgram.Build(font, [0, 3], Name), 2).FontDicts.Count);
        Assert.Single(Read(CffFontProgram.Build(font, [0], Name), 1).FontDicts);
    }

    [Fact]
    public void AFontDictsMatrixIsCopiedAndItsNameDropped()
    {
        var cff = new TestCffBuilder().CidKeyed(2).ClearGlyphs()
            .Glyph(TestCharString.Of("endchar"), 0, 0)
            .Glyph(TestCharString.Of("endchar"), 0, 1)
            .Glyph(TestCharString.Of("endchar"), 0, 0)
            .Glyph(TestCharString.Of("endchar"), 0, 0)
            .FontDictEntry(1, FontMatrix, HalfScale)
            .FontDictEntry(0, FontName, TestCffBuilder.Operands(393))
            .FontDictEntry(1, FontName, TestCffBuilder.Operands(393));

        var program = CffFontProgram.Build(Font(cff), [0, 1], Name);

        var table = Read(program, 2);
        var fdArray = Index(program, Offset(table.TopDict.Entries, FdArray));
        Assert.Equal(2, fdArray.Count);
        Assert.Equal([Private], FontDictEntries(program, fdArray, 0).Select(entry => entry.Operator));
        var second = FontDictEntries(program, fdArray, 1);
        Assert.Equal([FontMatrix, Private], second.Select(entry => entry.Operator));
        Assert.Equal(HalfScale, second[0].Operands);
        Assert.DoesNotContain(table.TopDict.Entries, entry => entry.Operator == FontMatrix);
    }

    // A name-keyed source without a matrix is scaled by its em, 1/unitsPerEm, as FreeType draws it and /W gives its
    // widths. The real is written from integers: the default's bytes for 1,000, exactly for an em of twos and fives, and
    // to ten digits otherwise.
    [Theory]
    [InlineData(1000, "1e1c3f8b8b1e1c3f8b8b")]
    [InlineData(2048, "1e48828125c11f8b8b1e48828125c11f8b8b")]
    [InlineData(400, "1e25c4ff8b8b1e25c4ff8b8b")]
    [InlineData(1200, "1e8333333333c13f8b8b1e8333333333c13f8b8b")]
    public void ANameKeyedSourceWithoutAMatrixIsScaledByItsEm(ushort unitsPerEm, string matrix)
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder(), unitsPerEm), Glyphs, Name);

        Assert.Equal(matrix, Convert.ToHexStringLower(Entry(Read(program, 4).TopDict.Entries, FontMatrix).Operands));
    }

    // A CID-keyed source without a matrix anywhere gets its em's scale in the Top DICT when its em isn't 1,000. One with
    // a matrix in a Font DICT keeps that matrix as its whole scale, as readers take the source's.
    [Theory]
    [InlineData(1000, false, null)]
    [InlineData(2048, false, "1e48828125c11f8b8b1e48828125c11f8b8b")]
    [InlineData(2048, true, null)]
    public void ACidKeyedSourceWithoutATopMatrixIsScaledByItsEm(ushort unitsPerEm, bool fontDictMatrix, string? matrix)
    {
        var cff = fontDictMatrix
            ? new TestCffBuilder().CidKeyed(1).FontDictEntry(0, FontMatrix, HalfScale)
            : new TestCffBuilder().CidKeyed(1);

        var program = CffFontProgram.Build(Font(cff, unitsPerEm), Glyphs, Name);

        var top = Read(program, 4).TopDict;
        Assert.Equal(matrix, top.TryGet(FontMatrix, out var entry) ? Convert.ToHexStringLower(entry.Operands) : null);
    }

    [Fact]
    public void ACidKeyedSourcesTopMatrixIsCopied()
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder().CidKeyed(1).TopDict(FontMatrix, HalfScale)), Glyphs, Name);

        Assert.Equal(HalfScale, Entry(Read(program, 4).TopDict.Entries, FontMatrix).Operands);
    }

    [Fact]
    public void AGlyphForTwoCidsIsWrittenForEach()
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder()), [0, 2, 2], Name);

        var table = Read(program, 3);
        var (start1, length1) = table.CharStrings.RangeOf(1);
        var (start2, length2) = table.CharStrings.RangeOf(2);
        Assert.NotEqual(start1, start2);
        Assert.Equal(program[start1..(start1 + length1)], program[start2..(start2 + length2)]);
        var charset = Offset(table.TopDict.Entries, Charset);
        Assert.Equal([0x02, 0x00, 0x01, 0x00, 0x01], program[charset..(charset + 5)]);
    }

    [Fact]
    public void AProgramOfOnlyNotdefIsWhole()
    {
        var program = CffFontProgram.Build(Font(new TestCffBuilder()), [0], Name);

        var table = Read(program, 1);
        Assert.Equal(1, table.CharStrings.Count);
        Assert.Equal(0x02, program[Offset(table.TopDict.Entries, Charset)]);
        var fdSelect = Offset(table.TopDict.Entries, FdSelect);
        Assert.Equal([0x03, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x01], program[fdSelect..(fdSelect + 8)]);
    }

    [Fact]
    public void TheSameGlyphsGiveTheSameBytes()
    {
        var font = Font(ThreeFontDicts());

        Assert.Equal(CffFontProgram.Build(font, [0, 3, 2, 1], Name), CffFontProgram.Build(font, [0, 3, 2, 1], Name));
    }

    // The CharStrings INDEX is written into the program, not built apart and copied in (the P3.25 review's minor 5): past
    // the glyphs' programs, building allocates the program and little more. Four glyphs of about 30 KB make the copy
    // stand out from the rest.
    [Fact]
    public void BuildingCopiesTheGlyphsOnce()
    {
        var lines = string.Join(" ", Enumerable.Repeat("1 0 rlineto", 10_000));
        var cff = new TestCffBuilder().ClearGlyphs();
        foreach (var sid in new ushort[] { 0, 1, 34, 35 })
        {
            cff.Glyph(TestCharString.Of($"0 0 rmoveto {lines} endchar"), sid);
        }

        var font = Font(cff);
        ushort[] glyphs = [0, 1, 2, 3];
        CffFontProgram.Build(font, glyphs, Name);

        var before = GC.GetAllocatedBytesForCurrentThread();
        font.GetCffPrograms(glyphs);
        var programs = GC.GetAllocatedBytesForCurrentThread() - before;
        before = GC.GetAllocatedBytesForCurrentThread();
        var program = CffFontProgram.Build(font, glyphs, Name);
        var building = GC.GetAllocatedBytesForCurrentThread() - before - programs;

        Assert.True(program.Length > 100_000, $"The program is {program.Length} bytes.");
        Assert.InRange(building, program.Length, program.Length * 5L / 4);
    }

    [Fact]
    public void WholeFontGlyphsFollowTheCids()
    {
        var font = Font(new TestCffBuilder());

        Assert.Equal([0, 3, 3, 1, 2], CffFontProgram.WholeFontGlyphs(font, [0, 3, 3, 1]));
        Assert.Equal([0, 1, 2, 3], CffFontProgram.WholeFontGlyphs(font, [0]));
    }

    [Fact]
    public void AWholeFontKeepsEveryFontDict()
    {
        var font = Font(ThreeFontDicts());
        var glyphs = CffFontProgram.WholeFontGlyphs(font, [0, 2]);

        var program = CffFontProgram.Build(font, glyphs, Name);

        Assert.Equal([0, 2, 1, 3], glyphs);
        var table = Read(program, 4);
        var expected = font.GetCffPrograms(glyphs);
        for (var cid = 0; cid < 4; cid++)
        {
            var (start, length) = table.CharStrings.RangeOf(cid);
            Assert.Equal(expected[cid], program[start..(start + length)]);
        }

        Assert.Equal([(500.0, 0.0), (1000.0, 0.0), (300.0, 50.0)], table.FontDicts.Select(fd => (fd.DefaultWidth, fd.NominalWidth)));
    }

    [Fact]
    public void TheArgumentsAreChecked()
    {
        var font = Font(new TestCffBuilder());
        const string NotdefFirst = "The program's glyph 0 must be .notdef, the font's glyph 0.";

        Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => CffFontProgram.Build(null!, Glyphs, Name)).ParamName);
        Assert.Equal("glyphs", Assert.Throws<ArgumentNullException>(() => CffFontProgram.Build(font, null!, Name)).ParamName);
        Assert.Equal("name", Assert.Throws<ArgumentNullException>(() => CffFontProgram.Build(font, Glyphs, null!)).ParamName);
        Assert.StartsWith(NotdefFirst, Assert.Throws<ArgumentException>(() => CffFontProgram.Build(font, [], Name)).Message);
        Assert.StartsWith(NotdefFirst, Assert.Throws<ArgumentException>(() => CffFontProgram.Build(font, [2, 0], Name)).Message);
        Assert.Equal("name", Assert.Throws<ArgumentException>(() => CffFontProgram.Build(font, Glyphs, "")).ParamName);
        Assert.Equal(
            "Cff-Test: The font's program would hold 65,536 glyphs, more than the 65,535 a CFF font can have. A font that may "
            + "not be subset holds all its glyphs, and a glyph drawn for two texts, such as a space and a no-break space, twice.",
            Assert.Throws<InvalidOperationException>(() => CffFontProgram.Build(font, new ushort[65_536], Name)).Message);
        Assert.Equal(
            "The font has TrueType outlines, so it has no CFF programs.",
            Assert.Throws<InvalidOperationException>(() => CffFontProgram.Build(TestFonts.NotoSans("Regular"), [0], Name)).Message);
    }

    [Fact]
    public void AProgramsErrorNamesTheFontAndTheGlyph()
    {
        var damaged = Font(WithGlyph2("10 20 rmoveto"));
        var computes = Font(WithGlyph2("1 2 add 0 rmoveto endchar"));

        var error = Assert.Throws<InvalidDataException>(() => CffFontProgram.Build(damaged, Glyphs, Name));
        var unsupported = Assert.Throws<NotSupportedException>(() => CffFontProgram.Build(computes, Glyphs, Name));

        Assert.Equal("Cff-Test: The 'CFF ' table has glyph 2, whose program ends without endchar.", error.Message);
        Assert.StartsWith("Cff-Test: ", unsupported.Message);
        Assert.Contains("uses 'add' (12 10)", unsupported.Message);
    }

    // A CID-keyed table whose glyphs 1 to 3 are in Font DICTs 2, 1 and 2, the Font DICTs' widths told apart.
    private static TestCffBuilder ThreeFontDicts() => new TestCffBuilder().CidKeyed(3).ClearGlyphs()
        .Glyph(TestCharString.Of("0 0 rmoveto 500 0 rlineto 0 700 rlineto endchar"), 0, 0)
        .Glyph(TestCharString.Of("endchar"), 0, 2)
        .Glyph(TestCharString.Of("0 0 rmoveto 600 0 rlineto -300 700 rlineto endchar"), 0, 1)
        .Glyph(TestCharString.Of("0 0 rmoveto 650 0 rlineto -325 700 rlineto endchar"), 0, 2)
        .Widths(0, 500, 0)
        .Widths(1, 1000, 0)
        .Widths(2, 300, 50);

    // The default four glyphs, with glyph 2 replaced.
    private static TestCffBuilder WithGlyph2(string program) => new TestCffBuilder().ClearGlyphs()
        .Glyph(TestCharString.Of("endchar"), 0)
        .Glyph(TestCharString.Of("endchar"), 1)
        .Glyph(TestCharString.Of(program), 34)
        .Glyph(TestCharString.Of("endchar"), 35);

    private static TrueTypeFont Font(TestCffBuilder cff, ushort unitsPerEm = 1000) => TrueTypeFont.Load(
        new TestFontBuilder().Names("Cff-Test", "Cff Test", "Regular").UnitsPerEm(unitsPerEm).CffOutlines(cff.Build().Data).Build());

    private static CffTable Read(byte[] program, int glyphCount) => CffTable.Read(program, glyphCount);

    private static CffIndex Index(byte[] program, int offset) =>
        CffIndex.Read(new FontTableReader(program, "CFF ", new ReadBudget(1_000_000)), offset, "test");

    private static IReadOnlyList<CffDictEntry> FontDictEntries(byte[] program, CffIndex fdArray, int fontDict)
    {
        var (start, length) = fdArray.RangeOf(fontDict);
        return CffDict.Read(new FontTableReader(program, "CFF ", new ReadBudget(1_000_000)), start, length, "Font DICT").Entries;
    }

    private static CffDictEntry Entry(IReadOnlyList<CffDictEntry> entries, int op) => entries.Single(entry => entry.Operator == op);

    private static int Offset(IReadOnlyList<CffDictEntry> entries, int op) => (int)Entry(entries, op).Values[0];

    private static byte[] Part(byte[] program, ref int at, int length)
    {
        var part = program[at..(at + length)];
        at += length;
        return part;
    }
}
