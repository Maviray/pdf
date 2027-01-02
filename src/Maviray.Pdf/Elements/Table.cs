using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A table (spec TB-01 to TB-06): columns of fixed and flexible widths, and three grids of cells in reading order: its
/// header rows, its body rows and its footer rows. Each cell takes the first free place after the one before it in its
/// grid, spanning columns and rows (TB-03).
/// <list type="bullet">
/// <item>The widths are resolved as a Row's are, without spacing (TB-02). Fixed columns wider than the space throw.</item>
/// <item>At an infinite width, each flexible column needs the width of its widest cell that spans only it, in any grid,
/// measured at an infinite width and a height no page has, and the table reports the narrowest width at which every
/// one gets it. Every cell counts, wherever the table is on its page (P2.6 review).</item>
/// <item>Rows follow one another without spacing, each as tall as its tallest cell that starts and ends in it. A cell
/// that spans rows grows the last of them by what it needs more (TB-04).</item>
/// <item>On every page, its header rows and its footer rows must each fit fully, and never split. Between them, from its
/// cursor, at a band, bands follow while each fits fully. A band that doesn't fit moves to the next page whole, and
/// the table is <see cref="Fit.Partial"/>. The first band on a page splits inside instead if it is one row, and its
/// cells continue on the next page as a Row's items do. When it can place nothing, or is several rows, the table is
/// <see cref="Fit.None"/>, and says why (TB-05; P2.7 plan, rulings 1 to 3).</item>
/// <item>It draws its header rows, its rows, then its footer rows directly below them, and resets the header and footer
/// after each draw, so they draw whole on every page (P2.7 plan, ruling 6).</item>
/// <item>After its first draw it keeps the width it was drawn at, and reports it at an infinite width, so its columns
/// stay where they were on later pages (P2.6 plan, ruling 3).</item>
/// <item>A table without cells is <see cref="Fit.Full"/>, with no size, whatever its columns.</item>
/// </list>
/// </summary>
internal sealed class Table : Element
{
    /// <summary>
    /// The height cells are measured at for their widths, and rows that never split for what they need: more than any
    /// page has. At the height left on a page, a cell that doesn't fit there wouldn't count, and a Row draws its Auto
    /// items at a smaller height than it measures them at, so the widths would depend on where the table is (P2.6
    /// review).
    /// </summary>
    private const double NeedsHeight = 1e9;

    private readonly TableColumns _columns;
    private readonly TableSection? _header;
    private readonly TableGrid _body;
    private readonly TableSection? _footer;
    private int _cursor;
    private double? _drawnWidth;

