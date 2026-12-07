# P3.7 Headings and bookmarks: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a heading, marked once with `Heading(title, level)`, makes a bookmark at its place. Bookmarks nest by level, and the viewer opens with its bookmarks panel showing. A document without headings is written as before, byte for byte.

**Architecture:**
- **A wrapper element,** `HeadingElement`, sits between a container and its child, as `SectionElement` does, and adds no name to paths.
  - On its first drawing in a pass, it reports itself to the pass's `NavigationRecorder`, which counts each heading once.
  - In the render pass, it reports to the canvas through `ICanvas.AddHeading`. Its place is the top of what its child draws, measured through P3.6's `BoundsCanvas`.
- **The PDF canvas** hands headings to `PdfPageWriter`, and `EndPage` gives them their page's reference.
- **When the document closes,** `PdfDocumentWriter` builds the outline from the headings in drawing order. It writes `/Outlines`, and `/PageMode /UseOutlines`, into the catalog.
- **A heading chained with `Section`** takes the section's name, and its bookmark points at the named destination.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf's JSON and veraPDF through the existing validators.

**Spec:** [P3 Links, bookmarks, contents and page numbering](../specs/2026-12-07-p3-navigation-design.md): NV-01's `Heading`, BK-01, BK-02, and RG-01.

Work item [#135](https://github.com/Maviray/pdf/issues/135). Branch `feature/135-headings`, cut from `develop` at `913fe50`. It builds on P3.6, merged in [#139](https://github.com/Maviray/pdf/pull/139). The contents page and `PageNumberOf` are P3.8's.

## Global Constraints

- **Nothing changes for a document without headings** (RG-01): it is written byte for byte as on `913fe50`, and runs the same passes. The ten gate files keep the SHA-256 values in P3.6's plan, which are 0.7.0's gate's.
- **The process rules hold:** one type per file, tests first, `TreatWarningsAsErrors`, XML docs on every public member, `PublicApi.txt`, clean-room. Each task ends with one commit, `#135 <summary>`. The records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree.

## Rulings made while planning

1. **The public call** is `IContainer Heading(this IContainer container, string title, int level = 1)`, returning the child's container.
   - **Checked at the call:**
     - a null title throws `ArgumentNullException`;
     - an empty or white-space title throws `ArgumentException`: `A heading's title can't be empty or only white space.`;
     - a level outside 1 to 6 throws `ArgumentOutOfRangeException`: `A heading's level is 1 to 6.`
   - **Line breaks:** each of CR LF, CR, LF, U+0085, U+2028 and U+2029 in the title becomes one space, at the call (BK-01).
2. **A heading's identity,** for "drawn again counts once" (BK-01):
   - **Outside a page component:** its element, which is built once per save and drawn again by a header, a footer, a repeated table row or a layer.
   - **Inside a page component,** whose content is built again for every page: the pair of the component's owner, P3.6's `BuildContext.Owner`, and the heading's title and level. Two headings with one title and level inside one page component are one bookmark. The cost: a page component that marks the same heading twice gets one bookmark.
3. **The place** is the top of what the child first draws, through a `BoundsCanvas`, or the element's top when the child draws nothing, as a section's is since P3.6's review. A child a `ShowWhen` hides isn't drawn, as for `Tally`.
4. **Chaining with `Section`** (BK-01), in either order:
   - a `SectionNode` whose slot holds a `HeadingNode` gives it its name before building;
   - a `HeadingNode` whose slot holds a `SectionNode` takes that node's name.
   - The bookmark's `/Dest` is then the name, a string, and otherwise `[page /XYZ null top null]`.
5. **The outline** (BK-02), written when the document closes, from the headings in the order the render pass drew them:
   - **Nesting:** a heading goes under the nearest heading before it of a lower level. One with none, whatever its level, is at the top. The rule is a stack: pop while the top's level is at least the new heading's.
   - **Objects:** each item's object number is reserved first, since items refer to each other. An item has `/Title`, then `/Parent`, `/Prev`, `/Next`, `/First` and `/Last` where they apply, then `/Count` when it has children, then `/Dest`. Each item is open, so `/Count` is the number of its descendants.
   - **The root:** `/Outlines << /Type /Outlines /First /Last /Count n >>`, n the number of items.
   - **The catalog:** it gains `/Outlines` and `/PageMode /UseOutlines` at its end, after `/ViewerPreferences`, only when there is a heading.
   - **Titles:** `PdfString.FromText`, so text beyond ASCII is UTF-16BE.
6. **The recorder** gains `bool Heading(object identity, PageContext page)`, true on the identity's first drawing in the pass. P3.8 adds what the contents page needs.
7. **The records** mark #134 merged in #139, and add #139's last CI run to #134's log.

## Review Focus

1. **A heading in a page component nested in another,** over three pages, gives one bookmark (Task 2).
2. **Levels that jump down and back,** 1, 3, 2, 1, 2: the 3 and the 2 under the first 1, and the last 2 under the second 1 (Task 1).
3. **A title in Cyrillic and Greek,** `Счёт № 42 — Ελληνικά`, reads back as it was written (Task 1).
4. **A heading whose child splits across pages:** its bookmark is on the first page, at the first part's top (Task 1).
5. **A heading inside a link, and a link inside a heading:** both the bookmark and the annotation are written (Task 2).

---

### Task 1: Headings and bookmarks

**Files:**
- Create:
  - `src/Maviray.Pdf/Fluent/Nodes/HeadingNode.cs` and `src/Maviray.Pdf/Elements/HeadingElement.cs`;
  - `tests/Maviray.Pdf.Tests/Validation/PdfOutlineItem.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/HeadingDocumentTests.cs`.
- Modify:
  - `Fluent/ContainerExtensions.cs` and `PublicApi.txt`;
  - `Layout/NavigationRecorder.cs`;
  - `Drawing/ICanvas.cs`, `NullCanvas.cs`, `BoundsCanvas.cs` and `PdfCanvas.cs`;
  - `Writer/PdfPageWriter.cs` and `Writer/PdfDocumentWriter.cs`;
  - the tests' `Drawing/RecordingCanvas.cs` and `CanvasCall.cs`, `Validation/PdfNavigation.cs`, and `Layout/NavigationPassTests.cs`.

**Interfaces:**
- Produces:
  - `public static IContainer ContainerExtensions.Heading(this IContainer container, string title, int level = 1)`;
  - `internal sealed class HeadingNode(string title, int level)`, with `string? Section { get; set; }`;
  - `internal sealed class HeadingElement(Element child, string title, int level, string? section, object? identity = null)`, where a null identity means the element itself;
  - `bool NavigationRecorder.Heading(object identity, PageContext page)`;
  - `void ICanvas.AddHeading(string title, int level, string? section, double y)`;
  - `void PdfPageWriter.AddHeading(string title, int level, string? section, double top)`;
  - the tests' `PdfNavigation.Outline(string path)`, giving `PdfOutlineItem(string Title, int Depth, int Page, double Top, string? Dest, int Count)` depth first, with `Page` and `Top` 0 for a named destination, and `Count` 0 for an item without children;
  - `PdfNavigation.OutlineCount(string path)`, the root's `/Count`, or null without `/Outlines`.

The tests' pages are P3.6's: A4 with `Margin(50)`, the content's top at 791.8898 pt.

- [ ] **Step 1: the failing tests,** in `HeadingDocumentTests`:
  - **`AHeadingIsABookmarkAtItsPlace`:** after a 100 pt spacer, `Heading("Payment terms").Height(40)` gives the outline `[("Payment terms", 0, 1, 691.8898, null, 0)]`, the root's count 1, and the catalog's `/PageMode` `/UseOutlines`.
  - **`BookmarksNestByLevel`** (Review Focus 2): headings A to E at levels 1, 3, 2, 1, 2 give depths 0, 1, 1, 0, 1. A's count is 2, D's is 1, and the root's is 5.
  - **`AFirstHeadingBelowLevelOneIsAtTheTop`:** levels 2 then 1 give depths 0, 0.
  - **`AHeadingThatSplitsIsFoundAtItsStart`** (Review Focus 4): after a 700 pt spacer, a heading around a column of twenty 100 × 20 pt boxes is on page 1 at 91.8898.
  - **`AHeadingPointsAtItsContentWhenItAlignsDown`:** `Heading("Low").Height(200).AlignBottom().Text("Low")` has its top below 641.8898, and above the bottom of the word `Low` as poppler places it.
  - **`ARepeatedHeadingCountsOnce`:** a header `Heading("Running title").Height(20)` over three pages gives one bookmark, on page 1.
  - **`AHeadingNeverDrawnHasNoBookmark`:** `ShowWhen(_ => false).Heading("a")` and `Heading("b").ShowWhen(_ => false)` give no `/Outlines` and no `/PageMode`.
  - **`ADocumentWithoutHeadingsHasNoOutline`:** the catalog has neither.
  - **`ATitleKeepsItsText`** (Review Focus 3): `Счёт № 42 — Ελληνικά` reads back as written.
  - **`LineBreaksInATitleAreSpaces`:** `Payment\nterms`, `Payment\r\nterms` and `Payment terms` each read back as `Payment terms`.
  - **`HeadingArgumentsFollowTheRules`:**
    - levels 0 and 7 throw `ArgumentOutOfRangeException` with `ParamName` `level`;
    - `` and three spaces throw `ArgumentException` with `ParamName` `title` and ruling 1's message;
    - null throws `ArgumentNullException`.
  - **`NavigationPassTests.AHeadingAddsNoPass`:** a `HeadingElement` around a `SinkProbe` is drawn once, in the render pass, and the recording canvas holds one `Heading` call.
  - **Run:** `--filter-class "Maviray.Pdf.Tests.Fluent.HeadingDocumentTests"` and `--filter-class "Maviray.Pdf.Tests.Layout.NavigationPassTests"`. **Expected:** a build failure on `Heading`.
- [ ] **Step 2: implement** rulings 1, 2 (the element's own identity), 3, 5 and 6. Add `Heading` to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** with `PublicApiTests`, `SectionDocumentTests` and `LinkDocumentTests`.
- [ ] **Step 4:** commit `#135 make headings bookmarks`.

### Task 2: Headings with sections, in page components, and in PDF/A

**Files:**
- Modify:
  - `Fluent/Nodes/HeadingNode.cs` and `Fluent/Nodes/SectionNode.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/HeadingDocumentTests.cs` and `ConformanceVeraPdfTests.cs`.

**Interfaces:**
- Consumes: Task 1's `HeadingNode.Section`, `HeadingElement`'s identity, and P3.6's `BuildContext.Owner`.

- [ ] **Step 1: the failing tests:**
  - **`AHeadingChainedWithASectionUsesItsName`:** `Section("terms").Heading("Payment terms")` and `Heading("Delivery").Section("delivery")` give bookmarks whose `/Dest` is `terms` and `delivery`. Each name is a named destination.
  - **`APageComponentsHeadingCountsOnce`:** a footer page component marking `Heading("Brand").Height(10)`, over three pages, gives one bookmark, on page 1.
  - **`ANestedPageComponentsHeadingCountsOnce`** (Review Focus 1): the same, with the heading in a page component that the footer's page component places.
  - **`HeadingsAndLinksNest`** (Review Focus 5): `Hyperlink("https://example.com").Heading("Linked").Height(10)` and `Heading("Holder").Hyperlink("https://example.com/2").Height(10)` give two bookmarks and two annotations.
  - **`ConformanceVeraPdfTests.ADocumentWithBookmarksPasses`,** for PDF/A-2b and 3b: headings on three levels, one with a non-ASCII title and one chained with a section. veraPDF passes it.
  - **Run:** `--filter-class "Maviray.Pdf.Tests.Fluent.HeadingDocumentTests"` and `--filter-class "Maviray.Pdf.Tests.Fluent.ConformanceVeraPdfTests"`.
  - **Expected:**
    - `AHeadingChainedWithASectionUsesItsName` fails on `/Dest`, and the two page component tests on three bookmarks.
    - `HeadingsAndLinksNest` and the veraPDF test may pass at once: they pin Task 1's behaviour in these combinations.
- [ ] **Step 2: implement** rulings 2's page component identity and 4.
- [ ] **Step 3: the tests pass.** Run the whole suite in Release: all pass. Hash the ten gate files: each keeps its value.
- [ ] **Step 4:** commit `#135 point headings at their sections, and count a page component's once`.

### Task 3: Records

**Files:**
- Modify:
  - `docs/releases/0.8.0/README.md`: #134 merged in #139, and #135 in review with its plan and log;
  - `docs/releases/0.8.0/execution-logs/2026-12-07-issue-134-links.md`: #139's last CI run, `b883a2b`'s Build [47847579773](https://github.com/Maviray/pdf/actions/runs/47847579773).
- Create: `docs/releases/0.8.0/execution-logs/2026-12-07-issue-135-headings.md`.

- [ ] **Step 1:** write them.
- [ ] **Step 2:** commit `#135 record headings and bookmarks`.
