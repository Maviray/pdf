using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf;

/// <summary>
/// Builds a page set: its size, margins and background, its default text style, its header, content and footer, and the
/// layers under and over its pages. Without any call it is A4, with no margins and no background.
/// </summary>
public sealed class PageBuilder
{
    private double _width = PageSize.A4.Width;
    private double _height = PageSize.A4.Height;
    private double _left;
    private double _top;
    private double _right;
    private double _bottom;
    private Color? _background;
    private TextStyle _defaultStyle = new();
    private NumberingRestart? _restart;
    private ContainerSlot? _header;
    private ContainerSlot? _content;
    private ContainerSlot? _footer;
    private ContainerSlot? _backgroundLayer;
    private ContainerSlot? _foregroundLayer;
    private bool _autoHeight;

    internal PageBuilder()
    {
    }

    /// <summary>The page size.</summary>
    /// <param name="size">The size, such as <see cref="PageSize.A4"/>.</param>
    public PageBuilder Size(PageSize size) => Size(size.Width, size.Height);

    /// <summary>The page size.</summary>
    /// <param name="width">The width, positive and finite.</param>
    /// <param name="height">The height, positive and finite.</param>
    /// <param name="unit">The lengths' unit.</param>
    /// <exception cref="ArgumentOutOfRangeException">A length isn't positive and finite, or <paramref name="unit"/> isn't defined.</exception>
    public PageBuilder Size(double width, double height, Unit unit = Unit.Point)
    {
        _width = Positive(Units.ToPoints(width, unit, nameof(width)), width, nameof(width));
        _height = Positive(Units.ToPoints(height, unit, nameof(height)), height, nameof(height));
        return this;
    }

    /// <summary>The same margin on all four sides.</summary>
    /// <param name="all">The margin in points, zero or more and finite.</param>
    public PageBuilder Margin(double all) => Margin(all, Unit.Point);

    /// <summary>The same margin on all four sides.</summary>
    /// <param name="all">The margin, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    public PageBuilder Margin(double all, Unit unit)
    {
        var points = Units.ToPoints(all, unit, nameof(all));
        (_left, _top, _right, _bottom) = (points, points, points, points);
        return this;
    }

    /// <summary>The left and right margins.</summary>
    /// <param name="horizontal">The margin in points, zero or more and finite.</param>
    public PageBuilder MarginHorizontal(double horizontal) => MarginHorizontal(horizontal, Unit.Point);

    /// <summary>The left and right margins.</summary>
    /// <param name="horizontal">The margin, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    public PageBuilder MarginHorizontal(double horizontal, Unit unit)
    {
        _left = _right = Units.ToPoints(horizontal, unit, nameof(horizontal));
        return this;
    }

    /// <summary>The top and bottom margins.</summary>
    /// <param name="vertical">The margin in points, zero or more and finite.</param>
    public PageBuilder MarginVertical(double vertical) => MarginVertical(vertical, Unit.Point);

    /// <summary>The top and bottom margins.</summary>
    /// <param name="vertical">The margin, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    public PageBuilder MarginVertical(double vertical, Unit unit)
    {
        _top = _bottom = Units.ToPoints(vertical, unit, nameof(vertical));
        return this;
    }

    /// <summary>The left margin.</summary>
    /// <param name="left">The margin in points, zero or more and finite.</param>
    public PageBuilder MarginLeft(double left) => MarginLeft(left, Unit.Point);

    /// <summary>The left margin.</summary>
    /// <param name="left">The margin, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    public PageBuilder MarginLeft(double left, Unit unit)
    {
        _left = Units.ToPoints(left, unit, nameof(left));
        return this;
    }

    /// <summary>The top margin.</summary>
    /// <param name="top">The margin in points, zero or more and finite.</param>
    public PageBuilder MarginTop(double top) => MarginTop(top, Unit.Point);

    /// <summary>The top margin.</summary>
    /// <param name="top">The margin, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    public PageBuilder MarginTop(double top, Unit unit)
    {
        _top = Units.ToPoints(top, unit, nameof(top));
        return this;
    }

    /// <summary>The right margin.</summary>
    /// <param name="right">The margin in points, zero or more and finite.</param>
    public PageBuilder MarginRight(double right) => MarginRight(right, Unit.Point);

    /// <summary>The right margin.</summary>
    /// <param name="right">The margin, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    public PageBuilder MarginRight(double right, Unit unit)
    {
        _right = Units.ToPoints(right, unit, nameof(right));
        return this;
    }

    /// <summary>The bottom margin.</summary>
    /// <param name="bottom">The margin in points, zero or more and finite.</param>
    public PageBuilder MarginBottom(double bottom) => MarginBottom(bottom, Unit.Point);

    /// <summary>The bottom margin.</summary>
    /// <param name="bottom">The margin, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    public PageBuilder MarginBottom(double bottom, Unit unit)
    {
        _bottom = Units.ToPoints(bottom, unit, nameof(bottom));
        return this;
    }

    /// <summary>The colour that fills each page before anything else.</summary>
    /// <param name="color">The colour.</param>
    public PageBuilder Background(Color color)
    {
        _background = color;
        return this;
    }

