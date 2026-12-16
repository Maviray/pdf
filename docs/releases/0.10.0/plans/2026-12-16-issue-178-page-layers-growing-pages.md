# P3.20 Page layers and growing pages: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a page set gets a background layer and a foreground layer that cover the whole page, and with `AutoHeight` each page is as tall as what it holds, up to the set's height.

**Architecture:**
- **Two more slots and a flag on `PageSet`.** The layers are `Slot`s, like the header and footer, and `AutoHeight` is a `bool`. `ShowsPageCount` and `Reset` cover the layers.
- **`RunPage` measures before it begins the page.** It measures the header, footer and content as today, works out the page's height, and measures the layers at the page's size. Then it begins the page at that height and draws, in order:
  1. the page's colour;
  2. the background layer;
  3. the header, the content and the footer;
  4. the foreground layer.

  Measuring draws nothing, so beginning the page later changes no bytes.
- **`PageBuilder`** gains `Background()`, `Foreground()` and `AutoHeight()`. The layers are built with the set's `BuildContext`, after the footer, so the set's needs cover them.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and veraPDF for reading the documents back.

**Spec:** [P3 Transformations and layouts](../specs/2026-12-14-p3-transformations-layouts-design.md):
- NA-01's `Background()`, `Foreground()` and `AutoHeight()`;
- PG-01 and PG-02;
- RG-01, and the anti-goals on page heights and lost content.

