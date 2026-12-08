# P3.8 The contents page: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `TableOfContents()` lists the document's headings, with dot leaders and page numbers, each entry a link to its heading. `PageNumberOf(name)` shows a section's page. Both are settled by layout passes. A document that uses neither is written as before, byte for byte, with the same passes.

**Architecture:**
- **What a pass learns, the next pass is given.** P3.6's `NavigationRecorder` already records each section's page. It now also keeps each heading's title, level, section, page and top. The engine hands the recorder of the pass before to every page, as `PageContext.Known`. The passes settle when one ends with the sections and headings it was given, as well as CO-04's values.
- **A heading's top in a layout pass.** The layout passes draw on the null canvas, which keeps no offsets, so a heading there has no position. When a document lists places, its layout passes draw on a `PlaceCanvas` instead: it draws nothing, but keeps the offsets and each page's height, so a heading reports its top as it does in the render pass.
- **The contents element** builds one entry per listed heading from `Known`. Each entry is three Text elements:
  - the title, which wraps;
  - the page number, flush right;
  - a dot leader between them, set at a fixed pitch measured from the right edge.

  The entry links to its heading's section, or to an explicit destination on the heading's page. That page may come later, so the writer reserves its object number.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; poppler, qpdf's JSON and veraPDF through the existing validators.

**Spec:** [P3 Links, bookmarks, contents and page numbering](../specs/2026-12-07-p3-navigation-design.md): NV-01's `TableOfContents`, `TableOfContentsBuilder` and `PageNumberOf`; TC-01, TC-02; LK-03 and LK-04 for `PageNumberOf` and the entries' links; RG-01.

