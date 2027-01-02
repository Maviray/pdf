# P2.7 Spans, header and footer: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a table's cells span columns and rows, and its header and footer rows head and close it on every page. Rows that a row span holds together move to the next page whole, and fail with their rows named when they are taller than a page (TB-01 for the spans, `Header` and `Footer`; TB-03; TB-04 and TB-05 for bands; TB-06).

**Architecture:**
- **`TablePlacement`** places a grid's cells in reading order around the row spans above them, and cuts each row span at the grid's last row (TB-03).
- **`TableGrid`** holds a grid's `TableRow`s and its bands. It measures and draws rows that never split: a band of several rows, or a whole header or footer (TB-04). A one-row band is still its `TableRow`, which splits as in P2.6.
- **`TableSection`** is the header or the footer: an element named `Header` or `Footer` that holds its grid.
- **`Table`** measures its header and footer first, then its bands in the height left, from its cursor at a band. It draws its header, its bands, then its footer (TB-05).
- **`Measurement.None`** can carry a reason, which L-04's error gives, so a table's error says why (ruling 1).
- **The fluent API** adds `Header`, `Footer`, `TableSectionBuilder` and the spans of `Cell`.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler.

**Spec:** [P2 Tables](../specs/2026-12-02-p2-tables-design.md), decisions TB-01, TB-03, TB-04, TB-05, TB-06 and TB-10's table sampler. Work item [#71](https://github.com/Maviray/pdf/issues/71). Branch `feature/71-spans-header-footer`, cut from `develop` at `cb68b75`, the merge of #74.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- No public name copies another library's (L-02).
- The element protocol is L-03's, unchanged. `LayoutEngine` changes in one place: L-04's error gives a `None`'s reason when it carries one (ruling 1).
- Every comparison of a length with its space goes through `LayoutTolerance.Fits`, and lengths in messages through `LayoutErrors.Length`.
- A document without a table is written byte for byte as in 0.2.0 (TB-09). The log compares the hello-world, fonts and text gate files with the SHA-256 values of the [0.2.0 index](../../0.2.0/README.md).
- Each task ends with one commit, subject `#71 <summary>`. The records are the last commit.

## Rulings made while planning

1. **`Measurement.None` takes an optional reason,** which L-04's error gives in place of "it can never fit…". TB-05 asks the error to say why, and only the table knows why. Measure, Draw and Reset, and their fits, don't change, and nothing drawn does.
2. **Rows that never split and don't fit are measured once more, at the height no page has** (P2.6's 10⁹ pt), to report what they need. That happens only when they don't fit. `None` there is an element that can never fit, and the error names it as measured at the real height. `Partial` there is an element that always splits, such as a page break, and the error names it.
3. **TB-05's second example becomes two errors:** header and footer rows taller than the space, and header and footer rows that leave the first row no room. The second applies only when the row places something at the table's full height. Otherwise the row's own `None` stands, as in P2.6, because the header isn't why.
4. **Cells that span rows grow rows in the order their spans end,** so a later span counts what an earlier one grew, and the rows grow the least. TB-04 doesn't fix the order.
5. **The header and footer are elements named `Header` and `Footer`,** each holding its rows. Body rows stay directly under the table. That gives TB-06's paths, and the errors a source.
6. **The table draws its header, its rows, then its footer,** so a page's content stream reads them in that order, as the engine does a page's header and footer. Each section is reset after its draw, so it draws whole again on the next page, as L-04's `DrawRepeating` does.
7. **`Cell()` becomes `Cell(int columnSpan = 1, int rowSpan = 1)`.** P2.6 isn't released, and calls without arguments compile unchanged. `TableSectionBuilder.Cell` has the same parameters.
8. **`Header` and `Footer` come after `Columns`,** before or after the body's cells, once each. A section callback that adds no cell gives no section, and still counts as the one call. A `TableSectionBuilder` kept after its callback still takes cells, as `TableBuilder` does (P2.6 log).
9. **The body-only `Table` constructor moves to the tests,** as `Tables.Of(columns, cells)`. Only P2.6's tests use it.
10. **The sampler** (TB-10) has pages of 420 × 600 pt with margins of 30, and 8 pt text at a line height of 1.25. Rows are 20 pt and lines 10 pt, so its layout is computed here, and its rules fall on whole pixels at 72 dpi.
    - Every cell of its split row runs onto the next page. A cell that finished draws nothing on later pages (TB-05), which would break the rules.
    - Its body cells don't span columns. They would cross the rules it checks, and TB-10 asks for the header's span only.
    - Its text is read in pdftotext's physical-layout mode, which reads lines top to bottom and left to right.

