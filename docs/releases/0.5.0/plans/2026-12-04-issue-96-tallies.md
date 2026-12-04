# P2.16 Tallies: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** an amount marked with `Tally(key, amount)` adds up on the page where its content is drawn in full, and a page component or a condition reads the page's sum and the sum before it from `PageInfo`, settled over the layout passes.

**Architecture:**
- **Recording:** a recorder per page, carried by `PageContext` as its diagnostics sink is, takes each tally when its content is drawn in full.
- **Settling:** what a pass ended with gains each page's tallies. The next pass gives each page its own sums and the running sums before it, and the passes settle on them too (CO-04).
- **The `Tally` element** wraps its content, records in `Draw`, and adds no name to paths (CO-06).

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler in the document tests.

**Spec:** [P2 Composition](../specs/2026-12-03-p2-composition-design.md), decision CO-06 and the tallies in CO-04, with CO-01's names for them. Work item [#96](https://github.com/Maviray/pdf/issues/96). Branch `feature/96-tallies`, cut from `develop` at `8b61c0d`, the merge of P2.15 (#99).

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **The public API grows by exactly** `PageInfo.Tally(string key)`, `PageInfo.TallyBefore(string key)` and `ContainerExtensions.Tally(this IContainer container, string key, decimal amount)`, which returns the `IContainer` it wraps. `PublicApi.txt` lists them.
- **A document without a tally,** or with tallies that nothing reads, is written as in 0.4.0, byte for byte, with the same passes (CO-10). The log compares the five gate files with the [0.4.0 index](../../0.4.0/README.md).
- **Each task ends with one commit,** subject `#96 <summary>`. The records are the last commit.

## Rulings made while planning

1. **`TallyRecorder`,** one per page and pass, made by the engine and carried by `PageContext`, which `Relaxed` copies share.
   - `Add(string key, decimal amount, Element source, PageContext page)` sums ordinally by key.
   - An overflow throws `LayoutException` at `Page n > <source's path>`, with `the tally 'net' overflows a decimal on this page.`
   - Only `Draw` records, so `Measure` stays free of side effects (L-03).
2. **What a page is told.** `PageInfo` holds this page's sums from the pass before and the running sums of the pages before it. The engine computes the running sums at the start of each pass.
   - An overflow there throws `LayoutException` at `Document`, with `the tally 'net' overflows a decimal before page 3.`
   - The first pass, and a page the pass before didn't reach, get no sums (CO-04).
3. **`PassEnd` gains `IReadOnlyList<IReadOnlyDictionary<string, decimal>> Tallies`,** one per page.
   - **`Matches` compares them too** when a set uses page information.
   - **The unsettled message** names, in order, the page count, then the first set whose last page changed, then the first page whose tallies changed and its first key, ordinally: `Document: the tally 'n' of page 1 keeps changing the layout: the passes ended it at 7, 6, 7 and 6.` Amounts are written with the invariant culture.
4. **A tally adds no name to paths.** `Element` gains `internal virtual string PathOfChildren => Path`, and `Path` becomes `Parent is null ? Name : Parent.PathOfChildren + " > " + Name`. `Tally` overrides `PathOfChildren` with its parent's. So `Page 1 > Content > Lines` holds no `Tally`, and every other path is unchanged.
5. **The `Tally` element records where its content is drawn in full.** In `Draw`, it measures its child at the space it is drawn in, draws it, and records when that measurement was `Full`. A child that is never drawn adds nothing, and one in a repeating place adds on every page it is drawn on.
6. **`PageInfo.Matches(PageInfo other)`,** internal, compares every value, tallies included. It takes the place of `PageComponent.Same`, as the P2.15 log asked.
7. **A tally alone runs no passes.** Its node doesn't set `LayoutNeeds.PageInfo`, because only a page component or a condition reads tallies, and they already run the passes.
8. **Keys:**
   - At the call, `Tally(key, amount)` throws `ArgumentNullException` for a null key, and `ArgumentException` for an empty or blank one (CO-01).
   - `PageInfo.Tally(key)` and `TallyBefore(key)` throw `ArgumentNullException` for a null key, and give 0 for a key that no amount used (CO-04).

## Review Focus

1. **A tally inside `KeepTogether`, or on a page the relax loop measures again:** it is recorded once, where its content is drawn (Task 2).
2. **A tally in a table's header or footer row,** which repeats: it adds on every page (Task 2).
3. **Amounts:** sums are exact as `decimal`, and keys compare ordinally, so `net` and `Net` are two tallies (Task 2).
4. **A footer that prints its own page's tally,** whose height doesn't depend on the amount, settles in two layout passes (Task 1).
5. **A document whose tallies nothing reads** runs no layout passes and writes the same bytes as without them (Task 2).

---

### Task 1: Tallies in the passes

**Files:**
- Create: `src/Maviray.Pdf/Layout/TallyRecorder.cs`, `src/Maviray.Pdf/Layout/PageTallies.cs`, `tests/Maviray.Pdf.Tests/Layout/TallyBlock.cs`, `tests/Maviray.Pdf.Tests/Layout/TallyProbe.cs`
- Modify: `src/Maviray.Pdf/Fluent/PageInfo.cs`, `src/Maviray.Pdf/Layout/PageContext.cs`, `PassEnd.cs`, `LayoutEngine.cs`, `src/Maviray.Pdf/Elements/PageComponent.cs`, `src/Maviray.Pdf/PublicApi.txt`
- Test: `tests/Maviray.Pdf.Tests/Layout/LayoutEngineTests.cs`, `PageContextTests.cs`, `tests/Maviray.Pdf.Tests/Elements/PageComponentTests.cs`

