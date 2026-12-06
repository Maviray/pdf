using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Fuzz;

// The fuzz targets (spec IM-09): each applies the contract to its bytes, swallowing only the documented exceptions, and
// tells whether the file was accepted.
public sealed class FuzzTargetsTests
{
    [Fact]
    public void EachTargetAcceptsItsKind()
    {
        Assert.Equal(["font", "jpeg", "png"], FuzzTargets.Names);
        Assert.All(FuzzTargets.Names, target => Assert.True(FuzzTargets.Run(target, Seed(target)), $"the {target} target refused its seed"));
    }

    [Theory]
    [InlineData("font")]
    [InlineData("jpeg")]
    [InlineData("png")]
    public void EachTargetRefusesTheStartOfAFile(string target)
    {
        var seed = Seed(target);
        foreach (var length in new[] { 0, 1, 7, 8 })
        {
            Assert.False(FuzzTargets.Run(target, seed.AsSpan(0, Math.Min(length, seed.Length))), $"the {target} target accepted {length} bytes");
        }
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

    // The font target applies the layout to a fixed text, as shaping will (P3.2 plan, ruling 15): in Noto Sans the text's
    // ff, ffl, ffi and fl ligatures form, and its pairs such as AV, To and Wa kern.
    [Fact]
    public void TheFontTargetShapesTheFixedText()
    {
        var (ligatures, kernedPairs, _, _) = FuzzTargets.ExerciseLayout(TestFonts.NotoSans("Regular"));

        Assert.True(ligatures >= 4, $"{ligatures} ligatures formed.");
        Assert.True(kernedPairs >= 5, $"{kernedPairs} pairs kerned.");
    }

    // The target also fills the fixed text through the text engine, kerned and not (P3.3 plan, ruling 8): Noto Sans
    // kerns it narrower.
    [Fact]
    public void TheFontTargetFillsTheFixedTextKerned()
    {
        var (_, _, kernedWidth, plainWidth) = FuzzTargets.ExerciseLayout(TestFonts.NotoSans("Regular"));

        Assert.True(kernedWidth < plainWidth - 1, $"Kerned, the text is {kernedWidth} pt wide; not kerned, {plainWidth}.");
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

    [Fact]
    public void AnUnknownTargetThrows() => Assert.Throws<ArgumentException>(() => FuzzTargets.Run("gif", []));

    private static byte[] Seed(string target) => target switch
    {
        "jpeg" => TestImages.Bytes("grey.jpg"),
        "png" => new TestPngBuilder(4, 3, 2, 8).Build(),
        _ => new TestFontBuilder().Build(),
    };
}
