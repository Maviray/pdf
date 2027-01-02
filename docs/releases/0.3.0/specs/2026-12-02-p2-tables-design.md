# P2 Tables: design

**Status:** approved, 2026-12-02. Release 0.3.0. The second spec for phase P2 of the [design document](../../../design/Maviray.Pdf-Design-Document.md) (draft v0.8). It builds on the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md) and the [P2 e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md).

## Intent

This spec adds the table that business documents are built around, and the rules that keep content together:
- a Table element: columns of fixed and flexible widths, header and footer rows repeated on every page, cells that span columns and rows, and rows that split across pages (FR-11);
- two of FR-13's flow controls: content kept whole on one page, and content that needs a minimum of space before it starts.

The driving invoice moves onto both. In 0.2.0 its line items are a Column of Rows, and their headings stand in the page header, so on page 1 they stand above the addresses. In a table, the headings head the line items on every page, and the totals never split.

Tables come before images because every business document has them, while images need parsers that are fuzz-tested (NFR-10). Images are 0.4.0.

**Gate:** the driving invoice, with its line items in a table and its totals kept together, passes these checks (TB-10):
- every check of the invoice gate (L-17) and of the e-invoice gate (E-10) still holds;
- each page shows the column headings once, at the top of its line items, and page 1 shows them below the addresses;
- the totals are together on the last page;
- the hello-world, fonts and text gate files are byte for byte those of 0.2.0.

## Goals, non-goals, anti-goals

**Goals**

1. A table is one call: its column widths, then its cells in reading order, as the design document's example shows.
2. A long table pages on its own. Its header rows head every page, its footer rows close every page, and a row too tall for a page splits inside.
3. Cells span columns and rows.
4. A block such as an invoice's totals moves to the next page whole rather than split. When it is taller than a page, it splits anyway, and a diagnostic says so.

**Non-goals for this spec**

- **Auto column widths,** a column as wide as its widest cell, and **explicit cell positions.** Cells take the next free place in reading order.
- **A footer whose content changes from page to page,** such as a running subtotal ("Übertrag"). It needs per-page dynamic content (FR-14). The footer rows here repeat unchanged.
- **Collapsed borders and cell spacing.** A cell draws its own background and border, like any container, so the borders of two neighbours lie side by side.
- **Splitting rows that a row span holds together.** They move to the next page whole (TB-05).
- **The rest of FR-13:** ShowOnce, SkipOnce and ShowIf, and widow and orphan control for text.
- **The rest of P2:** images (0.4.0), Layers, components, font fallback, justified text and the vector canvas.

**Anti-goals.** This work fails, even if every test passes, if:

- a cell's content is lost, or drawn twice, across a page break;
- a header row is drawn on a page without a row of its table below it;
- a table that fits loops forever, or one that can't fit fails without naming its row;
- a document without a table, `KeepTogether` or `RequireSpace` comes out different from 0.2.0 by a byte;
- a public name copies one that is distinctive to another library, such as `ShowEntire`, `EnsureSpace`, `ConstantColumn` or `RelativeColumn` (L-02);
- the same document and settings give different bytes in deterministic mode, on any platform.

## Constraints

- Every earlier constraint holds: no runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **The element protocol is L-03's, unchanged.** The table and the keep-together wrappers are elements like the others. The paging loop (L-04) gains one step (TB-08).
- **Memory** stays the tree, the fonts and the current page (NFR-05). A table's cells are part of the tree.

## Approaches considered

**What 0.3.0 carries.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. The table alone | The smallest release. But the invoice's totals can still split, and keep-together is what a table's users reach for next | Rejected |
| **B. The table and keep-together** | The invoice's line items and totals are done. Keep-together is small, and changes the paging loop in one place | **Chosen** |
| C. B and images, for the invoice's logo | P2's invoice would be complete. But JPEG and PNG parsing, with fuzz tests, is as large as the table, and would double the release | Rejected: images are 0.4.0 |

**How a table is built.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Compose it from Columns and Rows | Nothing new in the engine. But a Row can't span rows and a Column can't repeat a header, so both would grow table features | Rejected |
| **B. A Table element with a grid of its own** | One element owns the columns, the placement, the row heights and the paging. Its cells are ordinary containers | **Chosen** |

