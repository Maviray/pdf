using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// The CID-keyed CFF program a document embeds for a font with CFF outlines (spec CF-03; P3.25 plan, rulings 6 to 9).
/// Glyph n of the program, CID n, holds the program of the n-th glyph it is given, with its subroutines written in, so
/// the program has none. Its Font DICTs are the ones those glyphs use, in the order of their first glyph, each with its
/// Private DICT copied without <c>Subrs</c>. The Top DICT copies the source's <c>FontBBox</c> and <c>FontMatrix</c>. A
/// name-keyed source without a <c>FontMatrix</c> gets its em's scale written out, 1/<c>unitsPerEm</c>, the default's for
/// 1,000 units, and its one Font DICT the identity, as viewers need (ruling 1); a CID-keyed source of another em with no
/// matrix at all gets the scale too. Every number the program writes is an integer, a copy of the source's bytes, or a
/// real written from integers, so the same glyphs give the same bytes on every platform.
/// </summary>
internal static class CffFontProgram
{
    private const int MaxGlyphs = 65535;
    private const int FontBBoxOperator = 5;
    private const int CharsetOperator = 15;
    private const int CharStringsOperator = 17;
    private const int PrivateOperator = 18;
    private const int SubrsOperator = 19;
    private const int FontMatrixOperator = 0x0C07;
    private const int RosOperator = 0x0C1E;
    private const int CidCountOperator = 0x0C22;
    private const int FdArrayOperator = 0x0C24;
    private const int FdSelectOperator = 0x0C25;
    private const int AdobeSid = 391;
    private const int IdentitySid = 392;
    private const int DefaultUnitsPerEm = 1000;

    private static readonly byte[] Header = [1, 0, 4, 4];

    // [1 0 0 1 0 0].
    private static readonly byte[] IdentityMatrix = [0x8C, 0x8B, 0x8B, 0x8C, 0x8B, 0x8B];

    /// <summary>
    /// The program of <paramref name="glyphs"/>, the original glyph of each of its glyphs, named <paramref name="name"/>.
    /// The glyphs' programs come from one call of <see cref="TrueTypeFont.GetCffPrograms"/>, so they share its budget.
    /// Calls may run on many threads at once.
    /// </summary>
    /// <param name="font">A font with CFF outlines.</param>
    /// <param name="glyphs">The original glyph of each of the program's glyphs; glyph 0 must be the font's glyph 0.</param>
    /// <param name="name">The program's name, the font's name in the PDF.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="glyphs"/> doesn't start with glyph 0, or <paramref name="name"/>
    /// is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A glyph is past the font's last.</exception>
    /// <exception cref="InvalidOperationException">The font has TrueType outlines, the program would hold more than 65,535
    /// glyphs, or it would be too large for one array.</exception>
    /// <exception cref="InvalidDataException">A glyph's program is damaged.</exception>
    /// <exception cref="NotSupportedException">A glyph's program uses an operator that computes values.</exception>
    public static byte[] Build(TrueTypeFont font, IReadOnlyList<ushort> glyphs, string name)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(glyphs);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (glyphs.Count == 0 || glyphs[0] != 0)
        {
            throw new ArgumentException("The program's glyph 0 must be .notdef, the font's glyph 0.", nameof(glyphs));
        }

        if (glyphs.Count > MaxGlyphs)
        {
            // Only a font that may not be subset gets here: a document gives a font at most 65,534 CIDs.
            var fontName = font.PostScriptName is { } postScriptName ? $"{postScriptName}: " : string.Empty;
            throw new InvalidOperationException(
                $"{fontName}The font's program would hold {glyphs.Count.ToString("N0", CultureInfo.InvariantCulture)} glyphs, "
                + "more than the 65,535 a CFF font can have. A font that may not be subset holds all its glyphs, and a glyph "
                + "drawn for two texts, such as a space and a no-break space, twice.");
        }

        var programs = font.GetCffPrograms(glyphs);
        var cff = font.Cff!;
        var scale = EmScale(font, cff);

        // Each glyph's Font DICT in the program: its source Font DICT, numbered in the order of its first glyph.
        var used = new List<int>();
        var numbers = new Dictionary<int, int>();
        var fontDictOf = new int[glyphs.Count];
        for (var i = 0; i < glyphs.Count; i++)
        {
            var source = cff.FontDictIndexOf(glyphs[i]);
            if (!numbers.TryGetValue(source, out var number))
            {
                number = used.Count;
                numbers.Add(source, number);
                used.Add(source);
            }

            fontDictOf[i] = number;
        }

        var privates = used.Select(source => PrivateDict(cff.FontDicts[source].Private)).ToArray();
        var nameIndex = CffIndexWriter.Write([Encoding.ASCII.GetBytes(name)]);
        var strings = CffIndexWriter.Write([Encoding.ASCII.GetBytes("Adobe"), Encoding.ASCII.GetBytes("Identity")]);
        var globalSubrs = CffIndexWriter.Write([]);
        var charset = Charset(glyphs.Count);
        var fdSelect = FdSelect(fontDictOf);

