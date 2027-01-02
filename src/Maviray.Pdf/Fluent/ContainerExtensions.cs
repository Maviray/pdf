using System.Globalization;
using System.Runtime.CompilerServices;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf;

/// <summary>
/// The calls that fill an <see cref="IContainer"/>. A wrapping call, such as a padding or an alignment, returns the
/// container of its child; a call that ends the chain, such as a column or a line, returns nothing. Each container
/// takes one call. Lengths are in points unless an overload takes a <see cref="Unit"/>.
/// </summary>
public static class ContainerExtensions
{
    /// <summary>Items one below the other.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="compose">Adds the items.</param>
    public static void Column(this IContainer container, Action<ColumnBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var node = new ColumnNode();
        ContainerSlot.Of(container).Set(node);
        compose(new ColumnBuilder(node));
    }

    /// <summary>
    /// A list: items one below the other, each with a bullet, a number or a letter at its top left. An item holds any
    /// content, and a list inside an item is a nested list. A list breaks across pages between its items, and inside them
    /// as their content does; an item's marker is on the page where the item starts.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="compose">Adds the items, and sets the markers, the spacing and the indent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="compose"/> is null.</exception>
    public static void List(this IContainer container, Action<ListBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var node = new ListNode();
        ContainerSlot.Of(container).Set(node);
        compose(new ListBuilder(node));
    }