Work item [#178](https://github.com/Maviray/pdf/issues/178). Branch `feature/178-page-layers-growing-pages`, cut from `develop` at `57cdb71`, the merge of P3.19's minors in [#185](https://github.com/Maviray/pdf/pull/185). Worktree `scratchpad/w320`.

## Global Constraints

- **Nothing changes for a document without the new names** (RG-01). It is written byte for byte as on `57cdb71`, with the same passes.
  - Every set begins its page after measuring now, but each canvas sees the same calls in the same order.
  - The twelve gate files keep 0.9.0's SHA-256 values. The list is `scratchpad/p090/expected.txt`.
  - The allocation guard keeps its ceilings.
- **The element protocol (L-03) doesn't change,** and no pass is added (PG-02). A page's content is measured as often as today, and each layer once.
- **The public API** gains exactly three members, on `PageBuilder`, each with XML docs:
  - `IContainer Background()`;
  - `IContainer Foreground()`;
  - `PageBuilder AutoHeight()`.

  `PublicApi.txt` is rewritten with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, and its diff holds only those lines. The writer leaves LF in all three `PublicApi.txt` files, so CRLF is restored in each.
- **The errors:**
  - a second `Background()` or `Foreground()` throws `InvalidOperationException`, through `Once`: "The page set's background layer was already asked for: each slot takes one call.", or "foreground layer";
  - a layer that doesn't fit throws `LayoutException`, as a header does, with the kind "background layer" or "foreground layer": "Page 1 > Foreground > Tall: the foreground layer must fit in full, because it repeats on every page. The space is 595 × 842 pt, and it needs 595 × 900 pt."
- **Heights:** an `AutoHeight` page is never taller than its set's height, and never shorter than 3 pt, unless the set itself is (ruling 3). Each page's `/MediaBox` is its own size. PDF/A's rule of 3 to 14,400 pt still checks the set's height.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - a test's source stays ASCII. Escapes are written by script, and the file is checked with `LC_ALL=C grep -c '[^ -~]'`.

  Each task ends with one commit, `#178 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w320` and `LOGDIR` to `scratchpad/p320`. A class is picked with `--filter-class <full name>`. `scratchpad/p320/gate12.sh` compares the gate files.
- **The baseline** on `57cdb71`, in Release, is expected to pass 3,610 of 3,610, as P3.19's last local run did on the same code, with all twelve gate files matching `expected.txt`. Task 1 runs it first.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **`PageSet`** takes three more optional parameters, after `restart`: `Element? backgroundLayer = null, Element? foregroundLayer = null, bool autoHeight = false`.
   - The properties are `Slot? BackgroundLayer`, `Slot? ForegroundLayer` and `bool AutoHeight`.
   - The slots are named "Background" and "Foreground", so a path reads `Page 2 > Foreground > Text`. `Background` stays the page's colour.
   - `ShowsPageCount` and `Reset` take in both layers.
2. **`RunPage`'s order:**
   1. `inner`, the header's height and the footer's are measured as today, from the set's size.
   2. The content is measured in `space`, with today's rounds of relaxing and today's errors.
   3. The page's height is the set's height, or with `AutoHeight`:

      ```csharp
      Math.Min(set.Height, Math.Max(MinPageSide, margins.Top + headerHeight + content.Size.Height + footerHeight + margins.Bottom))
      ```

      `MinPageSide` is a private const of 3 in `LayoutEngine`, PDF's smallest page side.
   4. The page's size is the set's width and that height. The background layer, then the foreground layer, are measured at it through `MeasureRepeating`.
   5. Then the page is drawn:
      - `BeginPage(set.Width, height)` and `LabelPages`;
      - the colour over the page size;
      - the background layer, through `DrawRepeating` at (0, 0);
      - the header, as today;
      - the content, in `space`, or with `AutoHeight` in `new Size(space.Width, content.Size.Height)`;
      - the footer, at `height − margins.Bottom − footerHeight`;
      - the foreground layer at (0, 0), and `EndPage`.

   **A layer is drawn at the page size,** not at the height it measured. It covers the page, so an `AlignBottom` or an `AlignMiddle` inside it places its child on the page.
3. **The smallest page.** A set lower than 3 pt keeps its height on every page, as `Math.Min` gives. Without PDF/A, such a set is allowed today, and PDF/A refuses it already.
4. **The content is drawn in the height it measured,** as PG-02 says, and keeps the full width, as today. This rests on the contract that `ElementContract` checks on every element type: an element measured again at its measured size gives the same fit and size (P1.10 plan, ruling 1). So it draws on a short page what it measured on the tall one.
5. **The footer** stands at `height − margins.Bottom − footerHeight` on every page. On an `AutoHeight` page that is where the content ends, so it follows the content. On a page raised to 3 pt, it stands at the page's foot.
6. **`AutoHeight()`** returns the builder, and may be called more than once. `Size` sets the maximum, before or after it. Without a `Size`, the maximum is A4's height, as the builder's default size is A4.
7. **The layers are built after the footer,** so a set without them builds its elements in today's order.
8. **Reading the files back:**
   - **Page sizes:** a new `Poppler.MediaBoxes(string path)`, in `tests/Maviray.Pdf.Tests/Validation/Poppler.cs`, runs `pdfinfo -box -f 1 -l 9999` and returns each page's `MediaBox` as `(double Width, double Height)`, from its lines `Page    N MediaBox: x0 y0 x1 y1`.
   - **Text and order:** `Poppler.ExtractText` gives each page's text, split at `\f`, and `Poppler.ExtractRawText(path, page)` gives it in the order the content stream draws it. `Poppler.Words` gives each word's box.
   - **Destinations:** documents are written with `CompressionLevel.NoCompression`, and read as Latin-1 for `/XYZ null <top> null`.
   - **Tolerances:** sizes within 0.01 pt, and positions within 0.5 pt (RG-02).

## Review Focus

1. **Content that splits across `AutoHeight` pages** loses no line or row, and repeats none: a paragraph, a table and a column of blocks (Tasks 2 and 3).
2. **A stretching background or border** in `AutoHeight` content fills the content's height, not the maximum (Task 2).
3. **A heading, a section or a link on a short page** leads to its place on that page. Its top counts from that page's height, not the set's (Task 3).
4. **A layer with `ShowWhen` or a page component** sees each page as a header does, with the settled count and last page, after the passes (Tasks 1 and 3).
5. **PDF/A with pages of different heights** passes veraPDF, and the maximum is what the rule of 3 to 14,400 pt checks (Task 3).

---

### Task 1: The page layers in the engine

**Files:**
- Modify: `src/Maviray.Pdf/Layout/PageSet.cs` and `LayoutEngine.cs`.
- Create: `tests/Maviray.Pdf.Tests/Layout/PageLayerTests.cs`.

**Interfaces:**
- Produces: `PageSet`'s `backgroundLayer` and `foregroundLayer`, and its `BackgroundLayer` and `ForegroundLayer` (ruling 1); `RunPage`'s order (ruling 2), without `AutoHeight`.

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate12.sh`. Expected: 3,610 of 3,610, and twelve of twelve. Another count is ledgered as found, and becomes the count later tasks compare with.

- [ ] **Step 1: the failing tests.** `PageLayerTests` uses the recording canvas, on A4 with margins of 50, a header and a footer that are each a `FixedBlock` 495 × 10 in Grey, and `Blocks(n)` as `LayoutEngineTests` has them. Yellow is (1, 1, 0.8), Pale (0.9, 0.9, 1), and Red (1, 0, 0).

  | Test | It checks |
  | --- | --- |
  | `TheLayersCoverThePageInOrder` | `Blocks(3)`, the colour Yellow, a `SpaceProbe("Back", 10, 10, Pale)` as the background layer and a `SpaceProbe("Front", 10, 10, Red)` as the foreground layer. The page's colours run Yellow, Pale, Grey, Blue, Blue, Blue, Grey, Red. Its first two calls and its last are `Rectangle` (0, 0, 595, 842) |
  | `TheLayersRepeatAndTakeNoSpace` | `Blocks(30)` with both layers: 5 pages, with the blocks where `ATreeOfFixedBlocksPagesCorrectly` has them. With no colour, the Pale rectangle is each page's first call, and the Red one its last |
  | `ALayerThatDoesntFitNamesIt` | A theory over ("Background", "background layer") and ("Foreground", "foreground layer"): a `FixedBlock("Tall", 595, 900, Black)` as that layer. `ElementPath` is `Page 1 > Background > Tall`, or `Foreground`. The space is (595, 842), and the message is "Page 1 > Foreground > Tall: the foreground layer must fit in full, because it repeats on every page. The space is 595 × 842 pt, and it needs 595 × 900 pt.", or the background's |
  | `ALayerIsToldEachPageAsTheFooterIs` | A set with `usesPageInfo: true` and `Blocks(10)`, a `PageProbe` in the foreground and another as the footer. Their `Shown` lists are equal, and each ends with the render pass's (2, 2, false, true, true) |
  | `APageCountInALayerRunsThePasses` | `Blocks(10)`, with a `PageCountBlock("Count", _ => 10)` as the foreground layer and none elsewhere. Its `Shown` is `[(1, 1, false), (2, 2, false), (1, 2, false), (2, 2, false), (1, 2, true), (2, 2, true)]` |

- [ ] **Step 2: run** `PageLayerTests`. Expected: the build fails, because `PageSet` has no `backgroundLayer`.

- [ ] **Step 3: build** ruling 1's layers, without `autoHeight`, and ruling 2 without the height: the page is the set's height, and the content is drawn in `space`.

- [ ] **Step 4: run** `PageLayerTests` and `LayoutEngineTests`. Expected: all pass.

- [ ] **Step 5: the suite and the gates.** `t35.sh task1 -c Release`, then `gate12.sh`. Expected: every test passes, and twelve of twelve gate files match (RG-01).

- [ ] **Step 6: commit** `#178 draw page layers under and over each page`.

### Task 2: Pages as tall as their content, in the engine

**Files:**
- Modify: `src/Maviray.Pdf/Layout/PageSet.cs` and `LayoutEngine.cs`.
- Create:
  - `tests/Maviray.Pdf.Tests/Layout/AutoHeightTests.cs`;
  - `tests/Maviray.Pdf.Tests/Layout/FillingBlock.cs`: a test element `FillingBlock(string name, double width, RgbColor color)` that measures `Full` at its width and the whole height it is given, and fills the space it is drawn in with one rectangle.

**Interfaces:**
- Consumes: Task 1's `PageSet` and `RunPage`.
- Produces: `PageSet`'s `autoHeight` and `AutoHeight`; the page's height and the content's drawn height (rulings 2 to 5).

- [ ] **Step 1: the failing tests.** `AutoHeightTests` uses the same page, margins, header and footer as Task 1, with `autoHeight: true`. Heights are compared within 1e-9.

  | Test | It checks |
  | --- | --- |
  | `APageIsAsTallAsWhatItHolds` | `Blocks(3)`: one page, 595 × 420 (50 + 10 + 300 + 10 + 50). The footer is at (50, 360) |
  | `ContentPastTheMaximumGoesOnToAShorterPage` | `Blocks(10)`: pages of 820 and 420. The blocks are at (50, 60 + 100k) on each, and the footers at (50, 760) and (50, 360) |
  | `ABlockThatMovesOnWholeLeavesAShortPage` | Three `FixedBlock`s 200 × 300 in a `TestStack`: pages of 720 and 420 |
  | `APageBreakMakesTwoShortPages` | A `Column` of a block 100 high, a `PageBreak` and another block 100 high, with no spacing: two pages of 220 |
  | `ContentThatTakesAllItsHeightMakesTheTallestPage` | A `FillingBlock("Fill", 200, Blue)`: one page of 842, and its rectangle is (50, 60, 495, 722) |
  | `AStretchingChildIsDrawnInTheContentsHeight` | A `SpaceProbe("Probe", 100, 200, Blue)` as the content: a page of 320, and its rectangle is (50, 60, 495, 200), not 722 high |
  | `ASplitLosesAndRepeatsNothing` | A `SplittingBlock("Lines", 200, 7, 250, Blue)`: pages of 841, 841 and 428, holding 103, 103 and 44 lines. On each page the lines stand at y = 60 + 7k, and there are 250 Blue rectangles in all |
  | `APageIsAtLeast3PointsTall` | A set 595 × 842 with no margins, header or footer, and an empty `Column`: one page 3 high |
  | `ASetLowerThan3PointsKeepsItsHeight` | The same set, 2 high: one page 2 high (ruling 3) |
  | `TheLayersAreMeasuredAtThePagesOwnSize` | `Blocks(3)` with a `SpaceProbe("Front", 10, 10, Red)` as the foreground layer: its rectangle is (0, 0, 595, 420). With a `FixedBlock("Tall", 595, 500, Black)` as the background layer instead, it throws "Page 1 > Background > Tall: the background layer must fit in full, because it repeats on every page. The space is 595 × 420 pt, and it needs 595 × 500 pt." |
  | `AutoHeightAddsNoPass` | `Blocks(10)` with a `PageCountBlock("Probe", _ => 10, showsPageCount: false)` as the footer: its `Shown` is `[(1, 1, true), (2, 2, true)]` |
  | `WithoutAutoHeightEveryPageIsTheSetsHeight` | `Blocks(10)` with `autoHeight: false`: pages of 842 and 842 |

- [ ] **Step 2: run** `AutoHeightTests`. Expected: the build fails, because `PageSet` has no `autoHeight`.

- [ ] **Step 3: build** the height and the content's drawn size of rulings 2 to 5.

- [ ] **Step 4: run** `AutoHeightTests`, `PageLayerTests` and `LayoutEngineTests`. Expected: all pass.

- [ ] **Step 5: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#178 make pages as tall as their content with AutoHeight`.

### Task 3: The page builder, and documents

**Files:**
- Modify:
  - `src/Maviray.Pdf/Fluent/PageBuilder.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Validation/Poppler.cs`: `MediaBoxes` (ruling 8).
- Create:
  - `tests/Maviray.Pdf.Tests/Fluent/PageLayersDocumentTests.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/AutoHeightDocumentTests.cs`.

**Interfaces:**
- Consumes: Tasks 1 and 2's `PageSet`.
- Produces: `PageBuilder.Background()`, `Foreground()` and `AutoHeight()`.

- [ ] **Step 1: the failing tests.** The documents use Noto Sans, `Deterministic()` and `CompressionLevel.NoCompression`.
  - **`PageLayersDocumentTests`,** on A4 with margins of 50, and three pages of content split by `PageBreak`, each page's text "Inhalt n":

    | Test | It checks |
    | --- | --- |
    | `TheBackgroundIsDrawnFirstAndTheForegroundLast` | With the header "Kopf", the footer "Fuss", the background layer "Hinten" and the foreground layer "Vorne": in page 1's raw text, "Hinten", "Kopf", "Inhalt 1", "Fuss" and "Vorne" come in that order |
    | `TheLayersReachIntoTheMargins` | A background layer `AlignBottom().AlignRight().Text("Ecke")`: the word's right edge is past 545 and its bottom past 792, both within the page |
    | `ALayerShowsOnEveryPage` | A foreground layer "KOPIE": each of the three pages' text holds it |
    | `ALayerItemPicksItsPagesWithShowWhen` | A foreground layer `ShowWhen(info => info.IsLast).Text("Ende")`: the pages hold it as [false, false, true] |
    | `APageNumberInALayerCountsThePages` | A foreground layer of `Span("Seite ")`, `PageNumber()`, `Span(" von ")` and `PageCount()`: the pages hold "Seite 1 von 3", "Seite 2 von 3" and "Seite 3 von 3" |
    | `ALinkInALayerIsOnEveryPage` | A foreground layer `Hyperlink("https://example.com/").Text("Web")`: the file holds three `/Subtype /Link` annotations |
    | `ASecondBackgroundLayerThrows` | `Background()` twice: `InvalidOperationException`, "The page set's background layer was already asked for: each slot takes one call." `Background(Color)` with `Background()` throws nothing |
    | `ASecondForegroundLayerThrows` | The same for `Foreground()`, with "foreground layer" |
  - **`AutoHeightDocumentTests`:**

    | Test | It checks |
    | --- | --- |
    | `AReceiptIsAsTallAsItsLines` | `Size(80, 2000, Unit.Millimetre).Margin(5, Unit.Millimetre).AutoHeight()`, with a column of five items `Height(30).Text("Posten n")`: one page, 226.7717 × 178.3465 |
    | `ContentPastTheMaximumGoesOnToAShorterPage` | `Size(200, 300).Margin(10).AutoHeight()`, with ten items `Height(45)`: `MediaBoxes` is [(200, 290), (200, 200)] |
    | `APageBreakSplitsAReceiptIntoTwoCopies` | The same size, with three items `Height(20)`, a `PageBreak` and three more: [(200, 80), (200, 80)] |
    | `WithoutASizeTheMaximumIsA4` | `AutoHeight()` alone, with no margins and thirty items `Height(40)`: [(595.2756, 840), (595.2756, 360)], as A4's 841.8898 holds 21 items |
    | `AutoHeightComesBeforeOrAfterTheSize` | `AutoHeight().Size(200, 300)` gives the same pages as `Size(200, 300).AutoHeight()` (ruling 6) |
    | `ABookmarkOnAShortPageLeadsToItsHeading` | The ten items of `ContentPastTheMaximumGoesOnToAShorterPage`, the seventh a `Heading("Zweiter Teil")`: the file holds `/XYZ null 190 null`, and not `/XYZ null 290 null` |
    | `ASplitTableAndParagraphCopyOutWhole` | `Size(300, 400).Margin(20).AutoHeight()`, with a paragraph of the words "Wort1" to "Wort300" and a table of 60 rows "Zeile 1" to "Zeile 60": the text of all pages, joined, holds each word and each row exactly once, as a whole word, in order, and no page is above 400 |
    | `PagesOfDifferentHeightsPassPdfA2b` | PDF/A-2b, with both layers and the ten items of `ContentPastTheMaximumGoesOnToAShorterPage`: veraPDF and qpdf's check pass, and it raises no diagnostics |
    | `APdfAMaximumPastTheLimitIsRefused` | PDF/A-2b, `Size(200, 15000).AutoHeight()` with one short item: `InvalidOperationException`, "Page set 1 is 15000 points high, and PDF/A allows 3 to 14,400." |

- [ ] **Step 2: run** both classes. Expected: the build fails, because `PageBuilder` has no `Foreground`.

- [ ] **Step 3: build** the three members, with XML docs that state PG-01's order, coverage and fit, and PG-02's heights. The layers' slots use `Once` with "background layer" and "foreground layer", and `Build` passes them and `_autoHeight` to `PageSet` (ruling 7). Then rewrite `PublicApi.txt`, restore CRLF in the three files, and check that the diff holds only the three lines.

- [ ] **Step 4: run** both classes and `PublicApiTests`. Expected: all pass.

- [ ] **Step 5: show the tests catch faults.** Each mutant is restored by a reverse edit, and its file touched, before the next:
  - `RunPage` draws the foreground layer before the header. Expected: `TheLayersCoverThePageInOrder` and `TheBackgroundIsDrawnFirstAndTheForegroundLast` fail.
  - The height leaves out `MinPageSide`. Expected: `APageIsAtLeast3PointsTall` fails.
  - The layers are measured at the set's height. Expected: `TheLayersAreMeasuredAtThePagesOwnSize` fails.
  - The content is drawn in `space` on every page. Expected: `AStretchingChildIsDrawnInTheContentsHeight` fails.
  - `ShowsPageCount` leaves out the layers. Expected: `APageCountInALayerRunsThePasses` and `APageNumberInALayerCountsThePages` fail.
  - The footer stands at `set.Height − margins.Bottom − footerHeight`. Expected: `APageIsAsTallAsWhatItHolds` fails.

- [ ] **Step 6: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 7: commit** `#178 add page layers and AutoHeight to the page builder`.

### Task 4: The records

**Files:**
- Create: `docs/releases/0.10.0/execution-logs/<date>-issue-178-page-layers-growing-pages.md`, dated the day the work is done.
- Modify:
  - `docs/releases/0.10.0/README.md`;
  - `docs/releases/0.10.0/execution-logs/2026-12-15-issue-177-corners-shadows.md`.

- [ ] **Step 1: the log,** in the P3.19 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: carry #185's records.**
  - The P3.19 log's CI table for #185 gains run [49658310103](https://github.com/Maviray/pdf/actions/runs/49658310103), on `8dac0da`: Build passed, 3,636 of 3,636 and 555 of 555 without ICU, with the guard's invoice 1,226,152 bytes, report 141,747,992, table 322,495,400 and catalogue 617,827,280.
  - The index row for #177 says the review's minors merged, 2026-12-15, in #185 as `57cdb71`.
  - The row for #178 becomes "In review", with links to this plan and its log.
- [ ] **Step 3: the full suite once more.** Expected: all pass. Then commit `#178 record page layers and growing pages`.