## Review Focus

1. **A table with a header in a Row's `Auto` item** that runs onto a second page draws its header and rows at its first page's width (Task 2).
2. **A band that fills the space exactly** after a span grew its last row stays on the page, within the floating-point error of a sum (Task 1).
3. **A row span that reaches past its grid's end** in the header or the footer ends at that grid's last row, not the body's (Task 2).
4. **A page count in a header or footer cell** shows the right total, because the table reports its sections' `ShowsPageCount` (Tasks 2 and 3).
5. **A page break in a header, footer or band cell** fails with its path, and doesn't loop (Task 2).

---

### Task 1: Spans and bands

**Files:**
- Create: `src/Maviray.Pdf/Elements/TableCell.cs`, `TablePlace.cs`, `TablePlacement.cs`, `TableBand.cs`, `TableGrid.cs`
- Modify: `src/Maviray.Pdf/Elements/TableColumns.cs`, `TableRow.cs`, `Table.cs`
- Test: `tests/Maviray.Pdf.Tests/Elements/Tables.cs`, `TablePlacementTests.cs`, `TableGridTests.cs`, `TableSpanTests.cs`. P2.6's table tests call `Tables.Of`.

**Interfaces, produced:**
- `internal readonly record struct TableCell(Element Content, int ColumnSpan = 1, int RowSpan = 1)`.
- `internal readonly record struct TablePlace(int Row, int Column, int ColumnSpan, int RowSpan)`: row and column from 0, the row span cut.
- `internal static class TablePlacement` with `static TablePlace[] Place(int columnCount, IReadOnlyList<(int ColumnSpan, int RowSpan)> spans)`, one place per span, in order.
- `internal readonly record struct TableBand(int First, int Last)`: rows from 0.
- `TableColumns`: `static double Left(double[] widths, int column)` (moved from `TableRow`) and `static double Width(double[] widths, int column, int span)`.
- `TableRow(int number, TableColumns columns, IEnumerable<(TablePlace Place, Element Content)> cells)`, with `IReadOnlyList<(TablePlace Place, Slot Cell)> Cells`. Its `Measure` and `Draw` serve a one-row band, where every cell has a row span of 1, and give each cell the width of its columns. `AddNeeds` skips cells that span columns (TB-02).
- `internal sealed class TableGrid(TableColumns columns, IReadOnlyList<TableCell> cells, Func<TableRow, TableRow> adopt)`, whose owner passes its `Adopt`:
  - `IReadOnlyList<TableRow> Rows`, `IReadOnlyList<TableBand> Bands`, `bool ShowsPageCount`, `void Reset()`;
  - `void AddNeeds(double[] needs, double height, PageContext page)`;
  - `Measurement Measure(TableBand band, double[] widths, Size space, PageContext page, double[] heights)`, for rows that never split. It measures every cell of the band's rows at the width of its columns and `space.Height`. A cell's `None` or `Partial` comes back unchanged. Otherwise it fills `heights` (indexed by row) by TB-04 and ruling 4, and is `Full`, `(width of all columns, total)`, when the total fits, and else `Partial` with no size, source the band's first row;
  - `bool Draw(TableBand band, double[] widths, double[] heights, ICanvas canvas, PageContext page)`: each cell at its columns' x and width, below its band's rows above it, at the height of its rows.
- `Table(IEnumerable<TableColumn> columns, IEnumerable<TableCell> cells)`. Task 2 adds the header and footer.
- Tests: `Tables.Of(IEnumerable<TableColumn> columns, IEnumerable<Element> cells)` and `Tables.Of(IEnumerable<TableColumn> columns, IEnumerable<TableCell> cells)`.