    /// <param name="columns">The columns, from left to right.</param>
    /// <param name="header">The header rows' cells, in reading order. Without any, the table has no header.</param>
    /// <param name="cells">The body rows' cells, in reading order.</param>
    /// <param name="footer">The footer rows' cells, in reading order. Without any, the table has no footer.</param>
    public Table(IEnumerable<TableColumn> columns, IEnumerable<TableCell> header, IEnumerable<TableCell> cells, IEnumerable<TableCell> footer)
        : base("Table")
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(footer);
        _columns = new TableColumns(columns);
        _header = Section("Header", [.. header]);
        _body = new TableGrid(_columns, [.. cells], Adopt<TableRow>);
        _footer = Section("Footer", [.. footer]);
    }

    public override bool ShowsPageCount =>
        (_header?.ShowsPageCount ?? false) || _body.ShowsPageCount || (_footer?.ShowsPageCount ?? false);

    /// <summary>The header and footer, as the errors name them: <c>header and footer</c>, <c>header</c> or <c>footer</c>.</summary>
    private string Sections => _header is null ? "footer" : _footer is null ? "header" : "header and footer";

    public override Measurement Measure(Size available, PageContext page) => Run(Space(available, page), page, null, out _);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        _ = Run(Space(available, page), page, canvas, out var advanced);
        return advanced || _cursor == _body.Bands.Count;
    }

    public override void Reset()
    {
        _cursor = 0;
        _drawnWidth = null;
        _header?.Reset();
        _body.Reset();
        _footer?.Reset();
    }

    private Size Space(Size available, PageContext page) =>
        OwnHeights.Space(this, available, page, static (table, space, on) => table.Run(space, on, null, out _));

    /// <summary>
    /// The one loop that both measures and, with a <paramref name="canvas"/>, draws, so the two add up the same heights
    /// in the same order, as Column's does. Drawing moves the cursor past the bands that finished.
    /// </summary>
    /// <exception cref="LayoutException">The fixed columns need more than the width.</exception>
    private Measurement Run(Size available, PageContext page, ICanvas? canvas, out bool advanced)
    {
        advanced = false;
        if (_header is null && _body.Rows.Count == 0 && _footer is null)
        {
            // It takes no space, so its columns can't be too wide, and it fits wherever an Auto item puts it.
            advanced = true;
            return Measurement.Full(default, this);
        }

        var width = double.IsPositiveInfinity(available.Width)
            ? _drawnWidth ?? _columns.NeededWidth(Needs(page))
            : available.Width;
        if (!LayoutTolerance.Fits(_columns.FixedWidth, width))
        {
            throw LayoutErrors.TooNarrow(
                page,
                this,
                $"its fixed columns need {LayoutErrors.Length(_columns.FixedWidth)}, and the space is {LayoutErrors.Length(width)}.",
                available);
        }

        if (MeasureSections(width, available, page, out var headerHeight, out var footerHeight) is { } sectionsDontFit)
        {
            return sectionsDontFit;
        }

        if (canvas is not null)
        {
            DrawSection(_header, canvas, page, 0, new Size(width, headerHeight));
        }

        var widths = _columns.Widths(width);
        var total = widths.Sum();
        var room = Math.Max(0, available.Height - headerHeight - footerHeight);
        var heights = new double[_body.Rows.Count];
        var bands = _body.Bands;
        var height = 0.0;
        var i = _cursor;
        Measurement result;
        while (true)
        {
            if (i == bands.Count)
            {
                result = Measurement.Full(new Size(total, headerHeight + height + footerHeight), this);
                break;
            }

            var band = bands[i];
            var space = new Size(width, Math.Max(0, room - height));
            var single = band.First == band.Last;
            var measurement = single ? _body.Rows[band.First].Measure(space, page) : _body.Measure(band, widths, space, page, heights);
            if (measurement.Fit != Fit.Full && i > _cursor)
            {
                // A band that doesn't fit after others moves to the next page whole.
                result = Measurement.Partial(new Size(total, headerHeight + height + footerHeight), this, available);
                break;
            }

            if (!single && measurement.Fit != Fit.Full)
            {
                // Rows that a row span holds together never split.
                result = Unsplit(band, widths, width, available, headerHeight + footerHeight, page, measurement);
                break;
            }

            if (measurement.Fit == Fit.None)
            {
                result = NoRoom(band, width, available, headerHeight + footerHeight, page, measurement);
                break;
            }

            if (canvas is not null)
            {
                canvas.PushOffset(0, headerHeight + height);
                advanced |= single
                    ? _body.Rows[band.First].Draw(new Size(width, measurement.Size.Height), canvas, page)
                    : _body.Draw(band, widths, heights, canvas, page);
                canvas.PopOffset();
            }

            height += measurement.Size.Height;
            if (measurement.Fit == Fit.Partial)
            {
                // The first row on the page splits inside, and continues on the next.
                result = measurement.WithSize(new Size(total, headerHeight + height + footerHeight));
                break;
            }

            i++;
        }

        if (canvas is not null)
        {
            if (result.Fit != Fit.None)
            {
                DrawSection(_footer, canvas, page, headerHeight + height, new Size(width, footerHeight));
            }

            _drawnWidth ??= width;
            if (i > _cursor)
            {
                _cursor = i;
                advanced = true;
            }
        }

        return result;
    }

    /// <summary>
    /// Measures the header at the table's height, and the footer in what the header leaves, and gives their heights.
    /// When either isn't <see cref="Fit.Full"/>, the table is <see cref="Fit.None"/>, and each is measured again at a
    /// height no page has, to say why (P2.7 plan, ruling 2): a cell that can never fit there gives its measurement at the
    /// table's height, a split there gives an error that names it, and otherwise the error says what both need.
    /// </summary>
    /// <returns>Null when both fit, and otherwise the table's measurement.</returns>
    private Measurement? MeasureSections(double width, Size available, PageContext page, out double headerHeight, out double footerHeight)
    {
        var header = _header?.Measure(new Size(width, available.Height), page);
        headerHeight = header is { Fit: Fit.Full } fullHeader ? fullHeader.Size.Height : 0;
        var footer = _footer?.Measure(new Size(width, Math.Max(0, available.Height - headerHeight)), page);
        footerHeight = footer is { Fit: Fit.Full } fullFooter ? fullFooter.Size.Height : 0;
        if (header is not { Fit: Fit.Partial or Fit.None } && footer is not { Fit: Fit.Partial or Fit.None })
        {
            return null;
        }

        var need = 0.0;
        foreach (var (section, real) in new[] { (_header, header), (_footer, footer) })
        {
            if (section is null)
            {
                continue;
            }

            var tall = section.Measure(new Size(width, NeedsHeight), page);
            if (tall.Fit == Fit.None)
            {
                return real is { Fit: Fit.None } none ? none : tall;
            }

            if (tall.Fit == Fit.Partial)
            {
                var kind = section == _header ? "header" : "footer";
                return Measurement.None(tall.Source, available, reason: $"it splits, and a table's {kind} rows never split.");
            }

            need += tall.Size.Height;
        }

        return Measurement.None(
            (_header ?? _footer)!,
            available,
            reason: $"the {Sections} rows need {LayoutErrors.Length(need)}, and the space is {LayoutErrors.Length(available.Height)}.");
    }

    /// <summary>
    /// The table's measurement when the first band on the page, rows that a row span holds together, doesn't fit below
    /// the header and above the footer: <see cref="Fit.None"/>, because they never split. They are measured again at a
    /// height no page has, to say why (P2.7 plan, ruling 2). When they would fit in the table's full height, the header
    /// and footer are why, and the error names them, as for a single row (ruling 3; P2.7 review).
    /// </summary>
    private Measurement Unsplit(TableBand band, double[] widths, double width, Size available, double sections, PageContext page, Measurement real)
    {
        var tall = _body.Measure(band, widths, new Size(width, NeedsHeight), page, new double[_body.Rows.Count]);
        var rows = $"rows {band.First + 1} to {band.Last + 1} are held together by a row span";
        var room = Math.Max(0, available.Height - sections);
        if (tall.Fit == Fit.None)
        {
            return real.Fit == Fit.None ? real : tall;
        }

        if (tall.Fit == Fit.Partial)
        {
            return Measurement.None(tall.Source, available, reason: $"it splits, and {rows}.");
        }

        var need = LayoutErrors.Length(tall.Size.Height);
        return (_header is not null || _footer is not null) && LayoutTolerance.Fits(tall.Size.Height, available.Height)
            ? Measurement.None(
                (_header ?? _footer)!,
                available,
                reason: $"the {Sections} rows need {LayoutErrors.Length(sections)} of the {LayoutErrors.Length(available.Height)}, "
                    + $"and {rows} and need {need} in the {LayoutErrors.Length(room)} left.")
            : Measurement.None(
                _body.Rows[band.First],
                new Size(width, room),
                reason: $"{rows} and need {need}, and the space is {LayoutErrors.Length(room)}.");
    }

    /// <summary>
    /// The table's measurement when the first row on the page can't place anything below the header and above the
    /// footer: an error naming them when the row places something at the table's full height, and otherwise the row's
    /// own, because they aren't why (P2.7 plan, ruling 3). A row's own is also passed up when what can't fit is a
    /// <c>KeepTogether</c> or <c>RequireSpace</c> the page doesn't relax yet, so the paging loop can relax it there
    /// (TB-12; P2.10 review).
    /// </summary>
    private Measurement NoRoom(TableBand band, double width, Size available, double sections, PageContext page, Measurement real)
    {
        var row = _body.Rows[band.First];
        if ((_header is null && _footer is null)
            || (real.Source.KeepsTogether && !page.Relaxes(real.Source))
            || row.Measure(new Size(width, available.Height), page).Fit == Fit.None)
        {
            return real;
        }

        return Measurement.None(
            (_header ?? _footer)!,
            available,
            reason: $"the {Sections} rows need {LayoutErrors.Length(sections)} of the {LayoutErrors.Length(available.Height)}, "
                + $"and row {band.First + 1} can't place anything in the {LayoutErrors.Length(Math.Max(0, available.Height - sections))} left.");
    }

    /// <summary>Each column's need at an infinite width: the width of its widest cell there, at <see cref="NeedsHeight"/>.</summary>
    private double[] Needs(PageContext page)
    {
        var needs = new double[_columns.Count];
        _header?.AddNeeds(needs, NeedsHeight, page);
        _body.AddNeeds(needs, NeedsHeight, page);
        _footer?.AddNeeds(needs, NeedsHeight, page);
        return needs;
    }

    /// <summary>Draws a header or footer at <paramref name="y"/>, then resets it, so it draws whole again on the next page.</summary>
    private static void DrawSection(TableSection? section, ICanvas canvas, PageContext page, double y, Size size)
    {
        if (section is null)
        {
            return;
        }

        canvas.PushOffset(0, y);
        _ = section.Draw(size, canvas, page);
        canvas.PopOffset();
        section.Reset();
    }

    private TableSection? Section(string name, TableCell[] cells) =>
        cells.Length == 0 ? null : Adopt(new TableSection(name, _columns, cells));
}
