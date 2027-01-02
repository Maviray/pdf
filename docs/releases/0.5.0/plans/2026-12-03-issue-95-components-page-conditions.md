# P2.15 Components and page conditions: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a reusable block is one call; a block composed again for every page, and any content shown only on the pages a condition picks, are one call each; and `PageInfo`'s page count and last page settle over the layout passes.

**Architecture:**
- **The engine** settles the page count and each page set's last page over the layout passes, then opens the canvas it renders on. So the writer opens only after the layout passes.
- **`PageContext`** carries whether a page is the first or last of its set, and gives a `PageInfo`.
- **`ShowWhen`** and the page component are elements. A build-time flag tells the engine that a page set uses `PageInfo`, so it runs the layout passes.
- **A static component** is a call that composes into its container. It has no element.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and veraPDF in the document tests.

**Spec:** [P2 Composition](../specs/2026-12-03-p2-composition-design.md), decisions CO-01 to CO-05 without tallies, CO-08, CO-09 and CO-10. Work item [#95](https://github.com/Maviray/pdf/issues/95). Branch `feature/95-components-page-conditions`, cut from `develop` at `ffafa1a`, the merge of the spec (#94).

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room. No public name copies another library's (`DynamicComponent`, `IDynamicComponent`, `ShowOnce`, `SkipOnce`, `ShowIf`).
- The public API grows by exactly CO-01's names for this item: `IComponent`, `IPageComponent`, `PageInfo` with `Number`, `Count`, `IsFirst` and `IsLast`, the two `Component` overloads and `ShowWhen`. `PublicApi.txt` lists them. Tallies come in P2.16, and layers in P2.17.
- A document that uses none of this is written as in 0.4.0, byte for byte, with the same passes (CO-10). The log compares the five gate files with the [0.4.0 index](../../0.4.0/README.md).
- Each task ends with one commit, subject `#95 <summary>`. The records are the last commit.

## Rulings made while planning

1. **A build-time flag, not a tree query.** `BuildContext` gains a `LayoutNeeds` with `bool PageInfo`, which the nodes of `ShowWhen` and of a page component set. `PageSet` takes `bool usesPageInfo = false`, and `PageBuilder` passes the flag. `ShowsPageCount` stays as it is. A query like it would add an override to each of the 14 containers, and a page component's content doesn't exist until layout anyway.
2. **The writer opens after the layout passes.**
   - `LayoutEngine.Generate(IReadOnlyList<PageSet> sets, Func<ICanvas> openCanvas, DiagnosticSink? diagnostics)` runs the layout passes, then calls `openCanvas` once, for the render pass.
   - The overload that takes an `ICanvas` stays, for the tests.
   - `Document.Generate` opens the `PdfDocumentWriter` inside `openCanvas`. So a document that fails in its layout passes writes nothing, and an image that a page component composes is refused before the output is touched (E-08, ruling 8).
3. **What settles.** A pass ends with the page count and each set's last page number. The passes stop when one ends with what it was given (CO-04).
   - **The cap** is four layout passes when any set uses `PageInfo`, and three otherwise. The 0.4.0 message stays as it is.
   - **The message** names the page count when it changed between the last two passes: `Document: the page count keeps changing the layout: the passes ended with 1, 2, 1 and 2 pages.` Otherwise it names the first set whose last page did: `Document: the last page of page set 1 keeps changing the layout: the passes ended it on pages 1, 2, 1 and 2.`
4. **`PageContext`** takes `bool isFirst = false, bool isLast = false` after its existing parameters, and keeps them in `Relaxed`. Its `Info` property gives one `PageInfo` per context. The engine gives `isFirst` to a set's first page in every pass, and `isLast` to the page where the set ended in the pass before. A page that pass didn't reach gets `false`.
5. **`ShowWhen`'s element** asks its condition in `Measure` and in `Draw`, the same answer on one page.
   - **Hidden,** it measures `Full` at size 0 and draws nothing, so a Column opens no gap for it (L-06). Its draw marks it done, unless it is reset, which a repeating place does after each page.
   - **Once its child has drawn a part,** it is its child, whatever the condition says (CO-05).
6. **The page component's element** keeps its composed child for the page it was composed for, by page number, and drops it in `Reset` and when the page number changes. So the relax loop's measurements reuse one composition, and `Measure` changes nothing that can be seen (L-03).
   - It measures `None` where its child would split (CO-03).
   - It doesn't relax (`KeepsTogether` stays false), so content too tall for an empty page throws with its path.
   - After a full draw it is done, until reset.
7. **A static component** is `component.Compose(container)` at the call. It has no node and no element, so its output is its content's, byte for byte (CO-02).
8. **PDF/A and composed images.** A page component builds with the document's `BuildContext`, so its images join the same list. `Document` runs `ConformanceRules`' image check again after the layout passes, inside `openCanvas`, before the writer exists. A CMYK JPEG composed under PDF/A fails as one at the call does.
9. **`PageInfo`** is a public sealed class with an internal constructor and four get-only properties. `TallyBefore` and `Tally` come in P2.16.

## Review Focus

1. **A condition or a page component inside `KeepTogether`, a table row, or a page that relaxes:** the relax loop measures again, and nothing must loop or compose twice per measurement (Task 2, Task 3).
2. **A document with only a `PageCount` span:** the same passes, the same cap of three and the same message as in 0.4.0 (Task 1).
3. **An exception from `Compose` or a condition:** it propagates unchanged, from the first layout pass, with the output untouched (Task 3).
4. **Two saves of one document on two threads:** the same bytes, because each save builds its own tree and the components keep no state (Task 3).
5. **A hidden item between two Column items:** one spacing between them, not two (Task 2).

---

### Task 1: Settling `PageInfo` over the passes

**Files:**
- Create: `src/Maviray.Pdf/Fluent/PageInfo.cs`, `src/Maviray.Pdf/Fluent/Nodes/LayoutNeeds.cs`, `tests/Maviray.Pdf.Tests/Layout/PageProbe.cs`
- Modify: `src/Maviray.Pdf/Layout/LayoutEngine.cs`, `PageContext.cs`, `PageSet.cs`, `src/Maviray.Pdf/Fluent/Document.cs`, `PageBuilder.cs`, `Nodes/BuildContext.cs`, `src/Maviray.Pdf/PublicApi.txt`
- Test: `tests/Maviray.Pdf.Tests/Layout/LayoutEngineTests.cs`, `PageContextTests.cs`

**Interfaces, produced:**
- `PageInfo`: `Number`, `Count`, `IsFirst` and `IsLast`.
- `PageContext(int pageNumber, int pageCount, bool isRenderPass, DiagnosticSink? diagnostics = null, bool isFirst = false, bool isLast = false)`, with `IsFirst`, `IsLast` and `Info`.
- `PageSet(…, Element? footer, bool usesPageInfo = false)`, with `UsesPageInfo`.
- `LayoutEngine.Generate(IReadOnlyList<PageSet> sets, Func<ICanvas> openCanvas, DiagnosticSink? diagnostics = null)`.
- `BuildContext(…, LayoutNeeds? Needs = null)` and `LayoutNeeds.PageInfo`.
- `PageProbe(string name, Func<PageInfo, double> height)`, a test element 10 pt wide that records each draw's `(Number, Count, IsFirst, IsLast, Render)`.

- [ ] **Step 1: the failing tests.** In `LayoutEngineTests`, with sets that use `PageInfo`:
  - **`AFooterHiddenOnTheLastPageSettlesInTwoPasses`:** 16 blocks, the default header, and a footer `PageProbe(p => p.IsLast ? 0 : 22)`.
    - Three pages, from two layout passes: six layout draws.
    - The render pass shows `(1, 3, true, false)`, `(2, 3, false, false)` and `(3, 3, false, true)`.
  - **`AConditionOnTheCountSettlesInThreePasses`:** 16 blocks, a header `PageProbe(p => p.Count >= 2 ? 400 : 10)`, and the default footer. The passes end with 4, 6 and 6 pages: sixteen layout draws, then six in the render pass, each 400 high.
  - **`AFooterOnlyOnTheLastPageNeverSettles`:** 7 blocks, no header, and a footer `PageProbe(p => p.IsLast ? 100 : 0)`. Four layout passes, then ruling 3's page-count message with 1, 2, 1 and 2 pages.
  - **`ASetWhoseLastPageSwingsIsNamed`:**
    - Set 1 is the case above.
    - Set 2 has 5 blocks, under a header `PageProbe(p => p.Number == 2 ? 400 : 10)`.
    - The count stays 3, and ruling 3's message names set 1, with 1, 2, 1 and 2.
  - **`TheCanvasOpensOnlyAfterThePassesSettle`:** in the never-settling case, `openCanvas` is never called. In the two-pass case, it is called once.
  - **`IsLastComesFromThePassBefore`:** in the two-pass case, the first pass shows `IsFirst` on page 1 only, and `IsLast` on no page.
  - **`PageContextTests`:** `Relaxed` keeps `IsFirst` and `IsLast`, and `Info` gives the context's four values.
  - **The page-count tests,** `ACountThatKeepsChangingTheLayoutThrowsAfterThreePasses` among them, pass unchanged.
  - **Expected:** a build failure, then the new tests fail on the missing behaviour.
- [ ] **Step 2: implement** rulings 1 to 4 and 9. `Document.Generate` opens the writer in `openCanvas` (ruling 2). Add `PageInfo` to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** and so does the whole suite, with the five gate files' hashes of the 0.4.0 index.
- [ ] **Step 4: mutants,** each failing a test:
  - `IsLast` from the current pass instead of the one before;
  - a cap of three for every document;
  - the set check left out of "settled";
  - `openCanvas` called before the passes.
- [ ] **Step 5:** commit `#95 settle the page count and each set's last page`.

### Task 2: `ShowWhen`

**Files:**
- Create: `src/Maviray.Pdf/Elements/ShowWhen.cs`, `src/Maviray.Pdf/Fluent/Nodes/ShowWhenNode.cs`, `tests/Maviray.Pdf.Tests/Elements/ShowWhenTests.cs`, `tests/Maviray.Pdf.Tests/Fluent/PageConditionDocumentTests.cs`
- Modify: `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, `src/Maviray.Pdf/PublicApi.txt`

**Interfaces, produced:** `ShowWhen(this IContainer container, Func<PageInfo, bool> condition)` returns the child's `IContainer`. Internally, `ShowWhen(Element child, Func<PageInfo, bool> condition)` is named `ShowWhen`.

- [ ] **Step 1: the failing tests.**
  - **`ShowWhenTests`:**
    - a false condition measures `Full` at 0 × 0 and draws nothing;
    - a true one measures and draws as its child;
    - `ElementContract.Check` passes for both;
    - in a `TestStack`, false on page 1 means the child is never drawn, on any page;
    - true on page 1 with a child that is `None` there, then false on page 2, means the child is never drawn;
    - a child split across pages 1 and 2, under a condition true only on page 1, draws its second part on page 2;
    - after `Reset`, the condition is asked again;
    - an error inside names `… > ShowWhen > …`.
  - **`PageConditionDocumentTests`:**
    - a header item `ShowWhen(p => p.Number % 2 == 0)` shows on pages 2 and 4 of four, as `pdftotext` reads them;
    - a table header cell `ShowWhen(p => !p.IsFirst)` shows on pages 2 and 3 only;
    - a Column with spacing 10 and a hidden middle item puts its third item 10 pt below its first, by `Poppler.Words`;
    - `ShowWhen(null)` throws `ArgumentNullException`;
    - an exception from the condition propagates as itself;
    - a document whose only page condition is in its footer runs the layout passes, and its render draws with the settled `IsLast`.
  - **Expected:** a build failure, then failures on the missing element.
- [ ] **Step 2: implement** ruling 5. The node sets `LayoutNeeds.PageInfo`. Add `ShowWhen` to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** and so does the whole suite.
- [ ] **Step 4: mutants,** each failing a test:
  - the condition asked again after the child started;
  - a hidden item measured at its child's size;
  - the done mark not cleared by `Reset`;
  - the node not setting the flag.
- [ ] **Step 5:** commit `#95 add ShowWhen`.

### Task 3: Components

**Files:**
- Create: `src/Maviray.Pdf/Fluent/IComponent.cs`, `IPageComponent.cs`, `src/Maviray.Pdf/Elements/PageComponent.cs`, `src/Maviray.Pdf/Fluent/Nodes/PageComponentNode.cs`, `tests/Maviray.Pdf.Tests/Elements/PageComponentTests.cs`, `tests/Maviray.Pdf.Tests/Fluent/ComponentDocumentTests.cs`
- Modify: `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, `Document.cs`, `src/Maviray.Pdf/PublicApi.txt`

**Interfaces, produced:**
- `IComponent.Compose(IContainer container)` and `IPageComponent.Compose(IContainer container, PageInfo page)`.
- `Component(this IContainer container, IComponent component)` and `Component(this IContainer container, IPageComponent component)`, which return nothing.
- Internally, `PageComponent(Func<PageInfo, Element> compose)`, named `Component`.

- [ ] **Step 1: the failing tests.**
  - **`PageComponentTests`:**
    - composed once per page, however often measured, and again on a new page;
    - `ElementContract.Check` passes;
    - a child that splits measures `None`;
    - a child too tall for an empty page throws `LayoutException` with `… > Component > …`;
    - `Reset` drops the composition.
  - **`ComponentDocumentTests`:**
    - a static component placed twice writes the same bytes as its content written twice, inline;
    - a page component in the footer is composed with `(Number, Count, IsFirst, IsLast)` (1, 3, true, false), (2, 3, false, false) and (3, 3, false, true) in the render pass;
    - one in the content that doesn't fit the rest of page 1 moves to page 2 whole, composed there with `Number` 2;
    - one in a table's footer row, on a table over three pages, writes each page's own `Number` at the foot of the table;
    - one under a `DefaultTextStyle` of size 14 writes its text at 14 pt, by `Poppler.Words`;
    - an exception from `Compose` propagates as itself, and a `MemoryStream` it was saved to stays empty;
    - a CMYK JPEG composed under PDF/A-2b is refused as at the call, with the stream empty;
    - two saves on two threads give the same bytes;
    - each null argument throws `ArgumentNullException`.
  - **Expected:** a build failure, then failures on the missing parts.
- [ ] **Step 2: implement** rulings 6 to 8. The page component's node captures its `BuildContext`, sets `LayoutNeeds.PageInfo`, and composes into a fresh `ContainerSlot` per page. Add the three types and the two overloads to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** and so does the whole suite, in Release with every validator required. The five gate files keep their 0.4.0 hashes.
- [ ] **Step 4: mutants,** each failing a test:
  - composed on every measurement;
  - a split child measured as its fit;
  - the composition kept across pages;
  - the image check after the writer opens.
- [ ] **Step 5:** commit `#95 add components and page components`.

### Task 4: Records

**Files:**
- Create: `docs/releases/0.5.0/execution-logs/<date>-issue-95-components-page-conditions.md`
- Modify: `docs/releases/0.5.0/README.md`, `docs/releases/0.5.0/specs/2026-12-03-p2-composition-design.md`

- [ ] **The spec's status:** approved, 2026-12-03, in [#94](https://github.com/Maviray/pdf/pull/94).
- [ ] **The index:**
  - the spec row approved in #94;
  - the four work items linked to #95 to #98;
  - #95 in review, with its plan and log.
- [ ] **The log** records the commits, every ruling with its cost, the mutants, the gate hashes against the 0.4.0 index, and the review.
- [ ] **Commit** `#95 record P2.15`. Open the pull request into `develop`, and record its CI run.
