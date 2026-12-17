using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Writer;

/// <summary>
/// A font embedded in one document, with TrueType or CFF outlines (spec F-07, F-09 to F-11, CF-03, CF-04). It hands out
/// one CID per glyph and text, from 1 on first use, so every character copies out as itself, even one the font lacks and
/// draws as <c>.notdef</c>, and a ligature as its letters (F-07 amended by KL-02). When the document closes, it writes its
/// objects:
/// <list type="number">
/// <item><description>for TrueType outlines, <c>FontFile2</c>, holding the subset or, for a font that may not be subset,
/// the whole file; for CFF outlines, <c>FontFile3</c>, holding the CID-keyed program of the CIDs' glyphs or, for a font
/// that may not be subset, of every glyph;</description></item>
/// <item><description>the font descriptor;</description></item>
/// <item><description>for a whole TrueType font, the <c>CIDToGIDMap</c> stream;</description></item>
/// <item><description>the CIDFont, <c>CIDFontType2</c> or <c>CIDFontType0</c>;</description></item>
/// <item><description>ToUnicode;</description></item>
/// <item><description>the Type 0 font, at the reference pages already use.</description></item>
/// </list>
/// A CFF program's CIDs are its glyphs, so it needs no <c>CIDToGIDMap</c>. Its CIDs belong to its document and are never
/// shared (NFR-04).
/// </summary>
internal sealed class EmbeddedFont : PdfFont
{
    /// <summary>The last CID: a font holds at most 65,535 glyphs, and CID 0 is <c>.notdef</c> (F-07).</summary>
    public const int MaxCid = 65534;

    /// <summary>The most UTF-16 units a CID's text may have: a <c>bfchar</c> destination holds at most 512 bytes.</summary>
    public const int MaxTextLength = 256;

    // A CID's text of one code point is keyed by the code point, so drawing a character allocates nothing; a longer text,
    // such as a ligature's, by the string. The two never meet, and share one sequence of CIDs.
    private readonly Dictionary<(ushort Glyph, int CodePoint), ushort> _cids = [];
    private readonly Dictionary<(ushort Glyph, string Text), ushort> _textCids = [];
    private readonly List<ushort> _glyphs = [0];
    private readonly List<string> _texts = [string.Empty];
    private bool _written;

    internal EmbeddedFont(TrueTypeFont font, FontResources resources)
    {
        Font = font;
        Resources = resources;
    }

    public TrueTypeFont Font { get; }

    /// <summary>The fonts of the document this font belongs to.</summary>
    public FontResources Resources { get; }

    /// <summary>The CID for <paramref name="glyphId"/> drawn for <paramref name="codePoint"/>; a new pair gets the next one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The glyph is past the font, or the code point isn't a Unicode scalar
    /// value.</exception>
    /// <exception cref="InvalidOperationException">The font already has 65,534 CIDs, or its objects are written.</exception>
    public ushort Encode(ushort glyphId, int codePoint)
    {
        if (_written)
        {
            throw new InvalidOperationException("The font's objects are already written, because its document is closed.");
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)glyphId, Font.GlyphCount, nameof(glyphId));
        if (!Rune.IsValid(codePoint))
        {
            throw new ArgumentOutOfRangeException(nameof(codePoint), codePoint, "A code point must be a Unicode scalar value.");
        }

        if (_cids.TryGetValue((glyphId, codePoint), out var cid))
        {
            return cid;
        }

