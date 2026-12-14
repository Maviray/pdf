using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Text.Hyphenation;

namespace Maviray.Pdf.Text;

/// <summary>
/// A paragraph prepared once, independently of any width (spec T-14): the spans cleaned and normalized one by one and
/// joined (T-03), the grapheme clusters and break opportunities (T-05, T-06), and every code point's glyphs (T-07).
/// <see cref="Fill(double)"/> then lays it out at any width (T-08 to T-11). It is immutable, and holds no document state, so
/// it can be filled many times and shared across threads.
/// </summary>
internal sealed class PreparedParagraph
{
    private const int Tab = 0x0009;
    private const int Space = 0x0020;
    private const int NoBreakSpace = 0x00A0;
    private const int SoftHyphen = 0x00AD;
    private const int Hyphen = 0x2010;
    private const int HyphenMinus = 0x002D;
    private const int LineSeparator = 0x2028;

    /// <summary>The tolerance that absorbs floating-point noise in widths computed by the layout (T-09).</summary>
    private const double FitTolerance = 1e-6;

    // Per code point, with a sentinel at the end: UTF-16 start, span, and where its glyphs start.
    private readonly int[] _codePointStarts;
    private readonly int[] _codePointSpans;
    private readonly int[] _codePointFonts;
    private readonly int[] _glyphStarts;
    private readonly PreparedGlyph[] _glyphs;
    private readonly double[] _kerningAfter;

    // Each ligature's text, by its glyph's index less one (KL-02); empty when none formed.
    private readonly string[] _ligatureTexts;

    // Per UTF-16 boundary: the code point that starts there (−1 inside a surrogate pair), and cluster starts.
    private readonly int[] _codePointAt;
    private readonly bool[] _clusterStarts;

    // Per cluster, with a sentinel at the end where it applies.
    private readonly int[] _clusterFirst;
    private readonly ClusterKind[] _clusterKinds;
    private readonly double[] _clusterSpacing;
    private readonly double[] _clusterKerning;
    private readonly LineBreakKind[] _breakBefore;
    private readonly int[] _nextBreak;
    private readonly double[] _prefixWidth;
    private readonly int[] _lastDrawnBefore;
    private readonly int[] _contentEnd;
    private readonly double[] _negativeAfter;
    private readonly bool[] _stretchable;
    private readonly bool[] _word;

    // Per cluster: whether it continues a ligature, drawing nothing (KL-02); empty when no ligature formed.
    private readonly bool[] _continues;

    // Per cluster and the text's end: whether a hyphenation point is before it (HY-01); empty when there is none.
    private readonly bool[] _hyphenBefore;

    // Per span.
    private readonly PreparedGlyph?[] _spanHyphens;
    private readonly int[] _spanHyphenFonts;
    private readonly double[] _spanAbove;
    private readonly double[] _spanBelow;
    private readonly (double Top, double Thickness)[] _spanUnderlines;
    private readonly (double Top, double Thickness)[] _spanStrikethroughs;
    private readonly (double Ascent, double Descent)[] _spanBackgrounds;

    private PreparedParagraph(Paragraph source, string text, int[] spanStarts, MissingGlyph[] missing, Arrays arrays)
    {
        Source = source;
        Text = text;
        SpanStarts = spanStarts;
        Missing = missing;
        _codePointStarts = arrays.CodePointStarts;
        _codePointSpans = arrays.CodePointSpans;
        _codePointFonts = arrays.CodePointFonts;
        _glyphStarts = arrays.GlyphStarts;
        _glyphs = arrays.Glyphs;
        _kerningAfter = arrays.KerningAfter;
        _ligatureTexts = arrays.LigatureTexts;
        _codePointAt = arrays.CodePointAt;
        _clusterStarts = arrays.ClusterStarts;
        _clusterFirst = arrays.ClusterFirst;
        _clusterKinds = arrays.ClusterKinds;
        _clusterSpacing = arrays.ClusterSpacing;
        _clusterKerning = arrays.ClusterKerning;
        _breakBefore = arrays.BreakBefore;
        _nextBreak = arrays.NextBreak;
        _prefixWidth = arrays.PrefixWidth;
        _lastDrawnBefore = arrays.LastDrawnBefore;
        _contentEnd = arrays.ContentEnd;
        _negativeAfter = arrays.NegativeAfter;
        _stretchable = arrays.Stretchable;
        _word = arrays.Word;
        _continues = arrays.Continues;
        _hyphenBefore = arrays.HyphenBefore;
        _spanHyphens = arrays.SpanHyphens;
        _spanHyphenFonts = arrays.SpanHyphenFonts;
        _spanAbove = arrays.SpanAbove;
        _spanBelow = arrays.SpanBelow;
        _spanUnderlines = arrays.SpanUnderlines;
        _spanStrikethroughs = arrays.SpanStrikethroughs;
        _spanBackgrounds = arrays.SpanBackgrounds;
    }

    /// <summary>What a cluster is to filling.</summary>
    private enum ClusterKind : byte
    {
        Other,

        /// <summary>Starts with a break character, which ends its line and is never drawn.</summary>
        Break,

        /// <summary>Only U+0020 and U+0009, which hang at a line's end.</summary>
        HangingSpace,

        /// <summary>A soft hyphen, which draws a hyphen only where its line ends.</summary>
        SoftHyphen,

        /// <summary>
        /// An element's box (IE-01): a drawn word as wide as the box, with no glyph, letter spacing or kerning (P3.15
        /// plan, ruling 1).
        /// </summary>
        Inline,
    }

    public Paragraph Source { get; }

    /// <summary>The spans' cleaned and normalized texts, joined. Every range of the engine is a UTF-16 range in it.</summary>
    public string Text { get; }

    /// <summary>Where each span starts in <see cref="Text"/>, then <c>Text.Length</c>.</summary>
    public IReadOnlyList<int> SpanStarts { get; }

    /// <summary>Each code point the font of its span can't draw, once per span, in order of first occurrence.</summary>
    public IReadOnlyList<MissingGlyph> Missing { get; }

    private int ClusterCount => _clusterKinds.Length;

    public static PreparedParagraph Prepare(Paragraph paragraph)
    {
        ArgumentNullException.ThrowIfNull(paragraph);

        var spans = paragraph.Spans;
        var builder = new StringBuilder();
        var spanStarts = new int[spans.Count + 1];
        for (var s = 0; s < spans.Count; s++)
        {
            spanStarts[s] = builder.Length;
            builder.Append(TextNormalizer.ToNfc(spans[s].Text));
        }

        spanStarts[spans.Count] = builder.Length;
        var text = builder.ToString();

        var missing = new List<MissingGlyph>();
        var breaks = BreakOpportunities.Find(text);
        var clusterStarts = GraphemeClusters.FindStarts(text);
        for (var s = 0; s < spans.Count; s++)
        {
            // IE-01: a mark after U+FFFC joins its cluster (GB9), so an element's box is made a cluster of its own, and
            // the mark one after it (P3.15 plan, ruling 1).
            if (spans[s] is InlineSpan)
            {
                clusterStarts[spanStarts[s]] = true;
                clusterStarts[spanStarts[s + 1]] = true;
            }
        }

        var arrays = ResolveCodePoints(text, spans, spanStarts, clusterStarts, missing);

        // KL-02: ligatures form first, and the result is kerned.
        if (GlyphLigatures.Form(spans, arrays.CodePointStarts, arrays.CodePointSpans, arrays.CodePointFonts, arrays.ClusterStarts, breaks, text, arrays.GlyphStarts, arrays.Glyphs) is { } ligated)
        {
            arrays.LigatureTexts = ligated.Texts;
            arrays.LigatureContinuing = ligated.Continuing;
        }

        // HY-01: the patterns' points are found once ligatures have formed, so that none falls inside one, and each is a
        // break opportunity where a line that ends draws its span's hyphen (P3.11 plan, ruling 7).
        if (HyphenationPoints.Find(text, spans, spanStarts, breaks, arrays.ClusterStarts, arrays.CodePointAt, arrays.LigatureContinuing) is { } points)
        {
            var hyphenPoints = new bool[text.Length + 1];
            foreach (var point in points)
            {
                if (breaks[point] == LineBreakKind.None)
                {
                    breaks[point] = LineBreakKind.Allowed;
                    hyphenPoints[point] = true;
                }
            }

            arrays.HyphenPoints = hyphenPoints;
        }

        arrays.KerningAfter = GlyphKerning.Measure(spans, arrays.CodePointSpans, arrays.CodePointFonts, arrays.GlyphStarts, arrays.Glyphs);
        FindClusters(text, spans, breaks, arrays);
        MeasureSpans(spans, arrays);
        return new PreparedParagraph(paragraph, text, spanStarts, [.. missing], arrays);
    }