Work item [#136](https://github.com/Maviray/pdf/issues/136). Branch `feature/136-contents`, cut from `develop` at `97106b9`. It builds on P3.6, merged in [#139](https://github.com/Maviray/pdf/pull/139), and P3.7, merged in [#140](https://github.com/Maviray/pdf/pull/140). Numbers in a page's own format (`iii`, `A`) are P3.9's: here every number is decimal, as `PageNumber()` is today.

## Global Constraints

- **Nothing changes for a document without a contents element or a `PageNumberOf` span** (RG-01): it is written byte for byte as on `97106b9`, and runs the same passes. The ten gate files keep the SHA-256 values in P3.6's plan, which are 0.7.0's gate's.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member;
  - `PublicApi.txt` lists the public API;
  - clean-room.
  - Each task ends with one commit, `#136 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree. The baseline on `97106b9`, in Release, passes 2,895 of 2,895.

## Rulings made while planning

1. **The public calls** (NV-01). Each check runs at the call.
   - **`IContainer.TableOfContents()` and `TableOfContents(Action<TableOfContentsBuilder> configure)`:**
     - return `void`: a contents element is a leaf, as an image is;
     - `configure` runs at the call;
     - a null `configure` throws `ArgumentNullException`.
   - **`TableOfContentsBuilder`:** each call returns the builder.
     - **`Levels(int count)`:** outside 1 to 6, it throws `ArgumentOutOfRangeException` with `ParamName` `count`: `A contents lists 1 to 6 levels.`
     - **`Indent(double indent)`, `Indent(double indent, Unit unit)`, `Spacing(double spacing)` and `Spacing(double spacing, Unit unit)`:** go through `Units.ToPoints`, so a negative or non-finite length throws `ArgumentOutOfRangeException` with `A length must be zero or more, and finite.`
     - **`Level(int level, Func<TextStyle, TextStyle> style)`:**
       - a level outside 1 to 6 throws `ArgumentOutOfRangeException` with `ParamName` `level`: `A heading's level is 1 to 6.`;
       - a null `style` throws `ArgumentNullException`;
       - a function that returns null throws `ArgumentException`: `The style function returned null.`
       - The function is called at once with `new TextStyle()`, as `PageBuilder.DefaultTextStyle` does. A later call for the same level replaces the earlier one.
   - **`TextBuilder.PageNumberOf(string name)`:** returns a `TextSpanBuilder`. It checks the name with `SectionName.Check(name, nameof(name))`, so it gives P3.6's error.
2. **Which documents run passes, and what settles them** (TC-02):
   - **Listing places.** `LayoutNeeds.Places` is set by a contents node, and by a Text node with a `PageNumberOf` span. It reaches the engine as `PageSet.ListsPlaces`.
   - **When passes run:** when a set lists places, shows the page count, or uses page information.
   - **The cap:** 4 passes when a set lists places or uses page information, and 3 otherwise.
   - **When places are found:** when a set lists places or uses page information, since a page component may compose either. Their layout passes draw on a `PlaceCanvas` (ruling 3).
   - **When places are compared** (corrected after the review, Important 1):
     - when a set lists places;
     - when either of the last two passes measured a contents element or a `PageNumberOf` span, which a page component may have composed. Each marks its pass's recorder.
     - Comparing them whenever a set used page information, as this plan first had it, made a page-information document with a heading throw at the cap when CO-04's values settled only at the fourth pass. Nothing listed the heading, and `97106b9` generated it.
   - **What is compared:**
     - each section's page;
     - the headings in order: each one's title, level, section and page.
   - **The top isn't compared.** The render pass is given the last pass's tops. It draws as the last pass drew, so those are its own tops.
3. **Places in the layout passes:**
   - **`PlaceCanvas`,** in `Drawing`, is the layout passes' canvas when places are compared. It counts pages, and keeps each page's height and the offsets. Its `AddHeading` records a `PlacedHeading(Title, Level, Section, Page, Top)` in the pass's recorder. The top is in PDF space, as `PdfCanvas` gives it. Every other call draws nothing.
   - **The skip checks:**
     - `HeadingElement` keeps skipping only on the `NullCanvas`.
     - `SectionElement` and `LinkElement` skip on the `NullCanvas` or a `PlaceCanvas`. A section's page comes from `Place` already.
   - **`NavigationRecorder`:**
     - it keeps its places in drawing order, in an `OrderedDictionary`;
     - it gains `int? PageOf(string name)`, `void HeadingPlaced(PlacedHeading heading)`, `IReadOnlyList<PlacedHeading> Headings`, `bool SamePlaces(NavigationRecorder other)`, and `static string? Changed(IReadOnlyList<NavigationRecorder> ended)`, which gives ruling 4's reason;
     - after the review, `bool ListsPlaces` and `void MarkListsPlaces()`, for ruling 2.
   - **`PageContext.Known`:** the recorder the pass before ended with, or null in the first pass. `Relaxed` keeps it.
4. **When the passes don't settle** (TC-02):
   - **The order of the checks:**
     - when places are compared: headings, sections, then 0.7.0's order (the page count, the sets' last pages, the tallies);
     - otherwise: 0.7.0's order only (corrected after the review, with ruling 2).
     - The tallies check runs only when a page's tallies changed. Today it assumes one did.
   - **The messages:**
     - **A heading:** `Document: the heading '{title}' keeps changing the layout: the passes ended it on pages 2, 1, 2 and 1.`
       - The heading is at the first index where the last two passes' headings differ, when both passes have one there with the same title and level.
       - Each pass gives the page of its heading at that index, or `none`.
     - **The headings otherwise:** `Document: the document's headings keep changing the layout.`
     - **A section:** `Document: the section '{name}' keeps changing the layout: the passes ended it on pages 2, 1, 2 and 1.`
       - The section is the first name whose page differs: in the last pass's drawing order, then in the order of the pass before.
       - A pass that didn't draw it gives `none`.
5. **`PageNumberOf`** (TC-02, LK-03):
   - **The run:** `TextRunKind.PageNumberOf`, with the name in `TextRun.Text`.
   - **What it shows:** `Known.PageOf(name)`. In the first pass, and for a name the pass before didn't draw, it shows the page it is drawn on. The number is decimal, for now.
   - **Preparing:** a Text element with such a span prepares again when the page or `Known` changes. Other Text elements keep their key.
   - **Reporting:** it reports `Linked(name, this, page)` on the page that draws the span's first character. So a name no section has gives P3.6's error with that page's path.
