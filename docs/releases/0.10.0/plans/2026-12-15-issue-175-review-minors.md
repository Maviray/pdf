# P3.17 Review minors: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a heading, section, tally or link whose content a `ShowWhen` hides, one wrapper down or deeper, records nothing on that page. The outline is written in linear time, with a test of every entry's links. The two tests #135 and #131 left missing are added.

**Architecture:**
- **The search.** Each element that holds one child names it through a new internal `Element.OnlyChild`. `ShowWhen.HidesContent` walks down that chain from an element's child, and stops at the first element that holds none or several. The four elements ask it in place of today's direct-child check.
- **The outline.** `OutlineWriter` notes each item's place among its siblings as it adds the item, in place of `List.IndexOf`. Its bytes don't change.
- **The missing tests** pin behaviour that is already right. Each is shown to catch a mutant.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler for reading the documents back.

**Spec:** [P3 Transformations and layouts](../specs/2026-12-14-p3-transformations-layouts-design.md):
- MN-01, MN-02 and MN-03;
- RG-01, and its one exception.

Work item [#175](https://github.com/Maviray/pdf/issues/175). Branch `feature/175-review-minors`, cut from `develop` at `110ab69`, the merge of the spec in [#174](https://github.com/Maviray/pdf/pull/174). Worktree `scratchpad/w317`.

## Global Constraints

- **Nothing changes for a document without MN-01's case** (RG-01). Such a document is written byte for byte as on `110ab69`. MN-01's case is a `ShowWhen` that hides content one element or more inside a heading, section, tally or link.
- **The twelve gate files keep 0.9.0's SHA-256 values:**
  - the ten gate files;
  - the navigation sampler, `31658a95…`;
  - the paragraph sampler, `fe0e956f…`.

  The list is `scratchpad/p090/expected.txt`. The allocation guard keeps its ceilings.
- **No public API changes,** so `PublicApi.txt` stays as it is. `Tally`'s XML documentation changes, because it states today's rule.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - a test's source escapes every non-ASCII character. Escapes are written by script, and the file is checked with `LC_ALL=C grep -c '[^ -~]'`;
  - clean-room.

  Each task ends with one commit, `#175 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w317` and `LOGDIR` to `scratchpad/p317`. A class is picked with `--filter-class <full name>`.
- **The baseline** on `110ab69`, in Release, passes 3,341 of 3,341, and all twelve gate files match `expected.txt`.

## Rulings made while planning

1. **The search:**
   - `Element` gains `internal virtual Element? OnlyChild => null`: the one child of an element that holds one child, and null for one that holds none or several;
   - twelve elements return their child:
     - `Align`, `Background`, `Border`, `Padding` and `SizeLimit`;
     - `KeepTogether` and `RequireSpace`;
     - `LinkElement`, `SectionElement`, `HeadingElement` and `Tally`;
     - `ShowWhen`;
   - `ShowWhen` gains `internal static bool HidesContent(Element content, PageContext page)`. It goes from `content` down through `OnlyChild`, and returns true at the first `ShowWhen` whose `Hides(page)` is true;
   - `HeadingElement`, `SectionElement`, `Tally` and `LinkElement` call it with their child, in place of today's check. `HeadingElement.Child`, `SectionElement.Child` and `HeadingElement.Unchained` go, because `OnlyChild` does their work.
2. **A `ShowWhen` that shows is passed through.** MN-01's list doesn't name `ShowWhen`. But one that shows is its child, so a deeper one that hides still hides the content.
3. **What isn't searched:**
   - `DefaultTextStyle` and a content component build no element of their own, so they are passed through already.
   - `Slot` sits only under elements of several children (a Column, a Row, a table's row, Layers, and a text's inline elements), a contents entry and the page parts. It ends the search, as they would.
   - `PageComponent` isn't on MN-01's list, and it builds its child again on each page. It ends the search.
4. **What else follows from MN-01** (BK-01, LK-01, LK-03):
   - a section whose content a deeper `ShowWhen` hides has no place, so a link or a `PageNumberOf` span to it is refused, as one to a section never drawn is;
   - a heading whose content is hidden that way has no contents entry.

   Such a document saved before this change, and now it throws. RG-01 allows this. No gate file has the case.
5. **The outline:** `OutlineWriter` fills an `int[] position` in the loop that finds parents, with each item's index among its siblings as it is added. `IndexOf` goes. There is no timing test, because a time bound fails at random on CI runners. The structure test and the navigation sampler's hash pin the bytes.
6. **The outline's reader:**
   - a test record, `PdfOutlineLinks(string Title, string? Parent, string? Prev, string? Next, string? First, string? Last, int? Count)`, in its own file under `Validation`. Each reference is given as its item's title, and the outline dictionary as `Outlines`;
   - `PdfNavigation.OutlineLinks(string path)` returns the outline dictionary first, then every item depth first, as `Outline` walks them.
7. **The large PNG:** the finding's shape from `RowsTheDataCantHoldAreRefusedBeforeTheyAreAllocated`, with the 5 bytes `0x79 0x9C 1 2 3` as its image data. That is a header whose check bits fail, as in `AZlibHeaderPngDoesntAllowIsDamaged`:
   - its rows hold 134,217,730 bytes;
   - its data can inflate to at most 5,160;
   - so the row bound fails it too, if it runs first.
8. **Tests that pass at once:** the tests of MN-02 and MN-03, and the test that the search stops at several children, pin behaviour that is already right. Each is shown to catch a mutant, and each mutant is restored and its file touched before the next.

## Review Focus

1. **A link to a section whose content a deeper `ShowWhen` hides** is refused with LK-03's message, as one to a section hidden directly is (Task 1).
2. **A `PageNumberOf` span naming such a section** is refused in the same way (Task 1).
3. **A heading in a header, hidden one wrapper down on page 1 only,** has one bookmark, to page 2 (Task 1).
4. **A contents page** leaves out a heading whose content a deeper `ShowWhen` hides (Task 1).
5. **A wrapper above a container of several children:** in `Heading(...).Padding(5).Column(...)` with one hidden item, the heading keeps its bookmark (Task 1).

---

### Task 1: Hidden content through single-child elements

**Files:**
- Modify:
  - `src/Maviray.Pdf/Layout/Element.cs`;
  - `src/Maviray.Pdf/Elements/ShowWhen.cs`, `Align.cs`, `Background.cs`, `Border.cs`, `Padding.cs`, `SizeLimit.cs`, `KeepTogether.cs` and `RequireSpace.cs`;
  - `src/Maviray.Pdf/Elements/HeadingElement.cs`, `SectionElement.cs`, `Tally.cs` and `LinkElement.cs`, with their summaries;
  - `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, for `Tally`'s summary.
- Create: `tests/Maviray.Pdf.Tests/Fluent/HiddenContentDocumentTests.cs`.

**Interfaces:**
- Produces:
  - `internal virtual Element? OnlyChild` on `Element`;
  - `internal static bool ShowWhen.HidesContent(Element content, PageContext page)`.

- [ ] **Step 1: the failing tests,** in `HiddenContentDocumentTests`. The pages are A4 with 50 pt margins, the fonts are Noto Sans at 10 pt, and the settings are deterministic, as in `TallyDocumentTests`.
  - **`Wrappers`,** a `TheoryData<string>` of 14 names: `Padding`, `AlignCenter`, `Width`, `MinHeight`, `Border`, `Background`, `DefaultTextStyle`, `KeepTogether`, `RequireSpace`, `Hyperlink`, `Section`, `Heading`, `Tally` and `ShowWhen`.
  - **A helper,** `Through(IContainer container, string wrapper)`, which returns the container inside:
    - `Padding(5)`, `AlignCenter()`, `Width(50)` or `MinHeight(5)`;
    - `Border(1, Color.FromHex("#000000"))` or `Background(Color.FromHex("#EEEEEE"))`;
    - `DefaultTextStyle(style => style.FontSize(9))`;
    - `KeepTogether()` or `RequireSpace(10)`;
    - `Hyperlink("https://example.com/")`, `Section("inner")`, `Heading("Inner", 2)` or `Tally("m", 1m)`;
    - `ShowWhen(_ => true)`.
  - **Four theories over `Wrappers`.** Each puts the element in a Column's first item, then `Through`, then `ShowWhen(_ => false)`, then the content. A second item holds `Height(10)`.

    | Theory | The first item | It checks |
    | --- | --- | --- |
    | `AHeadingWhoseContentIsHiddenDeeperHasNoBookmark` | `Heading("Hidden")`, then `Height(10)` | The catalog has no `/Outlines` and no `/PageMode` |
    | `ASectionWhoseContentIsHiddenDeeperHasNoPlace` | `Section("s")`, then `Height(10)` | `PdfNavigation.Destinations` is empty |
    | `ATallyWhoseContentIsHiddenDeeperAddsNothing` | `Tally("n", 5m)`, then `Text("versteckt")`; the second item is `Tally("n", 2m).Text("sichtbar")`, and the footer is a private `Printed("n")` component, as in `TallyDocumentTests` | poppler's text holds `n=2` |
    | `ALinkWhoseContentIsHiddenDeeperHasNoAreaAndNoTarget` | `Link("nowhere")`, then `Height(10)` | Saving doesn't throw, and `PdfNavigation.Links` is empty |
  - **`AHiddenChildAmongSeveralLeavesTheHeading`,** over `Column`, `Row`, `Table`, `Layers` and `Text`. The content is `Heading("Shown").Padding(5)` (Review Focus 5), then the container, holding one child behind `ShowWhen(_ => false)` and one shown:
    - **Column:** two items of `Height(10)`.
    - **Row:** two `Flex()` items of `Height(10)`.
    - **Table:** `Columns(columns => columns.Flex().Flex())`, and two cells of `Height(10)`.
    - **Layers:** a `Layer()` and the `Main()` of `Height(10)`.
    - **Text:** `Span("Shown")`, and an `Inline()` of `Width(5).Height(5)`.

    It checks one bookmark, `Shown`.
  - **Review Focus 1, `ALinkToASectionHiddenDeeperIsRefused`:**
    - the items are `Section("b").Padding(5).ShowWhen(_ => false).Height(10)` and `Link("b").Width(10).Height(10)`;
    - `ToBytes` throws `LayoutException`, with the message `Page 1 > Content > Column > Item 2 > Link: no section named 'b' is drawn in the document.`
  - **Review Focus 2, `APageNumberOfASectionHiddenDeeperIsRefused`:**
    - the same section, and an item `Text(text => text.PageNumberOf("b"))`;
    - `LayoutException`, whose message starts with `Page 1 > ` and ends with `no section named 'b' is drawn in the document.`
  - **Review Focus 3, `AHeaderHeadingHiddenDeeperOnPageOneIsBookmarkedOnPageTwo`:**
    - three pages of `Height(10)` items with page breaks, as `HeadingDocumentTests.ThreePages` builds them;
    - the header is `Heading("Running").Padding(2).ShowWhen(info => info.Number > 1).Height(10)`;
    - the outline is one item, `("Running", 2)`.
  - **Review Focus 4, `AContentsPageLeavesOutAHeadingHiddenDeeper`:**
    - the items are `TableOfContents()`, `Heading("Shown").Height(10)` and `Heading("Hidden").Padding(5).ShowWhen(_ => false).Height(10)`;
    - poppler's text holds `Shown`, and doesn't hold `Hidden`.
- [ ] **Step 2: run** `--filter-class Maviray.Pdf.Tests.Fluent.HiddenContentDocumentTests`. **Expected:**
  - the four theories fail, except the cases that pass today:
    - `DefaultTextStyle` in all four;
    - `Section` in the heading theory and `Heading` in the section theory, which today's chained check finds;
  - `AHiddenChildAmongSeveralLeavesTheHeading` passes;
  - Review Focus 1 to 4 fail.
- [ ] **Step 3: implement** by rulings 1 to 3:
  - the summaries of `HeadingElement`, `SectionElement`, `Tally` and `LinkElement` name MN-01's rule in place of "right inside";
  - `Tally`'s public summary in `ContainerExtensions` says: "A condition around the tally, or inside it through containers that hold one child, such as a padding, a border or a link, hides its amount with its content. A condition inside a container of several children, such as a Column, hides only the content."
- [ ] **Step 4: run the class again.** **Expected:** all of it passes.
- [ ] **Step 5: mutants,** each restored and touched before the next. Each must turn a test red:
  - **`Column` gives its first item as `OnlyChild`, and `Slot` its child:** the Column case of `AHiddenChildAmongSeveralLeavesTheHeading`.
  - **`ShowWhen.OnlyChild` is null:** the `ShowWhen` case of the four theories.
- [ ] **Step 6: the suite passes,** in Release. All twelve gate files match `expected.txt`.
- [ ] **Step 7:** commit `#175 find a hidden ShowWhen through single-child elements`.

### Task 2: The outline in linear time

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Validation/PdfOutlineLinks.cs`.
- Modify:
  - `tests/Maviray.Pdf.Tests/Validation/PdfNavigation.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/HeadingDocumentTests.cs`;
  - `src/Maviray.Pdf/Writer/OutlineWriter.cs`.

**Interfaces:**
- Produces: `PdfNavigation.OutlineLinks(string path)`, returning `IReadOnlyList<PdfOutlineLinks>` (ruling 6).

- [ ] **Step 1: the test,** `EveryBookmarkLinksToItsParentSiblingsAndChildren`, in `HeadingDocumentTests`:
  - seven headings of `Height(10)`, at the levels A 1, B 3, C 2, D 1, E 2, F 2 and G 3;
  - `OutlineLinks` equals:

    | Title | Parent | Prev | Next | First | Last | Count |
    | --- | --- | --- | --- | --- | --- | --- |
    | Outlines | | | | A | D | 7 |
    | A | Outlines | | D | B | C | 2 |
    | B | A | | C | | | |
    | C | A | B | | | | |
    | D | Outlines | A | | E | F | 3 |
    | E | D | | F | | | |
    | F | D | E | | G | G | 1 |
    | G | F | | | | | |

    An empty cell is null.
- [ ] **Step 2: run** `--filter-class Maviray.Pdf.Tests.Fluent.HeadingDocumentTests`. **Expected:** it passes on today's writer (ruling 8).
- [ ] **Step 3: mutants of today's writer,** each restored and touched before the next. Each must turn the test red:
  - `/Prev` is the next sibling;
  - `/Last` is the first child;
  - a top item has no `/Parent`.

  *Correction, after the review:* every `/Prev` in this test was on a last sibling, so the first mutant was run as `/Prev` and `/Next` swapped. The review then showed that a `/Prev` of the first sibling passed every test. The fix adds H, at level 2 after G, so F has both a `/Prev` and a `/Next`, and the first mutant runs as written.
- [ ] **Step 4: implement** by ruling 5.
- [ ] **Step 5: the class passes, then the suite,** in Release. All twelve gate files match `expected.txt`.
- [ ] **Step 6:** commit `#175 write the outline in linear time, and test its links`.

### Task 3: The missing tests

**Files:**
- Modify:
  - `tests/Maviray.Pdf.Tests/Fluent/HeadingDocumentTests.cs`;
  - `tests/Maviray.Pdf.Tests/Imaging/PngImageTests.cs`.

- [ ] **Step 1: the title's line breaks.** `LineBreaksInATitleAreSpaces` gains three cases: `Payment`, then CR, U+0085 or U+2029, then `terms`. They are written as C# escapes, by script.
- [ ] **Step 2: the large PNG,** `ALargePngWithABadZlibHeaderIsntZlibData`, built by ruling 7. It expects `InvalidDataException`, with `Damaged + "its image data isn't zlib data."`.
- [ ] **Step 3: run** both classes. **Expected:** they pass (ruling 8). Both files are ASCII.
- [ ] **Step 4: mutants,** each restored and touched before the next. Each must turn a test red:
  - **the title's line endings replaced as CR LF and LF only:** the CR, U+0085, U+2028 and U+2029 cases;
  - **`PngRows`' row bound moved above `CheckZlibHeader`:** the new PNG test, with "ends before its last row".
- [ ] **Step 5: the suite passes,** in Release.
- [ ] **Step 6:** commit `#175 test a title's line breaks, and a large PNG with a bad zlib header`.

### Task 4: The records

- [ ] **The log:** `docs/releases/0.10.0/execution-logs/2026-12-15-issue-175-review-minors.md`, written as P3.16's is, with:
  - each task's red and green;
  - the mutants;
  - RG-01's comparison;
  - the review, every ruling, and the deferred minors.
- [ ] **The 0.10.0 index:**
  - the spec's row marks it approved on 2026-12-14, in #174, merged as `110ab69`. Its CI run, 49416042944, passed, and the run on its CI record, 49416914274, on `97a6019`, passed too;
  - rows for #175 to #181, with #175 in review.
- [ ] **The spec's status line:** approved, 2026-12-14, in #174.
- [ ] **Commit** `#175 record the review minors`. The CI record follows the pull request's runs.
