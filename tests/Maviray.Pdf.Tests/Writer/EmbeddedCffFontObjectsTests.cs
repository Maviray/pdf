using System.IO.Compression;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Cff;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>
/// The objects an embedded CFF font writes when its document closes (spec CF-04; P3.25 plan, ruling 10):
/// <c>FontFile3</c> holding the CID-keyed program, the font descriptor, a <c>CIDFontType0</c> without a
/// <c>CIDToGIDMap</c>, ToUnicode and, at the reserved reference, the Type 0 font, five objects whether the font is subset
/// or embedded whole. The font is the default <see cref="TestCffBuilder"/>'s in <see cref="TestFontBuilder"/>'s tables,
/// which map space, A and B to glyphs 1, 2 and 3, with advances 250, 600 and 650; <c>.notdef</c>'s is 500.
/// </summary>
public sealed class EmbeddedCffFontObjectsTests
{
    private static readonly (ushort Glyph, int CodePoint)[] Pairs = [(2, 'A'), (3, 'B'), (1, ' ')];

    [Fact]
    public void WritesTheFiveObjects()
    {
        var bytes = CffFont(new TestFontBuilder(), new TestCffBuilder());

        var file = WriteFont(bytes, PdfConformance.None, Pairs);

        AssertTheFiveObjects(file, EmbeddedFontName.Tagged(TrueTypeFont.Load(bytes), [0, 2, 3, 1]));
    }

    [Fact]
    public void FontFile3HoldsTheProgram()
    {
        var bytes = CffFont(new TestFontBuilder(), new TestCffBuilder());
        var font = TrueTypeFont.Load(bytes);
        var name = EmbeddedFontName.Tagged(font, [0, 2, 3, 1]);

        var file = WriteFont(bytes, PdfConformance.None, Pairs);

        var dictionary = EmbeddedFontObjectsTests.DictionaryOf(file.ObjectText(2));
        Assert.Contains("/Subtype /CIDFontType0C", dictionary, StringComparison.Ordinal);
        Assert.DoesNotContain("/Length1", dictionary, StringComparison.Ordinal);
        Assert.Equal(CffFontProgram.Build(font, [0, 2, 3, 1], name), EmbeddedFontObjectsTests.DataOf(file.ObjectText(2)));
    }

    [Fact]
    public void AWholeCffFontHasAllItsGlyphsAndNoTag()
    {
        var bytes = CffFont(new TestFontBuilder().FsType(0x0100), new TestCffBuilder());

        var file = WriteFont(bytes, PdfConformance.None, (2, 'A'), (3, 'B'));

        Assert.Equal(6, file.Offsets.Count); // the free entry and five objects
        Assert.Contains("/BaseFont /TestFont-Regular ", EmbeddedFontObjectsTests.DictionaryOf(file.ObjectText(1)), StringComparison.Ordinal);
        Assert.Equal(
            CffFontProgram.Build(TrueTypeFont.Load(bytes), [0, 2, 3, 1], "TestFont-Regular"),
            EmbeddedFontObjectsTests.DataOf(file.ObjectText(2)));
        var cidFont = EmbeddedFontObjectsTests.DictionaryOf(file.ObjectText(4));
        Assert.StartsWith("<</Type /Font /Subtype /CIDFontType0 /BaseFont /TestFont-Regular ", cidFont, StringComparison.Ordinal);
        Assert.EndsWith("/FontDescriptor 3 0 R /W [0 [500 600 650]]>>", cidFont, StringComparison.Ordinal);
        Assert.DoesNotContain("/CIDToGIDMap", cidFont, StringComparison.Ordinal);
    }

    // A whole font holds the CIDs' glyphs, then the glyphs they don't use: a font of 65,535 glyphs passes the most a CFF
    // program can hold as soon as one glyph has two CIDs, as a space and a no-break space may (the P3.25 review's minor 1).
    [Fact]
    public void AWholeCffFontOfTheMostGlyphsFailsNamingItOnceAGlyphHasTwoCids()
    {
        var builder = new TestFontBuilder().FsType(0x0100);
        var cff = new TestCffBuilder().CidKeyed(1).ClearGlyphs();
        for (var glyph = 0; glyph < 65_535; glyph++)
        {
            if (glyph >= 4)
            {
                builder.EmptyGlyph(250);
            }

            cff.Glyph(TestCharString.Of("endchar"));
        }

        var bytes = CffFont(builder, cff);

        Assert.Equal(6, WriteFont(bytes, PdfConformance.None, (1, ' ')).Offsets.Count);
        var error = Assert.Throws<InvalidOperationException>(() => WriteFont(bytes, PdfConformance.None, (1, ' '), (1, 0xA0)));
        Assert.Equal(
            "TestFont-Regular: The font's program would hold 65,536 glyphs, more than the 65,535 a CFF font can have. A font "
            + "that may not be subset holds all its glyphs, and a glyph drawn for two texts, such as a space and a no-break "
            + "space, twice.",
            error.Message);
    }