**Interfaces, produced:**
- `TallyRecorder`, with `Add` as in ruling 1 and `Amounts`, an `IReadOnlyDictionary<string, decimal>`.
- `PageTallies(IReadOnlyDictionary<string, decimal> thisPage, IReadOnlyDictionary<string, decimal> before)`, with `PageTallies.None`.
- `PageContext(…, bool isLast = false, PageTallies? tallies = null, TallyRecorder? recorder = null)`, with `Tallies` and `Recorder`.
- `PageInfo.Tally(string key)`, `PageInfo.TallyBefore(string key)` and the internal `PageInfo.Matches(PageInfo other)`.
- Test elements:
  - `TallyBlock(string name, double height, string key, decimal amount)`, 200 pt wide, which records in `Draw`, as the `Tally` element will;
  - `TallyProbe(string name, string key, Func<PageInfo, double> height)`, which records each draw's `(Number, Tally, TallyBefore, Render)`.

- [ ] **Step 1: the failing tests.**
  - **`LayoutEngineTests`:**
    - **`ATallyComesFromThePassBefore`:**
      - **Setup:** 16 `TallyBlock`s of 100 pt, each adding 1 to `n`, the default header, and a footer `TallyProbe` of 10 pt.
      - **Expected:** three pages, from two layout passes.
      - The first pass shows `(1, 0, 0)`, `(2, 0, 0)` and `(3, 0, 0)`.
      - The render pass shows `(1, 7, 0)`, `(2, 7, 7)` and `(3, 2, 14)`.
    - **`ATallyThatKeepsChangingTheLayoutIsNamed`:**
      - **Setup:** the same, with the footer 100 pt high when the page's `n` is 7, and 10 pt otherwise.
      - **Expected:** the passes end with 7, 6, 7 and 6 on page 1, and ruling 3's message.
    - **`ATallyOverflowingBeforeAPageIsNamed`:** three pages, each one block of 700 pt adding `decimal.MaxValue`, with a probe reading `TallyBefore`. The second pass throws `Document: the tally 'n' overflows a decimal before page 3.`
  - **`PageContextTests`:**
    - `Relaxed` keeps the tallies and the recorder;
    - `Info.Tally` and `Info.TallyBefore` read them;
    - an unknown key gives 0;
    - a null key throws.
  - **`PageComponentTests.OnlyOtherTalliesComposeAgain`:** the same page with other tallies composes again.
  - **Expected:** a build failure, then the new tests fail.
- [ ] **Step 2: implement** rulings 1, 2, 3 and 6. Add `PageInfo`'s two methods to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** and so does the whole suite, with the 0.4.0 gate hashes.
- [ ] **Step 4: mutants,** each failing a test:
  - this pass's tallies given in place of the pass before's;
  - the running sum leaving out a page;
  - tallies left out of `Matches`;
  - tallies left out of `PageInfo.Matches`.
- [ ] **Step 5:** commit `#96 settle the tallies over the passes`.

### Task 2: The `Tally` element

**Files:**
- Create: `src/Maviray.Pdf/Elements/Tally.cs`, `src/Maviray.Pdf/Fluent/Nodes/TallyNode.cs`, `tests/Maviray.Pdf.Tests/Elements/TallyTests.cs`, `tests/Maviray.Pdf.Tests/Fluent/TallyDocumentTests.cs`
- Modify: `src/Maviray.Pdf/Layout/Element.cs`, `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, `src/Maviray.Pdf/PublicApi.txt`

**Interfaces, produced:** `Tally(this IContainer container, string key, decimal amount)`, and internally `Tally(Element child, string key, decimal amount)`.

- [ ] **Step 1: the failing tests.**
  - **`TallyTests`:**
    - a child split over pages 1 and 2 adds its amount on page 2 only;
    - a child under `ShowWhen(_ => false)` adds nothing;
    - one in a header adds on each page;
    - inside a `KeepTogether` relaxed by TB-12, it adds once;
    - its child's path holds no `Tally`;
    - an overflow on one page throws ruling 1's message at the child's path;
    - `ElementContract.Check` passes.
  - **`TallyDocumentTests`:**
    - **A carried subtotal:** a footer page component prints `TallyBefore + Tally`, and a header one prints `TallyBefore`, over three pages of table rows with amounts from data. Each page's numbers equal sums computed from the data.
    - **A table footer row:** a tally in a table's footer row adds on each page.
    - **Two keys:** `net` and `Net` are two tallies.
    - **Hidden:** a hidden tally adds nothing.
    - **Unread tallies:** a document whose tallies nothing reads writes the same bytes as without them.
    - **Bad keys:** a null key throws `ArgumentNullException`, and a blank one `ArgumentException`.
  - **Expected:** a build failure, then failures on the missing element.
- [ ] **Step 2: implement** rulings 4, 5, 7 and 8. Add `Tally` to `PublicApi.txt`.
- [ ] **Step 3: the tests pass,** and so does the whole suite, in Release with every validator required. The five gate files keep their 0.4.0 hashes.
- [ ] **Step 4: mutants,** each failing a test:
  - recorded in `Measure`;
  - recorded on every part, not the last;
  - the path not skipping `Tally`;
  - the node setting `LayoutNeeds.PageInfo`.
- [ ] **Step 5:** commit `#96 add Tally`.

### Task 3: Records

**Files:**
- Create: `docs/releases/0.5.0/execution-logs/<date>-issue-96-tallies.md`
- Modify: `docs/releases/0.5.0/README.md`

- [ ] **The index:** #95 merged, 2026-12-04, in [#99](https://github.com/Maviray/pdf/pull/99). #96 in review, with its plan and log.
- [ ] **The log** records the commits, every ruling with its cost, the mutants, the gate hashes against the 0.4.0 index, and the review.
- [ ] **Commit** `#96 record P2.16`. Open the pull request into `develop`, and record its CI run.
