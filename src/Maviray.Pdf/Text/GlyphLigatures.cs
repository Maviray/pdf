using System.Text;
using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Text;

/// <summary>
/// Standard ligatures (spec KL-02; P3.4 plan, rulings 2 and 3). A ligature forms only over whole clusters of one glyph
/// each, next to each other, in one span and one font, in a span that asks for ligatures and has no letter spacing. A
/// cluster without glyphs, with two, or with <c>.notdef</c> ends a chain of such clusters, and so do a break opportunity
/// and a cluster holding U+200C. Each of the font's <c>liga</c> lookups walks each chain in turn: at each glyph the first
/// ligature it gives forms, and the walk goes on after it, so a later lookup may join an earlier one's ligature. A
/// ligature of one glyph, of <c>.notdef</c>, or of more than 16 clusters doesn't form. Its glyph replaces its first
/// letter's; the clusters after it continue it, and draw nothing. It copies out as its letters' code points. Each lookup
/// walks a chain once, so the work is linear in the text times the lookups (OT-02).
/// </summary>
internal static class GlyphLigatures
{
    /// <summary>The most clusters one ligature covers, across lookups (OT-02's bound of 16 components).</summary>
    private const int MaximumLetters = 16;

    private const char ZeroWidthNonJoiner = (char)0x200C;

    /// <param name="spans">The paragraph's spans.</param>
    /// <param name="codePointStarts">Each code point's UTF-16 start, with the text's length at the end.</param>
    /// <param name="codePointSpans">Each code point's span, with a sentinel at the end.</param>
    /// <param name="codePointFonts">Each code point's font, as an index in its span's fonts, with a sentinel at the end.</param>
    /// <param name="clusterStarts">Per UTF-16 boundary, whether a grapheme cluster starts there.</param>
    /// <param name="breaks">Per UTF-16 boundary, the break opportunity before it.</param>
    /// <param name="text">The paragraph's text.</param>
    /// <param name="glyphStarts">Where each code point's glyphs start, with the glyph count at the end.</param>
    /// <param name="glyphs">The paragraph's glyphs.</param>
    /// <returns>What the ligatures leave besides the glyphs, which they rewrite in place: <paramref name="glyphs"/> holds
    /// them, each ligature in place of its first letter's glyph, and <paramref name="glyphStarts"/> where each code point's
    /// start, a code point that continues a ligature having none. Null when none forms, so text without ligatures
    /// allocates nothing more.</returns>
    public static LigatedGlyphs? Form(
        IReadOnlyList<TextSpan> spans,
        int[] codePointStarts,
        int[] codePointSpans,
        int[] codePointFonts,
        bool[] clusterStarts,
        LineBreakKind[] breaks,
        string text,
        int[] glyphStarts,
        PreparedGlyph[] glyphs)
    {
        var count = glyphStarts.Length - 1;
        Chain? chain = null;
        for (var c = 0; c < count;)
        {
            var end = c + 1;
            while (end < count && !clusterStarts[codePointStarts[end]])
            {
                end++;
            }

            var span = codePointSpans[c];
            var font = codePointFonts[c];
            var candidate = glyphStarts[end] - glyphStarts[c] == 1
                && glyphs[glyphStarts[c]].GlyphId != 0
                && codePointSpans[end - 1] == span
                && Ligates(spans[span].Style, font);
            if (!candidate)
            {
                chain?.Flush();
            }
            else
            {
                chain ??= new Chain(spans, glyphs, count);
                if (!chain.Continues(span, font, breaks[codePointStarts[c]]))
                {
                    chain.Flush();
                }

                chain.Add(c, end, glyphStarts[c], span, font, HoldsZeroWidthNonJoiner(text, codePointStarts, c, end));
            }

            c = end;
        }

        chain?.Flush();
        return chain?.Result(glyphStarts);
    }

    // Whether the span forms ligatures in its font: it asks for them, has no letter spacing (as in CSS), and the font has
    // liga lookups. A span that doesn't ask never reads the font's layout.
    private static bool Ligates(SpanStyle style, int font) =>
        style.Ligatures && style.LetterSpacing == 0 && style.Fonts[font].Layout.LigatureLookups.Count > 0;

