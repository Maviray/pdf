using Maviray.Pdf.Drawing;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A paragraph of styled spans (spec L-07), named <c>Text</c> in paths.
/// <list type="bullet">
/// <item><b>Preparing.</b> Each span's style is resolved (L-08) and its font matched (L-09), and the paragraph is
/// prepared once, or again whenever a page number or page count it shows changes, or, for a <c>PageNumberOf</c> span,
/// the places it is shown from (TC-02).</item>
/// <item><b>Filling.</b> What is left of the paragraph, from its cursor, at the available width, and no more lines than
/// its line limit leaves after those it has drawn (PA-02), keeping the last finite fill and the fill at an infinite
/// width, which a Row measures an Auto item at again and again, both of the limit they were filled under.</item>
/// <item><b>Measuring.</b> The lines from its cursor that fit the height: all of them is <see cref="Fit.Full"/>, some
/// <see cref="Fit.Partial"/>, none <see cref="Fit.None"/>. Its width is the widest of them, its height down to the last
/// one's foot. A line among them that is wider than the space holds one cluster that can never fit, and throws.</item>
/// <item><b>Drawing.</b> Those lines, each at its own top less the first one's, and the cursor moves past them. Its
/// first draw in the render pass reports its missing glyphs and substituted faces (L-14). A text with a line limit
/// reports those of the lines it draws, as it draws them, since text after the limit never is (PA-02). In PDF/A, a
/// missing glyph in the lines it would draw throws instead (E-04).</item>
/// </list>
/// The cursor is a position in the text, the start of the first line not yet drawn, so each page part wraps at the
/// width it is drawn at: an Align or a Row draws a Text at another width than the content's (P1.11 review, which
/// replaced the plan's line index). It is kept as a span and an offset in it, so it survives a page number that
/// changes length when the paragraph is prepared again.
/// <para>
/// An element set in its lines (IE-01) is a span of one U+FFFC as wide as its box, adopted as <c>Inline n</c>. Each layout
/// measures the elements from the cursor on, shrunk to fit the width it fills at, with an unbounded height, and prepares
/// the paragraph again when a box's size changes; an element before the cursor keeps the size it was drawn at. A line
/// that holds one is drawn in reading order, its text before the element, the element, then its text after it (P3.15
/// plan, rulings 2 to 5, and its final review).
/// </para>
/// </summary>
internal sealed class TextElement : Element
{
    private readonly TextRun[] _runs;
    private readonly TextStyle _style;
    private readonly TextStyle _inherited;
    private readonly TextAlignment _alignment;
    private readonly FontRegistry _fonts;
    private readonly bool _showsPageNumber;
    private readonly bool _showsPageCount;
    private readonly bool _showsPageNumberOf;
    private readonly int _orphans;
    private readonly int _widows;
    private readonly HyphenationRegistry? _hyphenation;
    private readonly string? _language;
    private readonly ParagraphFormat? _format;

    // IE-01: the elements of its Inline runs, in order, each in its slot; null when it has none (RG-01).
    private readonly TextInline[]? _inlines;

    private PreparedText? _prepared;
    private TextLayout? _finite;
    private double _finiteWidth;
    private int _finiteFrom;
    private TextLayout? _infinite;
    private int _infiniteFrom;
    private int _fillLimit;
    private int _cursorSpan;
    private int _cursorOffset;
    private bool _reported;
    private int _drawn;