**Rows that a row span holds together, at a page break.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Split them like one tall row, each cell continuing | Never fails. But a cell that spans rows would continue beside rows whose cells have finished, and how its height divides between pages has no answer a reader expects | Rejected |
| **B. Move them whole, and fail when they are taller than a page** | Predictable: rows that belong together are read together. Rows without a row span still split | **Chosen** (TB-05) |

**How keep-together falls back** when its content is taller than a page.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Compare with the height a page gives its content | One measure. But inside a Row's item or a Padding, an element gets less than that height, so the comparison is wrong wherever it is nested | Rejected |
| B. Remember that it was moved once | Exact for one element. But measuring has no side effects (L-03), and the element that moves is never drawn, so nothing could record it | Rejected |
| **C. Where a page can place nothing, measure it again with keep-together relaxed** | Exact: it relaxes only where the alternative is an error, and at every level of nesting at once. Only such a page is measured twice | **Chosen** (TB-08) |

**How a cell names its span.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Chained calls, `Cell().ColumnSpan(2)` | Reads well. But the spans must come before the content, so a cell needs a builder type of its own between the table and its container | Rejected |
| **B. Parameters, `Cell(columnSpan: 2)`** | One method that returns the cell's container, as a Row's items do. Named arguments read as well | **Chosen** (TB-01) |

## Design

Decisions carry ids TB-01 to TB-12. Others are cited as "E-nn" (e-invoices), "L-nn" (layout), "T-nn" (text) and "F-nn" (fonts). Internal type names are working names; each plan fixes them. Public names are fixed by TB-01.

### TB-01 Public names

| Concept | Name | |
| --- | --- | --- |
| A table | `.Table(Action<TableBuilder>)`, an extension method of `IContainer` | |
| Its columns | `table.Columns(Action<TableColumnsBuilder>)`, returning nothing, as `Column` and `Row` do. `TableColumnsBuilder` has `Fixed(width)`, `Fixed(width, Unit)` and `Flex(weight = 1)`, each returning the builder | *own*, for `ColumnsDefinition`, `ConstantColumn` and `RelativeColumn` |
| Header and footer rows | `table.Header(Action<TableSectionBuilder>)` and `table.Footer(Action<TableSectionBuilder>)` | |
| A cell | `Cell(int columnSpan = 1, int rowSpan = 1)` on `TableBuilder` and `TableSectionBuilder`, returning the cell's `IContainer` | *own*, for `Cell().ColumnSpan(..)` |
| Keep together | `.KeepTogether()`, an extension method of `IContainer` | *own*, for `ShowEntire` |
| Minimum space | `.RequireSpace(height)` and `.RequireSpace(height, Unit)`, extension methods of `IContainer` | *own*, for `EnsureSpace` |
| The fallback's diagnostic | `DiagnosticKind.KeepTogetherBroken` | |

```csharp
column.Item().Table(table =>
{
    table.Columns(columns => columns.Fixed(25).Flex().Fixed(70));
    table.Header(header =>
    {
        header.Cell().Text("Pos.").Bold();
        header.Cell().Text("Beschreibung").Bold();
        header.Cell().AlignRight().Text("Betrag").Bold();
    });
    foreach (var item in items)
    {
        table.Cell().Text(item.Position);
        table.Cell().Text(item.Description);
        table.Cell().AlignRight().Text(item.Amount);
    }
});
column.Item().KeepTogether().Column(totals => Totals(totals, invoice));
```

