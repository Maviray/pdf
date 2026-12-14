using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A contents page (spec TC-01), named <c>TableOfContents</c> in paths. It lists the headings the pass before placed
/// (TC-02), down to its depth, as <see cref="ContentsEntry"/> elements named <c>Entry n</c> from 1, made again when the
/// places it is given change (P3.8 plan, ruling 6).
/// <list type="bullet">
/// <item>Without places, in the first pass, or with no heading to list, it is <see cref="Fit.Full"/> at 0 × 0 and draws
/// nothing.</item>
/// <item>It places its entries from its cursor as a column does, with its spacing between two entries on one page, and
/// never splits one: it stops at the first that doesn't fit, and is <see cref="Fit.None"/> only when that is its first
/// remaining entry.</item>
/// </list>
/// </summary>
internal sealed class TableOfContentsElement : Element
{
    private readonly int _levels;
    private readonly double _indent;
    private readonly double _spacing;
    private readonly TextStyle[] _styles;
    private readonly TextStyle _inherited;
    private readonly FontRegistry _fonts;
    private readonly HyphenationRegistry? _hyphenation;
    private readonly string? _language;
    private NavigationRecorder? _known;
    private ContentsEntry[] _entries = [];
    private int _cursor;

    /// <param name="levels">The deepest level it lists, from 1 to 6.</param>
    /// <param name="indent">The indent per level in points, zero or more and finite.</param>
    /// <param name="spacing">The space in points between two entries on one page, zero or more and finite.</param>
    /// <param name="styles">Each level's style, from level 1 to 6.</param>
    /// <param name="inherited">The style where it stands, under each level's.</param>
    /// <param name="fonts">The registry its families are matched in.</param>
    /// <param name="hyphenation">The registry its titles' patterns are found in, if any (HY-01).</param>
    /// <param name="language">The document's language, for titles without one of their own (HY-01).</param>
    public TableOfContentsElement(
        int levels, double indent, double spacing, IReadOnlyList<TextStyle> styles, TextStyle inherited, FontRegistry fonts, HyphenationRegistry? hyphenation = null, string? language = null)
        : base("TableOfContents")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(levels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(levels, 6);
        ArgumentNullException.ThrowIfNull(styles);
        ArgumentNullException.ThrowIfNull(inherited);
        ArgumentNullException.ThrowIfNull(fonts);
        if (styles.Count != 6)
        {
            throw new ArgumentException("A contents has a style for each of the six levels.", nameof(styles));
        }

        _levels = levels;
        _indent = NotNegative(indent, nameof(indent));
        _spacing = NotNegative(spacing, nameof(spacing));
        _styles = [.. styles];
        _inherited = inherited;
        _fonts = fonts;
        _hyphenation = hyphenation;
        _language = language;
    }

    public override Measurement Measure(Size available, PageContext page) => Run(available, page, null, out _);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        _ = Run(available, page, canvas, out var advanced);
        return advanced || _cursor == _entries.Length;
    }

    public override void Reset()
    {
        _cursor = 0;
        foreach (var entry in _entries)
        {
            entry.Reset();
        }
    }

    /// <summary>
    /// The one loop that both measures and, with a <paramref name="canvas"/>, draws, as a column's does. Drawing moves the
    /// cursor past the entries it drew.
    /// </summary>
    private Measurement Run(Size available, PageContext page, ICanvas? canvas, out bool advanced)
    {
        ArgumentNullException.ThrowIfNull(page);
        advanced = false;
        var entries = Entries(page);
        var width = 0.0;
        var height = 0.0;
        var i = _cursor;
        Measurement result;
        while (true)
        {
            if (i == entries.Length)
            {
                result = Measurement.Full(new Size(width, height), this);
                break;
            }

            var top = i > _cursor ? height + _spacing : height;
            var measurement = entries[i].Measure(new Size(available.Width, Math.Max(0, available.Height - top)), page);
            if (measurement.Fit != Fit.Full)
            {
                result = i == _cursor ? measurement : Measurement.Partial(new Size(width, height), this, available);
                break;
            }

            if (canvas is not null)
            {
                canvas.PushOffset(0, top);
                advanced |= entries[i].Draw(new Size(available.Width, measurement.Size.Height), canvas, page);
                canvas.PopOffset();
            }

            width = Math.Max(width, measurement.Size.Width);
            height = top + measurement.Size.Height;
            i++;
        }

        if (canvas is not null && i > _cursor)
        {
            _cursor = i;
            advanced = true;
        }

        return result;
    }

    /// <summary>
    /// The entries for the places the page was given, made again when those change. It marks the pass as listing places,
    /// so the passes settle them, even when a page component composed the contents (P3.8 review, Important 1).
    /// </summary>
    private ContentsEntry[] Entries(PageContext page)
    {
        page.Navigation?.MarkListsPlaces();
        if (!ReferenceEquals(page.Known, _known))
        {
            _known = page.Known;
            var listed = _known?.Headings.Where(heading => heading.Level <= _levels) ?? [];
            _entries = [.. listed.Select((heading, i) => Adopt(new ContentsEntry(i + 1, heading, _known!.LabelOf(heading.Page).ToString(), _styles[heading.Level - 1], _inherited, _fonts, _indent, _hyphenation, _language)))];
        }

        return _entries;
    }

    private static double NotNegative(double value, string paramName) => double.IsFinite(value) && value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(paramName, value, "A length must be zero or more, and finite.");
}
