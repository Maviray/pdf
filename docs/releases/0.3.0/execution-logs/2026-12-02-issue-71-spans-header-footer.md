# P2.7 Spans, header and footer: execution log

Issue [#71](https://github.com/Maviray/pdf/issues/71). Plan: [2026-12-02-issue-71-spans-header-footer.md](../plans/2026-12-02-issue-71-spans-header-footer.md).

The branch `feature/71-spans-header-footer` is cut from `develop` at `cb68b75`, the merge of #74. The plan was approved on 2026-12-02 and built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-02

- **Baseline:** not run on its own. The first full run, with Task 1's tests, had 1,921 tests: 1,920 passed and 1 was skipped, with poppler first on `PATH`.
- **Task 1, spans and bands** (`bc26774`):
  - **ruling:** for a table of one column, the column span's message says `the table's 1 column`. The plan shows only `3 columns`;
  - two tests passed on the stubs: the element contract, which holds for any table, and `ABandTallerThanTheSpaceIsNoneAsTheFirst`, whose stub row was `None` too. Task 2 sharpened the second with its reason.
- **Task 2, header, footer and errors that say why** (`5815de4`):
  - **ruling:** `HeaderAndFooterRowsDrawWholeAgainOnTheNextPage` is added. Its header and footer hold content that draws part of itself at a time, as text does. The plan's probes keep no state, so the mutant "a section not reset after its draw" passed every planned test;
  - **ruling:** "a section's row span reaching into the body" runs as the mutant "row spans not cut", against `ASectionsRowSpanEndsAtItsOwnLastRow`. Each section is a grid of its own, so no smaller change lets a span reach the body;
  - **ruling:** rows that never split and are `None` at 10⁹ pt give their measurement at the real height when that one is `None` too, and the one at 10⁹ otherwise. The plan's "unchanged" takes the first case for granted. The second needs an element that fits less in more space;
  - the element contract's comparison of two measurements now includes the reason.
- **Task 3, the fluent API** (`d904956`):
  - **ruling:** the check of a cell's spans takes a parameter name for each span. Placement passes `spans` and the builders pass `columnSpan` and `rowSpan`, so the messages have one source;
  - the API listing's diff is exactly the planned one. Rewriting it left the fonts package's listing with other line endings only, which was restored.
- **Task 4, the table sampler** (`5e8e49f`):
  - **ruling:** each cell is a black border of 1 pt, padding of 4 at the sides and a minimum height of 18. The plan says a one-line cell is 18 high inside its border and row 47's 47 lines take 472 pt. Lines are 10 pt, so only a minimum height gives both, where vertical padding would make page 3 480 pt;
  - **ruling:** row 47's cells are each a Column of 50 one-line texts;
  - it passed on its first run with the plan's layout: 4 pages, the table's top at pixel row 30 on each, and its bottom at 529, 569, 561 and 181;
  - three changed samplers each failed:
    - row 23 without its row span, on the page count;
    - one of row 47's cells with 10 lines, on page 3's tokens. With the text check removed: `Page 4's rule at x 250 breaks at y 70.`;
    - the footer drawn at the page's foot: `Page 1's table runs from y 30 to 569, not from 30 to 529.`
- **Mutants:** 19 of 19 failed a test: 7 in Task 1, 7 in Task 2 and 5 in Task 3.
- **Checked once:**
  - **Nothing changes without a table.** On `5e8e49f` and `7aef5a0`, in Debug and in Release, the three gate files have the SHA-256 values of the 0.2.0 index:
    - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`
    - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`
    - `TextGatePassesEveryCheck.pdf`: `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`
  - **Trimming.** A console app published for `win-x64` with `TrimMode=full` has no warnings. Its table has a header, a footer, and cells that span columns and rows. Its file of 7 pages passes qpdf.
- **Whole-branch review** by a fresh reviewer: ready to merge with fixes. It found nothing critical, one important issue and three minor ones, and all five review-focus items held.
  - It ran the table's tests in a worktree of its own, and probed with throwaway tests.
  - **Fixed** (`1463a3c`, `7aef5a0`), each with a test that failed first:
    - **A row span as long as an `int` can be broke placement.**
      - From any row but the first, its end overflowed, so later cells took places it had taken, and were drawn over it.
      - In the first row, across four columns, marking its places took 2³¹ steps per column. A test run held 35 GB before it was stopped.
      - Each column now keeps the row it is free from, and a span stops at the last `int`. A cell that row spans to the end leave no place for throws `InvalidOperationException`, which the `Cell` docs now mention.
      - `ARowSpanAsLongAsItCanBeEndsAtTheLastRow` failed, and `ARowSpanAsLongAsItCanBeAcrossEveryColumnTakesNoTime` and `ACellWithNoPlaceLeftThrows` hung. `ACellWithNoPlaceLeftFailsTheDocument` pins the public path.
      - **Ruling:** the throw. The spec cuts a span at the last row a cell starts in, which such a cell can't do.
    - **Regraded from minor to important:** rows held together that would fit in the table's full height named only themselves, as in `rows 1 to 2 are held together by a row span and need 50 pt, and the space is 12 pt.` TB-05's own example is this case, with the header and footer as the cause. They are now named, as for a single row. `TheHeaderAndFooterLeaveABandNoRoom` failed first.
  - **Deferred minor:** when drawing, the table draws its header before it knows whether its first band is `None`. No container draws an item that is `None`, so it can't happen today.
  - **Rulings on what the reviewer set aside:**
    - a page break in the first body cell leaves a page with only the header and footer. The break is the user's request, and the split row is that page's row. The anti-goal is about the automatic layout;
    - in an `Auto` item, a fixed-size cell that spans columns and is wider than the columns the other cells give makes the table `None`. TB-02 says such cells don't count at an infinite width;
    - the engine's error for a page header or footer that holds a table ignores the reason. The plan changes the engine in one place, and that message still names the right element;
    - a section or band that is `None` at 10⁹ pt but only splits at the real height reports a space of 10⁹. This is the ruling of Task 2;
    - how a reason works with `KeepTogether` and the relaxed measure is P2.8's;
    - its one failing font test came from its worktree's path of 260 characters. This branch's runs pass it.
- **Spec:** amended:
  - TB-01 says when `Header` and `Footer` may come, what an empty section is, and the span messages (plan, rulings 7 and 8);
  - TB-03 says how a row span of `int.MaxValue` reaches the end, and when a cell has no place (review);
  - TB-04 gives the order in which spans grow rows (ruling 4);
  - TB-05 gives the reason, the measure at 10⁹ and the errors, and says when the header and footer are named (rulings 1 to 3, 6, and the review);
  - TB-06 says what the header and footer are in a path (ruling 5);
  - TB-10's sampler checks are the ones built (ruling 10).
- **Full suite** on `7aef5a0`, after the fixes:
  - Release: 1,953 of 1,953;
  - Debug: 1,952 passed and 1 skipped;
  - the text tests without ICU: 306 of 306 in Release, and 305 passed and 1 skipped in Debug.

  The skipped test measures allocations, which it does only in an optimized build.
- **CI** on `a6fd763`, [run 46866494588](https://github.com/Maviray/pdf/actions/runs/46866494588): 1,953 of 1,953 tests passed with none skipped, and the text tests without ICU passed 306 of 306. In its `generated-pdfs` artifact the hello-world, fonts and text gate files have the SHA-256 values of the 0.2.0 index, and the sampler is `TableSamplerTests/TheTableSamplerPassesItsChecks.pdf`. The PR is [#75](https://github.com/Maviray/pdf/pull/75).
