using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Fuzz;

// The fuzz targets (spec IM-09): each applies the contract to its bytes, swallowing only the documented exceptions.
public sealed class FuzzTargetsTests
{
    [Fact]
    public void EachTargetAcceptsItsKind()
    {
        Assert.Equal(["font", "jpeg", "png"], FuzzTargets.Names);
        foreach (var target in FuzzTargets.Names)
        {
            FuzzTargets.Run(target, Seed(target));
        }
    }

    [Theory]
    [InlineData("font")]
    [InlineData("jpeg")]
    [InlineData("png")]
    public void EachTargetSwallowsTheDocumentedExceptions(string target)
    {
        var seed = Seed(target);
        foreach (var length in new[] { 0, 1, 7, 8 })
        {
            FuzzTargets.Run(target, seed.AsSpan(0, Math.Min(length, seed.Length)));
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
        FuzzTargets.Run("png", broken);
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
        FuzzTargets.Run("png", broken);
    }

    [Fact]
    public void AFontWithADamagedGlyphIsExercisedToItsSubset()
    {
        var font = TrueTypeFont.Load(new TestFontBuilder().CompositeGlyph(700, new TestComponent(9999, 0x0001)).Build());

        Assert.Throws<InvalidDataException>(() => CompositeGlyph.ReadComponents(font.GetGlyphData((ushort)(font.GlyphCount - 1)), font.GlyphCount));
        FuzzTargets.ExerciseFont(font);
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
