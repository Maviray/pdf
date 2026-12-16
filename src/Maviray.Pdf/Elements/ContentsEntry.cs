using System.Globalization;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Elements;

/// <summary>
/// One entry of a contents page (spec TC-01), named <c>Entry n</c> in paths: its heading's title, indented by its level,
/// a dot leader, and the heading's page number flush with the right edge, each a Text element in the entry's style
/// (P3.8 plan, rulings 6 and 7). The parts are named <c>Title</c>, <c>Leader</c> and <c>Number</c> in paths (L-05), so an
/// error or a diagnostic names the part that raised it.
/// <list type="bullet">
/// <item>The pitch <c>p</c> is half the font size, or a full stop's advance <c>d</c> if that is wider. The title wraps
/// within the width less its indent, the number's width and four pitches, the leader's least length, so one dot with a
/// pitch of space on each side always fits.</item>
/// <item>The dots' left edges stand at the width less a whole number of pitches, so the dots of entries in the same
/// style line up. Each stands a pitch or more after the title's last line, and ends a pitch or more before the number.
/// They are one span of full stops, letter-spaced to the pitch, without kerning or ligatures.</item>
/// <item>The leader and the number sit on the title's last baseline. The entry is the title's height, and at its full
/// width; at an infinite width, the width of its parts. It is never split: it is <see cref="Fit.Full"/> or
/// <see cref="Fit.None"/>.</item>
/// <item>Its whole box is a link to its heading (LK-04; ruling 8): to the section chained with it, by name, or to its
/// place, by an explicit destination. The section exists, since its heading was drawn, so the link isn't reported to
/// the pass's recorder.</item>
/// </list>
/// </summary>
internal sealed class ContentsEntry : Element
{
    private readonly TextStyle _style;
    private readonly TextStyle _inherited;
    private readonly FontRegistry _fonts;
    private readonly HyphenationRegistry? _hyphenation;
    private readonly string? _language;
    private readonly double _size;
    private readonly double _indent;
    private readonly TextElement _title;
    private readonly TextElement _number;
    private readonly TextElement _stop;
    private readonly LinkTarget _target;
    private (double Pitch, double Stop, double Number)? _metrics;
    private TextElement? _leader;
    private int _dots;

    /// <param name="number">The entry's number in its contents, from 1, which names it.</param>
    /// <param name="heading">The heading it lists.</param>
    /// <param name="pageLabel">The label of the heading's page, as its numbering shows it (TC-01, PN-02).</param>
    /// <param name="style">The style of the heading's level.</param>
    /// <param name="inherited">The style where the contents stands, under the level's.</param>
    /// <param name="fonts">The registry its families are matched in.</param>
    /// <param name="indent">The contents' indent per level, in points.</param>
    /// <param name="hyphenation">The registry the title's patterns are found in, if any, so it wraps as its heading does (HY-01).</param>
    /// <param name="language">The document's language, for a title without one of its own (HY-01).</param>
    public ContentsEntry(
        int number, PlacedHeading heading, string pageLabel, TextStyle style, TextStyle inherited, FontRegistry fonts, double indent, HyphenationRegistry? hyphenation = null, string? language = null)
        : base("Entry " + number.ToString(CultureInfo.InvariantCulture))
    {
        ArgumentNullException.ThrowIfNull(heading);
        ArgumentNullException.ThrowIfNull(pageLabel);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(inherited);
        ArgumentNullException.ThrowIfNull(fonts);
        _target = heading.Section is { } section ? new SectionTarget(section) : new PlaceTarget(heading.Page, heading.Top);
        _style = style;
        _inherited = inherited;
        _fonts = fonts;
        _hyphenation = hyphenation;
        _language = language;
        _size = ResolvedTextStyle.Resolve(new TextStyle(), style, inherited).Size;
        _indent = indent * (heading.Level - 1);
        _title = Part("Title", Text(heading.Title, new TextStyle(), orphans: 1, widows: 1));
        _number = Part("Number", Text(pageLabel, new TextStyle()));

        // One full stop, unspaced, whose width is the advance the leader's dots have.
        _stop = Part("Leader", Text(".", new TextStyle().LetterSpacing(0)));
    }

