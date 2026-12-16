# P3.21 Columns: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Columns(count, gap)` lays its child out in newspaper columns that fill in turn, and flow on from page to page (FL-01).

**Architecture:**
- **A new element, `Columns`,** gives each column to its child as if it were a page: it measures and draws the child in each column's size in turn, side by side, `gap` apart.
- **Measuring draws again** (the spec's approach A). To learn how far the child gets in this page's columns, `Columns` draws the child through the columns before the last onto `NullCanvas`, with a page context that records nothing. Then it puts the child back where it stood: it resets the child and replays every column it really drew, from the first page on. The result is kept for the page and the size.
- **Drawing keeps nothing from measuring.** It measures each column again, in the size it is drawn in, with the real page. So under `AutoHeight`, which draws the content in the height it measured, the columns are as tall as the tallest one, not the maximum.
- **`PageContext.Quiet()`** gives the same page without its diagnostics, its tally recorder and its navigation recorder. The trial draws and the replays use it, so only the real draw records.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and veraPDF for reading the documents back.

**Spec:** [P3 Transformations and layouts](../specs/2026-12-14-p3-transformations-layouts-design.md):
- NA-01's `Columns`;
- FL-01, and the approaches "How columns fill" and "How columns measure";
- RG-01, and the anti-goals on lost, repeated or reordered content, and on what columns record twice or on the wrong page.

Work item [#179](https://github.com/Maviray/pdf/issues/179). Branch `feature/179-columns`, cut from `develop` at `4b17ac5`, the merge of P3.20's minors in [#187](https://github.com/Maviray/pdf/pull/187). Worktree `scratchpad/w321`.

## Global Constraints

- **Nothing changes for a document without `Columns`** (RG-01). It is written byte for byte as on `4b17ac5`, with the same passes.
  - The twelve gate files keep 0.9.0's SHA-256 values. The list is `scratchpad/p090/expected.txt`.
  - The allocation guard keeps its ceilings.
- **The element protocol (L-03) doesn't change,** and no pass is added.
- **The public API** gains exactly two members, in `ContainerExtensions`, each with XML docs:
  - `static IContainer Columns(this IContainer container, int count, double gap = 0)`;
  - `static IContainer Columns(this IContainer container, int count, double gap, Unit unit)`.

  `PublicApi.txt` is rewritten with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, and its diff holds only those lines. The writer leaves LF in all three `PublicApi.txt` files, so CRLF is restored in each.
- **The errors:**
  - a `count` below 1 throws `ArgumentOutOfRangeException` with `ParamName` "count": "There must be one column or more.";
  - a `gap` goes through `Units.ToPoints`, as `Padding`'s lengths do, so a negative or non-finite one throws its `ArgumentOutOfRangeException` with `ParamName` "gap";
  - an unbounded width throws `LayoutException` through `LayoutErrors.Error`: "Page 1 > Content > Row > Auto 1 > Columns: columns need a bounded width, which a Row's Auto item and an element in a line of text don't give."
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - a test's source stays ASCII. Escapes are written by script, and the file is checked with `LC_ALL=C grep -c '[^ -~]'`.

  Each task ends with one commit, `#179 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w321` and `LOGDIR` to `scratchpad/p321`. A class is picked with `--filter-class <full name>`. `scratchpad/p321/gate12.sh` compares the gate files.
- **The baseline** on `4b17ac5`, in Release, is expected to pass 3,661 of 3,661, as #187's last local run did on the same code, with all twelve gate files matching `expected.txt`. Task 1 runs it first.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **The element** is `internal sealed class Columns : Element`, in `src/Maviray.Pdf/Elements/Columns.cs`.
   - Its constructor is `Columns(int count, double gap, Element child)`, named "Columns". It adopts the child, and throws `ArgumentOutOfRangeException` for a `count` below 1 ("count") or a `gap` that is negative or not finite ("gap").
   - `ShowsPageCount` is the child's, `OnlyChild` is the child (MN-01, so `OnlyChildTests` passes), and `KeepsTogether` stays false.
   - `internal const string NeedsABoundedWidth = "columns need a bounded width, which a Row's Auto item and an element in a line of text don't give."`
2. **The columns' widths and places.** In a width `W`, each column is `w = (W − gap × (count − 1)) / count` wide.
   - A `w` below `−LayoutTolerance.Points` is `Measurement.None(this, available)`, as a padding's is (L-06). Otherwise `w` is `Math.Max(0, w)`.
   - Column `i`, from 0, stands at `x = i × (w + gap)`, and is `(w, H)` in a height `H`.
   - The size is `(W, the tallest column's height)`.
3. **Measure:**
   1. An infinite width throws (Global Constraints).
   2. A measurement kept for this page and size is returned as it is. The page is compared by reference.
   3. Otherwise each column in turn: `m = child.Measure(column, page)`.
      - `None` in the first column returns `m` unchanged, as `Padding` passes on a child's `None`. So the engine sees the child's source, and can relax a `KeepTogether` there.
      - `None` in a later column stops the loop.
      - `Full` returns `Full((W, tallest))`.
      - `Partial` in a column before the last draws the child there: `child.Draw(column, NullCanvas.Instance, page.Quiet())`. Then the next column is tried.
   4. After the last column, or a stop, the result is `Partial((W, tallest), this, available)`.
   5. Before it returns, whichever way: if a trial drew anything, the child is reset and the log replayed (ruling 5), to put it back where it stood. The result is kept for the page and the size.

   FL-01's first two steps, reset and draw again to where the child stood, are skipped: between draws the child already stands there. With no trial draw there is no replay, so `Columns(1)` and a child that ends in the first column cost what the child does.
4. **Draw keeps nothing from Measure.** It clears the kept measurements, and then, for each column in the size it is drawn in:
   - it measures the child there with the real `page`, and stops on `None`;
   - it pushes the column's offset `(x, 0)`, draws the child in the column's size, and pops it;
   - it logs `(column, page.Quiet())`;
   - it stops on `Full`.

   It returns whether any column advanced. The child is drawn in the column's whole size, as the engine draws a page's content in its space, since each column is a page to it (FL-01).

   **Under `AutoHeight`, and in a container that draws its items at their measured size,** `Columns` is drawn in the height of its tallest column, not the height it was measured in. Each column is measured again in that height. The tallest column is then measured at its own height, which L-03 says gives the same fit and size, and `ElementContract` checks. A shorter column is measured in a height between its own and the one first given. It fits the same there because a child that fits in a height fits in a taller one, and one that splits takes as much as fits; every element of the library does. The differential test of P3.20 checks this through every maximum (Task 2). A kept measurement is never used to draw, so a child that fills its space, such as a `Background` or an `AlignBottom`, ends with the tallest column.
5. **The log and the replay.** The log is a `List<(Size Column, PageContext Page)>` of every column drawn since the last `Reset`, with the quiet page each was drawn on. The replay resets the child, and for each entry measures the child at `Column` with `Page`, then draws it onto `NullCanvas`. A replay so tells each part the page it was really drawn on, as a `ShowWhen` or a page component saw it then.
6. **`PageContext.Quiet()`** returns a context with the same `PageNumber`, `PageCount`, `IsRenderPass`, `IsFirst`, `IsLast`, `Tallies`, `Known`, `Label` and relaxed set, through the private constructor, and with `Diagnostics`, `Recorder` and `Navigation` null. A heading, a section, a link, a tally and a `KeepTogether` that is broken then record nothing, and lay out as they do with the real page.
7. **What is kept, and for how long.** The kept measurements are a `Dictionary<(PageContext Page, Size Available), Measurement>`, cleared by `Draw` and `Reset`. `Reset` clears the log and resets the child.
8. **A `KeepTogether` that doesn't fit an empty later column** ends the page's columns. On the next page it is `None` in the first column, so the engine relaxes it there, and it splits across that page's columns. The rest of the earlier page's columns stays empty, because `Columns` can't tell whether a later page gives it taller columns.
9. **`AutoHeight`.** FL-01's line on `AutoHeight` reads as: the content is measured in the height the maximum leaves, so a child that fits in that height stays in the first column, and the page is as tall as it. A longer child fills the columns to the maximum, as on a page of a fixed height.
10. **`ElementContract.CheckBounded(Func<Element> make, params Size[] sizes)`** runs every check of `Check` but the one at an infinite width. `ColumnsTests` checks the throw there itself.
11. **The fluent API:** `internal sealed class ColumnsNode(int count, double gap) : Node`, in `src/Maviray.Pdf/Fluent/Nodes/ColumnsNode.cs`, with a `ContainerSlot Slot`, as `ShrinkToFitNode` has. Its `Build` makes `new Columns(count, gap, Slot.Build(context))`. Both extension methods check `count`, convert `gap` through `Units.ToPoints`, and return `Wrap(container, node).Slot`.
12. **Reading the files back:**
    - **Text and order:** `Poppler.ExtractRawText(path, page)` gives a page's text in the order the content stream draws it, so column by column. `Poppler.Words` gives each word's box.
    - **Navigation:** `PdfNavigation.Destinations`, `Outline` and `Links`. `Poppler.MediaBoxes` gives page sizes.
    - **Tolerances:** positions within 0.5 pt (RG-02), and sizes within 0.01 pt.
13. **The time a 50-page flow takes** is measured by a throwaway test, not committed:
    - one warm-up, then five runs each, in Release;
    - three flows: the 50-page flow of Task 2 in `Columns(2, 12)`; the same paragraphs in a `Column`; and the first half of them in `Columns(2, 12)`, to show how the cost grows.

    The medians go in the log. No time is asserted.

## Review Focus

1. **A flow over many pages** keeps every line, word and row once, in order, with nothing lost at a column's or a page's end (Tasks 1 and 2).
2. **Columns drawn in a size other than the one measured,** in a `Column` item and under `AutoHeight`, lay out as they measured. A child that fills its space ends with the tallest column (Tasks 1 and 2).
3. **Tallies, sections, headings, links and diagnostics** are recorded once, on the page where they are really drawn, never by a trial draw or a replay (Tasks 1 and 2).
4. **A `ShowWhen` or a page component in the child** sees the page each part is drawn on, in the replays too, so a replay leaves the child where the real draws did (Tasks 1 and 2).
5. **Columns inside columns, and columns in a repeating footer,** lose nothing and repeat on every page (Task 1).

---

### Task 1: Columns in the engine

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/Columns.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/ColumnsTests.cs`: the element on its own;
  - `tests/Maviray.Pdf.Tests/Layout/ColumnsPagingTests.cs`: the element in the engine;
  - `tests/Maviray.Pdf.Tests/Layout/CallCounter.cs`: a test element `CallCounter(Element child)`, named "Counter", that counts its `Measures` and `Draws` and passes each to its child.
- Modify:
  - `src/Maviray.Pdf/Layout/PageContext.cs`: `Quiet()` (ruling 6);
  - `tests/Maviray.Pdf.Tests/Layout/ElementContract.cs`: `CheckBounded` (ruling 10);
  - `tests/Maviray.Pdf.Tests/Layout/PageContextTests.cs`;
  - `tests/Maviray.Pdf.Tests/Layout/TestElementContractTests.cs`: the contract of `CallCounter`.

**Interfaces:**
- Produces: `Columns(int count, double gap, Element child)` and `Columns.NeedsABoundedWidth` (rulings 1 to 8); `PageContext.Quiet()`.

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate12.sh`. Expected: 3,661 of 3,661, and twelve of twelve. Another count is ledgered as found, and becomes the count later tasks compare with.

- [ ] **Step 1: the failing tests.** The page is `PageSet(520, 140)` with margins of 10, so the space is 500 × 120, and `Columns(2, 20)` gives columns 240 wide, at x 10 and 270. `Lines(n)` is `SplittingBlock("Lines", 240, 10, n, Blue)`. Positions are compared within 1e-9.
  - **`PageContextTests.AQuietPageKeepsItsValuesAndRecordsNothing`:** a context with a sink, a recorder, a navigation recorder, a known recorder, a label, tallies and a relaxed element. `Quiet()` keeps the number, count, render pass, first, last, tallies, known recorder, label and `Relaxes(element)`, and its `Diagnostics`, `Recorder` and `Navigation` are null.
  - **`ColumnsTests`,** at `new PageContext(1, 1, isRenderPass: true)`, drawn onto a `RecordingCanvas`:

    | Test | It checks |
    | --- | --- |
    | `AShortChildStaysInTheFirstColumn` | `Lines(5)` at (500, 120): `Full`, (500, 50) |
    | `TheGapAndCountSetTheColumns` | `Columns(3, 10)` of `SplittingBlock("Lines", 160, 10, 36, Blue)` at (500, 120): `Full`, (500, 120), and the rectangles stand at x 0, 170 and 340, twelve each |
    | `APageBreakEndsAColumnAndTheTallestSetsTheHeight` | A `Column` of A (`FixedBlock` 240 × 30), a `PageBreak` and B (240 × 80), with no spacing: `Full`, (500, 80). A is drawn at (0, 0) and B at (260, 0) |
    | `AKeepTogetherThatDoesntFitMovesToTheNextColumn` | A `Column` of A (240 × 100) and a `KeepTogether` of `Lines(5)`: `Full`, (500, 100), and the five lines stand at x 260 |
    | `NothingInTheFirstColumnIsTheChildsNone` | A `FixedBlock("Wide", 300, 10, Blue)`: `None`, its source the block, its space (240, 120), and its need (300, 10) |
    | `AColumnWithNoRoomIsNone` | `Columns(3, 20)` of an empty `Column`: at (30, 100), `None` from `Columns` with the space (30, 100); at (40, 100), `Full`, (40, 0) |
    | `AnUnboundedWidthThrows` | At (∞, 120): a `LayoutException`, "Page 1 > Columns: columns need a bounded width, which a Row's Auto item and an element in a line of text don't give." |
    | `ItDrawsInTheSizeItIsGivenNotTheOneItMeasured` | `Lines(30)`, measured at (500, 120), then drawn at (500, 60): six lines at x 0 and six at x 260. Measured again at (500, 120), it is `Full`, (500, 120): 18 lines are left, twelve and six |
    | `MeasuringLeavesTheChildWhereItStood` | `Lines(60)`: three rounds of two measures at (500, 120) and a draw there draw 24, 24 and 12 lines, after `Partial`, `Partial` and `Full` |
    | `MeasuringAgainAtTheSamePageAndSizeDrawsNothing` | A `CallCounter` around `Lines(60)`. Its `Draws` after each call run 1, 1, 2, 4, 7, for: measure at page 1 and (500, 120); the same again, with the same `PageContext` instance; measure at page 1 and (500, 60); draw at (500, 120) on page 1; measure at page 2 and (500, 120) |
    | `KeepsTheContract` | `CheckBounded` with `Lines(30)`, and with the `Column` of `APageBreakEndsAColumnAndTheTallestSetsTheHeight`, at (500, 120), (500, 35), (500, 5) and (30, 100) |
    | `ShowsPageCountAsItsChild` | Around a `PageCountBlock`, true; around a `FixedBlock`, false |
    | `TheArgumentsAreChecked` | `count` 0 throws with "count"; `gap` −1, `NaN` and +∞ throw with "gap" |
    | `TheChildIsItsOnlyChild` | `OnlyChild` is the child, and the child's `Parent` is the `Columns` |
  - **`ColumnsPagingTests`,** through `LayoutEngine.Generate` onto a `RecordingCanvas`, as `LayoutEngineTests` does:

    | Test | It checks |
    | --- | --- |
    | `TheChildFillsEachColumnInTurn` | `Lines(30)`: page 1 has twelve lines at x 10 and twelve at x 270, each at y = 10 + 10k; page 2 has six at x 10 |
    | `AKeepTogetherTallerThanAColumnSplitsAtTheTopOfTheNextPage` | A `Column` of A (240 × 100) and a `KeepTogether` of twenty Red lines: page 1 holds A only; page 2 holds twelve Red lines at x 10 and eight at x 270 (ruling 8) |
    | `OneColumnIsTheChildAlone` | `Columns(1, 20)` of `Lines(30)` and `Lines(30)` alone give the same pages and calls |
    | `InAColumnItIsDrawnAtItsMeasuredSize` | A `Column` of "Top" (500 × 50) and `Columns(2, 20)` of `Lines(30)`: page 1 has seven lines at x 10 and seven at x 270, at y = 60 + 10k; page 2 has twelve and four |
    | `UnderAutoHeightAPageIsAsTallAsItsTallestColumn` | `autoHeight: true` with `Lines(30)`: pages of 140 and 80, with the lines of `TheChildFillsEachColumnInTurn` |
    | `UnderAutoHeightAShortChildStaysInTheFirstColumn` | `autoHeight: true` with `SpaceProbe("Probe", 100, 50, Blue)`: one page 520 × 70, and the probe's rectangle is (10, 10, 240, 50), not 120 high (ruling 4) |
    | `OnlyTheRealDrawRecords` | Ten `TallyBlock`s 40 high, each adding 1 to the key "n", and a `TallyProbe("Probe", "n", _ => 10)` as the footer: the probe's render-pass `Shown` is [(1, 4, 0, true), (2, 4, 4, true), (3, 2, 8, true)] |
    | `ReplaysCarryNoSink` | A `Column` of a `SinkProbe` and `Lines(40)`, with a diagnostic sink: of the probe's render-pass draws, exactly one has the sink |
    | `AReplayTellsEachPartThePageItWasDrawnOn` | A `Column` of a `PageProbe("Probe", _ => 0)` and `Lines(40)`: every `Shown` entry's number is 1 |
    | `NestedColumnsLoseNothing` | `Columns(2, 20)` of `Columns(2, 10)` of `SplittingBlock("Lines", 115, 10, 100, Blue)`: pages of 48, 48 and 4 lines, at x 10, 135, 270 and 395 |
    | `ColumnsInAFooterRepeatOnEveryPage` | `Lines(30)` as the content, and as the footer `Columns(2, 20)` of `SplittingBlock("Foot", 240, 10, 2, Red)`: two pages, of 22 lines and 8, and on each, Red rectangles at (10, 120) and (270, 120) |

- [ ] **Step 2: run** the three classes. Expected: the build fails, because there is no `Columns`.

- [ ] **Step 3: build** rulings 1 to 8 and 10, and `CallCounter` with its contract test.

- [ ] **Step 4: run** the three classes, `TestElementContractTests` and `OnlyChildTests`. Expected: all pass.

- [ ] **Step 5: show the tests catch faults.** Each mutant is restored by a reverse edit, and its file touched, before the next:
  - The trial draws with the real `page`. Expected: `OnlyTheRealDrawRecords` and `ReplaysCarryNoSink` fail.
  - The log keeps the real `page`. Expected: the same two fail.
  - The replay uses the page being measured, not the logged one. Expected: `AReplayTellsEachPartThePageItWasDrawnOn` fails.
  - Measure doesn't put the child back. Expected: `MeasuringLeavesTheChildWhereItStood` and `TheChildFillsEachColumnInTurn` fail.
  - The kept measurement ignores the size. Expected: `MeasuringAgainAtTheSamePageAndSizeDrawsNothing` fails.
  - `Draw` uses the height `Measure` last saw. Expected: `ItDrawsInTheSizeItIsGivenNotTheOneItMeasured` and `UnderAutoHeightAShortChildStaysInTheFirstColumn` fail.
  - A `None` in the first column becomes `None(this, available)`. Expected: `NothingInTheFirstColumnIsTheChildsNone` and `AKeepTogetherTallerThanAColumnSplitsAtTheTopOfTheNextPage` fail.
  - The second column leaves out the gap. Expected: `TheChildFillsEachColumnInTurn` fails.

- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, then `gate12.sh`. Expected: every test passes, and twelve of twelve gate files match (RG-01).

- [ ] **Step 7: commit** `#179 lay content out in columns`.

### Task 2: The fluent API, and documents

**Files:**
- Create:
  - `src/Maviray.Pdf/Fluent/Nodes/ColumnsNode.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/ColumnsDocumentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fluent/ContainerExtensionsTests.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/HiddenContentDocumentTests.cs`: `Wrappers` gains "Columns", which `Through` maps to `container.Columns(2, 10)`;
  - `tests/Maviray.Pdf.Tests/Layout/AutoHeightDifferentialTests.cs`: `Trees` gains "columns", which `Compose` makes as `content.Columns(2, 10).Column(...)` with the "blocks" tree in its first item and the "paragraphs" tree in its second.

**Interfaces:**
- Consumes: Task 1's `Columns`.
- Produces: the two `Columns` extension methods (ruling 11).

- [ ] **Step 1: the failing tests.**
  - **`ContainerExtensionsTests`:**
    - `ColumnsTakeAGapInAnyUnit`: `Columns(2, 1, Unit.Centimetre)` around `SplittingBlock("Lines", 100, 10, 100, Blue)`, drawn in `Space` (495 × 742): 74 rectangles at x 0 and 26 at x 261.6732, within 1e-4. `Columns(2, 12)` puts the second column at x 253.5;
    - the invalid-length theory gains `root.Columns(2, length)`, with "gap";
    - `AColumnsCountBelowOneThrows`: `Columns(0)` throws `ArgumentOutOfRangeException` with "count", and its message starts with "There must be one column or more.".
  - **`ColumnsDocumentTests`,** on A4 with margins of 50, Noto Sans, `Deterministic()` and `CompressionLevel.NoCompression`. `Columns(2, 12)` gives columns 241.6378 wide, the second from x 303.6378. Items are `Height(20).Text("Posten n")`, 37 to a column:

    | Test | It checks |
    | --- | --- |
    | `TermsInTwoColumnsCopyOutInOrder` | A text of the 1,500 words "Wort1" to "Wort1500": the raw text of all pages, joined, holds each word exactly once, as a whole word, in order. Each word's box lies in one column: x from 49.5 to 292.1378, or from 303.1378 to 545.7756 |
    | `SectionsHeadingsAndLinksInColumnsAreRecordedOnce` | 80 items, the tenth wrapped in `Link("zweiter-teil")`, the fiftieth in `Section("zweiter-teil")` and the sixtieth in `Heading("Zweiter Teil")`. One destination, "zweiter-teil", on page 1 at top 551.8898; one outline item, "Zweiter Teil", on page 1 at top 351.8898; one link, on page 1, to "zweiter-teil", its top at 611.8898 |
    | `ATallyInColumnsIsCountedOnce` | 100 items, each in `Tally("Posten", 1)`, and a footer `Height(20)` with a page component that writes `Posten={page.Tally("Posten")}`, as `HiddenContentDocumentTests` does: the pages show "Posten=72" and "Posten=28" |
    | `AKeepTogetherTallerThanAColumnIsReportedOnce` | A `Column` of an item `Height(100)` and an item `KeepTogether()` of 50 items: through `OnDiagnostic`, one diagnostic, `KeepTogetherBroken`, with the path "Page 2 > Content > Columns > Column > Item 2 > KeepTogether" |
    | `AShowWhenInColumnsIsDecidedOnThePageItIsDrawnOn` | 80 items, the fifth `ShowWhen(info => info.Number == 2)`: the raw text of both pages, joined, holds "Posten n" for every other n exactly once, in order, and no "Posten 5" |
    | `APageCountInColumnsCountsThePages` | A first item with `Span("Seite ")`, `PageNumber()`, `Span(" von ")` and `PageCount()`, and 100 items: page 1's text holds "Seite 1 von 2" |
    | `ColumnsInARowsAutoItemThrow` | `Row(row => row.Auto().Columns(2).Text("x"))`: a `LayoutException`, "Page 1 > Content > Row > Auto 1 > Columns: columns need a bounded width, which a Row's Auto item and an element in a line of text don't give." |
    | `ColumnsInALineOfTextThrow` | A text with `Span("a ")` and `Inline().Columns(2).Text("x")`: a `LayoutException` whose message ends with ": columns need a bounded width, which a Row's Auto item and an element in a line of text don't give." |
    | `UnderAutoHeightAShortFlowStaysInTheFirstColumn` | `Size(300, 600).Margin(20).AutoHeight()`, with `Columns(2, 12)` of five items: `MediaBoxes` is [(300, 140)], and every word ends left of x 144.5 |
    | `AFiftyPageFlowKeepsEveryWordInOrder` | Paragraphs of 40 numbered words, as many as fill 50 pages, a count found while building and then pinned: 50 pages, and the raw text of all of them, joined, holds each word exactly once, in order |

- [ ] **Step 2: run** `ColumnsDocumentTests`, `ContainerExtensionsTests`, `HiddenContentDocumentTests` and `AutoHeightDifferentialTests`. Expected: the build fails, because `IContainer` has no `Columns`.

- [ ] **Step 3: build** `ColumnsNode` and the two methods (ruling 11). Their XML docs state FL-01: the columns' widths, filling in turn, a `PageBreak` ending a column, a `KeepTogether` moving to the next column, the fit, the unbounded width, `AutoHeight`'s first column, and that each page draws the content again from its start, so the cost grows with the pages filled. Then rewrite `PublicApi.txt`, restore CRLF in the three files, and check that the diff holds only the two lines.

- [ ] **Step 4: run** the four classes and `PublicApiTests`. Expected: all pass.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - `OnlyChild` returns null. Expected: `OnlyChildTests` and the "Columns" cases of `HiddenContentDocumentTests` fail.
  - `ShowsPageCount` returns false. Expected: `APageCountInColumnsCountsThePages` fails.
  - The replay uses the page being measured. Expected: `AShowWhenInColumnsIsDecidedOnThePageItIsDrawnOn` fails.

- [ ] **Step 6: the time.** Run ruling 13's throwaway test, keep its output in `scratchpad/p321`, and delete the test.

- [ ] **Step 7: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 8: commit** `#179 add Columns to containers`.

### Task 3: The records

**Files:**
- Create: `docs/releases/0.10.0/execution-logs/<date>-issue-179-columns.md`, dated the day the work is done.
- Modify:
  - `docs/releases/0.10.0/README.md`;
  - `docs/releases/0.10.0/execution-logs/2026-12-16-issue-178-page-layers-growing-pages.md`.

- [ ] **Step 1: the log,** in the P3.20 log's form:
  - each task's red and green runs;
  - the mutants;
  - the times of ruling 13;
  - each ruling made while building;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: carry #187's records.**
  - The P3.20 log's CI table for #187 gains run [49700428444](https://github.com/Maviray/pdf/actions/runs/49700428444), on `526bfc4`: Build passed, 3,687 of 3,687 and 555 of 555 without ICU, with the guard's invoice 1,226,184 bytes, report 141,820,088, table 322,282,952 and catalogue 617,836,128.
  - The index row for #178 says the review's minors merged, 2026-12-16, in #187 as `4b17ac5`.
  - The row for #179 becomes "In review", with links to this plan and its log.
- [ ] **Step 3: the full suite once more.** Expected: all pass. Then commit `#179 record columns`.
