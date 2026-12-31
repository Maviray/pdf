using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Elements;

/// <summary>
/// The markers of a list (spec LS-01): what each one says, where they stand, and how many were drawn, since an item
/// that takes no height gets none and leaves its number to the next.
/// <list type="bullet">
/// <item><b>The indent,</b> unless set, is the widest marker's width and half the markers' font size. For numbers, the
/// widest is that of all the numbers the list could reach, so it is the same on every page, whatever is hidden. An indent
/// that the widest marker doesn't fit in counts as unset. It is measured once, in the first item that asks.</item>
/// <item><b>Bullets</b> stand at the list's left edge. <b>Numbers</b> end half a font size before the items, or, where
/// the indent leaves less, as far to the left as the widest allows, so their full stops line up.</item>
/// </list>
/// </summary>
internal sealed class ListMarkers
{
    private readonly string? _bullet;
    private readonly NumberFormat _format;
    private readonly int _start;
    private readonly int _count;
    private readonly double? _set;
    private readonly TextStyle _style;
    private readonly TextStyle _inherited;
    private readonly FontRegistry _fonts;
    private (double Indent, double Right, double Height)? _metrics;
    private int _drawn;

    /// <param name="bullet">The marker of every item, or null for numbers.</param>
    /// <param name="format">How numbers are written.</param>
    /// <param name="start">The first number, 1 or more.</param>
    /// <param name="count">How many items the list has.</param>
    /// <param name="indent">The indent in points, or null for the markers' own.</param>
    /// <param name="style">The markers' style, over the inherited one.</param>
    /// <param name="inherited">The style where the list stands.</param>
    /// <param name="fonts">The registry its families are matched in.</param>
    public ListMarkers(string? bullet, NumberFormat format, int start, int count, double? indent, TextStyle style, TextStyle inherited, FontRegistry fonts)
    {
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(inherited);
        ArgumentNullException.ThrowIfNull(fonts);
        _bullet = bullet;
        _format = format;
        _start = start;
        _count = count;
        _set = indent;
        _style = style;
        _inherited = inherited;
        _fonts = fonts;
    }

    /// <summary>The distance in points from the list's left edge to its items' content.</summary>
    public double Indent(ListItem item, PageContext page) => Metrics(item, page).Indent;

    /// <summary>The height in points of the tallest marker, which every item has at least.</summary>
    public double Height(ListItem item, PageContext page) => Metrics(item, page).Height;

    /// <summary>The left edge of a marker of <paramref name="width"/> points.</summary>
    public double Left(double width, ListItem item, PageContext page) => _bullet is null ? Metrics(item, page).Right - width : 0;

    /// <summary>The next marker's text. It is taken as an item draws it, so only drawn items count.</summary>
    /// <exception cref="LayoutException">The number is past the last that its format writes.</exception>
    public string Next(Element item, Size space, PageContext page)
    {
        var number = (long)_start + _drawn;
        if (_bullet is null && number > Last)
        {
            throw LayoutErrors.Error(page, item, FormattableString.Invariant($"it would be number {number}, and {PageLabel.Written(_format)} end at {Last}."), space);
        }

        _drawn++;
        return _bullet ?? Number(number);
    }

    /// <summary>A marker's element, in the markers' style.</summary>
    public TextElement Element(string text) =>
        new([new TextRun(TextRunKind.Text, text, new TextStyle())], _style, _inherited, TextAlignment.Left, _fonts);

    public void Reset() => _drawn = 0;

    private long Last => PageLabel.IsCapped(_format) ? PageLabel.Cap : int.MaxValue;

    private string Number(long number) => new PageLabel((int)number, _format) + ".";

    private (double Indent, double Right, double Height) Metrics(ListItem item, PageContext page)
    {
        if (_metrics is not { } metrics)
        {
            // Every number on a line of its own, laid out as one text, whose width is the widest one's. There is none where
            // the list starts past the last number, which its first item then reports.
            var last = Math.Min(Last, (long)_start + _count - 1);
            var numbers = Enumerable.Range(0, (int)Math.Max(0, last - _start + 1)).Select(i => Number((long)_start + i));
            var layout = item.Marker(_bullet ?? string.Join('\n', numbers)).LayoutAt(new Size(double.PositiveInfinity, 0), page);
            var gap = ResolvedTextStyle.Resolve(new TextStyle(), _style, _inherited).Size / 2;
            var indent = _set is { } set && LayoutTolerance.Fits(layout.Width, set) ? set : layout.Width + gap;
            metrics = (indent, Math.Max(layout.Width, indent - gap), _bullet is null ? layout.Lines.Select(line => line.Height).DefaultIfEmpty().Max() : layout.Height);
            _metrics = metrics;
        }

        return metrics;
    }
}