**Messages** (`ArgumentOutOfRangeException`, parameter `spans`): `A cell's column span is from 1 to the table's 3 columns.` and `A cell's row span is 1 or more.`

- [ ] **Step 1: the failing tests.** Spans are written (column span, row span). Columns as in P2.6, and `Cell(content, columnSpan, rowSpan)` gives a `TableCell`.
  - `TablePlacementTests`, as (row, column, column span, row span):
    - `CellsTakeTheirPlacesInReadingOrder`: seven (1, 1) in 3 columns: (0,0), (0,1), (0,2), (1,0), (1,1), (1,2), (2,0).
    - `AColumnSpanTakesFreeColumnsSideBySide`: (2, 1), (1, 1), (1, 1) in 3: (0,0,2,1), (0,2,1,1), (1,0,1,1).
    - `ACellThatDoesntFitTheRestOfItsRowStartsTheNext`: (1, 1), (1, 1), (2, 1), (1, 1) in 3: (0,0), (0,1), (1,0,2,1), (1,2). The place (0, 2) stays empty.
    - `APlaceARowSpanTookIsntFree`: (1, 2), (1, 1), (1, 1), (1, 1) in 2: (0,0,1,2), (0,1), (1,1), (2,0).
    - `AColumnSpanLooksPastPlacesARowSpanTook`: (1, 1), (1, 2), (1, 1), (2, 1) in 3: (0,0), (0,1,1,2), (0,2), (2,0,2,1).
    - `ARowSpanEndsAtTheLastRowACellStartsIn`: (1, 3), (1, 1) in 2 gives (0,0,1,1), (0,1). (1, 3), (1, 1), (1, 1) in 2 gives (0,0,1,2), (0,1), (1,1).
    - `BadSpansThrow`: column spans 0 and 4 in 3 columns, and a row span of 0, each with its message. No spans give no places.
  - `TableGridTests.BandsJoinTheRowsASpanCrosses`: in 2 columns, the cells a, b, c (1, 2), d, e (1, 2), f, g, h make 5 rows and the bands (0, 0), (1, 3), (4, 4). A row span cut to one row joins nothing: (1, 3), (1, 1) make one band, (0, 0).
  - `TableSpanTests`, at `new Size(495, 742)` unless said:
    - `AColumnSpanIsAsWideAsItsColumns`: `[Fixed 40, Flex 1, Fixed 80]` with `Probe(10, 10)` spanning (2, 1), then two probes: drawn at x and width (0, 415), (415, 80), (0, 40).
    - `ACellThatSpansRowsGrowsTheLastOne`: `[Fixed 100, Fixed 100]` with A `Probe(10, 50)` (1, 2), B `Probe(10, 10)` and C `Probe(10, 15)`: `Full`, `(200, 50)`. A is drawn at (0, 0, 100, 50), B at (100, 0, 100, 10) and C at (100, 10, 100, 40). With A `Probe(10, 5)`: `(200, 25)`, A drawn 25 high, C 15 high.
    - `CellsThatSpanRowsGrowRowsInTheOrderTheyEnd`: `[Fixed 100, Fixed 100]` with A `Probe(10, 100)` (1, 4), X `Probe(10, 10)`, B `Probe(10, 60)` (1, 2) and Y `Probe(10, 10)`: `Full`, `(200, 100)`. B is drawn at (100, 10, 100, 60), and Y at (100, 70, 100, 30). Growing A first, as it starts first and ends last, would give 160.
    - `AtAnInfiniteWidthACellThatSpansColumnsDoesntCount`: `[Flex 1, Flex 1]` with `Probe(80, 10)` spanning (2, 1), `Probe(50, 10)` and `Probe(20, 10)`, at `(∞, 742)`: `Full`, 100 wide. The spanning probe is drawn 100 wide.
    - `ABandMovesToTheNextPageWhole`: `[Fixed 100, Fixed 100]` at `(200, 100)`, with two `Probe(10, 50)`, then A `Probe(10, 10)` (1, 2) and two `Probe(10, 30)`: `Partial`, `(200, 50)`, source the table, though the band's first row would fit. Drawn: two calls. Then `Full`, `(200, 60)`: three calls, A 60 high.
    - `ABandThatFillsTheSpaceExactlyStaysOnIt`: `[Fixed 100, Fixed 100]` with A `Probe(10, 0.3)` (1, 2) and two `Probe(10, 0.1)`, at `(200, 0.3)`: `Full`. Its rows add up to 0.1 + 0.2.
    - `ABandTallerThanTheSpaceIsNoneAsTheFirst`: `[Fixed 100, Fixed 100]` at `(200, 100)` with A `Probe(10, 120)` (1, 2) and two `Probe(10, 10)`: `None`. Task 2 gives its reason.
    - `ItSatisfiesTheElementContract`: `ElementContract.Check` at `(495, 742)`, `(200, 95)` and `(495, 15)` for `[Fixed 40, Flex 1, Flex 2]` with ten rows of `SplittingBlock`s of 30, 50 and 100 wide, of 2 lines of 10, where row 3's first cell spans (2, 1) and row 5's spans (1, 3).
