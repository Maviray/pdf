namespace Maviray.Pdf.Fonts;

/// <summary>
/// Whether a simple glyph's data holds the outline its header promises, which PDF/A needs (spec E-04): a viewer draws
/// nothing for one that is cut short. Only lengths are read. The coordinates aren't interpreted, as everywhere else (F-05).
/// </summary>
internal static class SimpleGlyph
{
    private const int HeaderLength = 10;
    private const byte XIsShort = 0x02;
    private const byte YIsShort = 0x04;
    private const byte Repeats = 0x08;
    private const byte XIsSameOrPositive = 0x10;
    private const byte YIsSameOrPositive = 0x20;

    /// <summary>Checks one glyph's data. An empty glyph and a composite one pass.</summary>
    /// <exception cref="InvalidDataException">The data is cut short, or its contours' ends don't rise.</exception>
    public static void Check(ReadOnlySpan<byte> glyphData, ushort glyphId)
    {
        if (glyphData.IsEmpty)
        {
            return;
        }

        if (glyphData.Length < HeaderLength)
        {
            throw Cut(glyphData, glyphId);
        }

        var reader = new FontTableReader(glyphData, "glyf");
        var contours = reader.Int16(0);
        if (contours <= 0)
        {
            return;
        }

        // The last point of each contour, then the length of the instructions.
        var position = HeaderLength + (2 * contours);
        if (position + 2 > glyphData.Length)
        {
            throw Cut(glyphData, glyphId);
        }

        var last = -1;
        for (var contour = 0; contour < contours; contour++)
        {
            var end = reader.UInt16(HeaderLength + (2 * contour));
            if (end <= last)
            {
                throw reader.Error($"holds glyph {glyphId} with a contour that ends before it starts");
            }

            last = end;
        }

        position += 2 + reader.UInt16(position);
        var coordinates = 0;
        for (var point = 0; point <= last;)
        {
            if (position >= glyphData.Length)
            {
                throw Cut(glyphData, glyphId);
            }

            var flag = glyphData[position++];
            var count = 1;
            if ((flag & Repeats) != 0)
            {
                if (position >= glyphData.Length)
                {
                    throw Cut(glyphData, glyphId);
                }

                count += glyphData[position++];
            }

            // A repeat that runs past the last point adds nothing.
            count = Math.Min(count, last + 1 - point);
            coordinates += count * (Length(flag, XIsShort, XIsSameOrPositive) + Length(flag, YIsShort, YIsSameOrPositive));
            point += count;
        }

        if (position + coordinates > glyphData.Length)
        {
            throw Cut(glyphData, glyphId);
        }
    }

    // A coordinate is one byte, none if it repeats the one before, or two bytes.
    private static int Length(byte flag, byte isShort, byte isSame) =>
        (flag & isShort) != 0 ? 1 : (flag & isSame) != 0 ? 0 : 2;

    private static InvalidDataException Cut(ReadOnlySpan<byte> glyphData, ushort glyphId) =>
        new FontTableReader(glyphData, "glyf").Error($"holds glyph {glyphId} in {glyphData.Length} bytes, less than its outline needs");
}