    /// <summary>
    /// Makes each page as tall as what it holds: its top margin, header, content, footer and bottom margin, at least 3
    /// points, or the maximum where that is lower. The height of the set's size becomes the maximum, A4's without a size.
    /// The content is drawn in the height it measured, so what fills the space it is given ends with it: a
    /// <c>Background</c>, a <c>Border</c> or a <c>Layers</c> element around all of the content ends where the content
    /// does, and <c>AlignBottom</c> or <c>AlignMiddle</c> around all of it leaves it at the top. Content that goes on to the
    /// next page leaves a page as tall as what it holds, whatever makes it go on, and content that takes all the height it
    /// is given makes its page as tall as the maximum. A page layer that doesn't fit a page grows it, to the height the
    /// layer takes on a page of the maximum height. The width stays the size's. PDF/A's limits are checked on the maximum.
    /// </summary>
    public PageBuilder AutoHeight()
    {
        _autoHeight = true;
        return this;
    }

    /// <summary>The text style every text of the page set inherits, over the built-in default.</summary>
    /// <param name="configure">Sets values on an empty style and returns it.</param>
    /// <exception cref="ArgumentException"><paramref name="configure"/> returned null.</exception>
    public PageBuilder DefaultTextStyle(Func<TextStyle, TextStyle> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _defaultStyle = configure(new TextStyle()) ?? throw new ArgumentException("The style function returned null.", nameof(configure));
        return this;
    }

    /// <summary>
    /// Restarts the page numbers at the page set's first page (spec PN-01, PN-04): it is numbered
    /// <paramref name="start"/>, in <paramref name="format"/>, and the pages after it count on from there. The numbering
    /// runs on through the page sets after this one, up to the next that restarts it. A page set that doesn't call it
    /// continues the numbering before it, and a first page set that doesn't is numbered from 1, in
    /// <see cref="NumberFormat.Decimal"/>. Page-number and page-count spans, and <see cref="PageInfo"/>, count within the
    /// run, in its format, and <c>PageNumberOf</c> spans and contents pages show a page's number as its run does. The
    /// file's page labels carry the same numbers, so a viewer's page box shows what the page shows (PN-03). Diagnostics and
    /// element paths keep the page's position in the document. A page whose number would be past 3,999 in Roman numerals
    /// or letters, or past <see cref="int.MaxValue"/>, makes generating the document throw <see cref="LayoutException"/>.
    /// A later call replaces an earlier one.
    /// </summary>
    /// <param name="format">How the numbers are written.</param>
    /// <param name="start">The number of the page set's first page, 1 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> isn't a defined value, or
    /// <paramref name="start"/> is less than 1.</exception>
    public PageBuilder PageNumbers(NumberFormat format, int start = 1)
    {
        if (!Enum.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "The number format isn't a defined value.");
        }

        if (start < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "A page number starts at 1 or more.");
        }

        _restart = new NumberingRestart(format, start);
        return this;
    }

    /// <summary>The header, at the top of the area inside the margins on every page. It must fit in full.</summary>
    /// <exception cref="InvalidOperationException">The header was already asked for.</exception>
    public IContainer Header() => _header = Once(_header, "header");

    /// <summary>The content, which flows across as many pages as it needs, between the header and the footer.</summary>
    /// <exception cref="InvalidOperationException">The content was already asked for.</exception>
    public IContainer Content() => _content = Once(_content, "content");

    /// <summary>The footer, at the bottom of the area inside the margins on every page. It must fit in full.</summary>
    /// <exception cref="InvalidOperationException">The footer was already asked for.</exception>
    public IContainer Footer() => _footer = Once(_footer, "footer");

    /// <summary>
    /// The background layer, over the page's colour and under the header, the content and the footer. It covers the whole
    /// page, from edge to edge, margins included, on every page of the set, and takes no space. It must fit in full on
    /// the page, which with <see cref="AutoHeight"/> grows to hold it. A <c>ShowWhen</c> or a page component inside it
    /// picks its pages, as in a header.
    /// </summary>
    /// <exception cref="InvalidOperationException">The background layer was already asked for.</exception>
    public IContainer Background() => _backgroundLayer = Once(_backgroundLayer, "background layer");

    /// <summary>
    /// The foreground layer, over the header, the content and the footer, such as a watermark. It covers the whole page,
    /// from edge to edge, margins included, on every page of the set, and takes no space. It must fit in full on the
    /// page, which with <see cref="AutoHeight"/> grows to hold it. A <c>ShowWhen</c> or a page component inside it picks
    /// its pages, as in a header.
    /// </summary>
    /// <exception cref="InvalidOperationException">The foreground layer was already asked for.</exception>
    public IContainer Foreground() => _foregroundLayer = Once(_foregroundLayer, "foreground layer");

    internal PageSet Build(FontRegistry fonts, PlacedImages? images = null, SectionNames? sections = null, HyphenationRegistry? hyphenation = null, string? language = null)
    {
        var needs = new LayoutNeeds();
        var context = new BuildContext(_defaultStyle, fonts, images, needs, sections, Hyphenation: hyphenation, Language: language);
        var header = _header?.Build(context);
        var content = _content?.Build(context) ?? new Column([], 0);
        var footer = _footer?.Build(context);

        // The layers are built after the footer, so a set without them builds its elements in the same order as before.
        var backgroundLayer = _backgroundLayer?.Build(context);
        var foregroundLayer = _foregroundLayer?.Build(context);
        return new PageSet(_width, _height, new Margins(_left, _top, _right, _bottom), _background?.ToDevice(), header, content, footer, needs.PageInfo, needs.Places, _restart, backgroundLayer, foregroundLayer, _autoHeight);
    }

    private static ContainerSlot Once(ContainerSlot? slot, string name) => slot is null
        ? new ContainerSlot()
        : throw new InvalidOperationException($"The page set's {name} was already asked for: each slot takes one call.");

    private static double Positive(double points, double value, string paramName) => points > 0
        ? points
        : throw new ArgumentOutOfRangeException(paramName, value, "A page dimension must be positive and finite.");
}
