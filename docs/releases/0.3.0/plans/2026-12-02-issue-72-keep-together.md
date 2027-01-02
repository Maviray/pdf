# P2.8 Keep-together: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** content moves to the next page whole when it would split, or when too little of the page is left for it. Content that no page can hold splits anyway, with the diagnostic `KeepTogetherBroken` (TB-01, TB-07, TB-08, TB-09).

**Architecture:**
- **`KeepTogether`** and **`RequireSpace`** are elements with one child. Each turns its child's measurement into `None` where TB-07 says. Once the child has drawn part of itself, it acts as its child.
- **`PageContext`** says whether keep-together is relaxed on its page, and the elements read it (ruling 1).
- **The paging loop** measures the content again, relaxed, when it is `None` on a page (TB-08). The elements raise the diagnostic when they draw on such a page (ruling 3).
- **The fluent API** adds `KeepTogether()`, `RequireSpace(height)` and `RequireSpace(height, unit)`, and `DiagnosticKind.KeepTogetherBroken`.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler.

**Spec:** [P2 Tables](../specs/2026-12-02-p2-tables-design.md), decisions TB-01, TB-07, TB-08 and TB-09; L-03, L-04 and L-14 of the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md). Work item [#72](https://github.com/Maviray/pdf/issues/72). Branch `feature/72-keep-together`, cut from `develop` at `9db1fc9`, the merge of #75.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- No public name copies another library's: `KeepTogether` and `RequireSpace`, not `ShowEntire` and `EnsureSpace` (L-02).
- The element protocol is L-03's, unchanged: `Measure` has no side effects.
- Every comparison of a length with its space goes through `LayoutTolerance.Fits`, and lengths in messages through `LayoutErrors.Length`.
- A document without a table, `KeepTogether` or `RequireSpace` is written byte for byte as in 0.2.0 (TB-09). The log compares the hello-world, fonts and text gate files with the SHA-256 values of the [0.2.0 index](../../0.2.0/README.md).
- Each task ends with one commit, subject `#72 <summary>`. The records are the last commit.

## Rulings made while planning

1. **Relaxing is a property of the page:** `PageContext.KeepTogetherRelaxed`. TB-08 asks for no state in the elements, and every element already gets the page.
2. **Only the content is measured and drawn relaxed.** A page's header and footer must fit in full either way, and relaxing changes nothing for an element that fits in full.
3. **The diagnostic is raised from `Draw`:** the first draw on a relaxed page, in the render pass, which is the only pass with a sink. `Measure` has no side effects (L-03). Each element raises it at most once, because after its first draw it acts as its child.
4. **`RequireSpace` raises it only where it would have been `None`:** with less than its height and a child that doesn't fit fully, both judged at the size it is drawn at. With less than its height alone, it would also raise for a child that fits in less, which it never moves.
5. **The messages,** which the diagnostic's path and page complete:
   - `KeepTogether`: `its content doesn't fit on one page, so it splits across pages.`
   - `RequireSpace`: `it requires 900 pt, more than the page has for it, so its content starts here anyway.`
6. **The `None` of `KeepTogether` and `RequireSpace`** has the element as its source, its space, and no reason. On a page where nothing is drawn, the relaxed measurement replaces it, so its message never shows.
7. **`ElementContract.Check` takes a `PageContext`** in an overload, so the elements are checked strict and relaxed.

## Review Focus

1. **A `KeepTogether` in the first row below a table's header** splits relaxed, under the header, on the page where it starts (Task 2).
2. **A `KeepTogether` in a Row's `Auto` item** moves the whole Row to the next page (Task 2).
3. **A document with a page count** raises the diagnostic once, though layout passes run first (Task 2).
4. **A `KeepTogether` around a long table with a header** splits once, and the header still heads every page (Task 2).
5. **A `RequireSpace` drawn smaller than the space it was measured in** may raise the diagnostic when its child splits just short of its height on a relaxed page. That follows from ruling 4. The reviewer checks that nothing else reaches it.

---

### Task 1: The elements

**Files:**
- Create: `src/Maviray.Pdf/Elements/KeepTogether.cs`, `RequireSpace.cs`
- Modify: `src/Maviray.Pdf/Layout/PageContext.cs`
- Test: `tests/Maviray.Pdf.Tests/Elements/KeepTogetherTests.cs`, `RequireSpaceTests.cs`, `tests/Maviray.Pdf.Tests/Layout/ElementContract.cs`, `PageContextTests.cs`

**Interfaces, produced:**
- `PageContext(int pageNumber, int pageCount, bool isRenderPass, DiagnosticSink? diagnostics = null, bool keepTogetherRelaxed = false)`, with `bool KeepTogetherRelaxed` and `PageContext Relaxed()`, a copy with it true.
- `internal sealed class KeepTogether(Element child) : Element`, named `KeepTogether`.
- `internal sealed class RequireSpace(double height, Element child) : Element`, named `RequireSpace`. `height` is zero or more and finite, or it throws `ArgumentOutOfRangeException`.
- Both have `ShowsPageCount` as their child's, and a `_started` flag that `Draw` sets and `Reset` clears.

| | Measure, strict and not started | Otherwise |
| --- | --- | --- |
| `KeepTogether` | The child's, but `Partial` is `None` | The child's |
| `RequireSpace(h)` | `None` when `!Fits(h, height)` and the child isn't `Full` there; else the child's | The child's |

- [ ] **Step 1: the failing tests.** On `Strict = new PageContext(1, 1, true)` and `Strict.Relaxed()`, at `(495, 742)` unless said. `Lines(n)` is `SplittingBlock("Lines", 100, 10, n)`.
  - `PageContextTests.RelaxedKeepsEverythingElse`: number, count, render pass and sink are kept, and only `KeepTogetherRelaxed` changes.
  - `KeepTogetherTests`:
    - `AChildThatFitsIsMeasuredAsItself`: `FixedBlock(100, 300)` gives `Full`, `(100, 300)`.
    - `AChildThatWouldSplitIsNone`: `Lines(100)` gives `None`, source path `KeepTogether`, space `(495, 742)`.
    - `RelaxedItIsItsChild`: `Lines(100)` gives `Partial`, `(100, 740)`, source path `KeepTogether > Lines`.
    - `OnceItsChildHasDrawnPartOfItselfItIsItsChild`: after a relaxed draw of `Lines(100)`, strict gives `Full`, `(100, 260)`. With `Lines(200)` it gives `Partial`.
    - `ResetForgetsThatItStarted`: after the relaxed draw and `Reset`, strict gives `None`.
    - `InAColumnItMovesToTheNextPageWhole`: generated on pages of 595 × 842 with margins of 50, a Column of `FixedBlock(495, 500)` and `KeepTogether(Lines(30))`. Page 1 has the block only, and page 2 has 30 lines, the first at y 50.
    - `AroundATableItMovesTheWholeTable`: as above, with `FixedBlock(495, 600)` and a `KeepTogether` around a table `[Fixed 100]` of ten `Probe(10, 20)`. Page 2 has the ten rows at y 50 to 230.
    - `ItSatisfiesTheElementContract`: `KeepTogether(Lines(30))` at `(495, 742)`, `(200, 95)` and `(495, 15)`, strict and relaxed.
  - `RequireSpaceTests`:
    - `WithLessThanItsHeightAndAChildThatDoesntFitItIsNone`: `RequireSpace(200, Lines(30))` at `(495, 150)` gives `None`, source path `RequireSpace`. At `(495, 250)` it gives `Partial`, `(100, 250)`.
    - `AChildThatFitsInLessIsMeasuredAsItself`: `RequireSpace(200, FixedBlock(100, 100))` at `(495, 150)` gives `Full`, `(100, 100)`.
    - `AHeightOfZeroNeverMovesIt`: `RequireSpace(0, Lines(30))` at `(495, 15)` gives `Partial`, `(100, 10)`.
    - `RelaxedItIsItsChild`, `OnceItsChildHasDrawnPartOfItselfItIsItsChild` and `ResetForgetsThatItStarted`, as for `KeepTogether`, around `Lines(30)`. The relaxed draw is at `(495, 150)`. After it, strict at `(495, 100)` gives `Partial`, `(100, 100)`. After `Reset`, strict at `(495, 150)` gives `None`.
    - `AHeightThatFillsTheSpaceExactlyIsMet`, for the mutant below.
    - `InAColumnItStartsOnTheNextPage`: a Column of `FixedBlock(495, 600)` and `RequireSpace(200, Lines(30))`. Page 1 has the block only. With `RequireSpace(100, …)`, page 1 has the block and 14 lines.
    - `ABadHeightThrows`: −1, NaN and ∞ each throw, naming `height`.
    - `ItSatisfiesTheElementContract`, as for `KeepTogether`, with `RequireSpace(200, Lines(30))`.
- [ ] **Step 2:** run `--filter-class` on the three test classes. Expected: the build fails, then, on stubs that return the child's measurement, the assertions do.
- [ ] **Step 3: implement.** The `None` is `Measurement.None(this, available)` (ruling 6). `Draw` passes through, then sets `_started`.
- [ ] **Step 4:** the tests pass. Mutants, each failing a test:
  - `KeepTogether` without `_started`;
  - `Reset` that keeps `_started`;
  - relaxing ignored;
  - `RequireSpace` `None` whenever it has less than its height;
  - `RequireSpace` comparing without the tolerance. `RequireSpaceTests.AHeightThatFillsTheSpaceExactlyIsMet` catches it: `RequireSpace(0.1 + 0.2, SplittingBlock("Thin", 100, 0.1, 30))` at `(495, 0.3)` gives `Partial`.

  The suite. Commit `#72 keep content together, and require space before it`.

### Task 2: Relaxing on a page that can't be kept together

**Files:**
- Modify: `src/Maviray.Pdf/Layout/LayoutEngine.cs`, `DiagnosticSink.cs`, `src/Maviray.Pdf/Fluent/DiagnosticKind.cs`, `Diagnostic.cs`, `src/Maviray.Pdf/PublicApi.txt`, and the two elements
- Test: `tests/Maviray.Pdf.Tests/Layout/KeepTogetherPagingTests.cs`, `DiagnosticSinkTests.cs`

**Interfaces:**
- Consumes: Task 1's elements and `PageContext.Relaxed()`.
- Produces:
  - `DiagnosticKind.KeepTogetherBroken`, documented as "Content in a `KeepTogether` that no page can hold, or a `RequireSpace` that asks for more than a page has, so the content splits where it is instead. Reported once for each, on the page where its content starts.";
  - `DiagnosticSink.KeepTogetherBroken(string path, int page, string message)`, which passes each one on, with no dedupe (ruling 3);
  - `RunPage`: when the content is `None`, it is measured again on `page.Relaxed()`. If it is still `None`, L-04's error is that measurement's. Otherwise the content is drawn on the relaxed page. The header and footer keep the strict page (ruling 2).
- The elements' `Draw`, on a relaxed page and not started, before drawing: `KeepTogether` raises when its child is `Partial` at the draw size, and `RequireSpace` when it would be `None` there strictly (ruling 4). The path is `Page n > ` and the element's path, and the messages are ruling 5's.
- The docs of `Diagnostic` and `DiagnosticSink` name the third kind.

- [ ] **Step 1: the failing tests.** Generated as Task 1's Column tests, with a sink that collects. Diagnostics are (kind, path, page, message).
  - `DiagnosticSinkTests.KeepTogetherBrokenIsPassedOnEachTime`.
  - `KeepTogetherPagingTests`:
    - `ContentThatCantBeKeptTogetherSplitsAndIsReported`: `KeepTogether(Lines(100))` gives pages of 74 and 26 lines, and one diagnostic: `(KeepTogetherBroken, "Page 1 > Content > KeepTogether", 1, "its content doesn't fit on one page, so it splits across pages.")`.
    - `RelaxingLastsOnePage`: a Column of `KeepTogether(Lines(100))` and `KeepTogether(SplittingBlock("Next", 100, 10, 50))`. Page 2 has 26 lines, and page 3 the 50 of `Next`. One diagnostic.
    - `ContentThatStillDoesntFitFailsAsBefore`: `KeepTogether(FixedBlock("Big", 10, 800))` throws `Page 1 > Content > KeepTogether > Big: it can never fit. The space is 495 × 742 pt, and it needs 10 × 800 pt.`
    - `NestedOnesRelaxAtOnce`: `KeepTogether(Column(KeepTogether(Lines(100))))` gives two pages, and two diagnostics, the outer first: `Page 1 > Content > KeepTogether`, then `Page 1 > Content > KeepTogether > Column > Item 1 > KeepTogether`.
    - `ARequireSpaceNoPageHasIsReported`: `RequireSpace(900, Lines(100))` gives pages of 74 and 26 lines, and `(KeepTogetherBroken, "Page 1 > Content > RequireSpace", 1, "it requires 900 pt, more than the page has for it, so its content starts here anyway.")`.
    - `OnARelaxedPageOneThatFitsIsNotReported`: a Row of `Flex(KeepTogether(Lines(100)))` and `Flex(KeepTogether(FixedBlock(10, 100)))` gives one diagnostic, the first's.
    - `WithAPageCountItIsReportedOnce`: a Column of `PageCountBlock("Count", _ => 10)` and `KeepTogether(Lines(100))`. The lines start on page 2, and there is one diagnostic, for page 2 (Review Focus 3).
    - `InATableRowBelowTheHeaderItSplitsRelaxed`: a table `[Fixed 100]` with header `Probe(10, 40)`, rows `Probe(10, 20)` and `Probe(10, 20)`, and a third row of `KeepTogether(Lines(100))`. Page 1 has the header and two rows. Page 2 has the header and 70 lines, page 3 the header and 30. The diagnostic is `Page 2 > Content > Table > Row 3 > Cell 1 > KeepTogether` (Review Focus 1).
    - `InARowsAutoItemItMovesTheRowWhole`: a Column of `FixedBlock(495, 600)` and a Row of `Auto(KeepTogether(Lines(20)))` and `Flex(Probe(10, 10))`. Page 2 has the 20 lines and the probe (Review Focus 2).
    - `AroundALongTableTheHeaderStillHeadsEveryPage`: `KeepTogether` around a table `[Fixed 100]` with header `Probe(10, 40)` and 100 rows of `Probe(10, 20)`. Pages have 35, 35 and 30 rows, each below the header, and there is one diagnostic (Review Focus 4).
- [ ] **Step 2:** red, implement, green. Rewrite `PublicApi.txt`. Its diff is `KeepTogetherBroken = 2` only.
- [ ] **Step 3:** mutants, each failing a test:
  - the engine not relaxing;
  - relaxing that lasts past the page;
  - the content measured relaxed but drawn on the strict page;
  - a diagnostic from each draw;
  - `RequireSpace` raising with less than its height alone;
  - the inner element raising before the outer.

  The suite. Commit `#72 split what can't be kept together, with a diagnostic`.

### Task 3: The fluent API

**Files:**
- Create: `src/Maviray.Pdf/Fluent/Nodes/KeepTogetherNode.cs`, `RequireSpaceNode.cs`
- Modify: `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, `src/Maviray.Pdf/PublicApi.txt`
- Test: `tests/Maviray.Pdf.Tests/Fluent/ContainerExtensionsTests.cs`, `KeepTogetherDocumentTests.cs`

**Interfaces, produced, public**, each returning the container of the content, as `Padding` does:
- `IContainer KeepTogether(this IContainer container)`: "Keeps the content together: when it doesn't fit in the rest of the page, it moves to the next page whole. Content that no page can hold splits anyway, and raises the diagnostic `KeepTogetherBroken`."
- `IContainer RequireSpace(this IContainer container, double height)` and `RequireSpace(this IContainer container, double height, Unit unit)`: "Starts the content on the next page unless at least this height is left on this one, or the whole content fits in less. When no page has that height, it starts anyway, and raises the diagnostic `KeepTogetherBroken`." The height goes through `Units.ToPoints`, so a bad one throws naming `height`.

- [ ] **Step 1: the failing tests.**
  - `ContainerExtensionsTests.KeepTogetherAndRequireSpaceMakeTheirElements`: the built elements are named `KeepTogether` and `RequireSpace`. `RequireSpace(200)` around `Lines(30)` at `(495, 150)` is `None`, and `RequireSpace(1, Unit.Inch)` acts as `RequireSpace(72)`. `BadLengthsThrowNamingTheParameter` adds `RequireSpace`, naming `height`.
  - `KeepTogetherDocumentTests`, with the Noto Sans test fonts, at 10 pt with a line height of 1.2, so lines are 12 pt, on A4 with margins of 20 mm:
    - `TotalsMoveToTheNextPageWhole`: 58 lines `Line nn`, then a `KeepTogether` Column of five lines `Total n`. In pdftotext, page 1 has `Line 58` and no `Total`, and page 2 has `Total 1` to `Total 5`. No diagnostic is raised.
    - `ContentTallerThanAPageSplitsWithADiagnostic`: a `KeepTogether` around 100 lines. The file passes qpdf and has 2 pages. `OnDiagnostic` gets one `KeepTogetherBroken`, at `Page 1 > Content > KeepTogether`, page 1.
- [ ] **Step 2:** red, implement, green. Rewrite `PublicApi.txt`. Its diff is the three methods only.
- [ ] **Step 3:** mutants, each failing a test:
  - `RequireSpace(height, unit)` ignoring the unit;
  - `KeepTogether()` returning the outer container.

  The suite in Debug, in Release with every validator required, and the text tests without ICU. Commit `#72 add KeepTogether and RequireSpace to the fluent API`.
- [ ] **Step 4: checked once, for the log.**
  - **Nothing changes without them:** the three gate files have the SHA-256 values of the 0.2.0 index, locally in Debug and Release, and in the pull request's CI artifact.
  - **Trimming:** an app that is fully trimmed, with a `KeepTogether` around content taller than a page and an `OnDiagnostic` handler, has no warnings, and its file passes qpdf.

### Task 4: Records

**Files:**
- Create: `docs/releases/0.3.0/execution-logs/<date>-issue-72-keep-together.md`
- Modify: `docs/releases/0.3.0/README.md`, `docs/releases/0.3.0/specs/2026-12-02-p2-tables-design.md`

- [ ] **The spec:** TB-07 takes rulings 4 and 6. TB-08 takes rulings 1 to 3 and 5, and says where `RequireSpace` is judged. TB-01's list of diagnostic kinds is unchanged.
- [ ] **The index:** #71 merged, 2026-12-02, in [#75](https://github.com/Maviray/pdf/pull/75). #72 in review, linked to its plan and log.
- [ ] **The log:** each task's commit, what differed from this plan and why, the mutants, the one-off checks with the three hashes, and the review.
- [ ] Commit `#72 add the P2.8 plan and execution log`. Then open the pull request into `develop`, and record its CI run.