**Checks at the call,** as L-02:
- `Columns` comes first, and once. A `Cell`, `Header` or `Footer` before it throws `InvalidOperationException`, and so does a second `Columns`, `Header` or `Footer`.
- `Header` and `Footer` come before or after the body's cells. A `Header` or `Footer` callback that adds no cell gives the table no header or footer, and still counts as the one call. A `TableSectionBuilder` kept after its callback still takes cells, as a kept `TableBuilder` does (P2.7 plan, ruling 8).
- A table has at least one column. A `Columns` callback that adds none throws `ArgumentException`, and a `Table` callback that never calls `Columns` throws `InvalidOperationException` when it returns.
- A `TableColumnsBuilder` used after its callback returned throws `InvalidOperationException`, so the number of columns can't change once the cells are placed (P2.6 plan, ruling 7).
- `columnSpan` is from 1 to the number of columns, and `rowSpan` is 1 or more. Otherwise each throws `ArgumentOutOfRangeException`, naming its parameter: `A cell's column span is from 1 to the table's 3 columns.` or `A cell's row span is 1 or more.`
- `Fixed` and `Flex` take what a Row's take. `RequireSpace` takes a height of zero or more, and finite.

### TB-02 Columns and widths

- The widths are resolved as a Row's are (L-06), without spacing: the fixed columns get their widths, and the flexible ones share what is left by weight. Fixed columns wider than the space throw `LayoutException`, naming the table.
- A cell is as wide as the columns it spans together, and the table is as wide as all its columns.
- The widths are the same on every page, so the columns line up. After its first draw, a table keeps the width it was drawn at, and reports it at an infinite width. A drawn cell measures only what is left of it, so measuring again would narrow the columns of a table in a Row's `Auto` item on later pages (P2.6 plan, ruling 3).
- **At an infinite width,** as in a Row's `Auto` item: each flexible column needs the width of its widest cell that spans only it, measured at an infinite width and a height no page has. Every cell then counts, wherever the table is on its page, and a Row measures and draws the table at the same width (P2.6 review, which replaced the plan's ruling 2). The flexible columns then get the smallest widths in proportion to their weights at which each one covers its need, as a Row's flexible items do. A cell that spans columns doesn't count, and is laid out in the widths that result.

### TB-03 Placing cells

- The header, the body and the footer are each a grid of the table's columns. A span stays in its grid.
- A cell takes the first free place after the cell before it, in reading order, with `columnSpan` free columns side by side in one row. When the rest of the row has no such place, it looks in the next row, from its first column. A place that a row span from above has taken isn't free.
- A row span takes its columns in the rows below, too. It ends at its grid's last row, the last row a cell starts in, so a span that reaches past the end is cut there, and a row span of `int.MaxValue` reaches the end. A cell that row spans to the end leave no place for makes the document throw `InvalidOperationException` when it is generated (P2.7 review).
- A place no cell takes stays empty, and draws nothing.

### TB-04 Row heights and bands

- A row is as tall as its tallest cell that starts and ends in it, measured at its width. Each row is an element of its own, named as TB-06 says, so an error about a row has one to name (P2.6 plan, ruling 1).
- A cell that spans rows is measured at its width too. When it needs more than its rows together, its last row grows by the difference. Spans grow rows in the order they end, so a later span counts what an earlier one grew, and the rows grow the least (P2.7 plan, ruling 4).
- Each cell is drawn at the full height of the rows it takes, so backgrounds and borders line up, as in a Row (L-06, amended 2026-11-24).
- **A band** is the rows that row spans hold together. A span over rows r to s joins them, and bands that share a row merge. A row that no span crosses is a band of its own.

### TB-05 The table across pages

A table measures from its cursor, which is at a band of its body, or inside a row that split.

1. Its header rows and its footer rows must each fit fully, and they never split.
2. Bands follow in order, between the header and the footer, while each fits fully.
3. A band that doesn't fit:
   - after another band on this page, starts the next page, and the table is `Partial`;
   - as the first band on this page, splits inside if it is one row. Each of its cells draws what fits in the height that is left, at the row's height, and continues on the next page, as a Row's items do (L-06). A cell that finished draws nothing on later pages;
   - as the first band on this page, makes the table `None` if it is several rows, or if its one row can't place anything.
4. With every band drawn, the table is `Full`.

On each page, the table draws its header rows, then its rows, then its footer rows directly below them. The header and footer are drawn whole on every page, like a page's own header and footer (L-04), and the table resets them after each draw, as L-04 does a page's (P2.7 plan, ruling 6). A table that is `None` moves to the next page whole, header and all.