    public override Measurement Measure(Size available, PageContext page)
    {
        var (pitch, _, number) = Metrics(page);
        if (double.IsPositiveInfinity(available.Width))
        {
            var natural = _title.Measure(available, page);
            var layout = _title.LayoutAt(available, page);
            var width = _indent + layout.Width + (4 * pitch) + number;
            return natural.Fit == Fit.Full
                ? Measurement.Full(new Size(width, natural.Size.Height), this)
                : Measurement.None(this, available, new Size(width, layout.Height));
        }

        var space = TitleSpace(available, pitch, number);
        var title = _title.Measure(space, page);
        return title.Fit == Fit.Full
            ? Measurement.Full(new Size(available.Width, title.Size.Height), this)
            : Measurement.None(this, available, new Size(available.Width, _title.LayoutAt(space, page).Height));
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var measurement = Measure(available, page);
        if (measurement.Fit != Fit.Full)
        {
            return false;
        }

        var (pitch, stop, number) = Metrics(page);
        var space = TitleSpace(new Size(available.Width, measurement.Size.Height), pitch, number);
        var last = _title.LayoutAt(space, page).Lines[^1];
        var baseline = last.Top + last.Baseline;
        var end = _indent + last.Offset + last.Width;
        canvas.PushOffset(_indent, 0);
        _ = _title.Draw(space, canvas, page);
        canvas.PopOffset();

        // The dots' left edges are at the width less k pitches, from the most that leaves a pitch after the title to the
        // fewest that leave a pitch before the number.
        var most = Floor((available.Width - end - pitch) / pitch);
        var fewest = Ceiling((number + pitch + stop) / pitch);
        if (most >= fewest)
        {
            OnBaseline(Leader(most - fewest + 1, pitch, stop), available.Width - (most * pitch), baseline, canvas, page);
        }

        OnBaseline(_number, available.Width - number, baseline, canvas, page);
        canvas.AddLink(0, 0, available.Width, measurement.Size.Height, _target, Transform.Identity);
        return true;
    }

    public override void Reset()
    {
        _title.Reset();
        _number.Reset();
        _leader?.Reset();
    }

    /// <summary>The pitch, a full stop's advance and the number's width, which don't change from page to page.</summary>
    private (double Pitch, double Stop, double Number) Metrics(PageContext page)
    {
        if (_metrics is not { } metrics)
        {
            var stop = Width(_stop, page);
            metrics = (Math.Max(0.5 * _size, stop), stop, Width(_number, page));
            _metrics = metrics;
        }

        return metrics;
    }

    /// <summary>The space the title wraps in: the width less its indent, the number and the leader's least length.</summary>
    private Size TitleSpace(Size available, double pitch, double number) =>
        new(Math.Max(0, available.Width - _indent - number - (4 * pitch)), available.Height);

    /// <summary>The leader of <paramref name="dots"/> full stops, letter-spaced to the pitch, made again when the count changes.</summary>
    private TextElement Leader(int dots, double pitch, double stop)
    {
        if (_leader is null || _dots != dots)
        {
            var spaced = new TextStyle().LetterSpacing((pitch - stop) / _size).Kerning(false).Ligatures(false);
            _leader = Part("Leader", Text(new string('.', dots), spaced));
            _dots = dots;
        }

        return _leader;
    }

    /// <summary>Draws a one-line Text element with its left edge at <paramref name="x"/> and its baseline at <paramref name="baseline"/>.</summary>
    private static void OnBaseline(TextElement text, double x, double baseline, ICanvas canvas, PageContext page)
    {
        var layout = text.LayoutAt(new Size(double.PositiveInfinity, 0), page);
        var line = layout.Lines[0];
        canvas.PushOffset(x, baseline - line.Top - line.Baseline);
        _ = text.Draw(new Size(layout.Width, layout.Height), canvas, page);
        canvas.PopOffset();
    }

    private static double Width(TextElement text, PageContext page) => text.LayoutAt(new Size(double.PositiveInfinity, 0), page).Width;

    // A value within LayoutTolerance of a whole number counts as that number (P3.8 plan, ruling 7).
    private static int Floor(double value) => (int)Math.Floor(value + LayoutTolerance.Points);

    private static int Ceiling(double value) => (int)Math.Ceiling(value - LayoutTolerance.Points);

    /// <summary>Adopts <paramref name="text"/> in a slot named <paramref name="name"/>, so its path names the part.</summary>
    private TextElement Part(string name, TextElement text)
    {
        _ = Adopt(new Slot(name, text));
        return text;
    }

    private TextElement Text(string text, TextStyle span, int orphans = 2, int widows = 2) =>
        new([new TextRun(TextRunKind.Text, text, span)], _style, _inherited, TextAlignment.Left, _fonts, orphans, widows, _hyphenation, _language);
}