        cid = Assign(glyphId, char.ConvertFromUtf32(codePoint));
        _cids.Add((glyphId, codePoint), cid);
        return cid;
    }

    /// <summary>
    /// The CID for <paramref name="glyphId"/> drawn for <paramref name="text"/>, such as a ligature's letters (KL-02); a new
    /// pair gets the next one. Text of one code point gets that code point's CID.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The glyph is past the font.</exception>
    /// <exception cref="ArgumentException">The text is empty, longer than <see cref="MaxTextLength"/> UTF-16 units, or
    /// holds an unpaired surrogate.</exception>
    /// <exception cref="InvalidOperationException">The font already has 65,534 CIDs, or its objects are written.</exception>
    public ushort Encode(ushort glyphId, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_written)
        {
            throw new InvalidOperationException("The font's objects are already written, because its document is closed.");
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)glyphId, Font.GlyphCount, nameof(glyphId));
        if (text.Length == 0 || text.Length > MaxTextLength)
        {
            throw new ArgumentException($"A text must have 1 to {MaxTextLength} UTF-16 units, and this has {text.Length}.", nameof(text));
        }

        var runes = 0;
        var first = default(Rune);
        for (var i = 0; i < text.Length; runes++)
        {
            if (Rune.DecodeFromUtf16(text.AsSpan(i), out var rune, out var length) != OperationStatus.Done)
            {
                throw new ArgumentException($"The text has an unpaired surrogate at {i}.", nameof(text));
            }

            first = runes == 0 ? rune : first;
            i += length;
        }

        if (runes == 1)
        {
            return Encode(glyphId, first.Value);
        }

        if (_textCids.TryGetValue((glyphId, text), out var cid))
        {
            return cid;
        }

        cid = Assign(glyphId, text);
        _textCids.Add((glyphId, text), cid);
        return cid;
    }

    // The next CID, for the glyph drawn for the text.
    private ushort Assign(ushort glyphId, string text)
    {
        if (_glyphs.Count > MaxCid)
        {
            throw new InvalidOperationException("The font already has 65,534 CIDs, the most one embedded font can hold.");
        }

        _glyphs.Add(glyphId);
        _texts.Add(text);
        return (ushort)(_glyphs.Count - 1);
    }

    /// <summary>True for a CID from 1 to the last one assigned.</summary>
    public bool IsAssigned(ushort cid) => cid >= 1 && cid < _glyphs.Count;

    /// <exception cref="InvalidOperationException">The subset or the CFF program would pass 65,535 glyphs (F-07).</exception>
    /// <exception cref="InvalidDataException">A glyph the subset needs is damaged, or any glyph a CFF program holds. In
    /// PDF/A, also one a whole TrueType font needs, one whose outline is cut short, and a whole TrueType font whose tables
    /// can't be read (E-04).</exception>
    /// <exception cref="NotSupportedException">A glyph a CFF program holds uses an operator that computes values.</exception>
    public override void Write(PdfFileWriter file, PdfReference reference)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(reference);
        _written = true;

        // Everything that can throw runs before the first object is written.
        if (file.Conforms)
        {
            ConformingFont.Check(Font, _glyphs);
        }

        var cff = Font.Outlines == FontOutlines.Cff;
        var whole = Font.Embedding == FontEmbedding.Whole;
        var name = whole ? EmbeddedFontName.BaseName(Font) : EmbeddedFontName.Tagged(Font, _glyphs);
        var program = cff
            ? CffFontProgram.Build(Font, whole ? CffFontProgram.WholeFontGlyphs(Font, _glyphs) : _glyphs, name)
            : whole ? Font.FileData : FontSubsetter.Build(Font, _glyphs).Data;
        var fontFile = file.Reserve();
        var descriptor = FontDescriptor.Create(Font, name, fontFile);
        var widths = CidWidths.Create(Font, _glyphs);
        var toUnicode = ToUnicodeCMap.Build(_texts);

        var fontFileDictionary = cff
            ? new PdfDictionary().Set(PdfName.Subtype, PdfName.CIDFontType0C)
            : new PdfDictionary().Set(PdfName.Length1, new PdfInteger(program.Length));
        file.Write(fontFile, new PdfStream(fontFileDictionary, program));
        var descriptorReference = file.Write(descriptor);
        PdfObject? cidToGid = cff ? null : PdfName.Identity;
        if (whole && !cff)
        {
            var map = new byte[2 * _glyphs.Count];
            for (var cid = 0; cid < _glyphs.Count; cid++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(map.AsSpan(2 * cid), _glyphs[cid]);
            }

            cidToGid = file.Write(new PdfStream(new PdfDictionary(), map));
        }

        var baseFont = new PdfName(name);
        var cidFontDictionary = new PdfDictionary()
            .Set(PdfName.Type, PdfName.Font)
            .Set(PdfName.Subtype, cff ? PdfName.CIDFontType0 : PdfName.CIDFontType2)
            .Set(PdfName.BaseFont, baseFont)
            .Set(PdfName.CIDSystemInfo, new PdfDictionary()
                .Set(PdfName.Registry, PdfString.FromText("Adobe"))
                .Set(PdfName.Ordering, PdfString.FromText("Identity"))
                .Set(PdfName.Supplement, new PdfInteger(0)))
            .Set(PdfName.FontDescriptor, descriptorReference)
            .Set(PdfName.W, widths);
        if (cidToGid is not null)
        {
            cidFontDictionary.Set(PdfName.CIDToGIDMap, cidToGid);
        }

        var cidFont = file.Write(cidFontDictionary);
        var toUnicodeReference = file.Write(new PdfStream(new PdfDictionary(), toUnicode));

        file.Write(reference, new PdfDictionary()
            .Set(PdfName.Type, PdfName.Font)
            .Set(PdfName.Subtype, PdfName.Type0)
            .Set(PdfName.BaseFont, baseFont)
            .Set(PdfName.Encoding, PdfName.IdentityH)
            .Set(PdfName.DescendantFonts, new PdfArray(cidFont))
            .Set(PdfName.ToUnicode, toUnicodeReference));
    }
}