On a page where the content has drawn nothing, `None` means the table can never fit, and L-04's error names why. A `None` measurement can carry a reason, which L-04's error then gives in place of "it can never fit" (P2.7 plan, ruling 1). Rows that never split and don't fit are measured once more at a height no page has, to find what they need (ruling 2):
- `Table > Header: the header and footer rows need 750 pt, and the space is 742 pt.` A table with only one of them says `the header rows` or `the footer rows`.
- `Table > Row 4: rows 4 to 6 are held together by a row span and need 812 pt, and the space is 700 pt.` When rows held together would fit in the table's full height, the header and footer are why: `Table > Header: the header and footer rows need 730 pt of the 742 pt, and rows 1 to 2 are held together by a row span and need 50 pt in the 12 pt left.` (P2.7 review).
- `Table > Header: the header and footer rows need 730 pt of the 742 pt, and row 1 can't place anything in the 12 pt left.` This applies only when the row places something at the table's full height. Otherwise the row's own error stands, because the header and footer aren't why (ruling 3).
- An element that splits, such as a page break, in rows that never split: `Table > Footer > Row 1 > Cell 1 > PageBreak: it splits, and a table's footer rows never split.`, or `it splits, and rows 1 to 2 are held together by a row span.`
- A cell that can't fit at any height gives its own error, as in a table without a header.

A table without body rows draws its header and footer once. A table without cells is `Full`, with no size, whatever its columns: it takes no space, so its fixed columns can't be too wide, and it fits wherever a Row's `Auto` item puts it (P2.6 log).

### TB-06 Paths and errors

Paths run through the table's grids. The header and footer are elements named `Header` and `Footer` that hold their rows, and the body's rows are directly under the table (P2.7 plan, ruling 5). Rows count from 1 in each grid, and a cell is named by the column it starts in:
- `Table > Row 14 > Cell 3` in the body;
- `Table > Header > Row 1 > Cell 2` and `Table > Footer > Row 1 > Cell 1`.

Errors otherwise follow L-05. Fixed columns that are too wide give, for example, `Table: its fixed columns need 620 pt, and the space is 495 pt.`

### TB-07 Keep-together

| Element | Measure | Draw |
| --- | --- | --- |
| `KeepTogether` | As its child, except that `Partial` is `None`, so the child moves to the next page whole. Once the child has drawn part of itself, as its child | As its child |
| `RequireSpace(h)` | `None` when the space is less than h and the child doesn't fit fully in it. Otherwise as its child. Once the child has drawn part of itself, as its child | As its child |

Their names in paths are `KeepTogether` and `RequireSpace`. Wrapped around a table, `KeepTogether` moves the whole table to a page it fits on.

- Their `None` has the element as its source and its space, and no reason. On a page where nothing is drawn, the relaxed measurement replaces it (P2.8 plan, ruling 6).
- `RequireSpace` compares its height with the space within L-03's tolerance.
- Before the child has drawn anything, a `RequireSpace` that has its height and a child that splits short of it takes that height, up to the space, as `MinHeight` does. Containers draw an item at the height it measured, and there it must measure the same (L-03; P2.8 review).

### TB-08 When content can't be kept together

The paging loop (L-04, step 3) gains one step. When the content is `None` on a page where it has drawn nothing, the page is measured again with keep-together relaxed: every `KeepTogether` and `RequireSpace` on it acts as its child.

- If the content is still `None`, it can never fit, and L-04's error stands.
- Otherwise the page is drawn relaxed. Each `KeepTogether` whose child splits there, and each `RequireSpace` that has less than its height there, raises the diagnostic `KeepTogetherBroken` (L-14) once, in the render pass, with its path and page.
- Relaxing lasts one page.