    private static bool HoldsZeroWidthNonJoiner(string text, int[] codePointStarts, int first, int end)
    {
        for (var c = first; c < end; c++)
        {
            if (text[codePointStarts[c]] == ZeroWidthNonJoiner)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A ligature that formed: the glyph it replaces, the code points that continue it, and its glyph.</summary>
    private readonly record struct Formed(int GlyphIndex, int ContinueFirst, int End, ushort Glyph, double Advance, ushort Text);

    /// <summary>
    /// The chain of candidate clusters being gathered, and the ligatures formed so far. It is made at a paragraph's first
    /// candidate. Its buffers grow with its longest chain, from 16 clusters, so a paragraph pays for its longest word,
    /// not its length (the P3.4 review's Important 1).
    /// </summary>
    private sealed class Chain(IReadOnlyList<TextSpan> spans, PreparedGlyph[] glyphs, int codePointCount)
    {

        // Per cluster of the chain: its first code point, its end, and its glyph's index.
        private int[] _first = [];
        private int[] _end = [];
        private int[] _glyph = [];

        // The chain as the lookups see it: each item's glyph, its first cluster, and how many clusters it covers.
        private ushort[] _ids = [];
        private int[] _itemFirst = [];
        private int[] _itemSize = [];

        private (int First, int End, int Glyph) _pending;
        private int _length;
        private int _span;
        private int _font;
        private bool _endsAtNonJoiner;
        private List<Formed>? _formed;
        private Dictionary<string, ushort>? _textIndex;
        private List<string>? _texts;

        /// <summary>Whether a candidate in <paramref name="span"/> and <paramref name="font"/>, after
        /// <paramref name="breakBefore"/>, joins the chain.</summary>
        public bool Continues(int span, int font, LineBreakKind breakBefore) =>
            _length > 0 && span == _span && font == _font && breakBefore == LineBreakKind.None && !_endsAtNonJoiner;

        public void Add(int first, int end, int glyph, int span, int font, bool holdsNonJoiner)
        {
            if (_length == 0)
            {
                (_span, _font, _pending) = (span, font, (first, end, glyph));
            }
            else
            {
                if (_length >= _first.Length)
                {
                    Grow();
                }

                if (_length == 1)
                {
                    (_first[0], _end[0], _glyph[0]) = _pending;
                }

                (_first[_length], _end[_length], _glyph[_length]) = (first, end, glyph);
            }

            _length++;
            _endsAtNonJoiner = holdsNonJoiner;
        }

        /// <summary>Forms the chain's ligatures, when it has two clusters or more, and starts a new chain.</summary>
        public void Flush()
        {
            if (_length >= 2)
            {
                Ligate();
            }

            _length = 0;
        }

        public LigatedGlyphs? Result(int[] glyphStarts)
        {
            if (_formed is null)
            {
                return null;
            }

            // The arrays are rewritten in place, ligature by ligature: the glyphs before each move left over those already
            // dropped, in one copy, its glyph replaces its first letter's, and the code points that continue it keep none.
            var removed = 0;
            var kept = 0;
            var codePoint = 0;
            var total = glyphStarts[codePointCount];
            var continuing = new (int First, int End)[_formed.Count];
            for (var f = 0; f < _formed.Count; f++)
            {
                var formed = _formed[f];
                var dropFrom = glyphStarts[formed.ContinueFirst];
                var dropTo = glyphStarts[formed.End];
                for (; codePoint < formed.ContinueFirst; codePoint++)
                {
                    glyphStarts[codePoint] -= removed;
                }

                if (removed > 0)
                {
                    Array.Copy(glyphs, kept, glyphs, kept - removed, dropFrom - kept);
                }

                var first = formed.GlyphIndex - removed;
                glyphs[first] = new PreparedGlyph(formed.Glyph, glyphs[first].CodePoint, formed.Advance) { Ligature = formed.Text };
                for (; codePoint < formed.End; codePoint++)
                {
                    glyphStarts[codePoint] = dropFrom - removed;
                }

                removed += dropTo - dropFrom;
                kept = dropTo;
                continuing[f] = (formed.ContinueFirst, formed.End);
            }

            for (; codePoint <= codePointCount; codePoint++)
            {
                glyphStarts[codePoint] -= removed;
            }

            if (removed > 0)
            {
                Array.Copy(glyphs, kept, glyphs, kept - removed, total - kept);
            }

            return new LigatedGlyphs(continuing, [.. _texts!]);
        }

        // Doubles the buffers, from 16 clusters, up to the paragraph's code points.
        private void Grow()
        {
            var size = Math.Min(codePointCount, Math.Max(16, 2 * _first.Length));
            Array.Resize(ref _first, size);
            Array.Resize(ref _end, size);
            Array.Resize(ref _glyph, size);
            Array.Resize(ref _ids, size);
            Array.Resize(ref _itemFirst, size);
            Array.Resize(ref _itemSize, size);
        }

        // Each lookup walks the chain once, writing what it leaves behind over what it has read.
        private void Ligate()
        {
            var style = spans[_span].Style;
            var font = style.Fonts[_font];
            var count = _length;
            for (var k = 0; k < count; k++)
            {
                (_ids[k], _itemFirst[k], _itemSize[k]) = (glyphs[_glyph[k]].GlyphId, k, 1);
            }

            var lookups = font.Layout.LigatureLookups;
            for (var l = 0; l < lookups.Count; l++)
            {
                var lookup = lookups[l];
                var written = 0;
                for (var read = 0; read < count;)
                {
                    var size = 0;
                    if (count - read >= 2
                        && lookup.TryMatch(_ids.AsSpan(read, count - read), out var ligature, out var length)
                        && length >= 2
                        && ligature != 0
                        && (size = Size(read, length)) <= MaximumLetters)
                    {
                        (_ids[written], _itemFirst[written], _itemSize[written]) = (ligature, _itemFirst[read], size);
                        read += length;
                    }
                    else
                    {
                        (_ids[written], _itemFirst[written], _itemSize[written]) = (_ids[read], _itemFirst[read], _itemSize[read]);
                        read++;
                    }

                    written++;
                }

                count = written;
            }

            for (var i = 0; i < count; i++)
            {
                if (_itemSize[i] >= 2)
                {
                    Record(font, style.GlyphSize, _ids[i], _itemFirst[i], _itemSize[i]);
                }
            }
        }

        private int Size(int item, int length)
        {
            var size = 0;
            for (var k = item; k < item + length; k++)
            {
                size += _itemSize[k];
            }

            return size;
        }

        // Keeps a ligature over the chain's clusters [first, first + size), unless its paragraph already holds 65,535
        // distinct ligature texts and this one is new: then its letters keep their glyphs. Its text is built on the stack,
        // at most 16 letters of two UTF-16 units each, and looked up as a span, so a text already known makes no string.
        private void Record(TrueTypeFont font, double size, ushort ligature, int first, int count)
        {
            Span<char> text = stackalloc char[2 * MaximumLetters];
            var length = 0;
            for (var k = first; k < first + count; k++)
            {
                length += new Rune(glyphs[_glyph[k]].CodePoint).EncodeToUtf16(text[length..]);
            }

            _textIndex ??= new Dictionary<string, ushort>(StringComparer.Ordinal);
            _texts ??= [];
            if (!_textIndex.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(text[..length], out var index))
            {
                if (_texts.Count == ushort.MaxValue)
                {
                    return;
                }

                var added = new string(text[..length]);
                _texts.Add(added);
                index = (ushort)_texts.Count;
                _textIndex.Add(added, index);
            }

            _formed ??= [];
            var advance = font.GetAdvanceWidth(ligature) * size / font.UnitsPerEm;
            _formed.Add(new Formed(_glyph[first], _first[first + 1], _end[first + count - 1], ligature, advance, index));
        }
    }
}