6. **The contents element** (TC-01):
   - **`TableOfContentsElement`,** named `TableOfContents`:
     - **Its entries:** they are made from `Known.Headings`, down to its depth, and named `Entry n` from 1. They are made again when `Known` changes.
     - **No entries:** without `Known`, or with no heading to list, it is `Full` at 0 × 0 and draws nothing.
     - **Placing entries:** it places them as a column does, without slots. It starts from its cursor, with its spacing between two entries on one page, and never splits an entry. It is `Full`, `Partial`, or `None` when its first remaining entry doesn't fit.
   - **`ContentsEntry`** holds three Text elements, as its children, so their paths are `Entry n > Text`:
     - the title, with orphans and widows 1;
     - the page number;
     - the leader, made when the entry draws, since its dot count depends on the width.
   - **The style:** each Text runs in its level's style, over the style where the contents stands (L-08). The title is kerned and ligated, falls back, and raises diagnostics, as any text does.
   - **`TextElement.LayoutAt`:** the lines the element has from its cursor at a width, its private `Layout`, now internal. The entry needs the title's last line and the number's baseline.
7. **An entry's geometry** (TC-01).
   - **Measured,** with fontTools: Noto Sans's full stop is 0.268 em wide (0.281 em in bold), and every digit is 0.572 em.
   - **The terms:**
     - `W`: the entry's width;
     - `s`: its font size;
     - `d`: the full stop's advance in its style;
     - `nw`: the number's width;
     - `x_t`: the end of the title's last line.
   - **The pitch** `p` is max(0.5 · `s`, `d`): 6 pt at 12 pt.
   - **The title** wraps at max(0, `W` − indent · (level − 1) − `nw` − 4`p`). Four pitches is the leader's least length: one dot, with a pitch of space on each side, always fits.
   - **The dots:**
     - each dot's left edge is at `W` − k · `p`;
     - k runs from ceil((`nw` + `p` + `d`) / `p`) to floor((`W` − `x_t` − `p`) / `p`);
     - a value within `LayoutTolerance` of an integer counts as that integer.
     - They are drawn as one span of full stops, with letter spacing (`p` − `d`) / `s` em, and with kerning and ligatures off, so no ligature or kerning pair moves a dot.
   - **The number** is at `W` − `nw`.
   - **Baselines:** the leader and the number sit on the title's last baseline.
   - **The entry's size:**
     - its height is the title's;
     - its width is `W` at a finite width;
     - at an infinite width, a Row's `Auto` item, it is the indent + the title + 4`p` + `nw`.
   - **When it fits:** the title must be `Full` at its width and the available height. Otherwise the entry is `None`, with its needed size.
   - **A width too narrow for the title** gives the title's own error, `a character is … wide and the space is …`, with the path `… > TableOfContents > Entry n > Text`.
8. **An entry's link** (TC-01, LK-04):
   - **Its area:** the entry's whole box, 0, 0, `W`, its height.
   - **A heading chained with a section:** `SectionTarget(name)`, so `/Dest (name)`. It isn't reported to `Linked`: the section exists, since its heading was drawn.
   - **Any other heading:** a new `PlaceTarget(int Page, double Top)`, from `Known`, written as `/Dest [page /XYZ null top null]`.
   - **`PdfDocumentWriter.PageReference(int pageNumber)`:** a written page's reference, or a reserved one, which `EndPage` writes that page under. A document without such a link reserves nothing, so its object numbers and bytes don't change (RG-01).
   - **`LinkAnnotation`** becomes an instance method.
9. **The records:**
   - mark #135 merged in #140;
   - add `3b8faf3`'s Build [47857174839](https://github.com/Maviray/pdf/actions/runs/47857174839) to #135's log;
   - note there that the maintainer merged #140 without taking up its four minors, so they stay deferred.

## Review Focus