How it is built (P2.8 plan and review):
- Relaxing is a property of the page the elements are measured and drawn on. Only the content is measured and drawn relaxed: the header and footer fit in full either way (rulings 1 and 2).
- Each element raises the diagnostic from its first draw on the relaxed page (ruling 3).
- A `RequireSpace` raises it only where it would have been `None`: with less than its height and a child that doesn't fit fully, judged at the size it is drawn at (ruling 4).
- The messages are `its content doesn't fit on one page, so it splits across pages.` and `it requires 900 pt, more than the page has for it, so its content starts here anyway.` (ruling 5).
- Content that no page can hold, below other content, first moves to the next page, and splits there. A page where something was drawn isn't relaxed, so what was above it is left alone on its page.
- Relaxing every level at once also splits a `KeepTogether` or `RequireSpace` nested in an oversized one, though it would fit on the next page, and reports it. This is a known limitation, recorded in the P2.8 log.

This makes the design document's "falls back to splitting and logs a warning" exact. It relaxes only where the alternative is an error, and at every level of nesting at once. It needs no state in the elements, so `Measure` stays free of side effects (L-03).

*Amended 2026-12-02, by TB-12:* a page relaxes one element at a time, the one that can't fit first, and every one only when that can't place the content.

### TB-09 What doesn't change

- A document without a table, `KeepTogether` or `RequireSpace` is written as in 0.2.0, byte for byte. The hello-world, fonts and text gate files keep the SHA-256 that the [0.2.0 index](../../0.2.0/README.md) lists, and each work item's log records the comparison.
- Nothing new depends on time, platform or order, so deterministic mode (L-13) holds.

### TB-10 Invoice gate

The driving invoice (L-17) changes in three ways. Its data doesn't, so the e-invoice's XML and amounts (E-10) stay as they are.
- Its line items are a table: position, description, quantity, unit, unit price, VAT rate and amount. Each column is fixed but the description's, which is flexible. The headings are its header row, with a rule below.
- The page header no longer holds the headings.
- Its totals are in a `KeepTogether`.

Its layout is adjusted, if need be, so that it still runs to 10 pages.

How it is built (P2.9 plan):
- **Every item stays on its page, at its height** (ruling 1). Each row has above it the 3 pt the Column of Rows put between items, and the header row is the old heading block less those 3 pt. A Column adds no spacing at the top of a page, and a row's padding comes on every page, so both layouts put each item at the same height.
- **The columns** (ruling 2) are 24, flexible, 38, 38, 66, 38 and 70 pt wide. Every cell but the first has 4 pt on its left, the Row's spacing.

**It passes when:**
- every check of L-17 and E-10 holds, with the headings now the table's;
- `pdftotext` of each page shows the headings once, before the page's first line item, and on page 1 after the addresses;
- the totals are all on the last page;
- no `KeepTogetherBroken` diagnostic is raised.

**The table sampler,** a second test document, covers what the invoice doesn't: two header rows, the first with cells that span columns; cells that span rows, and a band that moves to the next page whole; a row that splits across a page, all of whose cells continue; and a footer row whose cells span columns. Its pages, text and rows are sized so that its layout is known in advance and its rules fall on whole pixels (P2.7 plan, ruling 10). It passes when:
- `qpdf --check` reports no errors, and it has the pages its layout predicts;
- each body cell's text comes out of `pdftotext` once, in reading order, on the page its layout predicts, and the header's and footer's text once on each page, before the page's first row and after its last;
- each page's render shows the table from the header's top to the footer's bottom where its layout predicts, the column edges unbroken over that height, and the edges that the header's first row and the footer span unbroken between them.

The viewer checklist's description of the invoice changes with it. The sampler doesn't join the viewer check: its render test checks what a viewer would show.

### TB-11 Documentation and delivery

As E-11. When 0.3.0 is released, the repository's `README.md` builds the lines of its first example as a table, and its note on the planned API no longer says that tables don't work. The test that runs the README's example (L-18) follows it.

This spec, the release index and the design document's amendments (draft v0.8) ship in one docs pull request. The amendments:
- `KeepTogether` and `RequireSpace` replace the working names ShowEntire and EnsureSpace, in FR-13 and in the element catalog;
- the Table's row in the element catalog says that rows a row span holds together move whole;
- the fallback for content taller than a page is TB-08's, one element at a time (TB-12);
- the roadmap gives 0.3.0 tables and keep-together, and 0.4.0 images.

### TB-12 Relaxing one at a time

