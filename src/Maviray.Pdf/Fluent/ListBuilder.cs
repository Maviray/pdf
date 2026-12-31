using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>
/// Builds a list: items one below the other, each with a marker at its top left. The settings hold for the whole list,
/// whether they are called before its items or after, and a later call replaces an earlier one.
/// </summary>
public sealed class ListBuilder
{
    private readonly ListNode _node;

    internal ListBuilder(ListNode node) => _node = node;

    /// <summary>
    /// A new item, below the ones before it. It holds any content, and a list inside it is a nested list, which has its
    /// own settings. An item that takes no height, such as one that <c>ShowWhen</c> hides, has no marker, and the next one
    /// gets its number.
    /// </summary>
    public IContainer Item()
    {
        var slot = new ContainerSlot();
        _node.Items.Add(slot);
        return slot;
    }

    /// <summary>Marks every item with <paramref name="marker"/>, at the list's left edge: a bullet, U+2022, unless set.</summary>
    /// <param name="marker">The marker's text, such as an en dash.</param>
    /// <exception cref="ArgumentNullException"><paramref name="marker"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="marker"/> is empty or white space.</exception>
    public ListBuilder Bullet(string marker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(marker);
        _node.Bullet = marker;
        return this;
    }

    /// <summary>
    /// Numbers the items, each number with a full stop after it, in place of the bullets. The full stops line up. An item
    /// whose number would be past 3,999 in Roman numerals or letters, or past <see cref="int.MaxValue"/>, makes generating
    /// the document throw <see cref="LayoutException"/>.
    /// </summary>
    /// <param name="format">How the numbers are written.</param>
    /// <param name="start">The first item's number, 1 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="format"/> isn't a defined value, or
    /// <paramref name="start"/> is less than 1.</exception>
    public ListBuilder Numbered(NumberFormat format = NumberFormat.Decimal, int start = 1)
    {
        if (!Enum.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "The number format isn't a defined value.");
        }

        if (start < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "A list's numbers start at 1 or more.");
        }

        _node.Bullet = null;
        _node.Format = format;
        _node.Start = start;
        return this;
    }

    /// <summary>The space between two items on one page: none unless set.</summary>
    /// <param name="spacing">The spacing in points, zero or more and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite.</exception>
    public ListBuilder Spacing(double spacing) => Spacing(spacing, Unit.Point);

    /// <summary>The space between two items on one page: none unless set.</summary>
    /// <param name="spacing">The spacing, zero or more and finite.</param>
    /// <param name="unit">The spacing's unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    public ListBuilder Spacing(double spacing, Unit unit)
    {
        _node.Spacing = Units.ToPoints(spacing, unit, nameof(spacing));
        return this;
    }

    /// <summary>
    /// The distance from the list's left edge to its items. Unless set, it is the width of the widest marker and half the
    /// markers' font size, and so it is where the widest marker doesn't fit in the one that is set.
    /// </summary>
    /// <param name="indent">The distance in points, zero or more and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="indent"/> is negative or not finite.</exception>
    public ListBuilder Indent(double indent) => Indent(indent, Unit.Point);

    /// <summary>
    /// The distance from the list's left edge to its items. Unless set, it is the width of the widest marker and half the
    /// markers' font size, and so it is where the widest marker doesn't fit in the one that is set.
    /// </summary>
    /// <param name="indent">The distance, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="indent"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    public ListBuilder Indent(double indent, Unit unit)
    {
        _node.Indent = Units.ToPoints(indent, unit, nameof(indent));
        return this;
    }

    /// <summary>The markers' style, over the style where the list stands. The items keep that one.</summary>
    /// <param name="style">Sets values on an empty style and returns it. It is called at once.</param>
    /// <exception cref="ArgumentNullException"><paramref name="style"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="style"/> returned null.</exception>
    public ListBuilder MarkerStyle(Func<TextStyle, TextStyle> style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _node.MarkerStyle = style(new TextStyle()) ?? throw new ArgumentException("The style function returned null.", nameof(style));
        return this;
    }
}
