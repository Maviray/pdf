# P3.9 Page numbering and labels: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `page.PageNumbers(format, start)` restarts the page numbers at a page set, in decimal, Roman numerals or letters. `PageNumber()`, `PageCount()`, `PageInfo`, `PageNumberOf` and the contents' numbers count within the page's run, in its format. The catalog's `/PageLabels` gives the viewer the same labels. A document that never calls `PageNumbers` is written as before, byte for byte, with the same passes.

**Architecture:**
- **Runs, known from the sets.** A run starts at the first set, and at each set that calls `PageNumbers`. Which sets start a run, and each run's format and first number, are known before any pass, from the sets alone. A pass knows where each run starts as it reaches it. Where a run ends comes from the pass before, through its sets' last pages, as the page count does today.
- **A page's label** is its number in its run and the run's format. `PageContext` carries it, beside the page's position in the document, which paths, diagnostics and places keep.
- **Labels the next pass needs.** `PageNumberOf` and the contents show the label of a page the pass before placed a section or heading on. The pass's `NavigationRecorder` keeps each page's label, so the next pass reads it from `Known`, with the places it goes with.
- **The viewer's labels.** The engine tells the canvas where each run starts. The PDF writer keeps the starts and writes `/PageLabels` into the catalog when the document closes (D-06).

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; poppler, qpdf's JSON, PDFium through pypdfium2, and veraPDF through the existing validators.

**Spec:** [P3 Links, bookmarks, contents and page numbering](../specs/2026-12-07-p3-navigation-design.md): NV-01's `PageNumbers` and `NumberFormat`; PN-01 to PN-03; TC-01's and TC-02's numbers in their page's format; RG-01.