- [ ] **Step 2:** run `dotnet test --project tests/Maviray.Pdf.Tests --filter-class "Maviray.Pdf.Tests.Elements.TablePlacementTests" --filter-class "Maviray.Pdf.Tests.Elements.TableGridTests" --filter-class "Maviray.Pdf.Tests.Elements.TableSpanTests"`. Expected: the build fails, then, on stubs, the assertions do.
- [ ] **Step 3: implement.**
  - `Place` keeps a set of taken places. Each cell looks from the place after the cell before it, in reading order, for `ColumnSpan` free columns side by side in one row, and else in the next row from its first column. It takes its columns in the rows below for its row span. The grid's rows are the last row a cell starts in plus one, and each row span is cut there.
  - A band joins the rows from a cell's row to the end of its row span, and bands that share a row merge.
  - `Table` keeps its cursor at a band. A one-row band is its row, measured and drawn as in P2.6. A band of several rows is measured by `TableGrid.Measure` at the height left, and drawn by `TableGrid.Draw`. Not `Full` after another band, it moves: `Partial`, source the table. As the first band on a page, it is `None`: the grid's `None` if it gave one, and else `None` with the band's first row as source, at the width and the height left.
- [ ] **Step 4:** the tests pass. Mutants, each failing a test:
  - cells placed without looking past places a row span took;
  - row spans not cut at the last row;
  - a spanning cell counted in its first row's height;
  - its first row grown instead of its last;
  - spans grown in the order they start;
  - a band of several rows split like one row;
  - a spanning cell counted at an infinite width.

  The suite. Commit `#71 place cells around spans, and keep bands together`.

### Task 2: Header and footer, and errors that say why

**Files:**
- Create: `src/Maviray.Pdf/Elements/TableSection.cs`
- Modify: `src/Maviray.Pdf/Layout/Measurement.cs`, `LayoutEngine.cs`, `src/Maviray.Pdf/Elements/Table.cs`
- Test: `tests/Maviray.Pdf.Tests/Layout/MeasurementTests.cs`, `tests/Maviray.Pdf.Tests/Elements/TableHeaderFooterTests.cs`, `TableErrorTests.cs`, `Tables.cs`

**Interfaces:**
- Consumes: `TableGrid`, `TableBand`, `TableCell` and `TableRow` from Task 1.
- Produces:
  - `Measurement.None(Element source, Size space, Size? needed = null, string? reason = null)` and `string? Reason`. `WithSize` keeps it. L-04's error is the reason when there is one;
  - `internal sealed class TableSection : Element`, named `Header` or `Footer`: `TableSection(string name, TableColumns columns, IReadOnlyList<TableCell> cells)`. Its `Measure` is `Full` (all columns' width, its rows' total) when its grid's whole band fits, and else the grid's measurement. Its `Draw` draws every row;
  - `Table(IEnumerable<TableColumn> columns, IEnumerable<TableCell> header, IEnumerable<TableCell> cells, IEnumerable<TableCell> footer)`. A section without cells is none.

`Run`, from the cursor:

