# P2.10 Relax keep-together one element at a time: execution log

Issue [#78](https://github.com/Maviray/pdf/issues/78). Plan: [2026-12-02-issue-78-relax-one-at-a-time.md](../plans/2026-12-02-issue-78-relax-one-at-a-time.md).

The P2.8 review found that TB-08 relaxes every `KeepTogether` and `RequireSpace` on a page at once, and proposed relaxing the one that can't fit first. The maintainer chose to do it before the release, on 2026-12-02. The branch `feature/78-relax-one-at-a-time` is cut from `develop` at `32cf22b`, the merge of #76. The plan was approved on 2026-12-02 and built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-02

- **Task 1, relax one element at a time** (`5e27c97`):
  - **Red as planned.** The new tests failed on the stubs. The three new paging tests failed with TB-08's pages: 74 and 6 lines where 70 and 10 belong, and 148 and 32 calls in the Row where 144 and 36 belong. The table test passed, as the plan says: it pins the fallback.
  - **Green:** rulings 1 to 3, with the loop as the plan gives it.
  - **Mutants:** 5 of 5 failed a test:
    - the loop relaxes every element at once: 3 paging tests;
    - the loop has no fallback: the table test;
    - `KeepTogether` asks whether its child is relaxed: 4 tests;
    - `RequireSpace` likewise: 1, its element test. In paging, the fallback relaxes it anyway;
    - `Relaxed(element)` relaxes every element: 6 tests.
  - **Recorded deviation:** `RequireSpaceTests.RelaxedForAnotherElementItStillKeepsTogether` measures `RequireSpace(200, Lines(30))` in the class's short space, where the plan said `RequireSpace(900, Lines(100))`. It is the class's own case for `None`, and tests the same thing.
- **Whole-branch review** by a fresh reviewer: ready with fixes. Nothing critical, one important finding, and five minor ones.
  - **What it ran:** the keep-together, page and table tests, and probes in worktrees of its own at the base and at the head.
  - **Relaxing reaches through every container it tried:** Padding, Border, Background, `MaxHeight`, Align, a Row's `Auto` item, a cell of a table without a header, a `RequireSpace` as the outer element, three levels of nesting, and a Row of three such groups. In each, the inner group moves to the next page whole, and only the outer one reports. At the base each split the inner group too, and reported it.
  - **Errors are as before** for content that can never fit, and the loop ends.
- **Fixed: a table with a header or footer still relaxed every element** (`60ac29a`).
  - **Why:** `Table.NoRoom` named the header as the source whenever the row places something at the table's full height, even when what couldn't fit was a `KeepTogether` the page could relax. The loop then relaxed every element, so a group inside or beside one too tall for the page split, as under TB-08.
  - **The fix,** the reviewer's: `NoRoom` passes the row's own `None` up while its source keeps together and the page doesn't relax it yet. Once every element is relaxed, an error names the header as before.
  - **Red, then green:** `InATableWithAHeaderOrFooterAGroupInsideMovesOnWhole`, with a header and with a footer, gave 1 + 70 and 1 + 2 calls where 1 + 60 and 1 + 12 belong, and two diagnostics where one belongs.
  - **Ruling:** the fallback stays. After the fix, no element of 0.3.0 reaches it where relaxing would help, so a test element, `SourceHider`, names itself as the source of its child's `None`, and `WhenTheSourceCantBeRelaxedEveryElementIs` pins it. It keeps TB-12 never worse than TB-08. Cost if wrong: a branch no element of today needs.
  - **Mutants:** the loop without its fallback fails the new fallback test, and `NoRoom` without the new condition fails both table cases.
  - The table test the plan named `WhenATablesHeaderIsWhyEveryElementIsRelaxed` is now `InATableAGroupThatFitsOnlyWithoutTheHeaderSplitsBelowIt`: the group is relaxed by the loop now, not by the fallback, with the same pages.
- **Rulings on what the reviewer set aside:**
  - **Measuring grows with the groups that can't fit:** linearly when nested, and quadratically side by side, where a Row of 50 oversized groups measures 1,625 leaves against 351. It happens only on a page whose content is `None`, and rows of dozens of oversized groups aren't documents people write. Cost if wrong: a slow page in such a document.
  - **Bands that a row span holds together, and a table's header and footer,** still name themselves when a group inside can't fit. They never split, so relaxing can't change the outcome, and the errors are as before.
  - **A Column whose first item has no height,** and is `Partial` ahead of a group too tall for a page: older than this change, which doesn't touch it.
  - **The contract checks** use only a page that relaxes every element. `Relaxes(this)` is a pure predicate, so they cover the same branch.
  - **The fallback starts again from the page,** not from the page with its elements relaxed. Relaxing every element makes them the same.
  - **The public docs of `KeepTogether()` and `RequireSpace()`** are still true. P2.8's deferred minor about them stays deferred.
- **Deferred minors:**
  - no paging test puts a group inside a relaxed `RequireSpace`, so its mutant fails only an element test;
  - the `LayoutEngine` class summary still says "relaxed (TB-08)", where it is now one element at a time;
  - the design document cites only TB-08 for the fallback. TB-11's amendments at the release can cite TB-12;
  - `PageContext.None`, the empty set, shares its name with `Fit.None` and `Measurement.None`.
- **Spec:** TB-12 added, with its approaches; TB-08 gets a dated line pointing to it; TB-11's amendment cites both; the work items gain P2.10.
- **Full suite** on `60ac29a`, in Release with every validator required: 2,006 of 2,006.