    /// <summary>
    /// The glyphs of the code point that starts at UTF-16 index <paramref name="index"/> of the text. A ligature's glyph is
    /// its first letter's, and the letters that continue it have none (KL-02).
    /// </summary>
    public IReadOnlyList<PreparedGlyph> GlyphsAt(int index)
    {
        if ((uint)index >= (uint)Text.Length || _codePointAt[index] < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "The index must be where a code point of the text starts.");
        }

        var codePoint = _codePointAt[index];
        return new ArraySegment<PreparedGlyph>(_glyphs, _glyphStarts[codePoint], _glyphStarts[codePoint + 1] - _glyphStarts[codePoint]);
    }

    /// <summary>The text a ligature copies out as: its letters (KL-02).</summary>
    /// <param name="ligature">A glyph's <see cref="PreparedGlyph.Ligature"/>, from 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">The paragraph has no ligature of that index.</exception>
    public string LigatureText(ushort ligature) =>
        ligature >= 1 && ligature <= _ligatureTexts.Length
            ? _ligatureTexts[ligature - 1]
            : throw new ArgumentOutOfRangeException(nameof(ligature), ligature, "The paragraph has no ligature of that index.");

    /// <summary>Whether a grapheme cluster starts at UTF-16 boundary <paramref name="index"/>, 0 to <c>Text.Length</c>.</summary>
    public bool IsClusterStart(int index) => _clusterStarts[index];

    /// <summary>Whether a glyph of span <paramref name="span"/> comes from its font <paramref name="fontIndex"/> (TX-04).</summary>
    public bool UsesFont(int span, int fontIndex)
    {
        for (var c = _codePointAt[SpanStarts[span]]; c < _codePointAt[SpanStarts[span + 1]]; c++)
        {
            if (_codePointFonts[c] == fontIndex && _glyphStarts[c] < _glyphStarts[c + 1])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Lays the paragraph out at <paramref name="width"/> points (T-08 to T-11): greedy lines, each ended where the
    /// next segment wouldn't fit, at a required break, or between clusters when a word is too wide for any line.
    /// </summary>
    /// <param name="width">Positive and finite, or positive infinity to measure the paragraph's natural width.</param>
    public TextLayout Fill(double width) => Fill(width, 0);

    /// <summary>
    /// Lays out what is left of the paragraph from UTF-16 index <paramref name="from"/>, which starts a line of an
    /// earlier fill, at <paramref name="width"/> points: the lines a fill of the whole would give from there, wrapped at
    /// this width (T-14, amended in P1.11). A paragraph split across pages fills its rest at each page part's width.
    /// The first line's top is 0. A fill from inside a ligature starts at its first letter, so it is drawn whole (KL-02;
    /// P3.4 plan, ruling 5). The paragraph's spacing goes above each line that starts a paragraph but the fill's first, so
    /// it falls only between two of the fill's lines, and in left-aligned and justified text such a line is indented: it
    /// starts at the indent and is that much shorter (PA-01; P3.14 plan, rulings 3 and 4). A fill from the cursor starts
    /// a paragraph only where the cluster before it ends one.
    /// </summary>
    /// <param name="width">Positive and finite, or positive infinity.</param>
    /// <param name="from">Where a grapheme cluster starts, from 0 to the text's length.</param>
    public TextLayout Fill(double width, int from) => Fill(width, from, int.MaxValue);

    /// <summary>
    /// Lays out at most <paramref name="limit"/> lines of what is left of the paragraph from <paramref name="from"/>, as
    /// <see cref="Fill(double, int)"/> does (PA-02; P3.14 plan, ruling 5). When text is left after the last of them, that
    /// line keeps what fits with an ellipsis, and ends in it. Line breaks and spaces alone aren't text left, so blank lines
    /// after the limit are dropped without one (P3.14's final review).
    /// </summary>
    /// <param name="width">Positive and finite, or positive infinity.</param>
    /// <param name="from">Where a grapheme cluster starts, from 0 to the text's length.</param>
    /// <param name="limit">The most lines, 0 or more.</param>
    public TextLayout Fill(double width, int from, int limit)
    {
        if (!(width > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "The width must be positive, or positive infinity.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(limit);

        var format = Source.Format;
        var spacing = format?.Spacing ?? 0;
        var indent = format is { Indent: > 0 } && Source.Alignment is TextAlignment.Left or TextAlignment.Justify ? format.Indent : 0;
        var lines = new List<TextLine>();
        var top = 0.0;
        var widest = 0.0;
        for (var start = ClusterAt(from); start < ClusterCount && lines.Count < limit;)
        {
            var startsParagraph = (spacing > 0 || indent > 0) && StartsParagraph(start);
            if (spacing > 0 && lines.Count > 0 && startsParagraph)
            {
                top += spacing;
            }

            // The natural width counts the indent, so a fill at it gives the same lines.
            var lineIndent = startsParagraph ? indent : 0;
            var (end, lineWidth, cut) = FitLine(start, width - lineIndent + FitTolerance);
            var line = lines.Count == limit - 1 && TextLeftFrom(end)
                ? BuildEllipsisLine(start, end, width, top, lineIndent)
                : BuildLine(start, end, end, lineWidth, width, top, cut, lineIndent, null);
            lines.Add(line);
            top += line.Height;
            widest = Math.Max(widest, line.Width + lineIndent);
            start = end;
        }

        return new TextLayout(this, widest, top, lines);
    }

    /// <summary>
    /// Whether text is left from UTF-16 index <paramref name="index"/> on, so that a line a limit ends there ends in an
    /// ellipsis (PA-02; P3.14's final review).
    /// </summary>
    /// <param name="index">Where a grapheme cluster starts, or the text's length.</param>
    internal bool LeavesText(int index) => TextLeftFrom(ClusterAt(index));

    // PA-02: text left is a cluster other than a line break or a space, so blank lines are dropped without an ellipsis.
    private bool TextLeftFrom(int cluster) => cluster < _contentEnd[ClusterCount];

    /// <summary>Whether the code point ends its line and is never drawn (spec T-06).</summary>
    internal static bool IsBreakCharacter(int codePoint) =>
        codePoint is 0x000A or 0x000B or 0x000C or 0x000D or 0x0085 or LineSeparator or 0x2029;

    /// <summary>
    /// Whether a line that starts at cluster <paramref name="cluster"/> starts a paragraph (PA-01; P3.14 plan, ruling 2):
    /// at the text's start, or after a break cluster, which ends its line, but U+2028, which keeps its paragraph.
    /// </summary>
    private bool StartsParagraph(int cluster) =>
        cluster == 0
        || (_clusterKinds[cluster - 1] == ClusterKind.Break && Text[_codePointStarts[_clusterFirst[cluster - 1]]] != LineSeparator);

    /// <summary>
    /// The clusters <c>[start, end)</c> of the next line, its width, and whether it is a cut. The line ends after the
    /// last segment, up to the next required break, with which it fits as it would be drawn (T-09): with the hyphen
    /// where it ends at a soft hyphen after drawn text. The scan stops once no later end can fit: the line's plain
    /// width plus the most that later clusters could narrow it is past the limit. Without negative letter spacing that
    /// bound is the plain width itself, so the scan stops at the first segment that doesn't fit.
    /// </summary>
    private (int End, double Width, bool Cut) FitLine(int start, double limit)
    {
        var end = start;
        var width = 0.0;
        for (var k = start; ;)
        {
            var next = _nextBreak[k];
            if (LowestWidthFrom(start, next) > limit)
            {
                break;
            }

            var finished = LineWidth(start, next);
            if (finished <= limit)
            {
                (end, width) = (next, finished);
            }

            if (next == ClusterCount || _breakBefore[next] == LineBreakKind.Required)
            {
                break;
            }

            k = next;
        }

        return end == start ? Cut(start, _nextBreak[start], limit) : (end, width, false);
    }

    /// <summary>
    /// A lower bound on the width of any line of clusters <c>[start, e)</c> with <c>e</c> at or after
    /// <paramref name="end"/>: its plain width now, plus every negative contribution still possible after its last
    /// drawn cluster, that cluster's own letter spacing among them.
    /// </summary>
    private double LowestWidthFrom(int start, int end)
    {
        var plain = PlainWidth(start, end);
        var lastDrawn = _lastDrawnBefore[Math.Max(start, _contentEnd[end])];
        return lastDrawn >= start
            ? plain + Math.Min(0, LowestGiveBack(_clusterSpacing[lastDrawn], ClusterKerning(lastDrawn))) + _negativeAfter[lastDrawn + 1]
            : plain + _negativeAfter[start];
    }

    /// <summary>
    /// When no segment end fits, the first segment is cut between clusters (T-09): the whole segment when it fits
    /// without its hyphen, which a cut doesn't draw, and otherwise the most clusters that fit, at least one, which may
    /// then overflow. In a kerned paragraph the scan stops once no longer prefix can fit, by the bound a line's fill uses,
    /// since kerning can make a prefix narrower than a shorter one. Without kerning it stops at the first prefix that doesn't
    /// fit, as in 0.6.0, so text that doesn't kern is cut as before (KL-04); a long word at a tiny width stays linear. The
    /// shortest cut takes the whole ligature its first cluster starts, since a line never ends inside one (KL-02). A longer
    /// cut never ends inside one either: the clusters that continue a ligature add no width, so the end after it ties with
    /// any end inside it, and the scan keeps the later (P3.4 plan, ruling 5).
    /// </summary>
    private (int End, double Width, bool Cut) Cut(int start, int segmentEnd, double limit)
    {
        var whole = PlainWidth(start, segmentEnd);
        if (whole <= limit)
        {
            return (segmentEnd, whole, true);
        }

        var end = start + 1;
        while (end < segmentEnd && Continues(end))
        {
            end++;
        }

        var width = PlainWidth(start, end);
        var kerned = _clusterKerning.Length > 0;
        for (var x = start + 2; x < segmentEnd; x++)
        {
            var candidate = PlainWidth(start, x);
            if (kerned ? LowestWidthFrom(start, x) > limit : candidate > limit)
            {
                break;
            }

            if (candidate <= limit)
            {
                (end, width) = (x, candidate);
            }
        }

        return (end, width, true);
    }

    /// <summary>
    /// The width of a line of clusters <c>[start, end)</c>: the drawn advances, and each drawn cluster's letter
    /// spacing but the last one's, without the trailing spaces and break character. When the line ends right after a
    /// soft hyphen, or at a hyphenation point, and text follows, the hyphen is drawn, as the line's last cluster.
    /// </summary>
    private double LineWidth(int start, int end)
    {
        if (EndsAtHyphen(start, end) && _spanHyphens[SpanOfCluster(end - 1)] is { } hyphen)
        {
            // KL-02: the cluster before the hyphen keeps its letter spacing, but its kerning pairs with the next line.
            var width = _prefixWidth[end] - _prefixWidth[start] + hyphen.Advance;
            var before = _lastDrawnBefore[end];
            return ClusterKerning(before) == 0 ? width : width - ClusterKerning(before);
        }

        return PlainWidth(start, end);
    }

    /// <summary>The width of a line of clusters <c>[start, end)</c> as if no hyphen were drawn at its end.</summary>
    private double PlainWidth(int start, int end)
    {
        var contentEnd = Math.Max(start, _contentEnd[end]);
        var lastDrawn = _lastDrawnBefore[contentEnd];
        var spacing = lastDrawn >= start ? _clusterSpacing[lastDrawn] : 0;
        var width = _prefixWidth[contentEnd] - _prefixWidth[start] - spacing;

        // KL-02: the line's last drawn cluster gives back its kerning with the glyph that starts the next line.
        return lastDrawn >= start && ClusterKerning(lastDrawn) != 0 ? width - ClusterKerning(lastDrawn) : width;
    }

    /// <summary>
    /// Whether a line of clusters <c>[start, end)</c> ends right after a soft hyphen, or at a hyphenation point, after
    /// drawn text and with text after it: the cases where the line draws a hyphen (T-07, HY-01). A soft hyphen draws
    /// nothing, so the last drawn cluster before the end is the one the hyphen follows in both.
    /// </summary>
    private bool EndsAtHyphen(int start, int end) =>
        end > start && end < ClusterCount
        && (_clusterKinds[end - 1] == ClusterKind.SoftHyphen || (_hyphenBefore.Length > 0 && _hyphenBefore[end]))
        && _lastDrawnBefore[end] >= start;

    private int SpanOfCluster(int cluster) => _codePointSpans[_clusterFirst[cluster]];

    // KL-02: the kerning after a glyph, and after a cluster's last glyph. Both arrays are empty when nothing is kerned.
    private double KerningAfter(int glyph) => _kerningAfter.Length == 0 ? 0 : _kerningAfter[glyph];

    private double ClusterKerning(int cluster) => _clusterKerning.Length == 0 ? 0 : _clusterKerning[cluster];

    // KL-02: whether a cluster continues a ligature. The array is empty when no ligature formed.
    private bool Continues(int cluster) => _continues.Length > 0 && _continues[cluster];

    /// <summary>The cluster that starts at UTF-16 index <paramref name="index"/>, or the cluster count at the text's end.</summary>
    private int ClusterAt(int index)
    {
        if (index == Text.Length)
        {
            return ClusterCount;
        }

        var codePoint = (uint)index < (uint)Text.Length && _clusterStarts[index] ? _codePointAt[index] : -1;
        var cluster = codePoint < 0 ? -1 : Array.BinarySearch(_clusterFirst, 0, ClusterCount, codePoint);
        while (cluster > 0 && Continues(cluster))
        {
            cluster--;
        }

        return cluster >= 0
            ? cluster
            : throw new ArgumentOutOfRangeException(nameof(index), index, "A fill starts where a grapheme cluster of the text starts.");
    }

    /// <summary>
    /// The last line a limit keeps, of clusters <c>[start, end)</c> as filled, when text is left after it (PA-02; P3.14
    /// plan, ruling 5). The ellipsis is its last drawn cluster's span's, or its first cluster's on a line with none. The
    /// line keeps, from its end back, the most clusters whose text, without its trailing spaces, fits with the ellipsis,
    /// never ending inside a ligature, and at least its first cluster with the ligature that starts there. A line with no
    /// drawn cluster keeps them all. Its height is the line's as filled, but for the elements' boxes it drops (IE-01;
    /// P3.15's final review, minor 1). Without an ellipsis to draw, the line just ends after the clusters it keeps (P3.14's
    /// final review).
    /// </summary>
    private TextLine BuildEllipsisLine(int start, int end, double available, double top, double indent)
    {
        var lastDrawn = _lastDrawnBefore[end];
        var span = SpanOfCluster(lastDrawn >= start ? lastDrawn : start);
        var ellipsis = Ellipsis.Find(Source.Spans[span].Style, span);
        if (lastDrawn < start)
        {
            return BuildLine(start, end, end, ellipsis.Width, available, top, false, indent, ellipsis);
        }

        var least = start + 1;
        while (least < end && Continues(least))
        {
            least++;
        }

        var limit = available - indent + FitTolerance;
        for (var kept = end; kept > least; kept--)
        {
            if (Continues(kept))
            {
                continue;
            }

            var width = KeptWidth(start, kept, ellipsis);
            if (width <= limit)
            {
                return BuildLine(start, end, kept, width, available, top, false, indent, ellipsis);
            }
        }

        return BuildLine(start, end, least, KeptWidth(start, least, ellipsis), available, top, false, indent, ellipsis);
    }

    /// <summary>
    /// The width of clusters <c>[start, kept)</c> and the ellipsis after them: without the trailing spaces, their last
    /// drawn cluster keeping its letter spacing and giving back its kerning, as before a drawn hyphen (KL-02). Before an
    /// ellipsis that draws nothing, they are as wide as a line of them.
    /// </summary>
    private double KeptWidth(int start, int kept, Ellipsis ellipsis)
    {
        if (!ellipsis.Draws)
        {
            return PlainWidth(start, kept);
        }

        var contentEnd = Math.Max(start, _contentEnd[kept]);
        var lastDrawn = _lastDrawnBefore[contentEnd];
        var width = _prefixWidth[contentEnd] - _prefixWidth[start];
        return (lastDrawn >= start && ClusterKerning(lastDrawn) != 0 ? width - ClusterKerning(lastDrawn) : width) + ellipsis.Width;
    }

    /// <summary>
    /// What line <paramref name="line"/> of a fill holds, for a message about a line too wide for its space: whether it
    /// keeps text, a cluster other than a line break or a space, and whether it draws a glyph after that text, a hyphen
    /// or an ellipsis (PA-02; P3.14's final review).
    /// </summary>
    internal (bool Text, bool After) Holds(TextLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var start = ClusterAt(line.Start);
        var contentEnd = Math.Max(start, _contentEnd[ClusterAt(line.Start + line.Length)]);
        var drawn = 0;
        foreach (var run in line.Runs)
        {
            drawn += run.Glyphs.Count;
        }

        return (contentEnd > start, drawn > _glyphStarts[_clusterFirst[contentEnd]] - _glyphStarts[_clusterFirst[start]]);
    }

    /// <summary>
    /// A line of clusters <c>[start, end)</c> as filled, keeping <c>[start, kept)</c>: its range, its glyphs and, with an
    /// <paramref name="ellipsis"/>, the ellipsis after them. Its height comes from all of them, but for the boxes after
    /// <c>kept</c> (IE-01; P3.15's final review, minor 1).
    /// </summary>
    private TextLine BuildLine(int start, int end, int kept, double width, double available, double top, bool cut, double indent, Ellipsis? ellipsis)
    {
        var firstCodePoint = _clusterFirst[start];
        var endCodePoint = _clusterFirst[end];
        var keptCodePoint = _clusterFirst[kept];
        var lineStart = _codePointStarts[firstCodePoint];
        var lineEnd = _codePointStarts[keptCodePoint];

        // T-08: every span with a code point on the line counts, hanging spaces and the break character included.
        // Every line has one, and either extent may be negative when the leading is.
        var above = double.NegativeInfinity;
        var below = double.NegativeInfinity;
        var spanStarts = SpanStarts;
        var hangs = false;
        for (var s = _codePointSpans[firstCodePoint]; s <= _codePointSpans[endCodePoint - 1]; s++)
        {
            if (spanStarts[s] < spanStarts[s + 1])
            {
                // IE-01: a box the line drops for its ellipsis leaves its height alone (P3.15's final review, minor 1).
                if (spanStarts[s] >= lineEnd && Source.Spans[s] is InlineSpan)
                {
                    continue;
                }

                // IE-01: a box at the line's top has no extent until the line's others are known (P3.15 plan, ruling 4).
                if (double.IsNegativeInfinity(_spanAbove[s]))
                {
                    hangs = true;
                    continue;
                }

                above = Math.Max(above, _spanAbove[s]);
                below = Math.Max(below, _spanBelow[s]);
            }
        }

        if (hangs)
        {
            (above, below) = HangBoxes(firstCodePoint, keptCodePoint, above, below);
        }

        // T-10: the line's offset, then its glyphs in order, hanging spaces and the break character left out. An indented
        // line starts at its indent, even where it overflows (PA-01; P3.14 plan, ruling 4).
        var offset = indent > 0 ? indent
            : width > available || double.IsInfinity(available) ? 0
            : Source.Alignment switch
            {
                TextAlignment.Center => (available - width) / 2,
                TextAlignment.Right => available - width,
                _ => 0,
            };
        // TX-02: a line that ends at an allowed break, and isn't a cut, is spread to the width when it is narrower; an
        // indented line, to what the indent leaves. A line that ends in an ellipsis isn't (PA-02).
        var stretch = Source.Alignment == TextAlignment.Justify && !cut && ellipsis is null && _breakBefore[end] == LineBreakKind.Allowed
            && !double.IsInfinity(available) && width < available - indent
            ? available - indent - width
            : 0;
        var (runs, decorations, links, backgrounds) = Place(start, kept, offset, above, above + below, cut, stretch, ellipsis);
        return new TextLine(lineStart, lineEnd - lineStart, width, offset, top, above + below, above, runs, decorations, links, stretch, backgrounds);
    }

    /// <summary>
    /// The extents of a line of code points <c>[first, end)</c> with boxes at its top (IE-01; P3.15 plan, ruling 4): each
    /// hangs from the line's top, <paramref name="above"/> its baseline, and reaches below it by its height less that, so
    /// the line is as deep as its deepest box. A line of such boxes alone has nothing above its baseline.
    /// </summary>
    private (double Above, double Below) HangBoxes(int first, int end, double above, double below)
    {
        above = double.IsNegativeInfinity(above) ? 0 : above;
        for (var s = _codePointSpans[first]; s <= _codePointSpans[end - 1]; s++)
        {
            if (Source.Spans[s] is InlineSpan { Alignment: InlineAlignment.Top } box)
            {
                below = Math.Max(below, box.Height - above);
            }
        }

        return (above, below);
    }

    /// <summary>
    /// The glyphs of clusters <c>[start, end)</c>, from <paramref name="offset"/>, as one run per span segment, and
    /// the decorations (T-10, T-11). A cluster's last glyph carries its letter spacing as the extra advance after it,
    /// except on the line's last drawn cluster; a hyphen drawn at a soft hyphen at the line's end is that last
    /// cluster. A decoration covers each run of consecutive clusters of one decorated span, from the first one's
    /// start to the end of the last one's advance. A linked span's area is measured the same way (LK-02; P3.6 plan,
    /// ruling 7), and the list is made only for a line with one, as a span's background is, cut to the line's
    /// <paramref name="height"/> (SP-02). A justified line's <paramref name="stretch"/> is shared equally by its
    /// stretchable spaces between its first and last word, after their glyphs (TX-02; P2.19 plan, rulings 3, 4). An
    /// <paramref name="ellipsis"/> is drawn where a hyphen would be, after the last drawn cluster, which keeps its letter
    /// spacing and gives back its kerning, and is decorated as its span (PA-02; P3.14 plan, ruling 5). An ellipsis that
    /// draws nothing ends the line after its last drawn cluster, with no hyphen (P3.14's final review).
    /// </summary>
    private (List<GlyphRun> Runs, List<TextDecoration> Decorations, List<LinkArea>? Links, List<TextBackground>? Backgrounds) Place(
        int start, int end, double offset, double baseline, double height, bool cut, double stretch, Ellipsis? ellipsis)
    {
        var contentEnd = Math.Max(start, _contentEnd[end]);
        var drawsEllipsis = ellipsis is { Draws: true };
        var hyphen = !cut && ellipsis is null && EndsAtHyphen(start, end) ? _spanHyphens[SpanOfCluster(end - 1)] : null;
        var lastDrawn = hyphen is null && !drawsEllipsis ? _lastDrawnBefore[contentEnd] : -1;
        var beforeHyphen = hyphen is not null ? _lastDrawnBefore[end] : drawsEllipsis ? _lastDrawnBefore[contentEnd] : -1;
        var (firstWord, lastWord, share) = Shares(start, contentEnd, stretch);

        var runs = new List<GlyphRun>();
        var decorations = new List<TextDecoration>();
        List<LinkArea>? links = null;
        List<TextBackground>? backgrounds = null;
        var glyphs = new List<PositionedGlyph>();
        var runSpan = -1;
        var runFont = 0;
        var decorationSpan = -1;
        var decorationStart = 0.0;
        var decorationEnd = 0.0;
        var decorationDrawn = false;
        var x = offset;
        for (var k = start; k < contentEnd; k++)
        {
            // IE-01: an element's box ends the run before it, and is a run of its own with no glyphs at its left edge. It
            // takes no letter spacing, kerning, stretch or decoration (P3.15 plan, ruling 1).
            if (_clusterKinds[k] == ClusterKind.Inline)
            {
                if (glyphs.Count > 0)
                {
                    runs.Add(new GlyphRun(runSpan, glyphs[0].X, glyphs.ToArray(), runFont));
                    glyphs.Clear();
                }

                var span = SpanOfCluster(k);
                runs.Add(new GlyphRun(span, x, []));
                runSpan = -1;
                Decorate(span, x, x, false);
                x += ((InlineSpan)Source.Spans[span]).Width;
                continue;
            }

            var clusterStart = x;
            var clusterEnd = x;
            var shared = 0.0;
            var lastGlyph = _glyphStarts[_clusterFirst[k + 1]] - 1;
            for (var c = _clusterFirst[k]; c < _clusterFirst[k + 1]; c++)
            {
                for (var g = _glyphStarts[c]; g < _glyphStarts[c + 1]; g++)
                {
                    var extra = g == lastGlyph && k != lastDrawn ? _clusterSpacing[k] : 0;

                    // KL-02: the kerning after a glyph, but after the line's last drawn cluster, which gives it back, and
                    // the cluster before a drawn hyphen, whose kerning pairs with the next line.
                    var kerning = KerningAfter(g);
                    if (kerning != 0 && (g != lastGlyph || (k != lastDrawn && k != beforeHyphen)))
                    {
                        extra += kerning;
                    }

                    var codePoint = _glyphs[g].CodePoint;
                    if (g == lastGlyph && _stretchable[k] && k > firstWord && k < lastWord)
                    {
                        extra += share;
                        shared = share;

                        // TX-02, amended in P2.23: a widened U+00A0 keeps its glyph but copies out as U+0020. PDFium
                        // copies a wide gap beside anything but U+0020 with a space of its own, so it would copy twice.
                        if (share > 0 && codePoint == NoBreakSpace)
                        {
                            codePoint = Space;
                        }
                    }

                    AddGlyph(_codePointSpans[c], _codePointFonts[c], new PositionedGlyph(_glyphs[g].GlyphId, codePoint, x, extra) { Ligature = _glyphs[g].Ligature });
                    clusterEnd = x + _glyphs[g].Advance;
                    x = clusterEnd + extra;
                }
            }

            // A stretched space's share is part of its width, so a decoration that ends at it covers the share too.
            Decorate(SpanOfCluster(k), clusterStart, clusterEnd + shared, lastGlyph >= _glyphStarts[_clusterFirst[k]]);
        }

        if (hyphen is { } drawn)
        {
            var span = SpanOfCluster(end - 1);
            AddGlyph(span, _spanHyphenFonts[span], new PositionedGlyph(drawn.GlyphId, drawn.CodePoint, x, 0));
            Decorate(span, x, x + drawn.Advance, true);
        }
        else if (ellipsis is { Draws: true })
        {
            var from = x;
            var dots = ellipsis.Glyphs;
            for (var i = 0; i < dots.Count; i++)
            {
                var extra = i < dots.Count - 1 ? ellipsis.Spacing : 0;
                AddGlyph(ellipsis.Span, ellipsis.Font, new PositionedGlyph(dots[i].GlyphId, dots[i].CodePoint, x, extra));
                x += dots[i].Advance + extra;
            }

            Decorate(ellipsis.Span, from, x, true);
        }

        if (glyphs.Count > 0)
        {
            runs.Add(new GlyphRun(runSpan, glyphs[0].X, glyphs.ToArray(), runFont));
        }

        FlushDecoration();
        return (runs, decorations, links, backgrounds);

        void AddGlyph(int span, int font, PositionedGlyph glyph)
        {
            if ((span != runSpan || font != runFont) && glyphs.Count > 0)
            {
                runs.Add(new GlyphRun(runSpan, glyphs[0].X, glyphs.ToArray(), runFont));
                glyphs.Clear();
            }

            runSpan = span;
            runFont = font;
            glyphs.Add(glyph);
        }

        void Decorate(int span, double clusterStart, double clusterEnd, bool clusterDrawn)
        {
            if (span != decorationSpan)
            {
                FlushDecoration();
                (decorationSpan, decorationStart, decorationDrawn) = (span, clusterStart, false);
            }

            if (clusterDrawn)
            {
                decorationEnd = clusterEnd;
                decorationDrawn = true;
            }
        }

        void FlushDecoration()
        {
            if (decorationSpan < 0 || !decorationDrawn)
            {
                return;
            }

            var style = Source.Spans[decorationSpan].Style;
            var width = decorationEnd - decorationStart;
            if (style.Linked)
            {
                (links ??= []).Add(new LinkArea(decorationSpan, decorationStart, width));
            }

            if (style.Background)
            {
                // SP-02: from the span's ascent above the baseline to its descent below it, cut to the line (P3.13 plan,
                // ruling 3); a background cut to nothing is left out.
                var (ascent, descent) = _spanBackgrounds[decorationSpan];
                var top = Math.Max(0, baseline - ascent);
                var bottom = Math.Min(height, baseline + descent);
                if (bottom > top)
                {
                    (backgrounds ??= []).Add(new TextBackground(decorationSpan, decorationStart, width, top, bottom - top));
                }
            }

            if (style.Underline)
            {
                var (top, thickness) = _spanUnderlines[decorationSpan];
                decorations.Add(new TextDecoration(DecorationKind.Underline, decorationSpan, decorationStart, width, baseline - top, thickness, style.UnderlineStyle));
            }

            if (style.Strikethrough)
            {
                var (top, thickness) = _spanStrikethroughs[decorationSpan];
                decorations.Add(new TextDecoration(DecorationKind.Strikethrough, decorationSpan, decorationStart, width, baseline - top, thickness, style.StrikethroughStyle));
            }
        }
    }

    /// <summary>
    /// The first and last word clusters of <c>[start, contentEnd)</c>, and each stretchable space's share of
    /// <paramref name="stretch"/>: 0 when there is nothing to stretch or no stretchable space between the words.
    /// </summary>
    private (int FirstWord, int LastWord, double Share) Shares(int start, int contentEnd, double stretch)
    {
        if (stretch <= 0)
        {
            return (-1, -1, 0);
        }

        var firstWord = -1;
        var lastWord = -1;
        for (var k = start; k < contentEnd; k++)
        {
            if (_word[k])
            {
                firstWord = firstWord < 0 ? k : firstWord;
                lastWord = k;
            }
        }

        var count = 0;
        for (var k = firstWord + 1; k < lastWord; k++)
        {
            count += _stretchable[k] ? 1 : 0;
        }

        return count == 0 ? (-1, -1, 0) : (firstWord, lastWord, stretch / count);
    }

    /// <summary>
    /// T-03 and T-07: each code point's span, its glyphs, and the font of its span's list they come from. Each grapheme
    /// cluster, part by part where it straddles spans, takes the first font that draws all of it without .notdef, and
    /// otherwise the span's own font, whose .notdefs are missing (TX-04; P2.20 plan, rulings 2 and 3). A cluster the
    /// span's own font covers is resolved once, as before.
    /// </summary>
    private static Arrays ResolveCodePoints(string text, IReadOnlyList<TextSpan> spans, int[] spanStarts, bool[] clusterStarts, List<MissingGlyph> missing)
    {
        var codePointStarts = new List<int>(text.Length + 1);
        var codePointSpans = new List<int>(text.Length + 1);
        var codePointAt = new int[text.Length + 1];
        var span = 0;
        for (var i = 0; i < text.Length;)
        {
            while (i >= spanStarts[span + 1])
            {
                span++;
            }

            codePointAt[i] = codePointStarts.Count;
            codePointStarts.Add(i);
            codePointSpans.Add(span);
            if (char.IsSurrogatePair(text, i))
            {
                codePointAt[i + 1] = -1;
                i += 2;
            }
            else
            {
                i++;
            }
        }

        var count = codePointStarts.Count;
        codePointAt[text.Length] = count;
        codePointStarts.Add(text.Length);
        codePointSpans.Add(spans.Count == 0 ? 0 : spans.Count - 1);

        var glyphStarts = new int[count + 1];
        var codePointFonts = new int[count + 1];
        var glyphs = new List<PreparedGlyph>(text.Length);
        var missed = new List<int>();
        var seen = new HashSet<MissingGlyph>();
        Span<int> decomposition = stackalloc int[NormalizationLookup.MaxDecompositionLength];
        for (var start = 0; start < count;)
        {
            var partSpan = codePointSpans[start];
            var end = start + 1;
            while (end < count && codePointSpans[end] == partSpan && !clusterStarts[codePointStarts[end]])
            {
                end++;
            }

            // IE-01: an element's U+FFFC draws no glyph, so it is never missing (P3.15 plan, ruling 1).
            if (spans[partSpan] is InlineSpan)
            {
                for (var c = start; c < end; c++)
                {
                    glyphStarts[c] = glyphs.Count;
                }

                start = end;
                continue;
            }

            var style = spans[partSpan].Style;
            var first = glyphs.Count;
            var covered = false;
            for (var f = 0; f < style.Fonts.Count && !covered; f++)
            {
                glyphs.RemoveRange(first, glyphs.Count - first);
                missed.Clear();
                covered = ResolvePart(text, codePointStarts, start, end, style.Fonts[f], f, style.GlyphSize, glyphs, glyphStarts, codePointFonts, missed, decomposition);
            }

            if (!covered && style.Fonts.Count > 1)
            {
                glyphs.RemoveRange(first, glyphs.Count - first);
                missed.Clear();
                ResolvePart(text, codePointStarts, start, end, style.Font, 0, style.GlyphSize, glyphs, glyphStarts, codePointFonts, missed, decomposition);
            }

            foreach (var codePoint in missed)
            {
                if (seen.Add(new MissingGlyph(codePoint, partSpan)))
                {
                    missing.Add(new MissingGlyph(codePoint, partSpan));
                }
            }

            start = end;
        }

        glyphStarts[count] = glyphs.Count;

        return new Arrays
        {
            CodePointStarts = [.. codePointStarts],
            CodePointSpans = [.. codePointSpans],
            CodePointAt = codePointAt,
            CodePointFonts = codePointFonts,
            ClusterStarts = clusterStarts,
            GlyphStarts = glyphStarts,
            Glyphs = [.. glyphs],
        };
    }

    /// <summary>
    /// Resolves code points <c>[start, end)</c> in <paramref name="font"/>, the span's font <paramref name="fontIndex"/>,
    /// adding each code point missing from it to <paramref name="missed"/>. Returns whether the font draws all of them.
    /// </summary>
    private static bool ResolvePart(
        string text,
        List<int> codePointStarts,
        int start,
        int end,
        TrueTypeFont font,
        int fontIndex,
        double size,
        List<PreparedGlyph> glyphs,
        int[] glyphStarts,
        int[] codePointFonts,
        List<int> missed,
        Span<int> decomposition)
    {
        for (var c = start; c < end; c++)
        {
            glyphStarts[c] = glyphs.Count;
            codePointFonts[c] = fontIndex;
            var codePoint = char.ConvertToUtf32(text, codePointStarts[c]);
            if (Resolve(codePoint, font, size, glyphs, decomposition))
            {
                missed.Add(codePoint);
            }
        }

        return missed.Count == 0;
    }

    /// <summary>
    /// T-05, T-06 and what filling needs per cluster: its kind, its letter spacing, the break before it, and the
    /// running sums that make each candidate line's width a constant-time lookup.
    /// </summary>
    private static void FindClusters(string text, IReadOnlyList<TextSpan> spans, LineBreakKind[] breaks, Arrays arrays)
    {
        var codePointCount = arrays.CodePointStarts.Length - 1;

        var first = new List<int>(codePointCount + 1);
        for (var c = 0; c < codePointCount; c++)
        {
            if (arrays.ClusterStarts[arrays.CodePointStarts[c]])
            {
                first.Add(c);
            }
        }

        var count = first.Count;
        first.Add(codePointCount);
        var kinds = new ClusterKind[count];
        var spacing = new double[count];
        var kerned = arrays.KerningAfter.Length > 0;
        var kerning = kerned ? new double[count] : [];
        var breakBefore = new LineBreakKind[count + 1];
        var prefix = new double[count + 1];
        var lastDrawn = new int[count + 1];
        var contentEnd = new int[count + 1];
        var stretchable = new bool[count];
        var word = new bool[count];
        lastDrawn[0] = -1;
        for (var k = 0; k < count; k++)
        {
            var advance = 0.0;
            var allSpaces = true;
            var lastGlyph = arrays.GlyphStarts[first[k + 1]] - 1;
            for (var c = first[k]; c < first[k + 1]; c++)
            {
                for (var g = arrays.GlyphStarts[c]; g < arrays.GlyphStarts[c + 1]; g++)
                {
                    advance += arrays.Glyphs[g].Advance;

                    // KL-02: kerning inside the cluster is part of its width; after its last glyph, it is the cluster's.
                    if (kerned && g != lastGlyph && arrays.KerningAfter[g] != 0)
                    {
                        advance += arrays.KerningAfter[g];
                    }
                }

                var codePoint = char.ConvertToUtf32(text, arrays.CodePointStarts[c]);
                allSpaces &= codePoint is Space or Tab;
            }

            var firstCodePoint = char.ConvertToUtf32(text, arrays.CodePointStarts[first[k]]);
            var span = spans[arrays.CodePointSpans[first[k]]];

            // IE-01: an element's box is drawn, as wide as the box, with no letter spacing or kerning (P3.15 plan, ruling 1).
            var inline = span as InlineSpan;
            if (inline is not null)
            {
                advance = inline.Width;
            }

            var drawn = inline is not null || arrays.GlyphStarts[first[k]] < arrays.GlyphStarts[first[k + 1]];
            kinds[k] = inline is not null ? ClusterKind.Inline
                : IsBreakCharacter(firstCodePoint) ? ClusterKind.Break
                : allSpaces ? ClusterKind.HangingSpace
                : firstCodePoint == SoftHyphen && !drawn ? ClusterKind.SoftHyphen
                : ClusterKind.Other;
            var glyphed = drawn && inline is null;
            spacing[k] = glyphed ? span.Style.LetterSpacing : 0;
            if (kerned)
            {
                kerning[k] = glyphed ? arrays.KerningAfter[lastGlyph] : 0;
            }

            var clusterKerning = kerned ? kerning[k] : 0;

            // TX-02: a space that stretches is a lone U+0020 or U+00A0; a word is a drawn cluster that isn't a space.
            stretchable[k] = drawn && first[k + 1] - first[k] == 1 && firstCodePoint is Space or NoBreakSpace;
            word[k] = drawn && firstCodePoint != Tab && !CharacterProperties.IsSpaceSeparator(firstCodePoint);
            breakBefore[k] = k == 0 ? LineBreakKind.None : breaks[arrays.CodePointStarts[first[k]]];
            prefix[k + 1] = prefix[k] + (drawn ? Width(advance, spacing[k], clusterKerning) : 0);
            lastDrawn[k + 1] = drawn ? k : lastDrawn[k];
            contentEnd[k + 1] = kinds[k] is ClusterKind.Break or ClusterKind.HangingSpace ? contentEnd[k] : k + 1;
        }

        // How much the clusters from each one on could narrow a line at most: their negative contributions, and
        // the most negative letter spacing and kerning among them, which a line's last drawn cluster gives back.
        var negativeAfter = new double[count + 1];
        var lowestSpacing = 0.0;
        var negativeSum = 0.0;
        for (var k = count - 1; k >= 0; k--)
        {
            var contribution = prefix[k + 1] - prefix[k];
            negativeSum += Math.Min(0, contribution);
            lowestSpacing = Math.Min(lowestSpacing, LowestGiveBack(spacing[k], kerned ? kerning[k] : 0));
            negativeAfter[k] = negativeSum + lowestSpacing;
        }

        breakBefore[count] = LineBreakKind.Required;
        var nextBreak = new int[count + 1];
        nextBreak[count] = count;
        for (var k = count - 1; k >= 0; k--)
        {
            nextBreak[k] = breakBefore[k + 1] != LineBreakKind.None ? k + 1 : nextBreak[k + 1];
        }

        arrays.ClusterFirst = [.. first];
        arrays.ClusterKinds = kinds;
        arrays.ClusterSpacing = spacing;
        arrays.ClusterKerning = kerning;
        arrays.BreakBefore = breakBefore;
        arrays.NextBreak = nextBreak;
        arrays.PrefixWidth = prefix;
        arrays.LastDrawnBefore = lastDrawn;
        arrays.ContentEnd = contentEnd;
        arrays.NegativeAfter = negativeAfter;
        arrays.Stretchable = stretchable;
        arrays.Word = word;
        if (arrays.HyphenPoints.Length > 0)
        {
            arrays.HyphenBefore = new bool[count + 1];
            for (var k = 0; k < count; k++)
            {
                arrays.HyphenBefore[k] = arrays.HyphenPoints[arrays.CodePointStarts[first[k]]];
            }
        }

        var continuing = arrays.LigatureContinuing;
        if (continuing.Length > 0)
        {
            arrays.Continues = new bool[count];
            for (int k = 0, range = 0; k < count; k++)
            {
                while (range < continuing.Length && first[k] >= continuing[range].End)
                {
                    range++;
                }

                arrays.Continues[k] = range < continuing.Length && first[k] >= continuing[range].First;
            }
        }
    }

    // The least a cluster gives back where a line ends: its letter spacing and kerning after the line's last drawn
    // cluster, or its letter spacing alone before a drawn hyphen, which drops its kerning (T-10, KL-02).
    private static double LowestGiveBack(double spacing, double kerning) => kerning == 0 ? spacing : Math.Min(spacing, spacing + kerning);

    // A drawn cluster's width in a line: its advances, its letter spacing, and its kerning, added only when there is some,
    // so text that isn't kerned measures exactly as before (KL-04).
    private static double Width(double advance, double spacing, double kerning) =>
        kerning == 0 ? advance + spacing : advance + spacing + kerning;

    /// <summary>
    /// Per span: the hyphen a soft hyphen draws (U+2010, else U+002D, else none), the line extent (T-08), and the
    /// underline and strikethrough (T-11).
    /// </summary>
    private static void MeasureSpans(IReadOnlyList<TextSpan> spans, Arrays arrays)
    {
        arrays.SpanHyphens = new PreparedGlyph?[spans.Count];
        arrays.SpanHyphenFonts = new int[spans.Count];
        arrays.SpanAbove = new double[spans.Count];
        arrays.SpanBelow = new double[spans.Count];
        arrays.SpanUnderlines = new (double, double)[spans.Count];
        arrays.SpanStrikethroughs = new (double, double)[spans.Count];
        for (var s = 0; s < spans.Count; s++)
        {
            // IE-01: an element's extent is its box's, by its alignment, and it draws no hyphen or decoration (P3.15 plan,
            // ruling 4). A box at the line's top has none until the line's others are known: BuildLine hangs it then.
            if (spans[s] is InlineSpan inline)
            {
                var (height, x) = (inline.Height, inline.XHeight);
                (arrays.SpanAbove[s], arrays.SpanBelow[s]) = inline.Alignment switch
                {
                    InlineAlignment.Baseline => (height, 0),
                    InlineAlignment.Middle => ((height / 2) + (x / 2), (height / 2) - (x / 2)),
                    _ => (double.NegativeInfinity, double.NegativeInfinity),
                };
                continue;
            }

            var style = spans[s].Style;
            var font = style.Font;
            var (hyphenFont, hyphen) = FindHyphen(style.Fonts);
            arrays.SpanHyphens[s] = hyphen == 0 ? null : Glyph(style.Fonts[hyphenFont], style.GlyphSize, hyphen, SoftHyphen);
            arrays.SpanHyphenFonts[s] = hyphenFont;

            // SP-01: a raised or lowered span's extent is its smaller text's, moved by its shift (P3.13 plan, ruling 2).
            var metrics = FontLineMetrics.Of(font);
            var (above, below) = metrics.Extent(style.GlyphSize, style.LineHeight);
            (arrays.SpanAbove[s], arrays.SpanBelow[s]) = (above + style.Shift, below - style.Shift);

            // T-11: each stroke's top edge above the baseline, and its thickness, in points, with the fallbacks.
            var scale = style.Size / font.UnitsPerEm;

            // SP-02: a background reaches the span's ascent and descent at its size, on the line's baseline (ruling 3).
            // The array is made at the first span with one, so a paragraph without any has none (#153's review).
            if (style.Background)
            {
                if (arrays.SpanBackgrounds.Length == 0)
                {
                    arrays.SpanBackgrounds = new (double, double)[spans.Count];
                }

                arrays.SpanBackgrounds[s] = (metrics.Ascent * scale, -metrics.Descent * scale);
            }

            var underline = font.UnderlineThickness == 0
                ? (-0.1 * style.Size, 0.05 * style.Size)
                : (font.UnderlinePosition * scale, font.UnderlineThickness * scale);
            arrays.SpanUnderlines[s] = underline;
            arrays.SpanStrikethroughs[s] = font.StrikeoutSize is int size && size > 0 && font.StrikeoutPosition is int position
                ? (position * scale, size * scale)
                : (0.3 * style.Size, underline.Item2);

            // SP-03: a double or wavy line reaches past its rectangle, and a raised or lowered span's line lies off its
            // moved text, so the span's extent makes room for them.
            var moved = style.Shift != 0;
            if (style.Underline)
            {
                MakeRoom(arrays, s, style.UnderlineStyle, DecorationKind.Underline, underline, moved);
            }

            if (style.Strikethrough)
            {
                MakeRoom(arrays, s, style.StrikethroughStyle, DecorationKind.Strikethrough, arrays.SpanStrikethroughs[s], moved);
            }
        }
    }

    /// <summary>
    /// Grows span <paramref name="s"/>'s extent to the band its line reaches (P3.13 plan, ruling 5), from the line's top
    /// edge <c>s</c> above the baseline and its thickness <c>t</c>: a double underline from <c>s - 3t</c> to <c>s</c>, a
    /// double strikethrough and a wave from <c>s - 2t</c> to <c>s + t</c>, and any other line from <c>s - t</c> to
    /// <c>s</c>. A solid, dotted or dashed line of a span that isn't <paramref name="moved"/> changes no line (RG-01). A
    /// raised or lowered span's line stays on the baseline, off its moved text, so the line makes room for it too (the
    /// final review). A negative thickness, from a font's <c>post</c> table, counts as the rectangle it gives.
    /// </summary>
    private static void MakeRoom(Arrays arrays, int s, TextLineStyle style, DecorationKind kind, (double Top, double Thickness) line, bool moved)
    {
        if (style is not (TextLineStyle.Double or TextLineStyle.Wavy) && !moved)
        {
            return;
        }

        var (top, thickness) = line.Thickness < 0 ? (line.Top - line.Thickness, -line.Thickness) : line;
        var (low, high) = style switch
        {
            TextLineStyle.Double when kind == DecorationKind.Underline => (top - 3 * thickness, top),
            TextLineStyle.Double or TextLineStyle.Wavy => (top - 2 * thickness, top + thickness),
            _ => (top - thickness, top),
        };
        arrays.SpanAbove[s] = Math.Max(arrays.SpanAbove[s], high);
        arrays.SpanBelow[s] = Math.Max(arrays.SpanBelow[s], -low);
    }

    /// <summary>
    /// The hyphen a soft hyphen draws (TX-04): from the first font that has U+2010 or U+002D, its U+2010 if it has one,
    /// else its U+002D (T-07), and none when no font has either (P2.20 review).
    /// </summary>
    private static (int Font, ushort Glyph) FindHyphen(IReadOnlyList<TrueTypeFont> fonts)
    {
        for (var f = 0; f < fonts.Count; f++)
        {
            var glyph = fonts[f].GetGlyphId(Hyphen);
            if (glyph == 0)
            {
                glyph = fonts[f].GetGlyphId(HyphenMinus);
            }

            if (glyph != 0)
            {
                return (f, glyph);
            }
        }

        return (0, 0);
    }

    /// <summary>
    /// Adds the glyphs of one code point by T-07's rules, in order, and returns whether it is missing from the font.
    /// A soft hyphen draws nothing here: filling decides whether its line ends at it.
    /// </summary>
    private static bool Resolve(int codePoint, TrueTypeFont font, double size, List<PreparedGlyph> glyphs, Span<int> decomposition)
    {
        if (IsBreakCharacter(codePoint) || codePoint == SoftHyphen)
        {
            return false;
        }

        if (codePoint == Tab)
        {
            AddIfMapped(font, size, Space, Tab, glyphs);
            return false;
        }

        // Invisible characters draw nothing even when the font maps them: Noto Sans maps U+2060 to a wide empty glyph,
        // and U+034F, U+200E and U+200F to glyphs with outlines.
        if (CharacterProperties.IsDefaultIgnorable(codePoint) || CharacterProperties.IsControl(codePoint))
        {
            return false;
        }

        var glyph = font.GetGlyphId(codePoint);
        if (glyph != 0)
        {
            glyphs.Add(Glyph(font, size, glyph, codePoint));
            return false;
        }

        if (CharacterProperties.IsSpaceSeparator(codePoint) && AddIfMapped(font, size, Space, codePoint, glyphs))
        {
            return false;
        }

        var length = NormalizationLookup.Decompose(codePoint, decomposition);
        if (length > 1 || decomposition[0] != codePoint)
        {
            var all = true;
            for (var k = 0; k < length && all; k++)
            {
                all = font.GetGlyphId(decomposition[k]) != 0;
            }

            if (all)
            {
                for (var k = 0; k < length; k++)
                {
                    glyphs.Add(Glyph(font, size, font.GetGlyphId(decomposition[k]), decomposition[k]));
                }

                return false;
            }
        }

        glyphs.Add(Glyph(font, size, 0, codePoint));
        return true;
    }

    /// <summary>Adds the glyph the font maps <paramref name="drawn"/> to, copying out as <paramref name="copiesOut"/>.</summary>
    private static bool AddIfMapped(TrueTypeFont font, double size, int drawn, int copiesOut, List<PreparedGlyph> glyphs)
    {
        var glyph = font.GetGlyphId(drawn);
        if (glyph == 0)
        {
            return false;
        }

        glyphs.Add(Glyph(font, size, glyph, copiesOut));
        return true;
    }

    /// <summary>A glyph of <paramref name="font"/> at <paramref name="size"/>, copying out as <paramref name="codePoint"/>.</summary>
    internal static PreparedGlyph Glyph(TrueTypeFont font, double size, ushort glyph, int codePoint) =>
        new(glyph, codePoint, font.GetAdvanceWidth(glyph) * size / font.UnitsPerEm);

    /// <summary>The arrays preparation builds, gathered while they are filled in.</summary>
    private sealed class Arrays
    {
        public int[] CodePointStarts { get; init; } = [];

        public int[] CodePointSpans { get; init; } = [];

        public int[] CodePointAt { get; init; } = [];

        public int[] CodePointFonts { get; init; } = [];

        public int[] GlyphStarts { get; init; } = [];

        /// <summary>The glyphs, which ligatures rewrite in place, so past the last code point's end it may hold stale ones.</summary>
        public PreparedGlyph[] Glyphs { get; init; } = [];

        /// <summary>Each ligature's text (KL-02).</summary>
        public string[] LigatureTexts { get; set; } = [];

        /// <summary>Each ligature's code points after its first cluster, as [first, end) (KL-02).</summary>
        public (int First, int End)[] LigatureContinuing { get; set; } = [];

        /// <summary>Per cluster, whether it continues a ligature (KL-02).</summary>
        public bool[] Continues { get; set; } = [];

        /// <summary>Per UTF-16 index, whether it is a hyphenation point (HY-01); empty when there is none.</summary>
        public bool[] HyphenPoints { get; set; } = [];

        /// <summary>Per cluster and the text's end, whether a hyphenation point is before it (HY-01).</summary>
        public bool[] HyphenBefore { get; set; } = [];

        /// <summary>Each glyph's kerning after it, in points (KL-02).</summary>
        public double[] KerningAfter { get; set; } = [];

        public bool[] ClusterStarts { get; set; } = [];

        public int[] ClusterFirst { get; set; } = [];

        public ClusterKind[] ClusterKinds { get; set; } = [];

        public double[] ClusterSpacing { get; set; } = [];

        /// <summary>Each cluster's kerning after its last glyph, which a line's end gives back as it does letter spacing.</summary>
        public double[] ClusterKerning { get; set; } = [];

        public LineBreakKind[] BreakBefore { get; set; } = [];

        public int[] NextBreak { get; set; } = [];

        public double[] PrefixWidth { get; set; } = [];

        public int[] LastDrawnBefore { get; set; } = [];

        public int[] ContentEnd { get; set; } = [];

        public double[] NegativeAfter { get; set; } = [];

        public bool[] Stretchable { get; set; } = [];

        public bool[] Word { get; set; } = [];

        public PreparedGlyph?[] SpanHyphens { get; set; } = [];

        public int[] SpanHyphenFonts { get; set; } = [];

        public double[] SpanAbove { get; set; } = [];

        public double[] SpanBelow { get; set; } = [];

        public (double Top, double Thickness)[] SpanUnderlines { get; set; } = [];

        public (double Top, double Thickness)[] SpanStrikethroughs { get; set; } = [];

        public (double Ascent, double Descent)[] SpanBackgrounds { get; set; } = [];
    }
}