1. **A title that wraps,** in a level style larger than the rest: the leader and the number sit on its last line's baseline, and the next entry starts below its last line (Task 2).
2. **A contents element too narrow for its titles,** in a 60 pt Row item: a `LayoutException` whose path ends `TableOfContents > Entry 1 > Text` (Task 2).
3. **A `PageNumberOf` in a footer:** every page shows the section's page, not its own (Task 1).
4. **A contents element whose entries push the body on by a page:** a heading on page 9 moves to page 10. The passes settle in three, and the number reads `10` (Task 2).
5. **Two contents elements of depths 1 and 3** in one document: each lists its own depth (Task 2).

---

### Task 1: `PageNumberOf`, and passes that settle sections and headings

**Files:**
- Create:
  - `src/Maviray.Pdf/Layout/PlacedHeading.cs` and `src/Maviray.Pdf/Drawing/PlaceCanvas.cs`;
  - `tests/Maviray.Pdf.Tests/Layout/KnownProbe.cs`, a test element of no size that records each draw's `page.Known` and whether it was the render pass;
  - `tests/Maviray.Pdf.Tests/Layout/PlacesPassTests.cs` and `tests/Maviray.Pdf.Tests/Fluent/PageNumberOfDocumentTests.cs`.
- Modify:
  - `Elements/TextRunKind.cs`, `Elements/TextElement.cs` and `Elements/PreparedText.cs`;
  - `Fluent/TextBuilder.cs`, `Fluent/Nodes/TextNode.cs` and `Fluent/Nodes/LayoutNeeds.cs`;
  - `Fluent/PageBuilder.cs`, `PublicApi.txt` and `Layout/PageSet.cs`;
  - `Layout/NavigationRecorder.cs`, `Layout/PageContext.cs`, `Layout/PassEnd.cs` and `Layout/LayoutEngine.cs`;
  - `Elements/SectionElement.cs` and `Elements/LinkElement.cs`.

**Interfaces:**
- Produces:
  - `public TextSpanBuilder TextBuilder.PageNumberOf(string name)`;
  - `internal sealed record PlacedHeading(string Title, int Level, string? Section, int Page, double Top)`;
  - `internal sealed class PlaceCanvas(NavigationRecorder recorder) : ICanvas`;
  - `NavigationRecorder.PageOf`, `HeadingPlaced`, `Headings`, `SamePlaces` and `Changed`, as ruling 3 has them;
  - `NavigationRecorder? PageContext.Known`, a new last constructor parameter `known`;
  - `bool LayoutNeeds.Places`;
  - `PageSet(…, bool usesPageInfo = false, bool listsPlaces = false)`, with `bool ListsPlaces`;
  - `bool PassEnd.Matches(PassEnd? given, bool usesPageInfo, bool tracksPlaces)`.

