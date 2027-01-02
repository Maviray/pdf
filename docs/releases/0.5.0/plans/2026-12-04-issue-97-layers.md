# P2.17 Layers: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** content stacks with other content: a main layer that drives size and paging, and layers over or under it that repeat in its space on every page, such as a watermark or a background.

**Architecture:**
- **The `Layers` element** measures its main layer as if it stood alone.
- **In `Draw`,** it lays every other layer out in the space it is drawn in, in the order of the calls. Each other layer must fit there in full, and is reset after each page, as a header is.
- **`LayersBuilder`** records the layers, and the call checks that exactly one is the main layer.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler in the document tests.

**Spec:** [P2 Composition](../specs/2026-12-03-p2-composition-design.md), decision CO-07, with CO-01's names and checks for it, and CO-03's page component in a layer. Work item [#97](https://github.com/Maviray/pdf/issues/97). Branch `feature/97-layers`, cut from `develop` at `36cc5d7`, the merge of P2.16 (#100).

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, no partial classes, tests first, only the fluent API public, XML docs on every public member, clean-room. `Main` takes the place of another library's `PrimaryLayer`.
- **The public API grows by exactly:**
  - `ContainerExtensions.Layers(this IContainer container, Action<LayersBuilder> layers)`, which returns nothing, as `Column` does;
  - `LayersBuilder` with `Layer()` and `Main()`, each returning an `IContainer`.

  `PublicApi.txt` lists them.
- **A document without layers** is written as in 0.4.0, byte for byte (CO-10). The log compares the five gate files with the [0.4.0 index](../../0.4.0/README.md).
- **Each task ends with one commit,** subject `#97 <summary>`. The records are the last commit.

## Rulings made while planning

1. **The element:** `Layers(IReadOnlyList<Element> layers, int main)`, named `Layers`. It wraps each layer in a `Slot`:
   - the main layer's is named `Main`;
   - every other is named `Layer n`, where `n` counts every layer by its position (CO-07).
2. **`Measure`** returns the main layer's measurement unchanged: its fit, its size and its source. So a container sizes the stack by the main layer, and TB-08's relax loop sees the main layer's source.
3. **`Draw(available, …)`** draws the layers in the order of the calls, so the first is at the bottom.
   - **The main layer** is drawn with `available`.
   - **Every other layer** is measured at `available`. When that isn't `Full`, it throws `LayoutException` at `Page n > <the layer's path>`, with the reason its measurement gives, or `a layer must fit in full in the space of its Layers, W × H pt.` Otherwise it is drawn at `available`, then reset (CO-07).
   - It returns whether the main layer advanced.
4. **`ShowsPageCount`** is true when any layer shows the page count. Layers itself uses no page information. A page component or a condition in a layer sets the flag through its own node, as everywhere.
5. **`LayersBuilder`** has an internal constructor over a `LayersNode`. `Layer()` and `Main()` each add a new `ContainerSlot` in order.
6. **The checks at the call:**
   - a null callback throws `ArgumentNullException`;
   - after the callback, a count of `Main()` calls other than 1 throws `ArgumentException`: `Layers needs exactly one Main layer, and the callback made 0.` (or 2, and so on).

## Review Focus

1. **The last page of a main layer that splits:** the other layers get the space `Layers` is drawn in there too. As the content slot's child, that is the whole content area, so a watermark stands at the same place on every page (Task 1).
2. **Layers inside a Column item:** a Column draws an item at its measured height, so the other layers get the main layer's height on each page (Task 1).
3. **A layer that doesn't fit:** the error names the layer, and the stack doesn't move to the next page or loop (Task 1).
4. **A page component, a condition or a tally in a layer other than the main one:** each repeats on every page, as in a header (Task 2).
5. **`Layers` around a `KeepTogether` main layer,** or the main layer moving to the next page: the other layers draw only where the main layer draws a part (Task 1).

---

### Task 1: The `Layers` element

**Files:**
- Create: `src/Maviray.Pdf/Elements/Layers.cs`, `tests/Maviray.Pdf.Tests/Elements/LayersTests.cs`

**Interfaces, produced:** `Layers(IReadOnlyList<Element> layers, int main)`, as in ruling 1.

- [ ] **Step 1: the failing tests,** in `LayersTests`, on pages of 595 × 842 with margins of 50, so a content area of 495 × 742:
  - **`TheMainLayersMeasurementIsReturned`:** with `Lines(100)` as the main layer and a `FixedBlock` as layer 1, the stack measures `Partial` at the main layer's size, from the main layer's source.
  - **`TheLayersDrawInTheOrderOfTheCalls`:** with layer 1, the main layer and layer 3, each a block of its own colour, the recording canvas shows the three colours in that order.
  - **`AsTheContentItGivesTheOtherLayersTheWholeAreaOnEveryPage`:**
    - **Setup:** `Lines(60)` as the main layer, over two pages, and a `SpaceProbe` as layer 2.
    - **Expected:** the probe's rectangle is 495 × 742 on both pages, the last included.
  - **`InAColumnItGivesTheOtherLayersTheMainLayersHeight`:**
    - **Setup:** the same stack as a Column's item.
    - **Expected:** the probe's rectangle is 495 × 740 on page 1 (37 lines), and 495 × 460 on page 2 (23).
  - **`ALayerThatDoesntFitThrowsWithItsPath`:**
    - **Setup:** a `FixedBlock` of 900 pt as layer 1, over a short main layer, as the content.
    - **Expected:** `LayoutException`, with its path starting `Page 1 > Content > Layers > Layer 1`.
  - **`ItDrawsTheOtherLayersOnlyWhereTheMainLayerDrawsAPart`:**
    - **Setup:** a `KeepTogether` main layer of `Lines(30)`, under a 400 pt block in a Column.
    - **Expected:** the layer's block appears on page 2 only.
  - **`ItSatisfiesTheElementContract`.**
  - **Expected:** a build failure, then failures on the missing element.
- [ ] **Step 2: implement** rulings 1 to 4.
- [ ] **Step 3: the tests pass,** and so does the whole suite.
- [ ] **Step 4: mutants,** each failing a test:
  - the other layers measured at the main layer's measured size, not at `available`;
  - a layer that doesn't fit drawn anyway;
  - the other layers not reset after a page;
  - the main layer drawn first.
- [ ] **Step 5:** commit `#97 add the Layers element`.

### Task 2: `Layers` in the fluent API

**Files:**
- Create: `src/Maviray.Pdf/Fluent/LayersBuilder.cs`, `src/Maviray.Pdf/Fluent/Nodes/LayersNode.cs`, `tests/Maviray.Pdf.Tests/Fluent/LayersDocumentTests.cs`
- Modify: `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, `src/Maviray.Pdf/PublicApi.txt`

**Interfaces, produced:** `Layers(this IContainer container, Action<LayersBuilder> layers)`, with `LayersBuilder.Layer()` and `LayersBuilder.Main()`.

- [ ] **Step 1: the failing tests,** in `LayersDocumentTests`:
  - **A watermark:**
    - **Setup:** `content.Layers(...)` with a main layer of three pages of text, and a layer above it holding a centred `KOPIE` at 60 pt.
    - **Expected:** `pdftotext` finds `KOPIE` on every page. By `Poppler.Words`, its box is the same on all three pages, the last included.
  - **A page component in a layer** (CO-03, deferred from P2.15): it writes `Seite n` on each page.
  - **A tally in a layer** adds on every page, as a footer component reading it shows.
  - **A condition in a layer,** `ShowWhen(p => !p.IsFirst)`, shows on pages 2 and 3 only.
  - **Background and Border** around `Layers` draw once per page part, around the whole stack.
  - **The checks:**
    - a callback with no `Main()` throws ruling 6's message with 0;
    - one with two throws it with 2;
    - a null callback throws `ArgumentNullException`.
  - **Expected:** a build failure, then failures on the missing call.
- [ ] **Step 2: implement** rulings 5 and 6. Add the new names to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** and so does the whole suite, in Release with every validator required. The five gate files keep their 0.4.0 hashes.
- [ ] **Step 4: mutants,** each failing a test:
  - the count of main layers unchecked;
  - the layers built in reverse order;
  - `Main` named `Layer n` in paths.
- [ ] **Step 5:** commit `#97 add Layers to the fluent API`.

### Task 3: Records

**Files:**
- Create: `docs/releases/0.5.0/execution-logs/<date>-issue-97-layers.md`
- Modify: `docs/releases/0.5.0/README.md`

- [ ] **The index:** #96 merged, 2026-12-04, in [#100](https://github.com/Maviray/pdf/pull/100). #97 in review, with its plan and log.
- [ ] **The log** records the commits, every ruling with its cost, the mutants, the gate hashes against the 0.4.0 index, and the review.
- [ ] **Commit** `#97 record P2.17`. Open the pull request into `develop`, and record its CI run.
