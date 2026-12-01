using System.Buffers.Binary;
using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Tests.Fonts;

// Whether a simple glyph's data holds the outline its header promises (E-04). Coordinates themselves aren't read.
public sealed class SimpleGlyphTests
{
    // Two contours of two and three points, three bytes of instructions, and each kind of flag: words, shorts, a repeat,
    // and coordinates that take no bytes.
    private static readonly byte[] Valid = Glyph(
        ends: [1, 4],
        instructions: 3,
        flags: [0x01, 0x0F, 1, 0x31, 0x03], // point 0: words; points 1 and 2: shorts, repeated once; 3: none; 4: x short, y word
        coordinateBytes: (2 + 1 + 1 + 0 + 1) + (2 + 1 + 1 + 0 + 2));

    [Fact]
    public void AValidGlyphPasses() => SimpleGlyph.Check(Valid, 7);

    [Fact]
    public void EveryCutIsRefused()
    {
        for (var length = 1; length < Valid.Length; length++)
        {
            var cut = Valid[..length];
            var error = Assert.Throws<InvalidDataException>(() => SimpleGlyph.Check(cut, 7));
            Assert.Contains("glyph 7", error.Message, StringComparison.Ordinal);
            Assert.StartsWith("The 'glyf' table ", error.Message, StringComparison.Ordinal);
        }
    }

    // Glyphs are padded to even or to four bytes.
    [Fact]
    public void BytesAfterTheOutlineAreAllowed() => SimpleGlyph.Check([.. Valid, 0, 0, 0], 7);

    [Fact]
    public void AnEmptyGlyphPasses() => SimpleGlyph.Check([], 7);

    [Fact]
    public void AGlyphWithoutContoursNeedsOnlyItsHeader() => SimpleGlyph.Check(new byte[10], 7);

    // The glyph closure reads composites.
    [Fact]
    public void ACompositeGlyphIsntRead()
    {
        var glyph = new byte[10];
        BinaryPrimitives.WriteInt16BigEndian(glyph, -1);

        SimpleGlyph.Check(glyph, 7);
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(0, 0, false)]
    [InlineData(1, 1, false)]
    [InlineData(2, 1, false)]
    public void TheContoursEndsMustRise(ushort first, ushort second, bool valid)
    {
        var glyph = Glyph([first, second], 0, [.. Enumerable.Repeat((byte)0x31, 3)], 0);
        if (valid)
        {
            SimpleGlyph.Check(glyph, 7);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => SimpleGlyph.Check(glyph, 7));
        }
    }

    // A repeat count that runs past the last point: the points it adds aren't there, so they need no coordinates.
    [Fact]
    public void ARepeatPastTheLastPointIsCut()
    {
        SimpleGlyph.Check(Glyph([2], 0, [0x0F, 255], 3 + 3), 7);
        Assert.Throws<InvalidDataException>(() => SimpleGlyph.Check(Glyph([2], 0, [0x0F, 255], 3 + 2), 7));
    }

    // The most points a glyph can have, all words.
    [Fact]
    public void ManyPointsAreCounted()
    {
        byte[] flags = [.. Enumerable.Repeat<byte[]>([0x09, 255], 256).SelectMany(pair => pair)];

        SimpleGlyph.Check(Glyph([65535], 0, flags, 65536 * 4), 7);
        Assert.Throws<InvalidDataException>(() => SimpleGlyph.Check(Glyph([65535], 0, flags, (65536 * 4) - 1), 7));
    }

    private static byte[] Glyph(ushort[] ends, ushort instructions, byte[] flags, int coordinateBytes)
    {
        var bytes = new List<byte>();
        void Word(int value)
        {
            var word = new byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(word, (ushort)value);
            bytes.AddRange(word);
        }

        Word(ends.Length);
        bytes.AddRange(new byte[8]); // the bounding box
        foreach (var end in ends)
        {
            Word(end);
        }

        Word(instructions);
        bytes.AddRange(new byte[instructions]);
        bytes.AddRange(flags);
        bytes.AddRange(new byte[coordinateBytes]);
        return [.. bytes];
    }
}
