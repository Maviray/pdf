using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;
using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Cff;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Fuzz;

// The fuzz targets (spec IM-09): each applies the contract to its bytes, swallowing only the documented exceptions, and
// tells whether the file was accepted.
public sealed class FuzzTargetsTests
{
    [Fact]
    public void EachTargetAcceptsItsKind()
    {
        Assert.Equal(["font", "jpeg", "png", "webp", "gif", "bmp", "tiff"], FuzzTargets.Names);
        Assert.All(FuzzTargets.Names, target => Assert.True(FuzzTargets.Run(target, Seed(target)), $"the {target} target refused its seed"));
    }

    [Theory]
    [InlineData("font")]
    [InlineData("jpeg")]
    [InlineData("png")]
    [InlineData("webp")]
    [InlineData("gif")]
    [InlineData("bmp")]
    [InlineData("tiff")]
    public void EachTargetRefusesTheStartOfAFile(string target)
    {
        var seed = Seed(target);
        foreach (var length in new[] { 0, 1, 7, 8 })
        {
            Assert.False(FuzzTargets.Run(target, seed.AsSpan(0, Math.Min(length, seed.Length))), $"the {target} target accepted {length} bytes");
        }
    }

    // P4.2 plan, ruling 10: a damaged profile is ignored, and its image accepted.
    [Fact]
    public void TheImageTargetsAcceptADamagedProfile()
    {
        var rgb = new TestProfileBuilder("RGB ").Build();
        var grey = new TestProfileBuilder("GRAY").Build();
        rgb[36] = (byte)'x';
        grey[36] = (byte)'x';

        Assert.True(FuzzTargets.Run("jpeg", DamagedJpegTests.ProfiledFile(rgb)));
        Assert.True(FuzzTargets.Run("png", DamagedPngTests.ProfiledFile(grey)));
    }

    // A profile that only IC-06 ignores, one without its tags and one whose tag is too short to hold its type at the
    // profile's end, is ignored without an exception, and its image accepted (#231 review, minor 1).
    [Fact]
    public void TheImageTargetsAcceptAProfileWithoutItsTags()
    {
        var rgb = new TestProfileBuilder("RGB ").Tags(("wtpt", "XYZ ")).Build();
        var grey = new TestProfileBuilder("GRAY").Tags(("kTRC", "curv")).Tag("kTRC", 164, 0).Build();

        Assert.True(FuzzTargets.Run("jpeg", DamagedJpegTests.ProfiledFile(rgb)));
        Assert.True(FuzzTargets.Run("png", DamagedPngTests.ProfiledFile(grey)));
    }