- [ ] **Step 1: the failing tests.**
  - **`PageNumberOfDocumentTests`,** with P3.6's pages:
    - **`APageNumberOfShowsASectionsPageForwardAndBack`:** page 1 says `see 3`, through `PageNumberOf("later")`. Page 3 holds the section `later`, and says `back to 1`, through `PageNumberOf("first")`, a section on page 1. Poppler reads `3` and `1` on their pages.
    - **`APageNumberOfInAFooterShowsTheSectionsPageOnEveryPage`** (Review Focus 3): a footer `PageNumberOf("terms")` over three pages, the section on page 2. Each page shows `2`.
    - **`ALinkedPageNumberOfIsALink`:** `PageNumberOf("terms").Link("terms")` writes an annotation with `/Dest` `terms`, covering the number.
    - **`APageNumberOfToANameNoSectionHasThrows`:**
      - `ToBytes` throws `LayoutException`, whose message ends `no section named 'nowhere' is drawn in the document.`;
      - its path starts `Page 1 > `.
    - **`APageNumberOfNameFollowsTheRule`:** `PageNumberOf("a b")` throws `ArgumentException` with `ParamName` `name` and P3.6's message.
  - **`PlacesPassTests`,** on the engine, with `KnownProbe`, P2's `PageProbe` and `FixedBlock`:
    - **`AHeadingsPlaceIsKnownToTheNextPass`:**
      - The page is 595 × 842, with 50 pt margins and `listsPlaces: true`. It holds a 100 pt `FixedBlock`, a `HeadingElement` level 2 around a 10 pt block, then a `KnownProbe`.
      - The render pass's `Known.Headings` is `[("T", 2, null, 1, 692)]`.
      - The probe was drawn three times: two layout passes, then the render pass.
    - **`ASectionsPageIsKnownToTheNextPass`:** with a section `s` on page 2, `Known` is null in the first pass, and `Known.PageOf("s")` is 2 in the render pass.
    - **`ASectionThatKeepsMovingNamesItself`:**
      - A `PageProbe` 400 pt tall when the page count is 1 and 0 otherwise. Then a 400 pt block, then a section `s`.
      - The set lists places.
      - It throws `Document: the section 's' keeps changing the layout: the passes ended it on pages 2, 1, 2 and 1.`
    - **`AHeadingThatKeepsMovingNamesItself`:** the same with `HeadingElement(…, "H", 1, null)`. It throws `Document: the heading 'H' keeps changing the layout: the passes ended it on pages 2, 1, 2 and 1.`
    - **`PageInformationAloneKeepsItsMessage`:** the same oscillation, with a section but without `listsPlaces`. It still throws CO-04's `Document: the page count keeps changing the layout: the passes ended with 2, 1, 2 and 1 pages.`
  - **`NavigationPassTests`:** `ALinkAddsNoPass` and `AHeadingAddsNoPass` stay as they are, and pin RG-01's passes.
  - **Run:** `--filter-class "Maviray.Pdf.Tests.Fluent.PageNumberOfDocumentTests"` and `--filter-class "Maviray.Pdf.Tests.Layout.PlacesPassTests"`. **Expected:** a build failure on `PageNumberOf`, `PlacedHeading` and `listsPlaces`.
- [ ] **Step 2: implement** rulings 1's `PageNumberOf`, 2, 3, 4 and 5. Add `PageNumberOf` to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** with `NavigationPassTests`, `LayoutEngineTests`, `PublicApiTests`, `SectionDocumentTests`, `LinkDocumentTests`, `SpanLinkDocumentTests` and `HeadingDocumentTests`.
- [ ] **Step 4:** commit `#136 show a section's page, and settle sections and headings over the passes`.

### Task 2: The contents element

**Files:**
- Create:
  - `src/Maviray.Pdf/Fluent/TableOfContentsBuilder.cs` and `src/Maviray.Pdf/Fluent/Nodes/TableOfContentsNode.cs`;
  - `src/Maviray.Pdf/Elements/TableOfContentsElement.cs` and `src/Maviray.Pdf/Elements/ContentsEntry.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/TableOfContentsDocumentTests.cs` and `tests/Maviray.Pdf.Tests/Elements/ContentsEntryTests.cs`.
- Modify:
  - `Fluent/ContainerExtensions.cs` and `PublicApi.txt`;
  - `Elements/TextElement.cs`, for `LayoutAt`;
  - `tests/Maviray.Pdf.Tests/Layout/PlacesPassTests.cs`.

**Interfaces:**
- Consumes: Task 1's `PageContext.Known`, `PlacedHeading`, `LayoutNeeds.Places` and `listsPlaces`.
- Produces:
  - `public static void ContainerExtensions.TableOfContents(this IContainer container)` and `TableOfContents(this IContainer container, Action<TableOfContentsBuilder> configure)`;
  - `public sealed class TableOfContentsBuilder`, with ruling 1's members;
  - `internal sealed class TableOfContentsElement(int levels, double indent, double spacing, IReadOnlyList<TextStyle> styles, TextStyle inherited, FontRegistry fonts)`, where `styles[level − 1]` is a level's style;
  - `internal sealed class ContentsEntry(int number, PlacedHeading heading, TextStyle style, TextStyle inherited, FontRegistry fonts, double indent)`, where `indent` is the contents' indent per level;
  - `internal TextLayout TextElement.LayoutAt(Size available, PageContext page)`.