        // Every offset is written in five bytes, so the DICTs that hold offsets are measured before they're known.
        var topIndexLength = CffIndexWriter.Write([TopDict(cff, scale, glyphs.Count, 0, 0, 0, 0)]).Length;
        var fdArrayLength = CffIndexWriter.LengthOf([.. used.Select((source, k) => FontDict(cff, source, privates[k].Length, 0))]);
        var charsetAt = Header.Length + nameIndex.Length + topIndexLength + strings.Length + globalSubrs.Length;
        var fdSelectAt = charsetAt + charset.Length;
        var charStringsAt = fdSelectAt + fdSelect.Length;
        var fdArrayAt = charStringsAt + CffIndexWriter.LengthOf(programs);
        var privatesAt = fdArrayAt + fdArrayLength;
        var length = privatesAt + privates.Sum(dict => (long)dict.Length);
        if (length > Array.MaxLength)
        {
            throw new InvalidOperationException(
                $"The font's program would be {length} bytes, too large for one file: at most {Array.MaxLength} bytes fit.");
        }

        var fontDicts = new byte[used.Count][];
        var privateAt = (int)privatesAt;
        for (var k = 0; k < used.Count; k++)
        {
            fontDicts[k] = FontDict(cff, used[k], privates[k].Length, privateAt);
            privateAt += privates[k].Length;
        }

        var topIndex = CffIndexWriter.Write([TopDict(cff, scale, glyphs.Count, charsetAt, fdSelectAt, charStringsAt, (int)fdArrayAt)]);
        var program = new byte[length];
        var at = Append(program, 0, [Header, nameIndex, topIndex, strings, globalSubrs, charset, fdSelect]);