    /// <summary>
    /// Content stacked in layers, such as a watermark over the text or a background under it. The main layer decides the
    /// size of the stack and how it splits across pages, and every other layer is laid out in the same space on each page
    /// the main layer draws a part of.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For a watermark at the same place on every page, put <c>Layers</c> directly in the page's content slot. There the
    /// other layers get the whole content area on every page, the last included. Inside another container, such as a
    /// column's item, they get only the space of the main layer's part on each page.
    /// </para>
    /// <para>
    /// The content area is the page less the header and the footer drawn on that page. So a watermark stays put only while
    /// they keep their heights from page to page. An item that a page condition shows on some pages only changes them:
    /// give it a fixed height. A watermark hung from the top of its layer with a padding, rather than centred, moves only
    /// with the header.
    /// </para>
    /// </remarks>
    /// <param name="container">The container to fill.</param>
    /// <param name="layers">Adds the layers, the first at the bottom, with exactly one <see cref="LayersBuilder.Main"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="layers"/> is null.</exception>
    /// <exception cref="ArgumentException">The callback made no main layer, or more than one.</exception>
    public static void Layers(this IContainer container, Action<LayersBuilder> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        var node = new LayersNode();
        ContainerSlot.Of(container).Set(node);
        layers(new LayersBuilder(node));
        if (node.MainCount != 1)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"Layers needs exactly one Main layer, and the callback made {node.MainCount}."),
                nameof(layers));
        }
    }

    /// <summary>Items side by side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="compose">Adds the items.</param>
    public static void Row(this IContainer container, Action<RowBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var node = new RowNode();
        ContainerSlot.Of(container).Set(node);
        compose(new RowBuilder(node));
    }

    /// <summary>
    /// Items left to right, as words are placed in a line (spec FL-02), such as tags or badges. An item that doesn't fit
    /// the rest of a line starts the next one, and a line holds at least one item.
    /// <list type="bullet">
    /// <item>The spacings between two items in a line and between two lines are 0 unless set. An item with no width, such
    /// as an empty one or one a <c>ShowWhen</c> hides, takes no spacing, and neither does a line with no height.</item>
    /// <item>An item is measured as an element in a line of text is: at its own width, or at the wrap's width where that
    /// is less, and with an unbounded height. It is set whole, so one that doesn't fit in full, such as one wider than the
    /// wrap or one holding a page break, throws <see cref="LayoutException"/>, naming its path.</item>
    /// <item>A line stands at the left of the wrap's width, in its middle, at its right, or spread with
    /// <see cref="WrapBuilder.Justify"/>, which leaves the wrap's last line at the left. Each item stands at the top,
    /// middle or bottom of its line, which is as tall as its tallest item.</item>
    /// <item>A line that doesn't fit the rest of the page moves to the next page whole, with no spacing above it there. A
    /// line too tall for an empty page throws <see cref="LayoutException"/>.</item>
    /// <item>The wrap is as wide as its space. In a space of unbounded width, such as a <c>Row</c>'s <c>Auto</c> item,
    /// its items stand on one line, and it is as wide as that line.</item>
    /// </list>
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="compose">Adds the items and sets the spacings and alignments.</param>
    /// <exception cref="ArgumentNullException"><paramref name="compose"/> is null.</exception>
    public static void Wrap(this IContainer container, Action<WrapBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var node = new WrapNode();
        ContainerSlot.Of(container).Set(node);
        compose(new WrapBuilder(node));
    }

    /// <summary>
    /// A table: columns of fixed and flexible widths, then the header rows, the footer rows and the cells, each in
    /// reading order. On every page the table is on, the header rows head its rows and the footer rows follow them
    /// directly. A row that doesn't fit below the rows before it moves to the next page whole, with the rows a row span
    /// holds it to. The first row on a page splits instead, unless a row span holds it to others: rows held together that
    /// are taller than a page fail.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="compose">Sets the columns, then adds the header, the footer and the cells.</param>
    /// <exception cref="InvalidOperationException"><paramref name="compose"/> doesn't set the columns.</exception>
    public static void Table(this IContainer container, Action<TableBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var node = new TableNode();
        ContainerSlot.Of(container).Set(node);
        compose(new TableBuilder(node));
        if (node.Columns is null)
        {
            throw new InvalidOperationException("A table needs its columns: call Columns in the Table callback.");
        }
    }

    /// <summary>Space on all four sides.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="all">The padding in points.</param>
    public static IContainer Padding(this IContainer container, double all) => Padding(container, all, Unit.Point);

    /// <summary>Space on all four sides.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="all">The padding.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer Padding(this IContainer container, double all, Unit unit)
    {
        var points = Units.ToPoints(all, unit, nameof(all));
        return Pad(container, points, points, points, points);
    }

    /// <summary>Space on the left and right.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="horizontal">The padding in points.</param>
    public static IContainer PaddingHorizontal(this IContainer container, double horizontal) => PaddingHorizontal(container, horizontal, Unit.Point);

    /// <summary>Space on the left and right.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="horizontal">The padding.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer PaddingHorizontal(this IContainer container, double horizontal, Unit unit)
    {
        var points = Units.ToPoints(horizontal, unit, nameof(horizontal));
        return Pad(container, points, 0, points, 0);
    }

    /// <summary>Space at the top and bottom.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="vertical">The padding in points.</param>
    public static IContainer PaddingVertical(this IContainer container, double vertical) => PaddingVertical(container, vertical, Unit.Point);

    /// <summary>Space at the top and bottom.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="vertical">The padding.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer PaddingVertical(this IContainer container, double vertical, Unit unit)
    {
        var points = Units.ToPoints(vertical, unit, nameof(vertical));
        return Pad(container, 0, points, 0, points);
    }

    /// <summary>Space on the left.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="left">The padding in points.</param>
    public static IContainer PaddingLeft(this IContainer container, double left) => PaddingLeft(container, left, Unit.Point);

    /// <summary>Space on the left.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="left">The padding.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer PaddingLeft(this IContainer container, double left, Unit unit) => Pad(container, Units.ToPoints(left, unit, nameof(left)), 0, 0, 0);

    /// <summary>Space at the top.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="top">The padding in points.</param>
    public static IContainer PaddingTop(this IContainer container, double top) => PaddingTop(container, top, Unit.Point);

    /// <summary>Space at the top.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="top">The padding.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer PaddingTop(this IContainer container, double top, Unit unit) => Pad(container, 0, Units.ToPoints(top, unit, nameof(top)), 0, 0);

    /// <summary>Space on the right.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="right">The padding in points.</param>
    public static IContainer PaddingRight(this IContainer container, double right) => PaddingRight(container, right, Unit.Point);

    /// <summary>Space on the right.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="right">The padding.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer PaddingRight(this IContainer container, double right, Unit unit) => Pad(container, 0, 0, Units.ToPoints(right, unit, nameof(right)), 0);

    /// <summary>Space at the bottom.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="bottom">The padding in points.</param>
    public static IContainer PaddingBottom(this IContainer container, double bottom) => PaddingBottom(container, bottom, Unit.Point);

    /// <summary>Space at the bottom.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="bottom">The padding.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer PaddingBottom(this IContainer container, double bottom, Unit unit) => Pad(container, 0, 0, 0, Units.ToPoints(bottom, unit, nameof(bottom)));

    /// <summary>Places the content at the left of the space it is drawn in.</summary>
    /// <param name="container">The container to fill.</param>
    public static IContainer AlignLeft(this IContainer container) => Align(container, HorizontalAlignment.Left, null);

    /// <summary>Centres the content across the space it is drawn in.</summary>
    /// <param name="container">The container to fill.</param>
    public static IContainer AlignCenter(this IContainer container) => Align(container, HorizontalAlignment.Center, null);

    /// <summary>Places the content at the right of the space it is drawn in.</summary>
    /// <param name="container">The container to fill.</param>
    public static IContainer AlignRight(this IContainer container) => Align(container, HorizontalAlignment.Right, null);

    /// <summary>Places the content at the top of the space it is drawn in.</summary>
    /// <param name="container">The container to fill.</param>
    public static IContainer AlignTop(this IContainer container) => Align(container, null, VerticalAlignment.Top);

    /// <summary>Centres the content down the space it is drawn in. A part split across pages stays at the top.</summary>
    /// <param name="container">The container to fill.</param>
    public static IContainer AlignMiddle(this IContainer container) => Align(container, null, VerticalAlignment.Middle);

    /// <summary>Places the content at the bottom of the space it is drawn in. A part split across pages stays at the top.</summary>
    /// <param name="container">The container to fill.</param>
    public static IContainer AlignBottom(this IContainer container) => Align(container, null, VerticalAlignment.Bottom);

    /// <summary>Exactly this width. With less space it doesn't fit.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width in points.</param>
    public static IContainer Width(this IContainer container, double width) => Width(container, width, Unit.Point);

    /// <summary>Exactly this width. With less space it doesn't fit.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer Width(this IContainer container, double width, Unit unit)
    {
        var points = Units.ToPoints(width, unit, nameof(width));
        return Limit(container, "Width", points, points, 0, double.PositiveInfinity);
    }

    /// <summary>At least this width. With less space it doesn't fit.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width in points.</param>
    public static IContainer MinWidth(this IContainer container, double width) => MinWidth(container, width, Unit.Point);

    /// <summary>At least this width. With less space it doesn't fit.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer MinWidth(this IContainer container, double width, Unit unit) =>
        Limit(container, "MinWidth", Units.ToPoints(width, unit, nameof(width)), double.PositiveInfinity, 0, double.PositiveInfinity);

    /// <summary>At most this width.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width in points.</param>
    public static IContainer MaxWidth(this IContainer container, double width) => MaxWidth(container, width, Unit.Point);

    /// <summary>At most this width.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer MaxWidth(this IContainer container, double width, Unit unit) =>
        Limit(container, "MaxWidth", 0, Units.ToPoints(width, unit, nameof(width)), 0, double.PositiveInfinity);

    /// <summary>Exactly this height on each page.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height in points.</param>
    public static IContainer Height(this IContainer container, double height) => Height(container, height, Unit.Point);

    /// <summary>Exactly this height on each page.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer Height(this IContainer container, double height, Unit unit)
    {
        var points = Units.ToPoints(height, unit, nameof(height));
        return Limit(container, "Height", 0, double.PositiveInfinity, points, points);
    }

    /// <summary>At least this height on each page; with less left on the page, it goes to the next one.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height in points.</param>
    public static IContainer MinHeight(this IContainer container, double height) => MinHeight(container, height, Unit.Point);

    /// <summary>At least this height on each page; with less left on the page, it goes to the next one.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer MinHeight(this IContainer container, double height, Unit unit) =>
        Limit(container, "MinHeight", 0, double.PositiveInfinity, Units.ToPoints(height, unit, nameof(height)), double.PositiveInfinity);

    /// <summary>At most this height on each page.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height in points.</param>
    public static IContainer MaxHeight(this IContainer container, double height) => MaxHeight(container, height, Unit.Point);

    /// <summary>At most this height on each page.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height.</param>
    /// <param name="unit">Its unit.</param>
    public static IContainer MaxHeight(this IContainer container, double height, Unit unit) =>
        Limit(container, "MaxHeight", 0, double.PositiveInfinity, 0, Units.ToPoints(height, unit, nameof(height)));

    /// <summary>A colour behind the content, on every page part.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="color">The colour.</param>
    /// <param name="stretch">Whether it fills the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer Background(this IContainer container, Color color, bool stretch = true) => Wrap(container, new BackgroundNode(color, stretch)).Slot;

    /// <summary>A border on all four sides, which takes space as in CSS.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width in points.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it frames the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer Border(this IContainer container, double width, Color color, bool stretch = true) => Border(container, width, Unit.Point, color, stretch);

    /// <summary>A border on all four sides, which takes space as in CSS.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width.</param>
    /// <param name="unit">Its unit.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it frames the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer Border(this IContainer container, double width, Unit unit, Color color, bool stretch = true)
    {
        var points = Units.ToPoints(width, unit, nameof(width));
        return Wrap(container, new BorderNode(points, points, points, points, color, stretch)).Slot;
    }

    /// <summary>A border on the left side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width in points.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it runs the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer BorderLeft(this IContainer container, double width, Color color, bool stretch = true) => BorderLeft(container, width, Unit.Point, color, stretch);

    /// <summary>A border on the left side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width.</param>
    /// <param name="unit">Its unit.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it runs the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer BorderLeft(this IContainer container, double width, Unit unit, Color color, bool stretch = true) =>
        Wrap(container, new BorderNode(Units.ToPoints(width, unit, nameof(width)), 0, 0, 0, color, stretch)).Slot;

    /// <summary>A border on the top side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width in points.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether the box is the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer BorderTop(this IContainer container, double width, Color color, bool stretch = true) => BorderTop(container, width, Unit.Point, color, stretch);

    /// <summary>A border on the top side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width.</param>
    /// <param name="unit">Its unit.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether the box is the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer BorderTop(this IContainer container, double width, Unit unit, Color color, bool stretch = true) =>
        Wrap(container, new BorderNode(0, Units.ToPoints(width, unit, nameof(width)), 0, 0, color, stretch)).Slot;

    /// <summary>A border on the right side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width in points.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it runs the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer BorderRight(this IContainer container, double width, Color color, bool stretch = true) => BorderRight(container, width, Unit.Point, color, stretch);

    /// <summary>A border on the right side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width.</param>
    /// <param name="unit">Its unit.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it runs the height it is drawn at, such as a row's, or only the content's.</param>
    public static IContainer BorderRight(this IContainer container, double width, Unit unit, Color color, bool stretch = true) =>
        Wrap(container, new BorderNode(0, 0, Units.ToPoints(width, unit, nameof(width)), 0, color, stretch)).Slot;

    /// <summary>A border on the bottom side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width in points.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it sits at the foot of the height it is drawn at, such as a row's, or under the content.</param>
    public static IContainer BorderBottom(this IContainer container, double width, Color color, bool stretch = true) => BorderBottom(container, width, Unit.Point, color, stretch);

    /// <summary>A border on the bottom side.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The border's width.</param>
    /// <param name="unit">Its unit.</param>
    /// <param name="color">Its colour.</param>
    /// <param name="stretch">Whether it sits at the foot of the height it is drawn at, such as a row's, or under the content.</param>
    public static IContainer BorderBottom(this IContainer container, double width, Unit unit, Color color, bool stretch = true) =>
        Wrap(container, new BorderNode(0, 0, 0, Units.ToPoints(width, unit, nameof(width)), color, stretch)).Slot;

    /// <summary>
    /// Rounds the corners of the borders and backgrounds directly inside by <paramref name="radius"/> points, and of a
    /// shadow directly around (spec DC-01). The content inside them is clipped to the rounded box, and without a border or
    /// background, to its own box, rounded. A radius larger than the box is made smaller in proportion. A radius of 0
    /// changes nothing. A <c>Shadow</c> goes outside it, as in <c>Shadow(...).CornerRadius(8).Background(...)</c>: inside,
    /// the clip hides the shadow.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="radius">The radius in points: zero or more, and at most 3.4028235E+38.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative, not finite, or larger than
    /// 3.4028235E+38.</exception>
    public static IContainer CornerRadius(this IContainer container, double radius) => CornerRadius(container, radius, Unit.Point);

    /// <summary>
    /// Rounds the corners of the borders and backgrounds directly inside by <paramref name="radius"/>, and of a shadow
    /// directly around (spec DC-01). The content inside them is clipped to the rounded box, and without a border or
    /// background, to its own box, rounded. A radius larger than the box is made smaller in proportion. A radius of 0
    /// changes nothing. A <c>Shadow</c> goes outside it, as in <c>Shadow(...).CornerRadius(8).Background(...)</c>: inside,
    /// the clip hides the shadow.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="radius">The radius: zero or more, and in points at most 3.4028235E+38.</param>
    /// <param name="unit">Its unit.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative, not finite, or larger in points
    /// than 3.4028235E+38, or <paramref name="unit"/> isn't defined.</exception>
    public static IContainer CornerRadius(this IContainer container, double radius, Unit unit) =>
        Wrap(container, new CornerRadiusNode(Units.LengthToPoints(radius, unit, nameof(radius)))).Slot;

    /// <summary>
    /// Casts a shadow of <paramref name="color"/> under the content: its box, rounded as a <c>CornerRadius</c> directly
    /// inside rounds it, moved right by <paramref name="offsetX"/> and down by <paramref name="offsetY"/>, and grown by
    /// <paramref name="spread"/> on every side (spec DC-02). <paramref name="blur"/> is CSS's: the edge is blurred with a
    /// standard deviation of half of it, and 0 gives a sharp edge. The shadow takes no space, and may reach past the box.
    /// When a <c>Border</c> or <c>Background</c> directly inside, or inside that <c>CornerRadius</c>, doesn't stretch, the
    /// shadow is only as tall as it. Call it outside <c>CornerRadius</c>, as in
    /// <c>Shadow(...).CornerRadius(8).Background(...)</c>: inside, the rounded clip hides it.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="color">The shadow's colour.</param>
    /// <param name="blur">The blur in points: zero or more, and at most 14,400, the largest page side PDF/A allows.</param>
    /// <param name="offsetX">How far right the shadow is moved, in points. A negative offset moves it left.</param>
    /// <param name="offsetY">How far down the shadow is moved, in points. A negative offset moves it up.</param>
    /// <param name="spread">How far the shadow grows on every side, in points: at most 14,400 either way. A negative
    /// spread shrinks it.</param>
    /// <param name="opacity">The shadow's opacity, from 0 to 1.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="blur"/> is negative, not finite, or larger than
    /// 14,400; the spread isn't finite, or is larger than 14,400 either way; an offset isn't finite, or is larger than
    /// 3.4028235E+38 either way; or <paramref name="opacity"/> isn't from 0 to 1.</exception>
    [OverloadResolutionPriority(1)]
    public static IContainer Shadow(this IContainer container, Color color, double blur, double offsetX = 0, double offsetY = 0, double spread = 0, double opacity = 1) =>
        Shadow(container, color, blur, Unit.Point, offsetX, offsetY, spread, opacity);

    /// <summary>
    /// Casts a shadow of <paramref name="color"/> under the content: its box, rounded as a <c>CornerRadius</c> directly
    /// inside rounds it, moved right by <paramref name="offsetX"/> and down by <paramref name="offsetY"/>, and grown by
    /// <paramref name="spread"/> on every side (spec DC-02). <paramref name="blur"/> is CSS's: the edge is blurred with a
    /// standard deviation of half of it, and 0 gives a sharp edge. The shadow takes no space, and may reach past the box.
    /// When a <c>Border</c> or <c>Background</c> directly inside, or inside that <c>CornerRadius</c>, doesn't stretch, the
    /// shadow is only as tall as it. Call it outside <c>CornerRadius</c>, as in
    /// <c>Shadow(...).CornerRadius(8).Background(...)</c>: inside, the rounded clip hides it.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="color">The shadow's colour.</param>
    /// <param name="blur">The blur: zero or more, and in points at most 14,400, the largest page side PDF/A allows.</param>
    /// <param name="unit">The unit of the blur, the offsets and the spread.</param>
    /// <param name="offsetX">How far right the shadow is moved. A negative offset moves it left.</param>
    /// <param name="offsetY">How far down the shadow is moved. A negative offset moves it up.</param>
    /// <param name="spread">How far the shadow grows on every side: in points, at most 14,400 either way. A negative
    /// spread shrinks it.</param>
    /// <param name="opacity">The shadow's opacity, from 0 to 1.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="blur"/> is negative, not finite, or larger in points
    /// than 14,400; the spread isn't finite, or is larger in points than 14,400 either way; an offset isn't finite, or is
    /// larger in points than 3.4028235E+38 either way; <paramref name="opacity"/> isn't from 0 to 1; or
    /// <paramref name="unit"/> isn't defined.</exception>
    public static IContainer Shadow(this IContainer container, Color color, double blur, Unit unit, double offsetX = 0, double offsetY = 0, double spread = 0, double opacity = 1)
    {
        var points = Units.ShadowLengthToPoints(blur, unit, nameof(blur), signed: false);
        var right = Units.OffsetToPoints(offsetX, unit, nameof(offsetX));
        var down = Units.OffsetToPoints(offsetY, unit, nameof(offsetY));
        var grown = Units.ShadowLengthToPoints(spread, unit, nameof(spread), signed: true);
        if (!(opacity >= 0 && opacity <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(opacity), opacity, "An opacity runs from 0 to 1.");
        }

        return Wrap(container, new ShadowNode(color, points, right, down, grown, opacity)).Slot;
    }

    /// <summary>
    /// An image, read now: each save draws it as it was read here. A JPEG's compressed data goes into the PDF as it is,
    /// without the file's metadata, such as a photo's location, and turned as its Exif orientation says. A PNG's goes in
    /// as it is where PDF can read it, and is decoded where it can't, keeping its transparency. A file drawn many times
    /// is embedded once. A colour profile the file carries goes into the PDF with it, once however many images carry
    /// it; one that can't be used is left out, with a <see cref="DiagnosticKind.ColorProfileIgnored"/> diagnostic.
    /// <see cref="SettingsBuilder.DownsampleImages"/> scales an image down that has more pixels than its draws need.
    /// </summary>
    /// <remarks>
    /// The <c>Maviray.Pdf.Images</c> package adds WebP, GIF, BMP and TIFF files: call its <c>ImageFormats.Register()</c>
    /// once, when the application starts. A lossy WebP is written as a JPEG of quality 90, and so is a TIFF whose JPEG data
    /// can't go into the PDF as it is. The others are written without loss. Their transparency is kept. Of a TIFF with several
    /// pages the first is drawn, with an <see cref="DiagnosticKind.ImagePagesLeftOut"/> diagnostic, and the package's
    /// <c>Tiff</c> draws any of them.
    /// </remarks>
    /// <param name="container">The container to fill.</param>
    /// <param name="data">The image file.</param>
    /// <param name="fit">How it fills its space: <see cref="ImageFit.Width"/> unless set. <see cref="ImageFit.Contain"/>
    /// and <see cref="ImageFit.Stretch"/> take the height they are given, which in a column is what is left of the page,
    /// so give them a height with <see cref="Height(IContainer, double)"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fit"/> isn't one of the three.</exception>
    /// <exception cref="NotSupportedException">The file isn't one the library reads: a JPEG or PNG that PDF can hold, or a
    /// WebP, GIF, BMP or TIFF with the <c>Maviray.Pdf.Images</c> package registered. A lossless, hierarchical,
    /// arithmetic-coded or 12-bit JPEG is refused, and so are a BMP that holds JPEG or PNG data, the kinds of TIFF that
    /// <c>ImageFormats.Register()</c> lists, and a PNG, WebP, GIF, BMP or TIFF that takes more than 256 MiB decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static void Image(this IContainer container, byte[] data, ImageFit fit = ImageFit.Width)
    {
        var slot = ContainerSlot.Of(container);
        ArgumentNullException.ThrowIfNull(data);
        CheckFit(fit);
        slot.Set(new ImageNode(RasterImage.Read(data), fit));
    }

    /// <summary>
    /// An image, read now: each save draws it as it was read here. A JPEG's compressed data goes into the PDF as it is,
    /// without the file's metadata, such as a photo's location, and turned as its Exif orientation says. A PNG's goes in
    /// as it is where PDF can read it, and is decoded where it can't, keeping its transparency. A file drawn many times
    /// is embedded once. A colour profile the file carries goes into the PDF with it, once however many images carry
    /// it; one that can't be used is left out, with a <see cref="DiagnosticKind.ColorProfileIgnored"/> diagnostic.
    /// <see cref="SettingsBuilder.DownsampleImages"/> scales an image down that has more pixels than its draws need.
    /// </summary>
    /// <remarks>
    /// The <c>Maviray.Pdf.Images</c> package adds WebP, GIF, BMP and TIFF files: call its <c>ImageFormats.Register()</c>
    /// once, when the application starts. A lossy WebP is written as a JPEG of quality 90, and so is a TIFF whose JPEG data
    /// can't go into the PDF as it is. The others are written without loss. Their transparency is kept. Of a TIFF with several
    /// pages the first is drawn, with an <see cref="DiagnosticKind.ImagePagesLeftOut"/> diagnostic, and the package's
    /// <c>Tiff</c> draws any of them.
    /// </remarks>
    /// <param name="container">The container to fill.</param>
    /// <param name="path">The image file's path.</param>
    /// <param name="fit">How it fills its space: <see cref="ImageFit.Width"/> unless set. <see cref="ImageFit.Contain"/>
    /// and <see cref="ImageFit.Stretch"/> take the height they are given, which in a column is what is left of the page,
    /// so give them a height with <see cref="Height(IContainer, double)"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fit"/> isn't one of the three.</exception>
    /// <exception cref="NotSupportedException">The file isn't one the library reads: a JPEG or PNG that PDF can hold, or a
    /// WebP, GIF, BMP or TIFF with the <c>Maviray.Pdf.Images</c> package registered. A lossless, hierarchical,
    /// arithmetic-coded or 12-bit JPEG is refused, and so are a BMP that holds JPEG or PNG data, the kinds of TIFF that
    /// <c>ImageFormats.Register()</c> lists, and a PNG, WebP, GIF, BMP or TIFF that takes more than 256 MiB decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    /// <exception cref="IOException">The file can't be read, for example because it doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public static void Image(this IContainer container, string path, ImageFit fit = ImageFit.Width)
    {
        var slot = ContainerSlot.Of(container);
        ArgumentNullException.ThrowIfNull(path);
        CheckFit(fit);
        slot.Set(new ImageNode(RasterImage.Read(File.ReadAllBytes(path)), fit));
    }

    /// <summary>
    /// A canvas of a fixed size, in points, drawn by <paramref name="draw"/>: lines, rectangles with rounded corners,
    /// ellipses, arcs and paths, filled and stroked, with dashes, caps, joins, opacity and clipping. Coordinates run from its
    /// top-left corner, with y growing downward, and everything is clipped to its box. The callback runs once, here, and
    /// every save draws what it recorded. The canvas never splits: like an image, it moves to the next page whole when it
    /// doesn't fit, and a canvas that can never fit throws <see cref="LayoutException"/> with its path.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width in points, positive and finite.</param>
    /// <param name="height">The height in points, positive and finite.</param>
    /// <param name="draw">Draws on the canvas, at this call.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or <paramref name="height"/> isn't positive and finite.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="draw"/> is null.</exception>
    /// <exception cref="ArgumentException">A shape is neither filled nor stroked.</exception>
    public static void Canvas(this IContainer container, double width, double height, Action<CanvasBuilder> draw) =>
        Canvas(container, width, height, Unit.Point, draw);

    /// <summary>
    /// A canvas of a fixed size in <paramref name="unit"/>, drawn by <paramref name="draw"/> in the same unit: its
    /// coordinates, sizes, stroke widths and dash lengths. Otherwise as
    /// <see cref="Canvas(IContainer, double, double, Action{CanvasBuilder})"/>.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="width">The width in <paramref name="unit"/>, positive and finite.</param>
    /// <param name="height">The height in <paramref name="unit"/>, positive and finite.</param>
    /// <param name="unit">The canvas's unit.</param>
    /// <param name="draw">Draws on the canvas, at this call.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or <paramref name="height"/> isn't positive and
    /// finite, or <paramref name="unit"/> isn't a defined value.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="draw"/> is null.</exception>
    /// <exception cref="ArgumentException">A shape is neither filled nor stroked.</exception>
    public static void Canvas(this IContainer container, double width, double height, Unit unit, Action<CanvasBuilder> draw)
    {
        var slot = ContainerSlot.Of(container);
        var scale = Units.ToPoints(1, unit, nameof(unit));
        if (!(double.IsFinite(width) && width > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "A canvas's width must be positive and finite.");
        }

        if (!(double.IsFinite(height) && height > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "A canvas's height must be positive and finite.");
        }

        ArgumentNullException.ThrowIfNull(draw);
        var canvas = new CanvasBuilder(width, height, scale);
        draw(canvas);
        slot.Set(new CanvasNode(canvas.Finish()));
    }

    /// <summary>A horizontal rule across the width it is drawn at.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="thickness">The rule's thickness in points.</param>
    /// <param name="color">Its colour.</param>
    public static void HorizontalLine(this IContainer container, double thickness, Color color) => HorizontalLine(container, thickness, Unit.Point, color);

    /// <summary>A horizontal rule across the width it is drawn at.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="thickness">The rule's thickness.</param>
    /// <param name="unit">Its unit.</param>
    /// <param name="color">Its colour.</param>
    public static void HorizontalLine(this IContainer container, double thickness, Unit unit, Color color) =>
        ContainerSlot.Of(container).Set(new LineNode(false, Units.ToPoints(thickness, unit, nameof(thickness)), color));

    /// <summary>A vertical rule down the height it is drawn at, which in a row is the row's height.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="thickness">The rule's thickness in points.</param>
    /// <param name="color">Its colour.</param>
    public static void VerticalLine(this IContainer container, double thickness, Color color) => VerticalLine(container, thickness, Unit.Point, color);

    /// <summary>A vertical rule down the height it is drawn at, which in a row is the row's height.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="thickness">The rule's thickness.</param>
    /// <param name="unit">Its unit.</param>
    /// <param name="color">Its colour.</param>
    public static void VerticalLine(this IContainer container, double thickness, Unit unit, Color color) =>
        ContainerSlot.Of(container).Set(new LineNode(true, Units.ToPoints(thickness, unit, nameof(thickness)), color));

    /// <summary>A paragraph of one span of text, styled through the builder it returns.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="text">The text; a line feed starts a new line.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static TextSpanBuilder Text(this IContainer container, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Wrap(container, new TextNode()).Add(TextRunKind.Text, text);
    }

    /// <summary>A paragraph of spans: text, the page number and the page count.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="compose">Adds the spans and sets the alignment.</param>
    public static void Text(this IContainer container, Action<TextBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        compose(new TextBuilder(Wrap(container, new TextNode())));
    }

    /// <summary>
    /// A contents page (spec TC-01), with the default settings: an entry for each heading of the document down to level
    /// 3, as <see cref="TableOfContents(IContainer, Action{TableOfContentsBuilder})"/> lists them.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    public static void TableOfContents(this IContainer container) => TableOfContents(container, _ => { });

    /// <summary>
    /// A contents page (spec TC-01): an entry for each heading of the document down to its depth, in the order the
    /// headings are first drawn, including those drawn before it. Each entry is the heading's title, indented by its
    /// level, a dot leader, and the number of the heading's page, as that page's numbering shows it, flush with the right
    /// edge; a long title wraps, and the leader and the number follow its last line. The dots are set at a fixed pitch
    /// from the right edge, so those of entries in the same style line up. Each entry is a link to its heading, and is
    /// never split across pages: the contents splits between entries. The entries are text in the style where the
    /// contents stands, with each level's style on top, and raise diagnostics as text does. A document with a contents
    /// page runs layout passes to find its headings; with none, the contents takes no space and draws nothing.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="configure">Sets the depth, the indent, the spacing and the levels' styles, at this call.</param>
    /// <exception cref="ArgumentNullException"><paramref name="configure"/> is null.</exception>
    public static void TableOfContents(this IContainer container, Action<TableOfContentsBuilder> configure)
    {
        var slot = ContainerSlot.Of(container);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new TableOfContentsBuilder();
        configure(builder);
        slot.Set(builder.Build());
    }

    /// <summary>Ends the page here; what follows starts on the next page.</summary>
    /// <param name="container">The container to fill.</param>
    public static void PageBreak(this IContainer container) => ContainerSlot.Of(container).Set(new PageBreakNode());

    /// <summary>
    /// Keeps the content together: when it doesn't fit in the rest of the page, it moves to the next page whole. Content
    /// that no page can hold splits anyway, and raises the diagnostic <see cref="DiagnosticKind.KeepTogetherBroken"/>.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer KeepTogether(this IContainer container) => Wrap(container, new KeepTogetherNode()).Slot;

    /// <summary>
    /// Starts the content on the next page unless at least this height is left on this one, or the whole content fits in
    /// less. When no page has that height, it starts anyway, and raises the diagnostic
    /// <see cref="DiagnosticKind.KeepTogetherBroken"/>.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height in points.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer RequireSpace(this IContainer container, double height) => RequireSpace(container, height, Unit.Point);

    /// <summary>
    /// Starts the content on the next page unless at least this height is left on this one, or the whole content fits in
    /// less. When no page has that height, it starts anyway, and raises the diagnostic
    /// <see cref="DiagnosticKind.KeepTogetherBroken"/>.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="height">The height.</param>
    /// <param name="unit">Its unit.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer RequireSpace(this IContainer container, double height, Unit unit) =>
        Wrap(container, new RequireSpaceNode(Units.ToPoints(height, unit, nameof(height)))).Slot;

    /// <summary>
    /// Marks the content as a heading (spec BK-01): its place, the top of what it first draws, becomes a bookmark with
    /// <paramref name="title"/>, nested under the nearest heading before it of a lower level. Every bookmark is open, and a
    /// document with one opens with the viewer's bookmarks panel showing. A contents page, from
    /// <see cref="TableOfContents(IContainer, Action{TableOfContentsBuilder})"/>, lists the heading down to its depth, with
    /// <paramref name="title"/> and the number of the heading's page. A heading drawn again, in a header, a footer, a
    /// table's repeated rows, a layer or a page component, counts once, where it is first drawn; one never drawn has no
    /// bookmark and no entry. Chained with <see cref="Section"/>, in either order, its bookmark and its entry point at the
    /// section. A heading adds no name to element paths.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="title">The bookmark's title, which needn't be the visible text. A line break in it becomes a
    /// space.</param>
    /// <param name="level">The level, from 1 for the top to 6.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="title"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="title"/> is empty or only white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is outside 1 to 6.</exception>
    public static IContainer Heading(this IContainer container, string title, int level = 1)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A heading's title can't be empty or only white space.", nameof(title));
        }

        if (level is < 1 or > 6)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "A heading's level is 1 to 6.");
        }

        // P3.7 plan, ruling 1: each line break, CR LF as one, becomes a space.
        var oneLine = title.ReplaceLineEndings(" ");
        return Wrap(container, new HeadingNode(oneLine, level)).Slot;
    }

    /// <summary>
    /// Makes the content a link to the section named <paramref name="name"/> (spec LK-02): on each page the content is
    /// drawn on, its area there jumps to the section's place. A link has no border and doesn't change how the content
    /// draws. Saving the document throws <see cref="LayoutException"/> when the link is drawn and no section of the name
    /// is. A link adds no name to element paths.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="name">The section's name, by <see cref="Section"/>'s rule.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> breaks the rule for a section's name.</exception>
    public static IContainer Link(this IContainer container, string name)
    {
        SectionName.Check(name, nameof(name));
        return Wrap(container, new LinkNode(new SectionTarget(name))).Slot;
    }

    /// <summary>
    /// Makes the content a link to the web address <paramref name="url"/> (spec LK-02): on each page the content is drawn
    /// on, its area there opens the address. A link has no border and doesn't change how the content draws. The address
    /// is written in ASCII: a host's non-ASCII letters in Punycode, and the rest percent-encoded. A link adds no name to
    /// element paths.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="url">An absolute address with the scheme <c>http</c>, <c>https</c>, <c>mailto</c> or <c>tel</c>.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> isn't absolute, or has another scheme.</exception>
    public static IContainer Hyperlink(this IContainer container, string url)
    {
        var address = LinkAddress.Parse(url, nameof(url));
        return Wrap(container, new LinkNode(new AddressTarget(address))).Slot;
    }

    /// <summary>
    /// Names the place of the content (spec LK-01): the top of its first drawn part, on the page where it is drawn. A link
    /// to <paramref name="name"/>, from a container or a span, jumps there, and so does a URL such as
    /// <c>report.pdf#nameddest=terms</c> in a viewer that opens named destinations. A span from
    /// <see cref="TextBuilder.PageNumberOf"/> shows the number of its page. Content drawn again, in a header, a footer, a
    /// table's repeated rows, a layer or a page component, is the same place, where it is first drawn. A section that is
    /// never drawn has no place. A section adds no name to element paths.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="name">The section's name: 1 to 127 characters, each an ASCII letter, a digit, <c>-</c>, <c>_</c> or
    /// <c>.</c>, compared ordinally. A document uses each name once. A second section of the name makes saving the
    /// document throw <see cref="ArgumentException"/>, or <see cref="LayoutException"/> when either is in a page
    /// component, whose content is built while the document is laid out.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> breaks the rule above.</exception>
    public static IContainer Section(this IContainer container, string name)
    {
        SectionName.Check(name, nameof(name));
        return Wrap(container, new SectionNode(name)).Slot;
    }

    /// <summary>
    /// Shows the content only on the pages <paramref name="condition"/> picks (spec CO-05). In a header, a footer, or a
    /// table's header and footer rows, it is asked on every page. In the flow of the content, it is asked where the
    /// content would start: false there, the content is left out; true, it runs to its end, across pages, whatever the
    /// condition would say later. The condition keeps no state, because it may be asked several times for one page while
    /// the page count and the last page settle.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="condition">Whether the content shows on a page.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> is null.</exception>
    public static IContainer ShowWhen(this IContainer container, Func<PageInfo, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return Wrap(container, new ShowWhenNode(condition)).Slot;
    }

    /// <summary>
    /// Adds <paramref name="amount"/> to <paramref name="key"/>'s tally on the page where the content is drawn in full: on
    /// the page of its last part, if it splits (spec CO-06). A page component or a page condition reads a page's tally, and
    /// the tally of the pages before it, from <see cref="PageInfo"/>, as a running subtotal does. Keys compare ordinally,
    /// and amounts add up exactly. A condition around the tally, or inside it through containers that hold one child, such
    /// as a padding, a border or a link, hides its amount with its content. A condition inside a container of several
    /// children, such as a Column, or inside a page component, which builds its content for each page, hides only the
    /// content. A tally adds no name to element paths.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="key">The tally's key: not empty or blank.</param>
    /// <param name="amount">The amount.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="key"/> is empty or blank.</exception>
    public static IContainer Tally(this IContainer container, string key, decimal amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return Wrap(container, new TallyNode(key, amount)).Slot;
    }

    /// <summary>
    /// Turns the content clockwise by <paramref name="degrees"/> about the centre of the space it is drawn in (spec TR-02).
    /// Its layout is the content's, so it may draw over its neighbours. Links, sections and headings inside follow it.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="degrees">The angle, clockwise. A negative angle turns counter-clockwise.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="degrees"/> isn't finite.</exception>
    public static IContainer Rotate(this IContainer container, double degrees)
    {
        if (!double.IsFinite(degrees))
        {
            throw new ArgumentOutOfRangeException(nameof(degrees), degrees, "The angle must be finite.");
        }

        return Wrap(container, new DrawnTransformNode(child => DrawnTransform.Rotate(degrees, child))).Slot;
    }

    /// <summary>
    /// Moves the content right by <paramref name="x"/> and down by <paramref name="y"/> points when it is drawn (spec
    /// TR-02). Its layout is the content's.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="x">The move to the right in points. A negative one moves left.</param>
    /// <param name="y">The move down in points. A negative one moves up.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="x"/> or <paramref name="y"/> isn't finite, or is
    /// larger than 3.4028235E+38, the largest number a PDF holds.</exception>
    public static IContainer Translate(this IContainer container, double x, double y) => Translate(container, x, y, Unit.Point);

    /// <summary>
    /// Moves the content right by <paramref name="x"/> and down by <paramref name="y"/> when it is drawn (spec TR-02). Its
    /// layout is the content's.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="x">The move to the right. A negative one moves left.</param>
    /// <param name="y">The move down. A negative one moves up.</param>
    /// <param name="unit">Their unit.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="x"/> or <paramref name="y"/> isn't finite, or is
    /// larger in points than 3.4028235E+38, the largest number a PDF holds, or <paramref name="unit"/> isn't
    /// defined.</exception>
    public static IContainer Translate(this IContainer container, double x, double y, Unit unit)
    {
        var right = Units.OffsetToPoints(x, unit, nameof(x));
        var down = Units.OffsetToPoints(y, unit, nameof(y));
        return Wrap(container, new DrawnTransformNode(child => DrawnTransform.Translate(right, down, child))).Slot;
    }

    /// <summary>
    /// Turns the content a quarter counter-clockwise, so its text reads upward (spec TR-03). It is laid out turned: the
    /// content gets the height as its width, and the width as its height. So in a Column item, which is as wide as the
    /// column, a background or border inside the turn stretches to the column's width. It doesn't split, so content that
    /// doesn't fit in full moves to the next page. So does content that needs more width than the height left on the page.
    /// A word that needs more is cut, as in any narrow box, and a <c>MinHeight</c> around the turn moves it on instead.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer TurnLeft(this IContainer container) => Wrap(container, new QuarterTurnNode(left: true)).Slot;

    /// <summary>
    /// Turns the content a quarter clockwise, so its text reads downward (spec TR-03). It is laid out turned: the content
    /// gets the height as its width, and the width as its height. So in a Column item, which is as wide as the column, a
    /// background or border inside the turn stretches to the column's width. It doesn't split, so content that doesn't fit
    /// in full moves to the next page. So does content that needs more width than the height left on the page. A word that
    /// needs more is cut, as in any narrow box, and a <c>MinHeight</c> around the turn moves it on instead.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer TurnRight(this IContainer container) => Wrap(container, new QuarterTurnNode(left: false)).Slot;

    /// <summary>
    /// Draws the content <paramref name="factor"/> times as large (spec TR-04). The content is laid out in the space
    /// divided by the factor, and still splits across pages.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="factor">The factor, across and down: from 0.0001 to 10,000. Below 1 it shrinks the content.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="factor"/> isn't from 0.0001 to 10,000.</exception>
    public static IContainer Scale(this IContainer container, double factor)
    {
        CheckFactor(factor, nameof(factor));
        return Wrap(container, new ScaleNode(factor, factor)).Slot;
    }

    /// <summary>
    /// Draws the content <paramref name="x"/> times as wide and <paramref name="y"/> times as tall (spec TR-04). The
    /// content is laid out in the space divided by the factors, and still splits across pages.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="x">The factor across: from 0.0001 to 10,000.</param>
    /// <param name="y">The factor down: from 0.0001 to 10,000.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="x"/> or <paramref name="y"/> isn't from 0.0001 to
    /// 10,000.</exception>
    public static IContainer Scale(this IContainer container, double x, double y)
    {
        CheckFactor(x, nameof(x));
        CheckFactor(y, nameof(y));
        return Wrap(container, new ScaleNode(x, y)).Slot;
    }

    /// <summary>
    /// Draws the content at the largest scale, at most 1, at which it fits in full in the space it is given (spec TR-05).
    /// Near a page's foot it is drawn small, so give it a box of a known size. Content that fits at no scale moves to the
    /// next page.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer ShrinkToFit(this IContainer container) => Wrap(container, new ShrinkToFitNode()).Slot;

    /// <summary>
    /// Gives the content a box <paramref name="ratio"/> times as wide as it is tall (spec TR-06): the width of the space,
    /// or in an unbounded width, such as a Row's auto item, the height. A box taller than the space moves to the next
    /// page.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="ratio">The width over the height: from 0.0001 to 10,000.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="ratio"/> isn't from 0.0001 to 10,000.</exception>
    public static IContainer AspectRatio(this IContainer container, double ratio)
    {
        if (!InBounds(ratio))
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "The ratio must be from 0.0001 to 10,000.");
        }

        return Wrap(container, new AspectRatioNode(ratio)).Slot;
    }

    /// <summary>
    /// Lays the content out in <paramref name="count"/> columns side by side, <paramref name="gap"/> points apart, as a
    /// newspaper does (spec FL-01). The columns share the width the gaps leave. The content fills the first
    /// column from the top, then the second, and so on, and what doesn't fit the last column goes on in the first column
    /// of the next page. Each column is a page to the content: a <c>PageBreak</c> ends a column, and a
    /// <c>KeepTogether</c> that doesn't fit moves to the next one, where it splits if it is taller than a column. The
    /// columns are as tall as the tallest of them, and aren't balanced, so a short text stays in the first.
    /// <para>
    /// Columns need a bounded width, which a <c>Row</c>'s <c>Auto</c> item, an element in a line of text and an item of
    /// a <c>Wrap</c> don't give. On a page with <c>AutoHeight</c>, content that fits in the maximum stays in the first
    /// column, so columns belong on pages of a fixed height. To measure a page's columns, the content is laid out again
    /// from its start, so the time they take grows with the pages they fill.
    /// </para>
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="count">The number of columns, one or more.</param>
    /// <param name="gap">The space between two columns in points.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is below 1, or <paramref name="gap"/> is
    /// negative or not finite.</exception>
    public static IContainer Columns(this IContainer container, int count, double gap = 0) => Columns(container, count, gap, Unit.Point);

    /// <summary>
    /// Lays the content out in <paramref name="count"/> columns side by side, <paramref name="gap"/> apart, as a
    /// newspaper does (spec FL-01). See <see cref="Columns(IContainer, int, double)"/>.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="count">The number of columns, one or more.</param>
    /// <param name="gap">The space between two columns.</param>
    /// <param name="unit">Its unit.</param>
    /// <returns>The container of the content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is below 1, or <paramref name="gap"/> is
    /// negative or not finite.</exception>
    public static IContainer Columns(this IContainer container, int count, double gap, Unit unit)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "There must be one column or more.");
        }

        return Wrap(container, new ColumnsNode(count, Units.ToPoints(gap, unit, nameof(gap)))).Slot;
    }

    /// <summary>Mirrors the content left to right in the space it is drawn in (spec TR-04). Its layout is the content's.</summary>
    /// <param name="container">The container to fill.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer FlipHorizontal(this IContainer container) =>
        Wrap(container, new DrawnTransformNode(DrawnTransform.FlipHorizontal)).Slot;

    /// <summary>Mirrors the content top to bottom in the space it is drawn in (spec TR-04). Its layout is the content's.</summary>
    /// <param name="container">The container to fill.</param>
    /// <returns>The container of the content.</returns>
    public static IContainer FlipVertical(this IContainer container) =>
        Wrap(container, new DrawnTransformNode(DrawnTransform.FlipVertical)).Slot;

    /// <summary>
    /// Composes a reusable block here, at the call, as if its content had been written in its place (spec CO-02).
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="component">The block.</param>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is null.</exception>
    public static void Component(this IContainer container, IComponent component)
    {
        _ = ContainerSlot.Of(container);
        ArgumentNullException.ThrowIfNull(component);
        component.Compose(container);
    }

    /// <summary>
    /// Places a block that is composed again for every page it stands on (spec CO-03). In the flow of the content, it is
    /// kept on one page: if it doesn't fit, it moves to the next page whole.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="component">The block.</param>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is null.</exception>
    public static void Component(this IContainer container, IPageComponent component)
    {
        var slot = ContainerSlot.Of(container);
        ArgumentNullException.ThrowIfNull(component);
        slot.Set(new PageComponentNode(component));
    }

    /// <summary>The text style everything inside inherits, over the one inherited from outside.</summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="configure">Sets values on an empty style and returns it.</param>
    /// <exception cref="ArgumentException"><paramref name="configure"/> returned null.</exception>
    public static IContainer DefaultTextStyle(this IContainer container, Func<TextStyle, TextStyle> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var slot = ContainerSlot.Of(container);
        var style = configure(new TextStyle()) ?? throw new ArgumentException("The style function returned null.", nameof(configure));
        var node = new DefaultStyleNode(style);
        slot.Set(node);
        return node.Slot;
    }

    /// <summary>Checks the fit of an <c>Image</c> call, or of a <c>Tiff</c> call of the <c>Maviray.Pdf.Images</c> package.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fit"/> isn't one of the three.</exception>
    internal static void CheckFit(ImageFit fit)
    {
        if (!Enum.IsDefined(fit))
        {
            throw new ArgumentOutOfRangeException(nameof(fit), fit, "The fit is Width, Contain or Stretch.");
        }
    }

    private static void CheckFactor(double factor, string paramName)
    {
        if (!InBounds(factor))
        {
            throw new ArgumentOutOfRangeException(paramName, factor, "A scale factor must be from 0.0001 to 10,000.");
        }
    }

    // A factor or ratio from 0.0001, the least the content's four decimals write, to 10,000: past these, matrices and
    // sizes have no use and no short form (P3.18 review, minors 2 to 4). NaN is in neither.
    private static bool InBounds(double value) => value is >= 0.0001 and <= 10_000;

    private static ContainerSlot Pad(IContainer container, double left, double top, double right, double bottom) =>
        Wrap(container, new PaddingNode(left, top, right, bottom)).Slot;

    private static ContainerSlot Align(IContainer container, HorizontalAlignment? horizontal, VerticalAlignment? vertical) =>
        Wrap(container, new AlignNode(horizontal, vertical)).Slot;

    private static ContainerSlot Limit(IContainer container, string name, double minWidth, double maxWidth, double minHeight, double maxHeight) =>
        Wrap(container, new SizeLimitNode(name, minWidth, maxWidth, minHeight, maxHeight)).Slot;

    private static T Wrap<T>(IContainer container, T node)
        where T : Node
    {
        ContainerSlot.Of(container).Set(node);
        return node;
    }
}