    /// <param name="runs">The spans, in order.</param>
    /// <param name="style">The element's own style, under each span's.</param>
    /// <param name="inherited">The style it inherits: the nearest container's default over each outer one, over the page's.</param>
    /// <param name="alignment">How its lines are aligned.</param>
    /// <param name="fonts">The registry its families are matched in.</param>
    /// <param name="orphans">The fewest lines it leaves at the foot of a page when it splits there, at least 1 (TX-03).</param>
    /// <param name="widows">The fewest lines it carries to the head of the next page, at least 1 (TX-03).</param>
    /// <param name="hyphenation">The registry its spans' hyphenation patterns come from, or null for none (HY-01).</param>
    /// <param name="language">The document's language, which a span without one of its own is in, or null (HY-01).</param>
    /// <param name="format">How its paragraphs are set, or null when it sets nothing (PA-01, PA-02).</param>
    /// <param name="inlines">The elements of its <see cref="TextRunKind.Inline"/> runs, in order, or null for none (IE-01).</param>
    public TextElement(IReadOnlyList<TextRun> runs, TextStyle style, TextStyle inherited, TextAlignment alignment, FontRegistry fonts, int orphans = 2, int widows = 2, HyphenationRegistry? hyphenation = null, string? language = null, ParagraphFormat? format = null, IReadOnlyList<TextInline>? inlines = null)
        : base("Text")
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(inherited);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentOutOfRangeException.ThrowIfLessThan(orphans, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(widows, 1);
        _orphans = orphans;
        _widows = widows;
        _hyphenation = hyphenation;
        _language = language;
        _format = format;
        _runs = [.. runs];
        _style = style;
        _inherited = inherited;
        _alignment = alignment;
        _fonts = fonts;
        _showsPageNumber = _runs.Any(run => run.Kind == TextRunKind.PageNumber);
        _showsPageCount = _runs.Any(run => run.Kind == TextRunKind.PageCount);
        _showsPageNumberOf = _runs.Any(run => run.Kind == TextRunKind.PageNumberOf);
        // A loop, not LINQ, so a text without inline elements allocates nothing more (RG-01).
        var count = 0;
        foreach (var run in _runs)
        {
            count += run.Kind == TextRunKind.Inline ? 1 : 0;
        }

        if (count != (inlines?.Count ?? 0))
        {
            throw new ArgumentException($"The text has {count} inline runs and {inlines?.Count ?? 0} inline elements.", nameof(inlines));
        }

        if (count > 0)
        {
            _inlines = new TextInline[count];
            for (var n = 0; n < count; n++)
            {
                var inline = inlines![n];
                ArgumentNullException.ThrowIfNull(inline.Element, nameof(inlines));
                _inlines[n] = inline with { Element = Adopt(new Slot($"Inline {n + 1}", inline.Element)) };
            }
        }
    }

    // IE-01: an element that shows the page count sizes its box by it (P3.15 plan, ruling 5).
    public override bool ShowsPageCount => _showsPageCount || (_inlines is not null && Array.Exists(_inlines, inline => inline.Element.ShowsPageCount));

    // PA-01: a first-line indent moves left-aligned and justified text only.
    private bool Indents => _alignment is TextAlignment.Left or TextAlignment.Justify;

    // PA-02: whether a line limit can cut the text.
    private bool Limited => _format is { MaxLines: < int.MaxValue };

    /// <summary>
    /// Whether widow and orphan control can keep lines together, so a page that can place nothing else relaxes it, as it
    /// relaxes a <c>KeepTogether</c> (TX-03; P2.19 plan, ruling 5). With both counts at 1, it splits as before.
    /// </summary>
    public override bool KeepsTogether => _orphans > 1 || _widows > 1;

    /// <summary>How many times it has filled its paragraph, for the cache's tests.</summary>
    internal int FillCount { get; private set; }

    public override Measurement Measure(Size available, PageContext page)
    {
        var layout = Layout(available, page);
        var (count, size) = Placed(layout, available, page);
        if (count == layout.Lines.Count)
        {
            return Measurement.Full(size, this);
        }

        if (count == 0)
        {
            // No line fits at all, or widow and orphan control keeps the lines that do fit together with the rest.
            var first = layout.Lines[0];
            return Count(layout, available, page).Count == 0
                ? Measurement.None(this, available, new Size(Extent(first), first.Height))
                : Measurement.None(this, available);
        }

        return Measurement.Partial(size, this, available);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var layout = Layout(available, page);
        var (count, _) = Placed(layout, available, page);
        // Only the render pass carries the sink, so a layout pass never throws here.
        if (page.Diagnostics is { RefusesMissingGlyphs: true } && _prepared!.Paragraph.Missing.Count > 0)
        {
            ThrowIfMissing(layout, count, available, page);
        }

        if (page.Diagnostics is { RefusesCmykColors: true })
        {
            ThrowIfCmyk(layout, count, available, page);
        }

        if (page.IsRenderPass && page.Diagnostics is { } sink)
        {
            if (!_reported)
            {
                _reported = true;
                Report(sink, page);
            }

            if (Limited)
            {
                ReportDrawn(sink, layout, count, page);
            }
        }

        var paints = _prepared!.Paints;

        // SP-02: every placed line's backgrounds before any line, so no line's background covers the text and lines of
        // the line above it (P3.13's final review).
        for (var i = 0; i < count; i++)
        {
            var line = layout.Lines[i];
            foreach (var background in line.Backgrounds)
            {
                if (paints[background.SpanIndex].Background is { } fill)
                {
                    canvas.FillRectangle(background.X, line.Top + background.Top, background.Width, background.Height, fill);
                }
            }
        }

        for (var i = 0; i < count; i++)
        {
            var line = layout.Lines[i];
            if (_inlines is null)
            {
                canvas.DrawTextLine(layout, i, 0, line.Top, paints);
            }
            else
            {
                DrawInReadingOrder(layout, i, canvas, page, paints);
            }

            // LK-02: each linked span's area on the line, from its top to its bottom.
            foreach (var area in line.LinkAreas)
            {
                var target = _runs[area.SpanIndex].Link!;
                canvas.AddLink(area.X, line.Top, area.Width, line.Height, target, Transform.Identity);
                if (target is SectionTarget section)
                {
                    page.Navigation?.Linked(section.Name, this, page);
                }
            }
        }

        if (count > 0)
        {
            var last = layout.Lines[count - 1];
            ReportPageNumbersOf(layout.Lines[0].Start, last.Start + last.Length, page);
            MoveCursor(last.Start + last.Length);
            _drawn += count;
        }

        return count > 0 || layout.Lines.Count == 0;
    }

