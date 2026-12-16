using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Text;

namespace Maviray.Pdf;

/// <summary>
/// Builds a wrap: items left to right, as words are placed in a line, that go on in the next line where one doesn't fit
/// the rest of a line. The spacings are 0, and the lines stand left with their items at the top, unless set.
/// </summary>
public sealed class WrapBuilder
{
    private readonly WrapNode _node;

    internal WrapBuilder(WrapNode node) => _node = node;

    /// <summary>The space between two items in a line, and between two lines, at once.</summary>
    /// <param name="spacing">The spacing in points, zero or more and finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite.</exception>
    public WrapBuilder Spacing(double spacing) => Spacing(spacing, Unit.Point);

    /// <summary>The space between two items in a line, and between two lines, at once.</summary>
    /// <param name="spacing">The spacing, zero or more and finite.</param>
    /// <param name="unit">The spacing's unit.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    public WrapBuilder Spacing(double spacing, Unit unit)
    {
        var points = Units.ToPoints(spacing, unit, nameof(spacing));
        _node.Horizontal = points;
        _node.Vertical = points;
        return this;
    }

    /// <summary>
    /// The space between two items in a line. An item with no width, such as an empty one or one a <c>ShowWhen</c>
    /// hides, takes none.
    /// </summary>
    /// <param name="spacing">The spacing in points, zero or more and finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite.</exception>
    public WrapBuilder HorizontalSpacing(double spacing) => HorizontalSpacing(spacing, Unit.Point);

    /// <summary>
    /// The space between two items in a line. An item with no width, such as an empty one or one a <c>ShowWhen</c>
    /// hides, takes none.
    /// </summary>
    /// <param name="spacing">The spacing, zero or more and finite.</param>
    /// <param name="unit">The spacing's unit.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    public WrapBuilder HorizontalSpacing(double spacing, Unit unit)
    {
        _node.Horizontal = Units.ToPoints(spacing, unit, nameof(spacing));
        return this;
    }

    /// <summary>
    /// The space between two lines on one page. A line at the top of a page has none above it, and a line with no
    /// height, such as one of hidden items, takes none.
    /// </summary>
    /// <param name="spacing">The spacing in points, zero or more and finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite.</exception>
    public WrapBuilder VerticalSpacing(double spacing) => VerticalSpacing(spacing, Unit.Point);

    /// <summary>
    /// The space between two lines on one page. A line at the top of a page has none above it, and a line with no
    /// height, such as one of hidden items, takes none.
    /// </summary>
    /// <param name="spacing">The spacing, zero or more and finite.</param>
    /// <param name="unit">The spacing's unit.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    public WrapBuilder VerticalSpacing(double spacing, Unit unit)
    {
        _node.Vertical = Units.ToPoints(spacing, unit, nameof(spacing));
        return this;
    }

    /// <summary>Each line stands at the left of the wrap's width. This is the default.</summary>
    /// <returns>This builder.</returns>
    public WrapBuilder AlignLeft() => Align(TextAlignment.Left);

    /// <summary>Each line stands in the middle of the wrap's width.</summary>
    /// <returns>This builder.</returns>
    public WrapBuilder AlignCenter() => Align(TextAlignment.Center);

    /// <summary>Each line stands at the right of the wrap's width.</summary>
    /// <returns>This builder.</returns>
    public WrapBuilder AlignRight() => Align(TextAlignment.Right);

    /// <summary>
    /// Each line's spare width is spread evenly between its items that take width, except on the wrap's last line, and
    /// on a line with fewer than two such items, which stand at the left. The last line of a page that the wrap goes on
    /// from is spread as any other.
    /// </summary>
    /// <returns>This builder.</returns>
    public WrapBuilder Justify() => Align(TextAlignment.Justify);

    /// <summary>Each item stands at the top of its line, which is as tall as its tallest item. This is the default.</summary>
    /// <returns>This builder.</returns>
    public WrapBuilder AlignTop() => AlignItems(VerticalAlignment.Top);

    /// <summary>Each item stands in the middle of its line's height, which is its tallest item's.</summary>
    /// <returns>This builder.</returns>
    public WrapBuilder AlignMiddle() => AlignItems(VerticalAlignment.Middle);

    /// <summary>Each item stands at the bottom of its line, which is as tall as its tallest item.</summary>
    /// <returns>This builder.</returns>
    public WrapBuilder AlignBottom() => AlignItems(VerticalAlignment.Bottom);

    /// <summary>A new item, after the ones before it.</summary>
    /// <returns>The item's container.</returns>
    public IContainer Item()
    {
        var slot = new ContainerSlot();
        _node.Items.Add(slot);
        return slot;
    }

    private WrapBuilder Align(TextAlignment alignment)
    {
        _node.Alignment = alignment;
        return this;
    }

    private WrapBuilder AlignItems(VerticalAlignment alignment)
    {
        _node.ItemAlignment = alignment;
        return this;
    }
}