```text
no cells in any grid                     -> Full, no size (P2.6)
width as P2.6, with every grid's needs; fixed columns that don't fit throw (P2.6)
header at (width, height), footer at (width, height - H): not Full -> None (A)
bands from the cursor in height - H - F, as P2.6's rows:
  one row: its TableRow, which may split; several rows: TableGrid.Measure, which never splits
  not Full after another band            -> Partial, (total, H + used + F), source this
  first, several rows, not Full          -> None (B)
  first, one row, None                   -> None (C)
  first, one row, Partial                -> draw it; that Partial with (total, H + used + F)
every band                               -> Full, (total, H + used + F)
drawing: header at y 0, bands below it, footer at y H + used; each section reset after its draw
```

**Why, in the `None`** (ruling 2):
- **(A) and (B), rows that never split.** They are measured again at 10⁹ pt. `None` there: the measurement at the real height, unchanged. `Partial` there: `None`, source its source, space the table's, reason `it splits, and a table's header rows never split.` (or `footer rows`), or `it splits, and rows 4 to 6 are held together by a row span.` `Full` there, needing h:
  - (A): source the header, or the footer without one, space the table's: `the header and footer rows need 750 pt, and the space is 742 pt.` A table with only one of them says `the header rows` or `the footer rows`;
  - (B): source the band's first row, space `(width, height - H - F)`: `rows 4 to 6 are held together by a row span and need 812 pt, and the space is 700 pt.`
- **(C)**, with header or footer rows, when the row isn't `None` at the table's full height: source the header, or the footer, space the table's: `the header and footer rows need 730 pt of the 742 pt, and row 1 can't place anything in the 12 pt left.` Otherwise the row's `None`, unchanged.