*Added 2026-12-02, after P2.8, by the maintainer's decision.* It replaces TB-08's "every `KeepTogether` and `RequireSpace` on it acts as its child". The rest of TB-08 stands: relaxing happens only where the content is `None` on a page where it has drawn nothing, lasts one page, and raises the same diagnostics.

When the content is `None` there, keep-together is relaxed one element at a time. The source of the `None` (L-05) is the innermost element that can't fit: for a `KeepTogether` or `RequireSpace` that can't, the element itself (TB-07).
- While the source is a `KeepTogether` or `RequireSpace` not yet relaxed, it acts as its child, and the page is measured again.
- A table whose header or footer leaves its first row no room says so (P2.7 plan, ruling 3), except where what can't fit is a `KeepTogether` or `RequireSpace` not yet relaxed. That one stays the source, so it is relaxed below the header (P2.10 review).
- If the content is still `None`, every one on the page is relaxed, as TB-08 had it. This is a safety net for an element that names itself as the source of a `None` inside it. No element of 0.3.0 does that where relaxing would help: a table's bands that a row span holds together, and its header and footer, never split.
- If the content is still `None` then, it can never fit, and L-04's error stands.

So a `KeepTogether` or `RequireSpace` inside or beside one that no page can hold still moves to the next page whole when it fits there, and only the elements that split raise `KeepTogetherBroken`. On pages of 74 lines, `KeepTogether(Column[70 lines, KeepTogether(10 lines)])` takes 70 lines and then 10, with one diagnostic. TB-08 gave 74 and 6, with two.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Every one at once (TB-08) | A page is measured once more. But it splits groups that would fit on the next page, and reports them | Replaced |
| **B. The one that can't fit, then the next** | Exact, and never worse than A: where it can't go on, it does what A does. A page is measured once more for each element it relaxes | **Chosen** |
| C. The outermost first, then deeper ones | It still relaxes neighbours at the same depth, such as a Row's items, and it needs every element's depth | Rejected |

How it is built (P2.10 plan): the page holds the elements it relaxes, or all of them, and each element asks whether it is relaxed (ruling 1). An element says whether it keeps together, so the loop knows which sources it may relax (ruling 3).

## Work items

They run in order, because each builds on the one before.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P2.6** Table | TB-01 for `Table`, `Columns` and `Cell` without spans; TB-02; TB-04 and TB-05 for rows; TB-06 | Widths in each order, and at an infinite width; placement in reading order; row heights; a row moving to the next page, and the first one splitting; a cell that finished early; `None`, and the empty-page error with its path; the checks at the call; the API listing | A 300-row table pages correctly on the recording canvas, and its file passes qpdf |
| **P2.7** Spans, header and footer | TB-01 for the spans, `Header` and `Footer`; TB-03; TB-04 and TB-05 for bands | Placement around row spans; a span cut at the last row; a span too wide; band heights; a band moving whole, and one too tall; header and footer on every page, and never alone; a table without body rows | The table sampler passes its checks |
| **P2.8** Keep-together | TB-01 for `KeepTogether`, `RequireSpace` and the diagnostic; TB-07 to TB-09 | Each element at its edges; each nested in a Column, a Row and a table cell; a relaxed page and its diagnostic; relaxing for one page only | Content taller than a page splits with a diagnostic, and the hello-world, fonts and text gate files keep their 0.2.0 hashes |
| **P2.9** Invoice gate on tables | TB-10 | The gate tests with every check | Both invoice gates pass in CI, and the viewer checklist describes the new invoice |
| **P2.10** Relax one at a time | TB-12 | A group inside, and one beside, one that no page can hold; a heading inside one; a table's header as the source; nested ones that both can't fit | A `KeepTogether` that fits on a page, inside one that doesn't, moves to the next page whole, and only the one that doesn't fit raises `KeepTogetherBroken` |

## Left to the builder

- Internal type and member names, and how the table holds its grids and its cursor.
- How the relaxed measure reaches the elements. The page context is one way.
- The table sampler's content, within TB-10.
- How the invoice's layout keeps its 10 pages.
- The exact wording of messages, which plans pin in tests.