Work item [#137](https://github.com/Maviray/pdf/issues/137). Branch `feature/137-numbering`, cut from `develop` at `10cf5bf`. It builds on P3.6 to P3.8, merged in [#139](https://github.com/Maviray/pdf/pull/139), [#140](https://github.com/Maviray/pdf/pull/140) and [#141](https://github.com/Maviray/pdf/pull/141), and on P3.8's minors, fixed in [#142](https://github.com/Maviray/pdf/pull/142).

## Global Constraints

- **Nothing changes for a document that never calls `PageNumbers`** (RG-01): it is written byte for byte as on `10cf5bf`, and runs the same passes. The ten gate files keep the SHA-256 values in P3.6's plan, which are 0.7.0's gate's.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member;
  - `PublicApi.txt` lists the public API;
  - clean-room.
  - Each task ends with one commit, `#137 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree. The baseline on `10cf5bf`, in Release, passes 2,934 of 2,934.

## Rulings made while planning

1. **The public calls** (NV-01, PN-01):
   - **`public enum NumberFormat { Decimal, LowerRoman, UpperRoman, LowerLetters, UpperLetters }`,** in `Fluent`, in the `Maviray.Pdf` namespace, as `Unit` is.
   - **`PageBuilder PageBuilder.PageNumbers(NumberFormat format, int start = 1)`** returns the builder, as `Background` does. A later call replaces an earlier one. Each check runs at the call:
     - a format that isn't a defined value throws `ArgumentOutOfRangeException` with `ParamName` `format`: `The number format isn't a defined value.`, as `AttachmentBuilder.Relationship` words it;
     - a start below 1 throws `ArgumentOutOfRangeException` with `ParamName` `start`: `A page number starts at 1 or more.`
2. **The formats.** `internal readonly record struct PageLabel(int Number, NumberFormat Format)`, in `Layout`, whose `ToString()` is the label's text:
   - **`Decimal`:** ASCII digits, no grouping, as `ToString(CultureInfo.InvariantCulture)` gives.
   - **`LowerRoman` and `UpperRoman`:** the standard subtractive form, 1 to 3,999: `iv`, `ix`, `xl`, `xc`, `cd`, `cm`.
   - **`LowerLetters` and `UpperLetters`:** the letter `(n − 1) mod 26` from `a`, written `(n − 1) / 26 + 1` times: `z` is 26, `aa` 27, `zz` 52, `aaa` 53.
   - **Measured,** with a throwaway `/PageLabels` read back by PDFium (pypdfium2 5.15.2's `get_page_label`), which Chrome's viewer uses: 26 is `z`, 27 `aa`, 52 `ZZ`, 53 `AAA`, 3,998 `mmmcmxcviii` and 3,999 `mmmcmxcix`. A `/r`, `/D`, `/A` tree read back as `i`, `ii`, `1`, `2`, `C`, `D`.
   - **No limit for letters.** A start near `int.MaxValue` in letters makes a label of tens of millions of letters, as a caller's long string would. The cost: such a number can't fit, and throws the text's own error.
3. **Runs** (PN-01). `internal sealed record NumberingRestart(NumberFormat Format, int Start)` is what a set's `PageNumbers` call leaves, and `PageSet` takes it as a new last constructor parameter `restart`, null for a set that continues. `internal sealed class PageRuns`, built once per `Generate` from the sets, knows:
   - **which sets start a run:** the first set, and every set with a restart;
   - **each set's run:** its first set, its last set (the set before the next restart, or the last set), its format and its first number. A first set without a restart is `Decimal` from 1;
   - **`bool Restarts`:** whether any set has a restart.
4. **A page's numbers, in each pass:**
   - **Its position** stays `PageContext.PageNumber`, counted from 1 through the document. Paths, diagnostics, places, tallies and the sets' last pages keep it (PN-02).
   - **Its label,** a new `PageContext.Label`: the run's first number plus the page's offset from the run's first page in this pass, in the run's format.
   - **`PageContext.PageCount`** becomes the number of the run's last page: its first number plus the length of the run as the pass before ended it, from that pass's `SetEnds`. In the first pass it is the page's own number, as now. Without a restart it is the document's count, as now.
   - **`PageInfo`** is given the label's number and that count. `IsFirst` and `IsLast` stay the set's.
   - **`PageContext`'s constructor** takes the label as a new optional last parameter, which defaults to the position in `Decimal`, so tests that build a context keep compiling. `Relaxed` keeps it.
   - **A number past the limits** throws before the page begins, in any pass, with the document's path for the page:
     - past 3,999 in Roman: `Page 2: the page would be number 4000, and Roman numerals end at 3999.`;
     - past `int.MaxValue`: `Page 2: the page would be number 2147483648, past the largest page number, 2147483647.`
5. **What the spans show** (PN-02):
   - **`PageNumber()`:** `page.Label`'s text.
   - **`PageCount()`:** `PageCount` in the label's format.
   - **The preparation key** of a Text element uses the label's number, not the position. A page's position can stay while its run starts elsewhere in a later pass, and the key must change with what the span shows. The format is the same on every page of a set, so the number is enough.
6. **When the passes compare the sets' last pages:** with page information, as now, and also whenever the numbering restarts. Where a run ends sets `PageCount`, and with it the labels of the pages `PageNumberOf` and the contents show. `PassEnd.Matches(PassEnd? given, bool usesPageInfo, bool restarts, bool tracksPlaces)` compares the sets' last pages when `usesPageInfo || restarts`, and the tallies only when `usesPageInfo`. The caps don't change. A run that won't settle gives CO-04's message for the set whose last page changes: `the last page of page set 2 keeps changing the layout: …`. A document whose numbering restarts and that shows no count, no page information and no places runs no layout pass: a page's own label needs none.
7. **Labels the next pass reads** (PN-02, TC-01):
   - **`NavigationRecorder.PageNumbered(PageLabel label)`** records the labels of the pass's pages in order. The engine calls it only when the numbering restarts, so other documents keep nothing new.
   - **`PageLabel NavigationRecorder.LabelOf(int page)`** gives a recorded page's label, or the position in `Decimal` when none is recorded.
   - **`PageNumberOf(name)`** shows `Known.LabelOf(page)` for the section's page, and in the first pass, or for a name the pass before didn't place, the page's own label.
   - **`ContentsEntry`** takes its number's text instead of reading `heading.Page`: `TableOfContentsElement` gives it `Known.LabelOf(heading.Page)`'s text. The entries are made again when `Known` changes, as now.
8. **The canvas and the writer** (PN-03):
   - **`ICanvas.LabelPages(NumberFormat format, int start)`:** the open page and those after it are labelled from `start`, in `format`. `PdfCanvas` passes it to the writer, `BoundsCanvas` to its inner canvas, and `NullCanvas` and `PlaceCanvas` do nothing. `RecordingCanvas` records `CanvasCall("Labels", 0, 0, Name: format.ToString(), Level: start)`. Like the canvas's other page calls, it throws `InvalidOperationException` with no open page.
   - **The engine** calls it right after `BeginPage` on each run's first page, when the numbering restarts. A first set without a restart gets `LabelPages(Decimal, 1)` on page 1.
   - **`PdfDocumentWriter.LabelPages(NumberFormat format, int start)`** keeps the open page's index with the format and start.
   - **`Close`** sets `/PageLabels` last in the catalog, after `/PageMode`, when a start was kept: `<< /Nums [0 << /S /r >> 2 << /S /D /St 5 >>] >>`, inline, in page order. The style is `/D`, `/r`, `/R`, `/a` or `/A`. `/St` is written only when the start isn't 1, and there is no `/P`. A document without a restart keeps none, so its catalog doesn't change (RG-01).
   - **Measured:** the throwaway's inline tree in a PDF/A-2b file passes veraPDF and qpdf's check. qpdf's JSON lists the ranges under `pagelabels`, with `/St` 1 filled in, so the tests that check `/St` read the catalog's raw `/PageLabels` instead.
9. **The tools the tests read labels with:**
   - **`pdfium_render.py labels <path>`** prints each page's label, as PDFium gives it, one per line. `Pdfium.PageLabels(string path)` returns them, and fails the test when PDFium can't read the file, as `Pdfium.Text` does.
   - **The catalog's raw `/PageLabels`** comes from `PdfNavigation.Catalog(path)`.
10. **The docs:**
    - `TextBuilder.PageNumber`, `PageCount` and `PageNumberOf` count within the page's run, in its format;
    - `PageInfo.Number` and `Count` are those numbers, as integers;
    - `Diagnostic.PageNumber` is the page's position in the document, whatever its label;
    - `ContainerExtensions.TableOfContents` shows each heading's page as its numbering shows it;
    - `PageBuilder.PageNumbers` says what a run is, and that the viewer shows the same labels.
11. **The records:**
    - #142's CI run goes in #136's log. The maintainer merged #142 before its CI record was pushed, so the record waits in the scratchpad's `p142-ci-record.md`;
    - the 0.8.0 index marks #137 in review.

## Review Focus

1. **A first set without `PageNumbers`, then a set that restarts:** `/PageLabels` starts with a `/D` range of its own at page 0, and PDFium reads `1`, `2`, `i`, `ii` (Task 3).
2. **A restart in the same format,** `Decimal` then `Decimal`: the numbers start again at 1, and the catalog has a new range (Tasks 1 and 3).
3. **`PageCount()` in front matter:** it shows the front matter's last number, `ii`, not the document's count (Task 1).
4. **`PageNumberOf` to a section in Roman front matter, from the body:** it shows `ii`, and the contents lists a front-matter heading as `ii` (Task 2).
5. **A diagnostic and a path on a page labelled `i`, the third in the document:** both say page 3 (Task 1).

---

### Task 1: the formats, runs, and the numbers on the page

**Files:**
- Create:
  - `src/Maviray.Pdf/Fluent/NumberFormat.cs`;
  - `src/Maviray.Pdf/Layout/PageLabel.cs`, `src/Maviray.Pdf/Layout/NumberingRestart.cs` and `src/Maviray.Pdf/Layout/PageRuns.cs`;
  - `tests/Maviray.Pdf.Tests/Layout/PageLabelTests.cs`, `tests/Maviray.Pdf.Tests/Layout/PassEndTests.cs` and `tests/Maviray.Pdf.Tests/Fluent/PageNumbersDocumentTests.cs`.
- Modify:
  - `Fluent/PageBuilder.cs`, `Fluent/PageInfo.cs`, `Fluent/TextBuilder.cs`, `Fluent/Diagnostic.cs` and `PublicApi.txt`;
  - `Layout/PageSet.cs`, `Layout/PageContext.cs`, `Layout/PassEnd.cs` and `Layout/LayoutEngine.cs`;
  - `Elements/TextElement.cs`.

**Interfaces:**
- Produces:
  - `public enum NumberFormat` and `public PageBuilder PageBuilder.PageNumbers(NumberFormat format, int start = 1)`;
  - `internal readonly record struct PageLabel(int Number, NumberFormat Format)`, whose `ToString()` is ruling 2's text;
  - `internal sealed record NumberingRestart(NumberFormat Format, int Start)`, and `PageSet(…, NumberingRestart? restart = null)` with `NumberingRestart? Restart`;
  - `internal sealed class PageRuns(IReadOnlyList<PageSet> sets)`, with `bool Restarts`;
  - `PageLabel PageContext.Label`, a new optional last constructor parameter `label`;
  - `bool PassEnd.Matches(PassEnd? given, bool usesPageInfo, bool restarts, bool tracksPlaces)`.

- [ ] **Step 1: the failing tests.**
  - **`PageLabelTests`:**
    - **`RomanNumeralsRunToThreeThousandNineHundredNinetyNine`:** 1 `i`, 4 `iv`, 9 `ix`, 14 `xiv`, 40 `xl`, 90 `xc`, 400 `cd`, 900 `cm`, 1994 `mcmxciv`, 3998 `mmmcmxcviii`, 3999 `mmmcmxcix`; in `UpperRoman`, 3999 `MMMCMXCIX`.
    - **`LettersRepeatPastZ`:** 1 `a`, 26 `z`, 27 `aa`, 52 `zz`, 53 `aaa`, 79 `aaaa`; in `UpperLetters`, 52 `ZZ` and 53 `AAA`.
    - **`DecimalHasNoGrouping`:** 12345 is `12345`.
  - **`PassEndTests`:**
    - **`TheSetsLastPagesCountWhenTheNumberingRestarts`:** two ends of 3 pages, whose sets end on pages 1, 3 and 2, 3, don't match with `restarts: true`, and match without it or page information.
  - **`PageNumbersDocumentTests`,** read through poppler, each set with a footer:
    - **`PageNumbersRestartInTheirFormat`:** a `LowerRoman` set of two pages, then a `Decimal` set of three, each footer `PageNumber()`. The footers read `i`, `ii`, `1`, `2`, `3`.
    - **`ASetWithoutPageNumbersContinuesTheRunBeforeIt`:** `UpperLetters` for two pages, then a set without the call for two more: `A`, `B`, `C`, `D`.
    - **`AFirstSetWithoutPageNumbersIsDecimalFromOne`:** two pages without the call, then `LowerRoman` from 5: `1`, `2`, `v`, `vi`.
    - **`ARestartInTheSameFormatStartsAgain`** (Review Focus 2): `Decimal`, then `Decimal`, two pages each: `1`, `2`, `1`, `2`.
    - **`AStartOtherThanOneOffsetsTheRun`:** `Decimal` from 10, two pages, footer `PageNumber() / PageCount()`: `10 / 11`, `11 / 11`.
    - **`APageCountShowsItsRunsLastNumber`** (Review Focus 3): a `LowerRoman` set of two pages, then a `Decimal` set of three, each footer `PageNumber() of PageCount()`: `i of ii`, `ii of ii`, `1 of 3`, `2 of 3`, `3 of 3`.
    - **`PageInfoCountsWithinTheRun`:** the same sets, each footer a page component that writes `{Number}/{Count}` from its `PageInfo`: `1/2`, `2/2`, `1/3`, `2/3`, `3/3`.
    - **`ARomanNumberPastThreeThousandNineHundredNinetyNineThrows`:** `UpperRoman` from 3999, two pages. `ToBytes` throws `LayoutException` with ruling 4's message for page 2, and `ElementPath` `Page 2`.
    - **`ANumberPastTheLargestThrows`:** `Decimal` from `int.MaxValue`, two pages: ruling 4's other message.
    - **`PageNumbersArgumentsAreCheckedAtTheCall`:** a start of 0, and `(NumberFormat)5`, throw ruling 1's exceptions at the call, with their `ParamName`s and messages.
    - **`PathsAndDiagnosticsKeepThePagesPosition`** (Review Focus 5): two `Decimal` pages, then a `LowerRoman` set whose first page draws `中`, which Noto Sans lacks. The one `MissingGlyph` diagnostic has `PageNumber` 3, and its path starts `Page 3 > `.
  - **`LayoutEngineTests`:**
    - **`ARestartAloneRunsNoLayoutPass`:** two sets, the second with a `LowerRoman` restart, and a `PageProbe` on each page. Every draw is the render pass's, and the second set's probe sees `Number` 1.
    - The existing pass tests stay as they are, and pin RG-01's passes.
  - **Run:** `--filter-class` for each of the three new classes and `LayoutEngineTests`. **Expected:** a build failure on `NumberFormat`, `PageLabel`, `PageNumbers` and `Matches`.
- [ ] **Step 2: implement** rulings 1 to 6, and ruling 10's docs for the spans, `PageInfo` and `Diagnostic`. Add `NumberFormat` and `PageNumbers` to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** with `PublicApiTests`, `PageConditionDocumentTests`, `PlacesPassTests` and `TextElementTests`. Then the suite, in Debug: none fails.
- [ ] **Step 4:** commit `#137 restart the page numbers per page set, in decimal, Roman numerals or letters`.

### Task 2: `PageNumberOf` and the contents in their page's format

**Files:**
- Modify:
  - `Layout/NavigationRecorder.cs` and `Layout/LayoutEngine.cs`;
  - `Elements/TextElement.cs`, `Elements/TableOfContentsElement.cs` and `Elements/ContentsEntry.cs`;
  - `Fluent/TextBuilder.cs` and `Fluent/ContainerExtensions.cs`, for ruling 10's docs.
- Test:
  - `tests/Maviray.Pdf.Tests/Layout/PlacesPassTests.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/PageNumberOfDocumentTests.cs`, `TableOfContentsDocumentTests.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/ContentsEntryTests.cs`, for the constructor's new argument.

**Interfaces:**
- Consumes: Task 1's `PageLabel`, `PageContext.Label` and `PageRuns.Restarts`.
- Produces: `void NavigationRecorder.PageNumbered(PageLabel label)` and `PageLabel NavigationRecorder.LabelOf(int page)`; `ContentsEntry(int number, PlacedHeading heading, string pageLabel, TextStyle style, TextStyle inherited, FontRegistry fonts, double indent)`.

- [ ] **Step 1: the failing tests.**
  - **`PlacesPassTests.APagesLabelIsKnownToTheNextPass`:** a `LowerRoman` set listing places, two pages, with a `KnownProbe` on the second. In the render pass, `Known.LabelOf(2)` is `PageLabel(2, LowerRoman)`, whose text is `ii`.
  - **`PlacesPassTests.WithoutARestartNoLabelIsKept`:** a set listing places, without a restart: `Known.LabelOf(2)` is `PageLabel(2, Decimal)`.
  - **`PageNumberOfDocumentTests.APageNumberOfShowsTheSectionsPageInItsFormat`** (Review Focus 4): a `LowerRoman` set of two pages, its second holding the section `preface`, then a `Decimal` set of two pages, its second holding the section `body`. Page 1 says `see 2` through `PageNumberOf("body")`, and the body's first page says `back to ii` through `PageNumberOf("preface")`.
  - **`TableOfContentsDocumentTests.ContentsNumbersAreTheirPagesLabels`** (Review Focus 4): a `LowerRoman` set with the contents on its first page and the heading `Preface` on its second, then a `Decimal` set with `Body` on its first page and `More` on its second. The contents lists `Preface`, `ii`, `Body`, `1`, `More`, `2`.
  - **Run:** `--filter-class` for the three classes. **Expected:** a build failure on `LabelOf`; once it builds, the document tests show decimal positions, `2` for `ii` and `3` for `1`.
- [ ] **Step 2: implement** ruling 7, and ruling 10's docs for `PageNumberOf` and `TableOfContents`.
- [ ] **Step 3: the tests pass,** with `ContentsEntryTests`, `PageNumberOfDocumentTests` and `TableOfContentsDocumentTests` whole. Then the suite, in Debug: none fails.
- [ ] **Step 4:** commit `#137 show a section's or heading's page as its numbering shows it`.

### Task 3: `/PageLabels`

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fluent/PageLabelsDocumentTests.cs`.
- Modify:
  - `Drawing/ICanvas.cs`, `Drawing/PdfCanvas.cs`, `Drawing/BoundsCanvas.cs`, `Drawing/NullCanvas.cs` and `Drawing/PlaceCanvas.cs`;
  - `Writer/PdfDocumentWriter.cs` and `Layout/LayoutEngine.cs`;
  - `tests/Maviray.Pdf.Tests/Drawing/RecordingCanvas.cs`;
  - `tests/Maviray.Pdf.Tests/Validation/pdfium_render.py` and `Validation/Pdfium.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/ConformanceVeraPdfTests.cs` and `Layout/LayoutEngineTests.cs`.

**Interfaces:**
- Consumes: Task 1's `PageRuns`, `NumberFormat` and `NumberingRestart`.
- Produces: `void ICanvas.LabelPages(NumberFormat format, int start)`; `void PdfDocumentWriter.LabelPages(NumberFormat format, int start)`; `IReadOnlyList<string> Pdfium.PageLabels(string path)`.

- [ ] **Step 1: the failing tests.**
  - **`PageLabelsDocumentTests`:**
    - **`PageLabelsFollowTheNumbering`:** `LowerRoman` for two pages, `Decimal` for two, `UpperLetters` for one, then a set without the call for one more. PDFium reads `i`, `ii`, `1`, `2`, `A`, `B`, and poppler reads each page's footer, `PageNumber()`, as its label (the anti-goal: the printed number and the viewer's label agree).
    - **`ARangeHasAStartOnlyWhenItIsntOne`:** `LowerRoman`, then `Decimal` from 5. The catalog's raw `/PageLabels` is `/Nums [0 {/S /r} 2 {/S /D /St 5}]`, with no `/St` in the first range.
    - **`AFirstSetWithoutPageNumbersGetsADecimalRange`** (Review Focus 1): two pages without the call, then `LowerRoman`. `/Nums` is `[0 {/S /D} 2 {/S /r}]`, and PDFium reads `1`, `2`, `i`, `ii`.
    - **`ARestartInTheSameFormatIsANewRange`** (Review Focus 2): `Decimal`, then `Decimal`: `/Nums [0 {/S /D} 2 {/S /D}]`.
    - **`ADocumentWithoutPageNumbersHasNoPageLabels`:** the catalog has no `/PageLabels`.
  - **`LayoutEngineTests`:**
    - **`EachRunsFirstPageIsLabelled`:** a `LowerRoman` set of two pages and a `Decimal` set of one, on a `RecordingCanvas`. Page 1's calls start with `BeginPage`'s effects, then `Labels` `LowerRoman` 1; page 3 has `Labels` `Decimal` 1; page 2 has none.
    - **`WithoutARestartNoPageIsLabelled`:** a document of two sets without restarts records no `Labels` call.
  - **`ConformanceVeraPdfTests.ADocumentWithPageNumbersPasses`,** in 2b and 3b: `LowerRoman` front matter, then a `Decimal` body with a footer `PageNumber() of PageCount()`.
  - **Run:** `--filter-class` for `PageLabelsDocumentTests`, `LayoutEngineTests` and `ConformanceVeraPdfTests`. **Expected:** a build failure on `Pdfium.PageLabels` and the `Labels` call.
- [ ] **Step 2: implement** rulings 8 and 9.
- [ ] **Step 3: the tests pass.** Then the suite, in Release, and the ten gate hashes against `scratchpad/p36/gate-hashes-eec9d00.txt`: all OK.
- [ ] **Step 4:** commit `#137 write the page labels`.

### Task 4: the records

- [ ] **Step 1:** the execution log `docs/releases/0.8.0/execution-logs/2026-12-08-issue-137-numbering.md`, in the earlier logs' form: the approval, each task's red, green and suite results, the rulings, the review, and its fixes.
- [ ] **Step 2:** ruling 11's records: #142's CI run in #136's log, and #137's row in the 0.8.0 index, in review, with links to this plan and the log.
- [ ] **Step 3:** commit `#137 record page numbering and labels`, with this plan.