- [ ] **Step 1: the failing tests.** Generated on a `PageSet` of 595 × 842 with margins of 50, as `TablePagingTests`. Header probes are red, body probes blue, footer probes green. Calls are (x, y, width, height) on the page.
  - `MeasurementTests.ANoneCarriesItsReason`, and `WithSizeKeepsIt`.
  - `TableHeaderFooterTests`:
    - `HeaderAndFooterRowsAreOnEveryPage`: `[Fixed 100]`, header `Probe(10, 40)`, footer `Probe(10, 22)`, 40 rows of `Probe(10, 20)`. Page 1: red (50, 50, 100, 40) first, 34 blue, green (50, 770, 100, 22) last. Page 2: red (50, 50, 100, 40), 6 blue, green (50, 210, 100, 22). Measured at `(495, 742)`: `Partial`, `(100, 742)`, source the table.
    - `AHeaderIsNeverAlone`: in a `Column` after a 495 × 680 block, the same header and three rows of `Probe(10, 30)`: page 1 has no red, and page 2 has red at y 50 and blue at y 90, 120 and 150.
    - `AFirstRowSplitsBetweenTheHeaderAndTheFooter`: `[Fixed 100]`, the same header and footer, one row `SplittingBlock("Long", 100, 10, 100)`. Page 1: red, 68 lines, green at y 770. Page 2: red, 32 lines, green at y 410.
    - `ATableWithoutBodyRowsDrawsItsHeaderAndFooterOnce`: `Full`, `(100, 62)`. Drawn: red (0, 0, 100, 40), then green (0, 40, 100, 22). Its draw returns true.
    - `HeaderRowsSpanToo`: `[Fixed 100, Fixed 100]`, header `Probe(10, 20)` spanning (2, 1) and two `Probe(10, 10)`, body two `Probe(10, 10)`: `Full`, `(200, 40)`, drawn at (0, 0, 200, 20), (0, 20, 100, 10), (100, 20, 100, 10), then the body at y 30.
    - `ASectionsRowSpanEndsAtItsOwnLastRow`: `[Fixed 100]`, header `Probe(10, 10)` spanning (1, 3), body two `Probe(10, 20)`, footer `Probe(10, 10)` spanning (1, 2): `Full`, `(100, 60)`. The header is drawn 10 high, the body at y 10 and 30, and the footer at y 50, 10 high.
    - `AtAnInfiniteWidthHeaderAndFooterCellsCount`: `[Flex 1]`, header `Probe(60, 10)`, body `Probe(20, 10)`, footer `Probe(80, 10)`, at `(∞, 742)`: `Full`, `(80, 30)`.
    - `InAnAutoItemTheHeaderKeepsTheTablesWidth`: a `Row` of `Auto(table)` and `Flex(1, SplittingBlock("Long", 100, 10, 100))`. The table is `[Flex 1]` with header `Probe(60, 10)`, and rows `SplittingBlock("Wide", 100, 10, 70)` and ten `Probe(20, 10)`. On page 2 the red and blue calls are 100 wide, and Long's lines are at x 150.
    - `ItShowsAPageCountInAHeaderOrFooterCell`: `ShowsPageCount` is true for a table whose only `PageCountBlock` is in a header cell, and for one whose only one is in a footer cell.
    - `ItSatisfiesTheElementContract`, at `(495, 742)`, `(200, 95)` and `(495, 15)`: Task 1's table, with a header of two rows whose first cell spans (2, 1) and a footer of one row, all `SplittingBlock`s of 1 line of 10; and a table with only a header.
  - `TableErrorTests`, each on a page where nothing else is drawn:
    - `HeaderAndFooterRowsTallerThanThePage`: `[Fixed 100]`, header `Probe(10, 700)`, footer `Probe(10, 50)` and one body row: `Page 1 > Content > Table > Header: the header and footer rows need 750 pt, and the space is 742 pt.` A footer of `Probe(10, 750)` alone: `Page 1 > Content > Table > Footer: the footer rows need 750 pt, and the space is 742 pt.`
    - `ABandTallerThanThePage`: `[Fixed 100, Fixed 100]`, header two `Probe(10, 42)`, rows 1 to 3 two `Probe(10, 10)` each, then `FixedBlock("Tall", 10, 812)` spanning (1, 3) and three `Probe(10, 4)`. Rows 1 to 3 are on page 1, and the error is `Page 2 > Content > Table > Row 4: rows 4 to 6 are held together by a row span and need 812 pt, and the space is 700 pt.`, with `AvailableHeight` 700.
    - `TheHeaderAndFooterLeaveTheFirstRowNoRoom`: `[Fixed 100]`, header `Probe(10, 700)`, footer `Probe(10, 30)`, row `FixedBlock("Row", 10, 20)`: `Page 1 > Content > Table > Header: the header and footer rows need 730 pt of the 742 pt, and row 1 can't place anything in the 12 pt left.` With header `Probe(10, 42)`, no footer and row `FixedBlock("Big", 10, 800)`: `Page 1 > Content > Table > Row 1 > Cell 1 > Big: it can never fit. The space is 100 × 700 pt, and it needs 10 × 800 pt.`
    - `ACellThatCanNeverFitInAHeaderIsNamed`: `[Fixed 100, Fixed 100, Fixed 100]`, header `Probe(10, 10)` spanning (2, 1) and `FixedBlock("Wide", 200, 10)`: `Page 1 > Content > Table > Header > Row 1 > Cell 3 > Wide: it can never fit. The space is 100 × 742 pt, and it needs 200 × 10 pt.`
    - `APageBreakInRowsThatNeverSplitIsNamed`: a footer cell holding a `PageBreak`: `Page 1 > Content > Table > Footer > Row 1 > Cell 1 > PageBreak: it splits, and a table's footer rows never split.` A `PageBreak` spanning (1, 2) beside two probes: `Page 1 > Content > Table > Row 1 > Cell 1 > PageBreak: it splits, and rows 1 to 2 are held together by a row span.`
- [ ] **Step 2:** red, then implement `Run` and the reasons as above, and green. Mutants, each failing a test:
  - the engine ignoring the reason;
  - the footer drawn at the page's foot, or before the rows;
  - a section not reset after its draw;
  - the bands given the height left after the header only;
  - (C) without the measure at the full height;
  - a section's row span reaching into the body.

  The suite. Commit `#71 head and close tables on every page`.

### Task 3: The fluent API

**Files:**
- Create: `src/Maviray.Pdf/Fluent/TableSectionBuilder.cs`, `Fluent/Nodes/TableCellSlot.cs`
- Modify: `src/Maviray.Pdf/Fluent/TableBuilder.cs`, `Nodes/TableNode.cs`, `ContainerExtensions.cs`, `src/Maviray.Pdf/PublicApi.txt`
- Test: `tests/Maviray.Pdf.Tests/Fluent/TableBuilderTests.cs`