    [Theory]
    [InlineData(PdfConformance.None)]
    [InlineData(PdfConformance.PdfA2b)]
    public void ADamagedGlyphFailsTheWrite(PdfConformance conformance)
    {
        var cff = new TestCffBuilder().ClearGlyphs()
            .Glyph(TestCharString.Of("endchar"), 0)
            .Glyph(TestCharString.Of("endchar"), 1)
            .Glyph(TestCharString.Of("10 20 rmoveto"), 34)
            .Glyph(TestCharString.Of("endchar"), 35);
        var bytes = CffFont(new TestFontBuilder(), cff);

        var error = Assert.Throws<InvalidDataException>(() => WriteFont(bytes, conformance, Pairs));

        Assert.Equal("TestFont-Regular: The 'CFF ' table has glyph 2, whose program ends without endchar.", error.Message);
    }

    [Fact]
    public void APdfAFileWritesACffFontAsAnyOther()
    {
        var bytes = CffFont(new TestFontBuilder(), new TestCffBuilder());

        var file = WriteFont(bytes, PdfConformance.PdfA2b, Pairs);

        AssertTheFiveObjects(file, EmbeddedFontName.Tagged(TrueTypeFont.Load(bytes), [0, 2, 3, 1]));
    }

    private static void AssertTheFiveObjects(PdfFileStructure file, string name)
    {
        Assert.Equal(6, file.Offsets.Count); // the free entry and five objects
        Assert.Equal(
            $"<</Type /Font /Subtype /Type0 /BaseFont /{name} /Encoding /Identity-H /DescendantFonts [4 0 R] /ToUnicode 5 0 R>>",
            EmbeddedFontObjectsTests.DictionaryOf(file.ObjectText(1)));
        Assert.Equal(
            $"<</Type /Font /Subtype /CIDFontType0 /BaseFont /{name} "
            + "/CIDSystemInfo <</Registry (Adobe) /Ordering (Identity) /Supplement 0>> /FontDescriptor 3 0 R "
            + "/W [0 [500 600 650 250]]>>",
            EmbeddedFontObjectsTests.DictionaryOf(file.ObjectText(4)));
        var descriptor = EmbeddedFontObjectsTests.DictionaryOf(file.ObjectText(3));
        Assert.StartsWith($"<</Type /FontDescriptor /FontName /{name} ", descriptor, StringComparison.Ordinal);
        Assert.EndsWith("/FontFile3 2 0 R>>", descriptor, StringComparison.Ordinal);
        Assert.Equal(ToUnicodeCMap.Build(["", "A", "B", " "]), EmbeddedFontObjectsTests.DataOf(file.ObjectText(5)));
    }

    private static byte[] CffFont(TestFontBuilder builder, TestCffBuilder cff) => builder.CffOutlines(cff.Build().Data).Build();

    /// <summary>Embeds the font, encodes the pairs, and closes a file holding only its objects; object 1 is the Type 0 font.</summary>
    private static PdfFileStructure WriteFont(byte[] fontFile, PdfConformance conformance, params (ushort Glyph, int CodePoint)[] pairs)
    {
        var destination = new MemoryStream();
        var options = new PdfWriterOptions { CompressionLevel = CompressionLevel.NoCompression, Conformance = conformance };
        using (var file = new PdfFileWriter(destination, options))
        {
            var fonts = new FontResources(file);
            var font = fonts.Embed(TrueTypeFont.Load(fontFile));
            foreach (var (glyph, codePoint) in pairs)
            {
                font.Encode(glyph, codePoint);
            }

            fonts.NameOf(font);
            fonts.WriteAll();
            file.Close(fonts.ReferenceOf(font));
        }

        return PdfFileStructure.Parse(destination.ToArray());
    }
}