    /// <summary>
    /// Reports each <c>PageNumberOf</c> span whose first character lies in the drawn range, from <paramref name="start"/>
    /// to <paramref name="end"/>, as a link to its section, so a name no section has is found (LK-03; P3.8 plan, ruling 5).
    /// </summary>
    private void ReportPageNumbersOf(int start, int end, PageContext page)
    {
        if (!_showsPageNumberOf || page.Navigation is not { } navigation)
        {
            return;
        }

        var starts = _prepared!.Paragraph.SpanStarts;
        for (var i = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Kind == TextRunKind.PageNumberOf && starts[i] >= start && starts[i] < end)
            {
                navigation.Linked(_runs[i].Text, this, page);
            }
        }
    }

    /// <summary>
    /// Draws line <paramref name="lineIndex"/> in reading order: the runs before each box, then the box's element at its
    /// top-left and size, with the page's context, then the runs after it, so a reader that follows the content reads the
    /// element in its place; the last part draws the line's decorations (IE-01; P3.15 plan, ruling 5, and its final
    /// review, Important 1). A box is a run of an <see cref="InlineSpan"/> with no glyphs, at its left edge. A line
    /// without one is drawn whole.
    /// </summary>
    private void DrawInReadingOrder(TextLayout layout, int lineIndex, ICanvas canvas, PageContext page, IReadOnlyList<SpanPaint> paints)
    {
        var line = layout.Lines[lineIndex];
        var spans = layout.Source.Source.Spans;
        var first = 0;
        for (var r = 0; r < line.Runs.Count; r++)
        {
            var run = line.Runs[r];
            if (run.Glyphs.Count == 0 && spans[run.SpanIndex] is InlineSpan box)
            {
                if (r > first)
                {
                    canvas.DrawTextLine(layout, lineIndex, 0, line.Top, paints, first, r);
                }

                canvas.PushOffset(run.X, line.Top + box.TopIn(line));
                InlineSizing.Draw(_inlines![box.Index].Element, new(box.Width, box.Height), canvas, page);
                canvas.PopOffset();
                first = r + 1;
            }
        }

        canvas.DrawTextLine(layout, lineIndex, 0, line.Top, paints, first);
    }

    public override void Reset()
    {
        _cursorSpan = 0;
        _cursorOffset = 0;
        _reported = false;
        _drawn = 0;
        foreach (var inline in _inlines ?? [])
        {
            inline.Element.Reset();
        }
    }

    /// <summary>
    /// The lines of the fill from the cursor that this page takes, and their size: those that fit, trimmed by widow and
    /// orphan control unless the page relaxes it (TX-03; P2.19 plan, ruling 6). Say k lines fit and r remain, with
    /// 0 &lt; k &lt; r: when r − k is less than the widows, the page takes r − widows; when that is less than the orphans,
    /// it takes none.
    /// </summary>
    private (int Count, Size Size) Placed(TextLayout layout, Size available, PageContext page)
    {
        var (count, size) = Count(layout, available, page);
        var remaining = layout.Lines.Count;
        if (count == 0 || count >= remaining || page.Relaxes(this))
        {
            return (count, size);
        }

        var kept = remaining - count < _widows ? remaining - _widows : count;
        if (kept < _orphans)
        {
            return (0, default);
        }

        if (kept == count)
        {
            return (count, size);
        }

        var width = 0.0;
        for (var i = 0; i < kept; i++)
        {
            width = Math.Max(width, Extent(layout.Lines[i]));
        }

        var last = layout.Lines[kept - 1];
        return (kept, new(width, last.Top + last.Height));
    }

    /// <summary>
    /// The lines of the fill from the cursor that fit the height, and their size. A line fits by its top plus its height,
    /// so the paragraph spacing above a line that doesn't fit takes no room (PA-01; P3.14 plan, ruling 3). A line among
    /// them wider than the space throws.
    /// </summary>
    private (int Count, Size Size) Count(TextLayout layout, Size available, PageContext page)
    {
        var lines = layout.Lines;
        var width = 0.0;
        var height = 0.0;
        var count = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var bottom = lines[i].Top + lines[i].Height;
            if (!LayoutTolerance.Fits(bottom, available.Height))
            {
                break;
            }

            var extent = Extent(lines[i]);
            if (!LayoutTolerance.Fits(extent, available.Width))
            {
                throw LayoutErrors.TooNarrow(page, this, TooWide(layout, i, available.Width), available);
            }

            width = Math.Max(width, extent);
            height = bottom;
            count++;
        }

        return (count, new(width, height));
    }

    /// <summary>
    /// How far a line reaches from the text's left edge: its offset and width in left-aligned and justified text, where
    /// only a first-line indent moves a line, and its width in any other (PA-01; P3.14 plan, ruling 4).
    /// </summary>
    private double Extent(TextLine line) => line.Offset != 0 && Indents ? line.Offset + line.Width : line.Width;

    /// <summary>
    /// Why line <paramref name="index"/>, wider than the space, can't be placed: the one cluster it holds, and the ellipsis
    /// after it on the line a limit ends with, the layout's last, which ends before the text does (PA-02), after its indent
    /// if it has one. A line that holds no character is the ellipsis alone, or its indent alone (P3.14's final review). A
    /// cluster that is an element's box names the element (IE-01; P3.15 plan, ruling 6).
    /// </summary>
    private string TooWide(TextLayout layout, int index, double space)
    {
        var line = layout.Lines[index];
        var (text, after) = layout.Source.Holds(line);
        var ellipsis = after && index == layout.Lines.Count - 1 && layout.Source.LeavesText(line.Start + line.Length);
        var width = LayoutErrors.Length(line.Width);
        var cluster = InlineOn(layout, line) is { } box ? $"Inline {box.Index + 1}" : "a character";
        var what = (text, ellipsis) switch
        {
            (true, true) => $"{cluster} and the ellipsis after it are {width} wide",
            (true, false) => $"{cluster} is {width} wide",
            (false, true) => $"the ellipsis is {width} wide",
            _ => null,
        };
        var indent = line.Offset != 0 && Indents ? LayoutErrors.Length(line.Offset) : null;
        return what is null ? $"the first-line indent is {indent} and the space is {LayoutErrors.Length(space)}."
            : indent is not null ? $"{what} after a first-line indent of {indent}, and the space is {LayoutErrors.Length(space)}."
            : $"{what} and the space is {LayoutErrors.Length(space)}.";
    }

    /// <summary>The first element's box on <paramref name="line"/>, or null when it holds none.</summary>
    private InlineSpan? InlineOn(TextLayout layout, TextLine line)
    {
        if (_inlines is null)
        {
            return null;
        }

        foreach (var run in line.Runs)
        {
            if (run.Glyphs.Count == 0 && layout.Source.Source.Spans[run.SpanIndex] is InlineSpan box)
            {
                return box;
            }
        }

        return null;
    }

    /// <summary>
    /// The lines the element has from its cursor at <paramref name="available"/>'s width, prepared for the page, which a
    /// contents entry reads its title's last line and its number's baseline from (P3.8 plan, ruling 6).
    /// </summary>
    internal TextLayout LayoutAt(Size available, PageContext page) => Layout(available, page);

    /// <summary>What is left of the paragraph, from the cursor, filled at the available width and prepared for the page's numbers.</summary>
    private TextLayout Layout(Size available, PageContext page)
    {
        // The engine fills at a positive width; at zero, a paragraph of visible text holds a character too wide anyway.
        var width = available.Width > 0 ? available.Width : LayoutTolerance.Points;
        var prepared = Prepare(available, page, width);
        var from = From(prepared.Paragraph);

        // PA-02: a fill takes the lines the limit leaves after those drawn, so both caches hold fills of one limit (P3.14's
        // final review). Without a limit, it never changes.
        var limit = Limited ? _format!.MaxLines - _drawn : int.MaxValue;
        if (limit != _fillLimit)
        {
            _finite = null;
            _infinite = null;
            _fillLimit = limit;
        }

        if (double.IsPositiveInfinity(width))
        {
            if (_infinite is null || _infiniteFrom != from)
            {
                _infinite = Fill(prepared, width, from, limit);
                _infiniteFrom = from;
            }

            return _infinite;
        }

        // ReSharper disable once CompareOfFloatsByEqualityOperator - any other width can have other lines
        if (_finite is null || _finiteWidth != width || _finiteFrom != from)
        {
            _finite = Fill(prepared, width, from, limit);
            _finiteWidth = width;
            _finiteFrom = from;
        }

        return _finite;
    }

    /// <summary>The cursor as a position in the prepared text: its span's start plus its offset, at a cluster's start.</summary>
    private int From(PreparedParagraph paragraph)
    {
        var starts = paragraph.SpanStarts;
        if (starts.Count < 2)
        {
            return 0;
        }

        var span = Math.Min(_cursorSpan, starts.Count - 2);
        var from = Math.Min(starts[span] + _cursorOffset, starts[span + 1]);
        while (from < paragraph.Text.Length && !paragraph.IsClusterStart(from))
        {
            from++;
        }

        return from;
    }

    /// <summary>Moves the cursor to <paramref name="position"/> in the prepared text, kept as a span and an offset in it.</summary>
    private void MoveCursor(int position)
    {
        var starts = _prepared!.Paragraph.SpanStarts;
        var span = 0;
        while (span + 1 < starts.Count - 1 && starts[span + 1] <= position)
        {
            span++;
        }

        _cursorSpan = span;
        _cursorOffset = position - starts[span];
    }

    /// <summary>
    /// Fills from <paramref name="from"/>, keeping <paramref name="limit"/> lines at most: what is left of the line limit
    /// after the lines drawn before it (PA-02; P3.14 plan, ruling 5).
    /// </summary>
    private TextLayout Fill(PreparedText prepared, double width, int from, int limit)
    {
        FillCount++;
        return prepared.Paragraph.Fill(width, from, limit);
    }

    /// <summary>
    /// The paragraph prepared for the page's numbers and, with inline elements, for their boxes' sizes at
    /// <paramref name="width"/> (IE-01; P3.15 plan, ruling 2), prepared again when any of them changes.
    /// </summary>
    private PreparedText Prepare(Size available, PageContext page, double width)
    {
        // A PageNumberOf span shows its own page for a name the pass before didn't place, so it depends on both (TC-02). It
        // marks the pass as listing places, so the passes settle them (P3.8 review, Important 1).
        if (_showsPageNumberOf)
        {
            page.Navigation?.MarkListsPlaces();
        }

        // The page's number in its run, not its position: a later pass may start the run elsewhere (P3.9 plan, ruling 5).
        // A set's pages share one format, so the number is enough.
        var number = _showsPageNumber || _showsPageNumberOf ? page.Label.Number : 0;
        var total = _showsPageCount ? page.PageCount : 0;
        var known = _showsPageNumberOf ? page.Known : null;
        Span<Size> sizes = _inlines is null ? default : _inlines.Length <= 16 ? stackalloc Size[_inlines.Length] : new Size[_inlines.Length];
        if (_inlines is not null)
        {
            MeasureInlines(width, page, sizes);
        }

        if (_prepared is { } prepared && prepared.Number == number && prepared.Total == total && prepared.Known == known && SameSizes(prepared.Paragraph, sizes))
        {
            return prepared;
        }

        var spans = new List<TextSpan>(_runs.Length);
        var paints = new SpanPaint[_runs.Length];
        var substitutions = new List<FaceSubstitution>();
        for (var i = 0; i < _runs.Length; i++)
        {
            var run = _runs[i];
            if (run.Kind == TextRunKind.Inline)
            {
                // IE-01: set below, from the spans around it (P3.15 plan, ruling 3).
                spans.Add(null!);
                continue;
            }

            var style = ResolvedTextStyle.Resolve(run.Style, _style, _inherited);
            var fonts = MatchFonts(style, i, substitutions, available, page);

            var text = run.Kind switch
            {
                TextRunKind.PageNumber => page.Label.ToString(),
                TextRunKind.PageCount => (page.Label with { Number = page.PageCount }).ToString(),
                TextRunKind.PageNumberOf => page.Known?.PageOf(run.Text) is { } placed ? page.Known.LabelOf(placed).ToString() : page.Label.ToString(),
                _ => run.Text,
            };
            // HY-01: the patterns of the span's language, else the document's, unless the span says Hyphenate(false).
            var language = style.Language ?? _language;
            var patterns = style.Hyphenate && language is not null ? _hyphenation?.Find(language)?.Table : null;
            var spanStyle = new SpanStyle(fonts[0], style.Size, style.LineHeight, style.LetterSpacing * style.Size, style.Underline, style.Strikethrough, fonts[1..], style.Kerning, style.Ligatures, run.Link is not null, patterns, style.Script, style.UnderlineStyle, style.StrikethroughStyle, style.Background is not null);
            spans.Add(new(text, spanStyle));
            // SP-03: a line without a colour of its own is drawn in the text's; SP-02: a span without a background has none.
            var color = style.Color.ToDevice();
            paints[i] = new(color, style.UnderlineColor?.ToDevice() ?? color, style.StrikethroughColor?.ToDevice() ?? color, style.Background?.ToDevice());
        }

        if (_inlines is not null)
        {
            SetInlines(spans, paints, sizes, available, page);
        }

        _prepared = new(PreparedParagraph.Prepare(new(spans, _alignment, _format)), paints, substitutions, number, total, known);
        _finite = null;
        _infinite = null;
        return _prepared;
    }

    /// <summary>
    /// The fonts of <paramref name="style"/>, run <paramref name="run"/>'s: its family, then each fallback, matched alike
    /// (TX-04). Each substituted face is added to <paramref name="substitutions"/>, unless it is null, and a fallback's
    /// counts only if it draws.
    /// </summary>
    private List<TrueTypeFont> MatchFonts(ResolvedTextStyle style, int run, List<FaceSubstitution>? substitutions, Size available, PageContext page)
    {
        var fonts = new List<TrueTypeFont>(1 + style.Fallbacks.Count);
        for (var f = 0; f <= style.Fallbacks.Count; f++)
        {
            var family = f == 0 ? style.Family : style.Fallbacks[f - 1];
            var match = _fonts.Match(family, style.Weight, style.Italic)
                ?? throw LayoutErrors.Error(page, this, UnknownFamily(family), available);
            if (match.Substituted)
            {
                substitutions?.Add(new(family, style.Weight, style.Italic, match.Face, run, f));
            }

            fonts.Add(match.Face.Font);
        }

        return fonts;
    }

    /// <summary>
    /// Measures each inline element from the cursor on, with the page's context, into <paramref name="sizes"/>, shrunk to
    /// fit (IE-01; P3.15 plan, ruling 2, and its final review, minor 2): see <see cref="InlineSizing.Measure"/>. One that
    /// doesn't fit in full, such as one wider than the text, throws, naming its measurement's source. An element before
    /// the cursor was drawn, and keeps the size it was drawn at.
    /// </summary>
    private void MeasureInlines(double width, PageContext page, Span<Size> sizes)
    {
        // The narrowest line is a paragraph's first, after its indent, unless the indent leaves it no room.
        var indent = Indents && _format is { Indent: > 0 } format && format.Indent < width ? format.Indent : 0;
        for (int r = 0, n = 0; r < _runs.Length; r++)
        {
            if (_runs[r].Kind != TextRunKind.Inline)
            {
                continue;
            }

            if ((r < _cursorSpan || (r == _cursorSpan && _cursorOffset > 0)) && _prepared?.Paragraph.Source.Spans[r] is InlineSpan drawn)
            {
                sizes[n++] = new(drawn.Width, drawn.Height);
                continue;
            }

            var measurement = InlineSizing.Measure(_inlines![n].Element, width, width - indent, page);
            if (measurement.Fit != Fit.Full)
            {
                throw LayoutErrors.TooNarrow(
                    page,
                    measurement.Source,
                    measurement.WidthReason ?? $"an inline element must fit in full, because it is set in a line whole. The space is {LayoutErrors.Size(measurement.Space)}{LayoutErrors.Needs(measurement)}.",
                    measurement.Space);
            }

            sizes[n++] = measurement.Size;
        }
    }

    /// <summary>Whether the boxes of <paramref name="paragraph"/>'s elements have <paramref name="sizes"/>, in order.</summary>
    private bool SameSizes(PreparedParagraph paragraph, ReadOnlySpan<Size> sizes)
    {
        var spans = paragraph.Source.Spans;
        for (int r = 0, n = 0; _inlines is not null && r < _runs.Length; r++)
        {
            if (_runs[r].Kind == TextRunKind.Inline)
            {
                var box = (InlineSpan)spans[r];
                // ReSharper disable CompareOfFloatsByEqualityOperator - any other size can give other lines
                if (box.Width != sizes[n].Width || box.Height != sizes[n].Height)
                {
                    return false;
                }
                // ReSharper restore CompareOfFloatsByEqualityOperator

                n++;
            }
        }

        return true;
    }

    /// <summary>
    /// Sets each inline run's span: an <see cref="InlineSpan"/> of its box's size in <paramref name="sizes"/> (IE-01;
    /// P3.15 plan, ruling 3). Its fonts and size, for an ellipsis after it and its x-height, are the span's before it, else
    /// the text's first span's, else the text's own style's, and nothing else of them; its paint is that span's colour.
    /// No face substitution is reported for it.
    /// </summary>
    private void SetInlines(List<TextSpan> spans, SpanPaint[] paints, ReadOnlySpan<Size> sizes, Size available, PageContext page)
    {
        var first = Array.FindIndex(_runs, run => run.Kind != TextRunKind.Inline);
        var before = -1;
        for (int i = 0, n = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Kind != TextRunKind.Inline)
            {
                before = i;
                continue;
            }

            var source = before >= 0 ? before : first;
            SpanStyle plain;
            DeviceColor color;
            if (source >= 0)
            {
                var style = spans[source].Style;
                plain = new(style.Font, style.Size, fallbacks: style.Fonts.Count > 1 ? [.. style.Fonts.Skip(1)] : null);
                color = paints[source].Text;
            }
            else
            {
                var own = ResolvedTextStyle.Resolve(_runs[i].Style, _style, _inherited);
                var fonts = MatchFonts(own, i, null, available, page);
                plain = new(fonts[0], own.Size, fallbacks: fonts[1..]);
                color = own.Color.ToDevice();
            }

            spans[i] = new InlineSpan(plain, n, _inlines![n].Alignment, sizes[n].Width, sizes[n].Height);
            paints[i] = new(color);
            n++;
        }
    }

    private string UnknownFamily(string family)
    {
        var families = _fonts.Families;
        var message = families.Count == 0
            ? $"the font family '{family}' isn't registered, and no family is registered."
            : $"the font family '{family}' isn't registered. The registered families are {string.Join(", ", families)}.";
        return string.Equals(family, ResolvedTextStyle.BuiltIn.Family, StringComparison.OrdinalIgnoreCase)
            ? message + " Reference Maviray.Pdf.Fonts.Default and call RegisterNotoSans(), or register a font and make it the default style's family."
            : message;
    }

    /// <summary>
    /// Throws for the first character without a glyph in the lines this page draws. Only what is drawn counts: the text
    /// may hold characters of other pages, and page numbers that were drawn as another page's.
    /// </summary>
    private void ThrowIfMissing(TextLayout layout, int count, Size available, PageContext page)
    {
        for (var i = 0; i < count; i++)
        {
            foreach (var run in layout.Lines[i].Runs)
            {
                foreach (var glyph in run.Glyphs)
                {
                    if (glyph.GlyphId == 0)
                    {
                        var font = layout.Source.Source.Spans[run.SpanIndex].Style.Font;
                        throw LayoutErrors.Error(
                            page,
                            this,
                            $"{FontName(font)} has no glyph for U+{glyph.CodePoint:X4}, and PDF/A doesn't allow .notdef in its place. Use a font that has it.",
                            available);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Throws for the first CMYK colour that the lines this page draws paint, in the order they paint them: the spans'
    /// backgrounds, then each line's glyph runs, underlines and strikethroughs (CM-03; P4.3 plan, ruling 7). Only what is
    /// drawn counts: an underline's colour without its underline, and the spans of lines that aren't drawn, are not refused.
    /// </summary>
    private void ThrowIfCmyk(TextLayout layout, int count, Size available, PageContext page)
    {
        var paints = _prepared!.Paints;
        for (var i = 0; i < count; i++)
        {
            foreach (var background in layout.Lines[i].Backgrounds)
            {
                if (paints[background.SpanIndex].Background is { } fill)
                {
                    CmykRefusal.ThrowIfRefused(fill, page, this, available);
                }
            }
        }

        for (var i = 0; i < count; i++)
        {
            var line = layout.Lines[i];
            foreach (var run in line.Runs)
            {
                if (run.Glyphs.Count > 0)
                {
                    CmykRefusal.ThrowIfRefused(paints[run.SpanIndex].Text, page, this, available);
                }
            }

            foreach (var decoration in line.Decorations)
            {
                var paint = paints[decoration.SpanIndex];
                CmykRefusal.ThrowIfRefused(decoration.Kind == DecorationKind.Underline ? paint.Underline : paint.Strikethrough, page, this, available);
            }
        }
    }

    /// <summary>
    /// Reports, at the first draw in the render pass, the whole text's missing glyphs, its substituted faces that draw, and
    /// the layout tables its fonts can't read (L-14, TX-04, KL-03). A text with a line limit reports here only the faces
    /// its spans ask for first, and the rest as its lines draw them (<see cref="ReportDrawn"/>).
    /// </summary>
    private void Report(DiagnosticSink sink, PageContext page)
    {
        var prepared = _prepared!;
        var limited = Limited;
        var path = $"Page {page.PageNumber} > {Path}";
        for (var m = 0; !limited && m < prepared.Paragraph.Missing.Count; m++)
        {
            var missing = prepared.Paragraph.Missing[m];
            ReportMissing(sink, prepared.Paragraph.Source.Spans[missing.SpanIndex].Style.Font, missing.CodePoint, path, page);
        }

        foreach (var substitution in prepared.Substitutions)
        {
            if (substitution.FontIndex == 0 || (!limited && prepared.Paragraph.UsesFont(substitution.Span, substitution.FontIndex)))
            {
                ReportSubstitution(sink, substitution, path, page);
            }
        }

        // KL-03: each font that text which kerns or ligates draws with names the layout tables it can't read, for what the
        // text asks of them. Text that does neither never reads them.
        var spans = prepared.Paragraph.Source.Spans;
        for (var s = 0; !limited && s < spans.Count; s++)
        {
            var style = spans[s].Style;
            for (var f = 0; (style.Kerning || style.Ligatures) && f < style.Fonts.Count; f++)
            {
                if (prepared.Paragraph.UsesFont(s, f))
                {
                    ReportIgnoredTables(sink, style, style.Fonts[f], path, page);
                }
            }
        }
    }

    /// <summary>
    /// Reports what the first <paramref name="count"/> lines of <paramref name="layout"/> draw, for a text with a line
    /// limit: their missing glyphs, the substituted fallback faces they draw with, the ellipsis's among them, and the
    /// layout tables those fonts can't read, for text that kerns or ligates (PA-02; P3.14's final review). The sink
    /// reports each once.
    /// </summary>
    private void ReportDrawn(DiagnosticSink sink, TextLayout layout, int count, PageContext page)
    {
        var prepared = _prepared!;
        var spans = prepared.Paragraph.Source.Spans;
        var path = $"Page {page.PageNumber} > {Path}";
        for (var i = 0; i < count; i++)
        {
            foreach (var run in layout.Lines[i].Runs)
            {
                var style = spans[run.SpanIndex].Style;
                foreach (var glyph in run.Glyphs)
                {
                    if (glyph.GlyphId == 0)
                    {
                        ReportMissing(sink, style.Font, glyph.CodePoint, path, page);
                    }
                }

                for (var n = 0; run.FontIndex > 0 && n < prepared.Substitutions.Count; n++)
                {
                    var substitution = prepared.Substitutions[n];
                    if (substitution.Span == run.SpanIndex && substitution.FontIndex == run.FontIndex)
                    {
                        ReportSubstitution(sink, substitution, path, page);
                    }
                }

                if (style.Kerning || style.Ligatures)
                {
                    ReportIgnoredTables(sink, style, style.Fonts[run.FontIndex], path, page);
                }
            }
        }
    }

    private static void ReportMissing(DiagnosticSink sink, TrueTypeFont font, int codePoint, string path, PageContext page) =>
        sink.MissingGlyph(font, codePoint, path, page.PageNumber, $"{FontName(font)} has no glyph for U+{codePoint:X4}, which draws as .notdef.");

    private static void ReportSubstitution(DiagnosticSink sink, FaceSubstitution substitution, string path, PageContext page)
    {
        var face = substitution.Face;
        sink.Substituted(
            substitution.Family,
            substitution.Weight,
            substitution.Italic,
            path,
            page.PageNumber,
            $"No {Slant(substitution.Italic)} face of weight {substitution.Weight} in '{substitution.Family}'; {face.Family} {face.Weight} {Slant(face.Italic)} is used instead.");
    }

    private static void ReportIgnoredTables(DiagnosticSink sink, SpanStyle style, TrueTypeFont font, string path, PageContext page)
    {
        foreach (var table in font.Layout.IgnoredTables)
        {
            if (IgnoredTableEffect(table, style, font.Layout) is { } effect)
            {
                sink.FontFeaturesIgnored(font, table, path, page.PageNumber, $"{FontName(font)}'s {table} table can't be read, so {effect}.");
            }
        }
    }

    // What the span's kerning or ligatures lose without the table (KL-03), or null for a table they don't use. Ligatures
    // skip nothing, so they don't use GDEF (P3.4 plan, ruling 8), and kerning uses it only through GPOS's kern lookups.
    private static string? IgnoredTableEffect(string table, SpanStyle style, FontLayout layout) => table switch
    {
        "GDEF" when style.Kerning && layout.KerningLookups.Count > 0 => "its kerning skips no marks",
        "GSUB" when style.Ligatures => "its text has no ligatures",
        "GPOS" when style.Kerning => layout.LegacyKerning is not null ? "its text is kerned by its kern table" : "its text isn't kerned",
        "kern" when style.Kerning => "its text isn't kerned",
        _ => null,
    };

    private static string FontName(TrueTypeFont font) => font.PostScriptName ?? font.FamilyName ?? "The font";

    private static string Slant(bool italic) => italic ? "italic" : "upright";
}