- [ ] **Step 1: the failing tests.**
  - **`TableOfContentsDocumentTests`,** with P3.6's pages, reading words through poppler:
    - **`AContentsListsTheHeadingsToLevelThree`:**
      - A contents element, then headings at levels 1, 2, 3 and 4, each on a page of its own.
      - Its words read their titles and pages `2`, `3` and `4`.
      - The level-4 heading has a bookmark and no entry.
    - **`AContentsListsHeadingsBeforeIt`:** a heading above the contents is its first entry.
    - **`EntriesIndentByLevel`:** each title's left edge is 50 + 12 · (level − 1) pt within 0.5. With `Indent(20)`, it is 50 + 20 · (level − 1).
    - **`APageNumberIsFlushRight`:** each number's right edge is 545.2756 within 0.5.
    - **`SpacingGoesBetweenEntries`:** with `Spacing(10)`, the second title's top is the first's + its line height + 10, within 0.5.
    - **`ALevelsStyleApplies`:** with `Level(1, s => s.FontSize(20))`, the level-1 title's height in poppler is more than 1.5 times a level-2 title's.
    - **`TwoContentsListTheSameHeadingsToTheirOwnDepths`** (Review Focus 5): `Levels(1)` and the default, over headings at levels 1, 2 and 3, list one entry and three.
    - **`AContentsWithoutHeadingsTakesNoSpace`:** a 10 pt block after it starts at the content's top, 50 pt.
    - **`ALongContentsRunsOntoTheNextPageBetweenEntries`:**
      - With 80 headings, the contents spans two pages.
      - No title's words are split between them.
      - Every number is its heading's page.
    - **`ContentsThatPushTheBodyOnSettleWithTheNewNumbers`** (Review Focus 4): the body's headings follow the contents in one set. The entries move a heading from page 9 to page 10, and its entry reads `10`.
    - **`AContentsTitleRaisesDiagnosticsAsText`:** a heading titled `中` gives a `MissingGlyph` diagnostic whose path ends `TableOfContents > Entry 1 > Text`.
    - **`AContentsTooNarrowForItsTitlesThrows`** (Review Focus 2): the contents in a 60 pt Row item throws `LayoutException`, with a path ending `TableOfContents > Entry 1 > Text` and a message containing `wide and the space is`.
    - **`ContentsArgumentsFollowTheRules`:**
      - `Levels(0)` and `Levels(7)`, and `Level(0, …)` and `Level(7, …)`, throw ruling 1's errors;
      - `Indent(-1)`, `Spacing(double.NaN)`, `Level(1, null!)`, `Level(1, _ => null!)` and `TableOfContents(null!)` throw theirs.
  - **`ContentsEntryTests`:** a `TableOfContentsElement` drawn on a `RecordingCanvas` at the origin, at 495 × 742, so `W` = 495. Its `PageContext`'s `Known` is a recorder given its `PlacedHeading`s directly, so a heading can be on any page. The text is at the built-in 12 pt, so `p` = 6.
    - **`DotsSitOnAPitchFromTheRightEdge`:**
      - Two entries, `A` on page 1 and `Bb` on page 12.
      - Every dot's left edge is at 495 − k · 6, within 0.001: the call's x, plus the line's offset and the glyph's x.
      - The first dot is at least one pitch after its title's last line.
      - The last dot ends at least one pitch before its number.
      - Both entries' dots share their k values where they overlap.
    - **`AWrappedTitleCarriesItsLeaderAndNumberOnItsLastLine`** (Review Focus 1):
      - A 300-character title wraps to more than one line.
      - The number's and the dots' baselines equal the title's last line's, within 0.001.
      - The entry's height is the title's.
    - **`EveryTitleLengthGetsADot`:** titles of `x` repeated 1 to 120 times, the longest wrapping, each get at least one dot.
  - **`PlacesPassTests`:**
    - **`AContentsSettlesInTwoPassesWhenItMovesNoPage`:** the contents is alone in the first page set, and its heading is in the second. A `SinkProbe` in the second set is drawn three times: two layout passes and the render pass.
    - **`AContentsThatMovesAPageSettlesInThreePasses`:** one set holds the contents, a 730 pt block, a heading around a 10 pt block, and a `SinkProbe`. The first pass fits them on page 1. The listed entry pushes the block and the heading to page 2. The probe is drawn four times.
  - **Run:** `--filter-class "Maviray.Pdf.Tests.Fluent.TableOfContentsDocumentTests"`, `--filter-class "Maviray.Pdf.Tests.Elements.ContentsEntryTests"` and `--filter-class "Maviray.Pdf.Tests.Layout.PlacesPassTests"`. **Expected:** a build failure on `TableOfContents`.