    // P4.6 plan, Task 6: a JPEG that was read decodes or has a reason why not, never both and never neither. One that
    // doesn't decode is accepted all the same, since a document takes it as it is.
    [Fact]
    public void TheJpegTargetDecodesWhatItReads()
    {
        var samples = new JpegSamples(1, 1, JpegColours.AsStored, [new JpegPlane([0], 1, 1, 1, 1, 1)]);
        FuzzTargets.CheckDecoded(samples, null);
        FuzzTargets.CheckDecoded(null, "scan 1 is damaged");
        Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckDecoded(null, null));
        Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckDecoded(samples, "scan 1 is damaged"));

        var damaged = JpegDamageTests.WithScanData(new TestJpegEncoder(8, 8, (1, 1, 1)).Build(), "");
        Assert.Null(JpegDecoder.Decode(JpegImage.Read(damaged), out _));
        Assert.True(FuzzTargets.Run("jpeg", damaged));
        Assert.True(FuzzTargets.Run("jpeg", new TestJpegEncoder(8, 8, (1, 1, 1)).Build()));
    }

    // P4.8 plan, Task 5: 61 by 47 pixels, whose larger side gets half of its pixels.
    [Fact]
    public void ADecodedFileIsWrittenOnceMoreScaled()
    {
        var file = TestImages.Bytes("texture-444.jpg");

        var (document, diagnostics) = FuzzTargets.WriteDownsampled(file, JpegImage.Read(file));

        var image = Assert.Single(DownsampledImagesTests.Images(document));
        Assert.Equal((31, 31), (image.Width, image.Height));
        Assert.Empty(diagnostics);
    }

    // The limit counts what is held beside the decoder's own, so a file that decodes may be over it. An image of 1 by 1
    // pixels has nothing to scale. An ignored colour profile isn't the check's.
    [Fact]
    public void AnUndecodedFileMustSaySo()
    {
        const string Limit = "it would take 300,000,000 bytes to decode and scale, more than the 268,435,456 the library allows";
        var image = JpegImage.Read(new TestJpegEncoder(8, 8, (1, 1, 1)).Build());
        var pixel = JpegImage.Read(new TestJpegEncoder(1, 1, (1, 1, 1)).Build());
        static Diagnostic Kept(string reason) => new(DiagnosticKind.ImageNotDownsampled, $"The JPEG is written as it is, not downsampled: {reason}.", "Image", 1);
        var profile = new Diagnostic(DiagnosticKind.ColorProfileIgnored, "The JPEG has a colour profile that is ignored.", "Image", 1);

        FuzzTargets.CheckDownsampled(image, [profile], null);
        FuzzTargets.CheckDownsampled(image, [profile, Kept("scan 1 is damaged")], "scan 1 is damaged");
        FuzzTargets.CheckDownsampled(image, [Kept(Limit)], null);
        FuzzTargets.CheckDownsampled(image, [Kept(Limit)], "scan 1 is damaged");
        FuzzTargets.CheckDownsampled(pixel, [], "scan 1 is damaged");

        Finding(image, [], "scan 1 is damaged");
        Finding(image, [profile], "scan 1 is damaged");
        Finding(image, [Kept("scan 1 is damaged")], null);
        Finding(image, [Kept("scan 2 is damaged")], "scan 1 is damaged");
        Finding(image, [Kept("scan 1 is damaged"), Kept("scan 1 is damaged")], "scan 1 is damaged");
        Finding(pixel, [Kept("scan 1 is damaged")], "scan 1 is damaged");

        static void Finding(JpegImage image, Diagnostic[] diagnostics, string? problem) =>
            Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckDownsampled(image, diagnostics, problem));
    }

    // P4.10 plan, ruling 10: a WebP, GIF, BMP or TIFF that reads decodes, and one small enough to be written scaled is far under
    // the limit, so a report that it wasn't scaled is a finding, whatever the reason.
    [Fact]
    public void ADecodedImageThatIsReportedIsAFinding()
    {
        var gif = RasterImage.Read(TestImages.Bytes("texture.gif"));
        var profile = new Diagnostic(DiagnosticKind.ColorProfileIgnored, "The BMP has a colour profile that is ignored.", "Image", 1);
        var kept = new Diagnostic(
            DiagnosticKind.ImageNotDownsampled,
            "The GIF is written as it is, not downsampled: it would take 300,000,000 bytes to decode and scale, more than the 268,435,456 the library allows.",
            "Image",
            1);

        FuzzTargets.CheckDownsampled(gif, [], null);
        FuzzTargets.CheckDownsampled(gif, [profile], null);

        var error = Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckDownsampled(gif, [profile, kept], null));
        Assert.StartsWith("the GIF decodes, and was reported as [The GIF is written as it is", error.Message, StringComparison.Ordinal);
    }

    // P4.10 plan, ruling 10: 268 million pixels in 60 bytes are read, and not written, so that a run stays short. So are the
    // 89 million that a WebP may have, whose lossless reader keeps the 4 MiB that a copy can reach (P4.11 plan, ruling 11).
    [Theory]
    [InlineData("bmp", "bmp", 1)]
    [InlineData("tiff", "tiff", 1)]
    [InlineData("webp", "lossless", 5)]
    [InlineData("webp", "lossy", 5)]
    public void AHugeImageIsReadAndNotWritten(string target, string kind, int mebibytes)
    {
        var file = kind switch
        {
            "bmp" => new TestBmpBuilder(16_384, 16_384, 8).Palette((255, 0, 0)).Compression(1).Data(0, 1).Build(),
            "tiff" => new TestTiffBuilder().Page(16_384, 16_384, 1, 1).Compression(8)
                .Segments(TestTiffCodes.Deflate(new byte[16_384 * 2_048])).Build(),
            "lossless" => TestWebP.File(TestWebP.Chunk("VP8L", TestVp8lWriter.OneColour(16_384, 5_461, 0xFF336699))),
            _ => TestWebP.File(TestWebP.Chunk("VP8 ", new TestVp8Writer(16_383, 5_461) { IsSkipped = _ => true }.Build())),
        };

        var before = GC.GetAllocatedBytesForCurrentThread();
        var accepted = FuzzTargets.Run(target, file);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(accepted);
        Assert.True(allocated < mebibytes << 20, $"{allocated:N0} bytes were allocated.");
    }

    // A page that isn't read doesn't refuse the file, and one that can't be written is a finding on any of the first four.
    [Fact]
    public void TheTiffTargetReadsTheFirstPages()
    {
        TestTiffBuilder Of(params bool[] readable)
        {
            var file = new TestTiffBuilder();
            foreach (var isRead in readable)
            {
                file.Page(2, 2, 8, 1, 1, 2, 3, 4);
                _ = isRead ? file : file.Field(259, 3, 7);
            }

            return file;
        }

        Assert.True(FuzzTargets.Run("tiff", Of(true, false).Build()));
        Assert.True(FuzzTargets.Run("tiff", Of(false, false, false, true).Build()));
        Assert.False(FuzzTargets.Run("tiff", Of(false, false, false, false, true).Build()));
        Assert.False(FuzzTargets.Run("tiff", Of(true, true).EndsAt(0).Build()));
        Assert.False(FuzzTargets.Run("tiff", TestImages.Bytes("grey.jpg")));
    }

    [Fact]
    public void TheTiffTargetTakesFaxAndJpegPages()
    {
        TestTiffBuilder Page(int height, byte[] jpeg) => TestTiffJpegs.Page(16, height, 1, 1).Strips(16).Segments(jpeg);
        var jpeg = new TestJpegEncoder(16, 16, (1, 1, 1)).Build();
        var damaged = JpegDamageTests.WithScanData(jpeg, "1111");

        Assert.All(DamagedTiffTests.CodedKinds, kind => Assert.True(FuzzTargets.Run("tiff", DamagedTiffTests.FileOf(kind)), kind));
        Assert.False(FuzzTargets.Run("tiff", new TestTiffBuilder().Page(16, 16, 1, 1).Compression(4).Segments([0, 0, 0]).Build()));

        // The strip of a page that is lower has to be decoded.
        Assert.True(FuzzTargets.Run("tiff", Page(15, jpeg).Build()));
        Assert.False(FuzzTargets.Run("tiff", Page(15, damaged).Build()));
        Assert.True(FuzzTargets.Run("tiff", Page(16, damaged).Build()));
    }

    // A TIFF's JPEG data that goes into the PDF as it is, is a JPEG in all but its wrapping. Decoded, it is written with exact
    // pixels too.
    [Fact]
    public void ATiffsUndecodedJpegMustSaySo()
    {
        const string Problem = "the data of scan 1 ends in MCU 1 of 4";
        var jpeg = new TestJpegEncoder(16, 16, (1, 1, 1)).Build();
        byte[] Of(int height, byte[] strip) => TestTiffJpegs.Page(16, height, 1, 1).Strips(16).Segments(strip).Build();
        var file = Of(16, JpegDamageTests.WithScanData(jpeg, "1111"));
        var (whole, damaged, decoded) = (TiffImage.Read(Of(16, jpeg)), TiffImage.Read(file), TiffImage.Read(Of(15, jpeg)));

        Assert.Equal([null, Problem, null], new[] { whole, damaged, decoded }.Select(FuzzTargets.ProblemOf));
        Assert.Equal([false], FuzzTargets.ExactPixelsFor(whole));
        Assert.Equal([false, true], FuzzTargets.ExactPixelsFor(decoded));

        var (_, diagnostics) = FuzzTargets.WriteDownsampled(file, damaged);
        FuzzTargets.CheckDownsampled(damaged, diagnostics, Problem);
        Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckDownsampled(damaged, [], Problem));
        Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckDownsampled(whole, diagnostics, null));

        var overTheLimit = new Diagnostic(
            DiagnosticKind.ImageNotDownsampled,
            "The JPEG is written as it is, not downsampled: "
                + "it would take 300,000,000 bytes to decode and scale, more than the 268,435,456 the library allows.",
            "Image",
            1);
        FuzzTargets.CheckDownsampled(whole, [overTheLimit], null);
        Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckDownsampled(decoded, [overTheLimit], null));
    }

    [Fact]
    public void ThePngTargetPutsTheCrcsRight()
    {
        var png = new TestPngBuilder(4, 3, 2, 8).Build();
        var broken = (byte[])png.Clone();
        for (var position = 8; position < broken.Length;)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(broken.AsSpan(position));
            broken[position + 8 + length] ^= 0xFF;
            position += 12 + length;
        }

        Assert.Throws<InvalidDataException>(() => RasterImage.Read(broken));
        Assert.Equal(png, FuzzTargets.WithRightCrcs(broken));
        Assert.True(FuzzTargets.Run("png", broken));
    }

    [Fact]
    public void TheCrcRepairLeavesAChunkThatRunsPastTheEnd()
    {
        var png = new TestPngBuilder(4, 3, 2, 8).Build();
        var broken = (byte[])png.Clone();
        broken[8 + 8 + 13] ^= 0xFF;                                          // IHDR's CRC, which the repair puts right
        BinaryPrimitives.WriteUInt32BigEndian(broken.AsSpan(8 + 25), 0x7FFF_FFFF); // the next chunk runs past the end

        var repaired = FuzzTargets.WithRightCrcs(broken);

        Assert.Equal(png[..33], repaired[..33]);
        Assert.Equal(broken[33..], repaired[33..]);
        Assert.False(FuzzTargets.Run("png", broken));
    }

    // The font target shapes a fixed text through the text engine (P3.4 plan, ruling 11): in Noto Sans the text's ff, ffl,
    // ffi and ffl ligatures form, and its pairs such as AV, To and Wa kern.
    [Fact]
    public void TheFontTargetShapesTheFixedText()
    {
        var layout = FuzzTargets.ExerciseLayout(TestFonts.NotoSans("Regular"));

        Assert.True(layout.Ligatures >= 4, $"{layout.Ligatures} ligatures formed.");
        Assert.True(layout.KernedPairs >= 5, $"{layout.KernedPairs} pairs kerned.");
    }

    // Shaped, kerned and ligated, the fixed text is narrower in Noto Sans than plain (P3.3 plan, ruling 8).
    [Fact]
    public void TheFontTargetFillsTheFixedTextShaped()
    {
        var layout = FuzzTargets.ExerciseLayout(TestFonts.NotoSans("Regular"));

        Assert.True(layout.ShapedWidth < layout.PlainWidth - 1, $"Shaped, the text is {layout.ShapedWidth} pt wide; plain, {layout.PlainWidth}.");
    }

    // A damaged layout table is ignored, not refused: the font is accepted (KL-03).
    [Fact]
    public void AFontWithADamagedGposIsAccepted() =>
        Assert.True(FuzzTargets.Run("font", new TestFontBuilder().Table("GPOS", [0xDE, 0xAD, 0xBE, 0xEF]).Build()));

    [Fact]
    public void AFontWithADamagedGlyphIsExercisedToItsSubset()
    {
        var font = TrueTypeFont.Load(new TestFontBuilder().CompositeGlyph(700, new TestComponent(9999, 0x0001)).Build());

        Assert.Throws<InvalidDataException>(() => CompositeGlyph.ReadComponents(font.GetGlyphData((ushort)(font.GlyphCount - 1)), font.GlyphCount));
        Assert.False(FuzzTargets.ExerciseFont(font)); // the subset reached the damaged glyph, which refused it
    }

    // A CFF font's programs take the subset's place: each glyph's program builds and is checked, then the program a
    // document embeds, of every glyph, builds and reads back (P3.24 plan, ruling 19; P3.25 plan, ruling 17).
    [Theory]
    [InlineData("Noto Serif Regular")]
    [InlineData("Noto Sans CJK SC cut")]
    public void TheFontTargetBuildsEveryCffProgram(string name)
    {
        var path = name == "Noto Serif Regular" ? TestFonts.NotoSerifPath("Regular") : TestFonts.NotoSansCjkCutPath();

        Assert.True(FuzzTargets.Run("font", File.ReadAllBytes(path)));
    }

    [Fact]
    public void AnEmbeddedProgramThatReadsBackPasses() =>
        FuzzTargets.CheckEmbeddedProgram(EveryGlyph(TestFonts.NotoSerif("Regular")), 3830, 1);

    [Fact]
    public void AnEmbeddedProgramThatDoesntReadBackIsAFinding()
    {
        var program = EveryGlyph(TestFonts.NotoSerif("Regular"));

        var error = Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckEmbeddedProgram(program[..^1], 3830, 1));

        Assert.StartsWith("the embedded program", error.Message, StringComparison.Ordinal);
    }

    // The cut CJK font's program keeps all 8 of its Font DICTs, more than the 7 it is checked against.
    [Fact]
    public void AnEmbeddedProgramWithMoreFontDictsIsAFinding()
    {
        var font = TestFonts.NotoSansCjkCut();

        var error = Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckEmbeddedProgram(EveryGlyph(font), font.GlyphCount, 7));

        Assert.StartsWith("the embedded program", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACffFontWithADamagedProgramIsRefusedAtItsPrograms()
    {
        var font = CffFont("0 0 rmoveto 10 0 rlineto");

        Assert.Throws<InvalidDataException>(() => font.GetCffPrograms([2]));
        Assert.False(FuzzTargets.ExerciseFont(font));
    }

    [Fact]
    public void ACffFontWithAComputingGlyphIsRefusedAtItsPrograms()
    {
        var font = CffFont("1 2 add 0 rmoveto endchar");

        Assert.Throws<NotSupportedException>(() => font.GetCffPrograms([2]));
        Assert.False(FuzzTargets.ExerciseFont(font));
    }

    // The glyphs built one by one spend one budget, the one a call for all of them has, so a font whose every glyph reads
    // the most takes no longer than that call; with a budget each, 65,535 such glyphs took 10.5 seconds (the P3.24
    // review's minor 2). Glyphs 2 and 3 each read 200,304 bytes: under one glyph's limit, so each builds alone, and
    // together more than the four glyphs' budget, so glyph 3 is refused.
    [Fact]
    public void TheFontTargetsGlyphsShareOneBudget()
    {
        var heavy = TestCharString.Of($"0 0 rmoveto {string.Join(' ', Enumerable.Repeat("-107 callsubr", 100))} endchar");
        var font = TrueTypeFont.Load(new TestFontBuilder()
            .CffOutlines(new TestCffBuilder().ClearGlyphs()
                .Glyph(TestCharString.Of("endchar"), 0)
                .Glyph(TestCharString.Of("endchar"), 1)
                .Glyph(heavy, 34)
                .Glyph(heavy, 35)
                .LocalSubrs(0, TestCharString.Of($"{string.Join(' ', Enumerable.Repeat("dotsection", 1000))} return"))
                .Build().Data)
            .Build());

        Assert.Single(font.GetCffPrograms([3]));
        Assert.Equal(3, FuzzTargets.ExerciseEachProgram(font));
    }

    // An image is accepted when the call reads it and a document that draws it is written (IM-09), so only the read may
    // refuse it: a documented exception from the write is a finding.
    [Fact]
    public void AFileThatIsReadMustBeWritten()
    {
        Assert.Throws<InvalidDataException>(() => FuzzTargets.Accepted(() => { }, () => throw new InvalidDataException("write")));
        Assert.Throws<NotSupportedException>(() => FuzzTargets.Accepted(() => { }, () => throw new NotSupportedException("write")));
        Assert.True(FuzzTargets.Accepted(() => { }, () => { }));
    }

    [Fact]
    public void AFileThatIsntReadIsRefusedAndNotWritten()
    {
        var written = false;

        Assert.False(FuzzTargets.Accepted(() => throw new InvalidDataException("read"), () => written = true));
        Assert.False(FuzzTargets.Accepted(() => throw new NotSupportedException("read"), () => written = true));
        Assert.Throws<ArgumentException>(() => FuzzTargets.Accepted(() => throw new ArgumentException("read"), () => written = true));
        Assert.False(written);
    }

    // The font target lists a file's faces, then loads each (P3.26 plan, ruling 11).
    [Fact]
    public void TheFontTargetLoadsEachFaceOfACollection()
    {
        var otc = File.ReadAllBytes(TestFonts.NotoSerifCollectionPath());

        Assert.Equal((2, true), FuzzTargets.ExerciseFaces(otc, FontRegistry.ReadFaces(otc)));
        Assert.True(FuzzTargets.Run("font", otc), "The font target refused the collection.");
    }

    [Fact]
    public void OnlyTheFirstFourFacesAreLoaded()
    {
        var file = new TestCollectionBuilder().Face(new TestFontBuilder().Build(), times: 6).Build();

        Assert.Equal(4, FuzzTargets.ExerciseFaces(file, FontRegistry.ReadFaces(file)).Loaded);
    }

    [Fact]
    public void AListingThatDisagreesWithItsFaceIsAFinding()
    {
        var ttc = File.ReadAllBytes(TestFonts.DejaVuSansCollectionPath());
        var faces = FontRegistry.ReadFaces(ttc);

        var finding = Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckListing(faces[0], TrueTypeFont.Load(ttc, 1)));

        Assert.StartsWith("the listing of face 0", finding.Message, StringComparison.Ordinal);
    }

    // A face listed as damaged must not load (the review's minor 1).
    [Fact]
    public void AFaceListedAsDamagedThatLoadsIsAFinding()
    {
        var os2 = new byte[80];
        os2[1] = 4;
        var damaged = Assert.Single(FontRegistry.ReadFaces(new TestFontBuilder().Table("OS/2", os2).Build()));
        var sound = new TestFontBuilder().Build();

        var finding = Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckListing(damaged, TrueTypeFont.Load(sound)));

        Assert.StartsWith("the listing of face 0 gives damage, \"TestFont-Regular: The 'OS/2' table ", finding.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => FuzzTargets.ExerciseFaces(sound, [damaged]));
    }

    // A single font the listing refuses must not load. A collection's refusal isn't checked: the listing refuses it for
    // any face's directory, and one face loads without reading the others.
    [Fact]
    public void ARefusalOfAFontThatLoadsIsAFinding()
    {
        var refusal = new InvalidDataException("A refusal.");

        var finding = Assert.Throws<InvalidOperationException>(
            () => FuzzTargets.CheckRefusal(File.ReadAllBytes(TestFonts.NotoSansPath("Regular")), refusal));

        Assert.StartsWith("the listing refused the file", finding.Message, StringComparison.Ordinal);
        FuzzTargets.CheckRefusal(File.ReadAllBytes(TestFonts.DejaVuSansCollectionPath()), refusal);
    }

    // A face that loading refuses as unsupported must be listed with that reason, save the CFF table's own refusals,
    // which the listing doesn't read (ruling 6; the review's finding).
    [Fact]
    public void ALoadRefusalTheListingDidNotGiveIsAFinding()
    {
        var restricted = new TestFontBuilder().FsType(0x0002).Build();
        var usable = Assert.Single(FontRegistry.ReadFaces(new TestFontBuilder().Build()));
        var listed = Assert.Single(FontRegistry.ReadFaces(restricted));
        var refusal = Assert.Throws<NotSupportedException>(() => TrueTypeFont.Load(restricted));

        var unlisted = Assert.Throws<InvalidOperationException>(() => FuzzTargets.CheckLoadRefusal(usable, refusal));
        var another = Assert.Throws<InvalidOperationException>(
            () => FuzzTargets.CheckLoadRefusal(listed, new NotSupportedException("TestFont-Regular: A variable font.")));

        Assert.StartsWith("the listing of face 0 gives no reason, and loading refuses it: ", unlisted.Message, StringComparison.Ordinal);
        Assert.StartsWith("the listing of face 0 gives the reason \"", another.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => FuzzTargets.ExerciseFaces(restricted, [usable]));
        FuzzTargets.CheckLoadRefusal(listed, refusal);
        FuzzTargets.CheckLoadRefusal(usable, new NotSupportedException("TestFont-Regular: The 'CFF ' table has a SyntheticBase, which isn't supported."));
    }

    [Fact]
    public void AnUnknownTargetThrows() => Assert.Throws<ArgumentException>(() => FuzzTargets.Run("svg", []));

    // The program a document embeds for a font that may not be subset, of every glyph in glyph order.
    private static byte[] EveryGlyph(TrueTypeFont font) =>
        CffFontProgram.Build(font, [.. Enumerable.Range(0, font.GlyphCount).Select(g => (ushort)g)], "Fuzz");

    // The builder's four glyphs with CFF outlines, glyph 2, mapped from A, given this program.
    private static TrueTypeFont CffFont(string glyph2) => TrueTypeFont.Load(new TestFontBuilder()
        .CffOutlines(new TestCffBuilder().ClearGlyphs()
            .Glyph(TestCharString.Of("endchar"), 0)
            .Glyph(TestCharString.Of("endchar"), 1)
            .Glyph(TestCharString.Of(glyph2), 34)
            .Glyph(TestCharString.Of("0 0 rmoveto 650 0 rlineto endchar"), 35)
            .Build().Data)
        .Build());

    private static byte[] Seed(string target) => target switch
    {
        "jpeg" => TestImages.Bytes("grey.jpg"),
        "png" => new TestPngBuilder(4, 3, 2, 8).Build(),
        "webp" => TestImages.Bytes("texture-lossless-palette.webp"),
        "gif" => TestImages.Bytes("texture-transparent.gif"),
        "bmp" => TestImages.Bytes("texture-palette.bmp"),
        "tiff" => TestImages.Bytes("texture-packbits.tif"),
        _ => new TestFontBuilder().Build(),
    };
}