**Interfaces:**
- Consumes: `Table(columns, header, cells, footer)` and `TableCell`.
- Produces, public:
  - `TableBuilder`: `IContainer Cell(int columnSpan = 1, int rowSpan = 1)`, `void Header(Action<TableSectionBuilder> compose)` and `void Footer(Action<TableSectionBuilder> compose)`;
  - `sealed class TableSectionBuilder` with `IContainer Cell(int columnSpan = 1, int rowSpan = 1)`.
- Internal: `readonly record struct TableCellSlot(ContainerSlot Slot, int ColumnSpan, int RowSpan)`. `TableNode` holds `List<TableCellSlot> Cells`, and `List<TableCellSlot>? Header` and `Footer`, which each section call sets before it runs its callback, so a nested call throws. Both builders check the spans through one internal method of `TableSectionBuilder`.

**Messages**, each `InvalidOperationException` but the spans':
- `A table's columns come first: call Columns before Header.`, and `before Footer.`;
- `A table's header is set once.` and `A table's footer is set once.`;
- `A cell's column span is from 1 to the table's 3 columns.` (`ArgumentOutOfRangeException`, parameter `columnSpan`) and `A cell's row span is 1 or more.` (parameter `rowSpan`).

**Docs:**
- `Table` and `TableBuilder`: "Columns first, then the header rows, the footer rows and the cells, each in reading order. On every page the table is on, the header rows head its rows and the footer rows follow them directly. A row that doesn't fit below the rows before it moves to the next page whole, with the rows a row span holds it to. The first row on a page splits instead, unless a row span holds it to others: rows held together that are taller than a page fail."
- `Header`: "The header rows, drawn whole above the table's rows on every page it is on. After `Columns`, and once." `Footer` likewise, "directly below the table's rows".
- `Cell`: "The next cell: the first place after the cell before it with `columnSpan` free columns side by side, in its row or a later one. A place a row span above has taken isn't free. A row span ends at the last row a cell starts in."
- `TableSectionBuilder`: "A table's header or footer rows: cells in reading order, placed as the table's own."

- [ ] **Step 1: the failing tests** (`TableBuilderTests`):
  - `CellsSpanColumnsAndRows`: in `Columns(c => c.Fixed(40).Flex().Fixed(80))`, a cell spanning two columns is drawn at x 0 and 415 wide. In `Fixed(100).Fixed(100)`, a cell with a row span of 2 beside two probes 10 high is drawn 20 high.
  - `HeaderAndFooterRowsAreBuilt`: header, body and footer probes 10, 20 and 5 high are drawn at y 0, 10 and 30. The table is 35 high.
  - `HeaderAndFooterComeAfterTheColumnsAndOnce`: each before `Columns`; each twice; `Header` inside its own callback. Each with its message.
  - `SpansAreChecked`: on both builders, in three columns: column spans 0 and 4, and a row span of 0, each with its message and parameter.
  - `NullSectionCallbacksThrow`.
  - `AnEmptyHeaderIsNoHeader`: the table draws only its body, and a second `Header` still throws.
  - `ASectionBuilderKeptAfterItsCallbackStillTakesCells`.
  - `APageCountInAHeaderShowsTheTotal`: a document with the Noto Sans test fonts, whose header cell holds `Page `, `PageNumber()`, ` of ` and `PageCount()`, over 90 rows of text. Each page's text, from `Poppler.ExtractText`, holds `Page n of N` once, with N `Poppler.Info["Pages"]`.
- [ ] **Step 2:** red, implement, green. Rewrite `PublicApi.txt` with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`. Its diff is exactly:
  - `Cell()` becoming `Cell(int columnSpan = 1, int rowSpan = 1)`;
  - `Header` and `Footer` on `TableBuilder`;
  - `TableSectionBuilder`, with its `Cell`.
- [ ] **Step 3:** mutants, each failing a test:
  - `Header` accepted before `Columns`;
  - a second `Footer` accepted;
  - a column span past the columns accepted;
  - the section set after its callback;
  - the header's cells built into the footer.

  The suite in Debug, in Release with every validator required, and without ICU. Commit `#71 add header, footer and spans to the fluent API`.