- [ ] **Step 2: implement** rulings 1's contents calls, 6 and 7. Add the new public members to `PublicApi.txt`, with XML docs from TC-01.
- [ ] **Step 3: the tests pass,** with `PublicApiTests` and Task 1's tests.
- [ ] **Step 4:** commit `#136 list the headings on a contents page`.

### Task 3: Entries as links, and PDF/A

**Files:**
- Create: `src/Maviray.Pdf/Drawing/PlaceTarget.cs`.
- Modify:
  - `Elements/ContentsEntry.cs`, `Writer/PdfDocumentWriter.cs`;
  - `tests/Maviray.Pdf.Tests/Validation/PdfLinkAnnotation.cs` and `PdfNavigation.cs`, so that an explicit `/Dest` reads back as `DestPage` and `DestTop`;
  - `tests/Maviray.Pdf.Tests/Fluent/TableOfContentsDocumentTests.cs` and `ConformanceVeraPdfTests.cs`.

**Interfaces:**
- Consumes: Task 2's `ContentsEntry`, and Task 1's `PlacedHeading`.
- Produces:
  - `internal sealed record PlaceTarget(int Page, double Top) : LinkTarget`;
  - `internal PdfReference PdfDocumentWriter.PageReference(int pageNumber)`.

- [ ] **Step 1: the failing tests.**
  - **`TableOfContentsDocumentTests`:**
    - **`AnEntryIsALinkToItsHeading`:**
      - The contents is on page 1, and a plain heading is on page 3 after a 100 pt block.
      - The entry's annotation covers the entry's box: left 50, right 545.2756.
      - Its `/Dest` leads to page 3, with a top of 691.8898 within 0.001, the heading's bookmark's.
    - **`AnEntryOfAChainedHeadingLinksToItsSection`:** `Section("terms").Heading("Payment terms")` gives an entry whose `/Dest` is `terms`.
    - **`AnEntryLinksBackToAnEarlierPage`:** a heading on page 1 and the contents on page 2. The entry leads to page 1.
    - **`ADocumentWithoutContentsKeepsItsObjectNumbers`:** P3.7's `HeadingsAndLinksNest` document gives the same bytes as on `97106b9`, by its SHA-256, recorded in the test.
  - **`ConformanceVeraPdfTests.ADocumentWithContentsPasses`,** for PDF/A-2b and 3b:
    - a contents element listing three levels;
    - one heading chained with a section;
    - a `PageNumberOf` with a link.

    veraPDF passes it.
  - **Run:** `--filter-class "Maviray.Pdf.Tests.Fluent.TableOfContentsDocumentTests"` and `--filter-class "Maviray.Pdf.Tests.Fluent.ConformanceVeraPdfTests"`.
  - **Expected:**
    - the three link tests fail on a missing annotation;
    - the object-number and veraPDF tests may pass at once: they pin RG-01 and PDF/A across this task's writer change.
- [ ] **Step 2: implement** ruling 8.
- [ ] **Step 3: the tests pass.** Run the whole suite in Release: all pass. Hash the ten gate files: each keeps its value.
- [ ] **Step 4:** commit `#136 link each contents entry to its heading`.

### Task 4: Records

**Files:**
- Modify:
  - `docs/releases/0.8.0/README.md`: #135 merged in #140; #136 in review, with its plan and log;
  - `docs/releases/0.8.0/execution-logs/2026-12-07-issue-135-headings.md`: `3b8faf3`'s run, and the minors left deferred.
- Create: `docs/releases/0.8.0/execution-logs/2026-12-07-issue-136-contents.md`.

- [ ] **Step 1:** write them.
- [ ] **Step 2:** commit `#136 record the contents page`.