        // The CharStrings INDEX, most of the program, is written in place, not built apart and copied in.
        at += CffIndexWriter.Write(programs, program.AsSpan(at));
        Append(program, at, [CffIndexWriter.Write(fontDicts), .. privates]);
        return program;
    }

    // Copies the parts into the program from at, and returns where they end.
    private static int Append(byte[] program, int at, byte[][] parts)
    {
        foreach (var part in parts)
        {
            part.CopyTo(program, at);
            at += part.Length;
        }

        return at;
    }

    /// <summary>
    /// The glyphs of a font that may not be subset (spec F-06, F-11, CF-03): <paramref name="glyphs"/>, the CIDs'
    /// glyphs, then every glyph of the font not among them, in glyph order.
    /// </summary>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static ushort[] WholeFontGlyphs(TrueTypeFont font, IReadOnlyList<ushort> glyphs)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(glyphs);
        var listed = new bool[font.GlyphCount];
        foreach (var glyph in glyphs)
        {
            if (glyph < listed.Length)
            {
                listed[glyph] = true;
            }
        }

        var whole = new List<ushort>(glyphs.Count + font.GlyphCount);
        whole.AddRange(glyphs);
        for (var glyph = 0; glyph < listed.Length; glyph++)
        {
            if (!listed[glyph])
            {
                whole.Add((ushort)glyph);
            }
        }

        return [.. whole];
    }

    private static byte[] TopDict(
        CffTable cff, byte[]? scale, int glyphCount, int charsetAt, int fdSelectAt, int charStringsAt, int fdArrayAt)
    {
        var dict = new CffDictWriter()
            .Integer(AdobeSid).Integer(IdentitySid).Integer(0).Operator(RosOperator)
            .Integer(glyphCount).Operator(CidCountOperator);
        if (cff.TopDict.TryGet(FontBBoxOperator, out var bbox))
        {
            dict.Operands(bbox.Operands).Operator(FontBBoxOperator);
        }

        if (cff.TopDict.TryGet(FontMatrixOperator, out var matrix))
        {
            dict.Operands(matrix.Operands).Operator(FontMatrixOperator);
        }
        else if (scale is not null)
        {
            dict.Operands(scale).Operator(FontMatrixOperator);
        }

        return dict
            .Offset(charsetAt).Operator(CharsetOperator)
            .Offset(fdSelectAt).Operator(FdSelectOperator)
            .Offset(charStringsAt).Operator(CharStringsOperator)
            .Offset(fdArrayAt).Operator(FdArrayOperator)
            .ToArray();
    }

    // The Top DICT's matrix where the source has none: its em's scale, as FreeType draws the source and /W gives its
    // widths. A CID-keyed source of 1,000 units gets none, and so does one with a matrix in a Font DICT, which readers
    // take as the whole of its scale; either is read as the source is.
    private static byte[]? EmScale(TrueTypeFont font, CffTable cff)
    {
        if (cff.TopDict.TryGet(FontMatrixOperator, out _))
        {
            return null;
        }

        if (cff.IsCidKeyed
            && (font.UnitsPerEm == DefaultUnitsPerEm || cff.FontDicts.Any(fontDict => fontDict.Dict!.TryGet(FontMatrixOperator, out _))))
        {
            return null;
        }

        var (mantissa, exponent) = Reciprocal(font.UnitsPerEm);
        var real = Real(mantissa, exponent);
        return [.. real, 0x8B, 0x8B, .. real, 0x8B, 0x8B];
    }

    // 1/u as m E-e from integers alone. It is exact where a power of ten up to 10^14 is a multiple of u, as for 1,000
    // (1E-3, the default) and 2,048 (48828125E-11): 'head' allows 16 to 16,384 units, so that covers every em of twos and
    // fives. Otherwise it is rounded to ten digits, 10^(9 + d) / u for an em of d digits, without trailing zeros.
    private static (long Mantissa, int Exponent) Reciprocal(int unitsPerEm)
    {
        var power = 1L;
        for (var exponent = 0; exponent <= 14; exponent++, power *= 10)
        {
            if (power % unitsPerEm == 0)
            {
                return (power / unitsPerEm, exponent);
            }
        }

        var rounded = 9 + unitsPerEm.ToString(CultureInfo.InvariantCulture).Length;
        var scaled = 1L;
        for (var i = 0; i < rounded; i++)
        {
            scaled *= 10;
        }

        var mantissa = (scaled + (unitsPerEm / 2)) / unitsPerEm;
        while (mantissa % 10 == 0)
        {
            mantissa /= 10;
            rounded--;
        }

        return (mantissa, rounded);
    }

    // A real in form 30: the mantissa's digits, E- (nibble c), the exponent's digits, and f to end it, with another f to
    // fill its last byte.
    private static byte[] Real(long mantissa, int exponent)
    {
        var nibbles = mantissa.ToString(CultureInfo.InvariantCulture).Select(digit => digit - '0')
            .Append(0xC)
            .Concat(exponent.ToString(CultureInfo.InvariantCulture).Select(digit => digit - '0'))
            .Append(0xF)
            .ToList();
        if (nibbles.Count % 2 == 1)
        {
            nibbles.Add(0xF);
        }

        var bytes = new byte[1 + (nibbles.Count / 2)];
        bytes[0] = 30;
        for (var i = 0; i < nibbles.Count; i += 2)
        {
            bytes[1 + (i / 2)] = (byte)((nibbles[i] << 4) | nibbles[i + 1]);
        }

        return bytes;
    }

    // A name-keyed source's one Font DICT has the identity matrix; a CID-keyed source's keeps its own, if it has one.
    private static byte[] FontDict(CffTable cff, int source, int privateLength, int privateAt)
    {
        var dict = new CffDictWriter();
        if (!cff.IsCidKeyed)
        {
            dict.Operands(IdentityMatrix).Operator(FontMatrixOperator);
        }
        else if (cff.FontDicts[source].Dict!.TryGet(FontMatrixOperator, out var matrix))
        {
            dict.Operands(matrix.Operands).Operator(FontMatrixOperator);
        }

        return dict.Integer(privateLength).Offset(privateAt).Operator(PrivateOperator).ToArray();
    }

    private static byte[] PrivateDict(CffDict source)
    {
        var dict = new CffDictWriter();
        foreach (var entry in source.Entries)
        {
            if (entry.Operator != SubrsOperator)
            {
                dict.Operands(entry.Operands).Operator(entry.Operator);
            }
        }

        return dict.ToArray();
    }

    // Format 2: CIDs 1 to the last in one range, or nothing more for .notdef alone.
    private static byte[] Charset(int glyphCount) =>
        glyphCount == 1 ? [2] : [2, 0, 1, (byte)((glyphCount - 2) >> 8), (byte)(glyphCount - 2)];

    // Format 3: one range for each run of glyphs in one Font DICT, then the glyph count as the sentinel.
    private static byte[] FdSelect(int[] fontDictOf)
    {
        var starts = Enumerable.Range(0, fontDictOf.Length).Where(g => g == 0 || fontDictOf[g] != fontDictOf[g - 1]).ToList();
        var bytes = new byte[3 + (3 * starts.Count) + 2];
        bytes[0] = 3;
        bytes[1] = (byte)(starts.Count >> 8);
        bytes[2] = (byte)starts.Count;
        var at = 3;
        foreach (var start in starts)
        {
            bytes[at++] = (byte)(start >> 8);
            bytes[at++] = (byte)start;
            bytes[at++] = (byte)fontDictOf[start];
        }

        bytes[at++] = (byte)(fontDictOf.Length >> 8);
        bytes[at] = (byte)fontDictOf.Length;
        return bytes;
    }
}
