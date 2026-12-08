using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>
/// The settings of a contents page (spec TC-01): how many heading levels it lists, the indent per level, the space between
/// entries, and each level's text style. Each call checks its arguments at once and returns the builder.
/// </summary>
public sealed class TableOfContentsBuilder
{
    private const int MaxLevel = 6;

    private readonly TextStyle[] _styles = [.. Enumerable.Range(0, MaxLevel).Select(_ => new TextStyle())];
    private int _levels = 3;
    private double _indent = 12;
    private double _spacing;

    internal TableOfContentsBuilder()
    {
    }

    /// <summary>
    /// Lists the headings of levels 1 to <paramref name="count"/>: 3 unless set. Deeper headings make bookmarks, but no
    /// entry.
    /// </summary>
    /// <param name="count">The deepest level listed, from 1 to 6.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is outside 1 to 6.</exception>
    public TableOfContentsBuilder Levels(int count)
    {
        if (count is < 1 or > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "A contents lists 1 to 6 levels.");
        }

        _levels = count;
        return this;
    }

    /// <summary>How far each level's titles stand in from the level above: 12 pt unless set. Level 1 isn't indented.</summary>
    /// <param name="indent">The indent per level in points, zero or more and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="indent"/> is negative or not finite.</exception>
    public TableOfContentsBuilder Indent(double indent) => Indent(indent, Unit.Point);

    /// <summary>How far each level's titles stand in from the level above: 12 pt unless set. Level 1 isn't indented.</summary>
    /// <param name="indent">The indent per level, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="indent"/> is negative or not finite, or
    /// <paramref name="unit"/> isn't a defined value.</exception>
    public TableOfContentsBuilder Indent(double indent, Unit unit)
    {
        _indent = Units.ToPoints(indent, unit, nameof(indent));
        return this;
    }

    /// <summary>The space between two entries on one page: none unless set.</summary>
    /// <param name="spacing">The space in points, zero or more and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite.</exception>
    public TableOfContentsBuilder Spacing(double spacing) => Spacing(spacing, Unit.Point);

    /// <summary>The space between two entries on one page: none unless set.</summary>
    /// <param name="spacing">The space, zero or more and finite.</param>
    /// <param name="unit">Its unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite, or
    /// <paramref name="unit"/> isn't a defined value.</exception>
    public TableOfContentsBuilder Spacing(double spacing, Unit unit)
    {
        _spacing = Units.ToPoints(spacing, unit, nameof(spacing));
        return this;
    }

    /// <summary>
    /// The text style of a level's entries, over the style where the contents stands: their titles, leaders and page
    /// numbers. A later call for the same level replaces it.
    /// </summary>
    /// <param name="level">The heading level, from 1 to 6.</param>
    /// <param name="style">Sets values on an empty style and returns it. It is called at once.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is outside 1 to 6.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="style"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="style"/> returned null.</exception>
    public TableOfContentsBuilder Level(int level, Func<TextStyle, TextStyle> style)
    {
        if (level is < 1 or > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "A heading's level is 1 to 6.");
        }

        ArgumentNullException.ThrowIfNull(style);
        _styles[level - 1] = style(new TextStyle()) ?? throw new ArgumentException("The style function returned null.", nameof(style));
        return this;
    }

    internal TableOfContentsNode Build() => new(_levels, _indent, _spacing, [.. _styles]);
}