### Task 4: The table sampler

**Files:**
- Test: `tests/Maviray.Pdf.Tests/Fluent/TableSamplerTests.cs`

**The document** (ruling 10). Pages of 420 × 600 pt, margins of 30, the Noto Sans test fonts at 8 pt with a line height of 1.25. Its content is one table, `Fixed(50).Flex().Fixed(70).Fixed(70)`: widths 50, 170, 70 and 70, so the column edges are at x 30, 80, 250, 320 and 390.
- Every cell has a black border of 1 pt and horizontal padding of 4. A one-line cell is 18 high inside its border, so its row is 20 pt.
- Header row 1: `Article` spanning (2, 1), `Amounts` spanning (2, 1). Row 2: `Pos.`, `Description`, `Net` and `Gross`.
- Footer: `Sampler` spanning (2, 1) and `Footer` spanning (2, 1).
- 50 body rows. Each cell holds `R{row:00}C{column}`, with its row and column from 1. In column 1, rows 5 and 23 span (1, 3), without a fixed height, so rows 6, 7, 24 and 25 have three cells. Row 47's four cells each hold 50 lines, `R47C{column}L{line:00}`.

**Its layout:** the header and footer take 60 pt, which leaves 480 for rows.
- Page 1: rows 1 to 22. Rows 23 to 25 are a band of 60 pt, and move whole, though row 23 would fit.
- Page 2: rows 23 to 46, which fill the 480 pt.
- Page 3: row 47's first 47 lines, 472 pt with its borders.
- Page 4: its last 3 lines, then rows 48 to 50.

- [ ] **Step 1: the test, `TheTableSamplerPassesItsChecks`.** It saves the file through `GeneratedFiles.Save`, so CI keeps it.
  - `Qpdf.Check` passes, and the file has 4 pages.
  - The body's tokens, in `Poppler.ExtractText(path, physicalLayout: true)`, are exactly, in order: rows 1 to 46 cell by cell, then row 47 line by line, each line from column 1 to 4, then rows 48 to 50. Each page holds the rows above. On each page, `Article`, `Amounts`, `Pos.`, `Description`, `Net` and `Gross` come once each, before its first body token, and `Sampler` and `Footer` once each, after its last.
  - On each page's render, the first and last pixel rows that are dark across x 30 to 389 are the header's top and the footer's bottom: y 30 on every page, and 529, 569, 561 and 181. Between them, the pixel columns 30, 249, 250 and 389 are dark at every y. From 20 below the top to 20 above the bottom, so are 79, 80, 319 and 320. Dark is below 128 in every channel.
- [ ] **Step 2:** run it. Then check that it fails, for the reason its message gives, on three changed samplers: row 23's cell without its row span, one of row 47's cells with 10 lines, and the footer drawn at the page's foot.
- [ ] **Step 3: checked once, for the log.**
  - **Nothing changes without a table:** the three gate files of the pull request's CI run (`generated-pdfs`) have the SHA-256 values the 0.2.0 index lists.
  - **Trimming,** as in P2.6: an app that is fully trimmed, with a table that has a header, a footer and spans, has no warnings, and its file passes qpdf.

  Commit `#71 add the table sampler`.

### Task 5: Records

**Files:**
- Create: `docs/releases/0.3.0/execution-logs/<date>-issue-71-spans-header-footer.md`
- Modify: `docs/releases/0.3.0/README.md`, `docs/releases/0.3.0/specs/2026-12-02-p2-tables-design.md`

- [ ] **The spec:** TB-01 takes rulings 7 and 8. TB-04 takes ruling 4. TB-05's error examples become the messages of Task 2, with rulings 1 to 3. TB-10's sampler checks become Task 4's: the header's and footer's text once on each page, and which rules run the full height.
- [ ] **The index:** #70 is merged, 2026-12-02, in [#74](https://github.com/Maviray/pdf/pull/74). #71 is in review, linked to its plan and log.
- [ ] **The log:** each task's commit, what differed from this plan and why, the mutants, the one-off checks with the three hashes, and the review.
- [ ] Commit `#71 add the P2.7 plan and execution log`. Then open the pull request into `develop`, and record its CI run.
