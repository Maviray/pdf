# #179 P3.21 Columns: execution log

Issue [#179](https://github.com/Maviray/pdf/issues/179). Plan: [2026-12-16-issue-179-columns.md](../plans/2026-12-16-issue-179-columns.md).

- **Approval:** the maintainer approved the plan on 2026-12-16 ("yes proceed").
- **The branch:** `feature/179-columns`, cut from `develop` at `4b17ac5`, the merge of [#187](https://github.com/Maviray/pdf/pull/187).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `4b17ac5`, in Release: 3,661 of 3,661, none skipped. The twelve gate files match 0.9.0's hashes.

## 2026-12-16

- **Task 1, Columns in the engine** (`8f86f7b`):
  - **Red:** the build failed, because there is no `Columns`, and `PageContext` has no `Quiet`.
  - **What was built:**
    - `Columns(count, gap, child)`, in `src/Maviray.Pdf/Elements/Columns.cs`. Its columns share the width the gaps leave, and stand side by side. A width that leaves a column no room is `None`, and an unbounded width throws "columns need a bounded width, which a Row's Auto item and an element in a line of text don't give.";
    - **measuring:** the child is measured in each column in turn. In each column but the last where it splits, it is drawn onto `NullCanvas` with the quiet page. Then it is reset, and every column really drawn since the last reset is replayed, each on the quiet page it was drawn on. Nothing in the first column is the child's own `None`. The result is kept for the page, compared by reference, and the size;
    - **drawing:** the kept results are dropped, and each column is measured again in the size `Columns` is drawn in, with the real page. The child is drawn in the column's size, and the column is logged with the quiet page;
    - `PageContext.Quiet()`, the same page with no diagnostics, tally recorder or navigation recorder;
    - `ElementContract.CheckBounded`, which checks the contract at each size but not at an infinite width, and `CallCounter`, a test element that counts its measures and draws, with its contract test.
  - **Green:** `ColumnsTests`, `ColumnsPagingTests`, `PageContextTests`, `TestElementContractTests` and `OnlyChildTests`, 48 of 48.
  - **Rulings:**
    - **The footer test's input.** In `ColumnsInAFooterRepeatOnEveryPage`, the plan's footer of two lines fits whole in the first column, as a footer is measured in the page's height and columns fill in turn. So the footer is now a `Column` of a block, a `PageBreak` and a block, which puts one in each column. The content then runs 11, 11 and 8 lines on three pages.
    - **The log's mutant** fails `ReplaysCarryNoSink`, but not `OnlyTheRealDrawRecords` as the plan expected. A replay on page 1's real context adds page 1's tallies for page 1 again, which the tally recorder doesn't count twice. The mutant is caught, and the code doesn't change.
    - **The first column's `None`.** Its mutant failed only `NothingInTheFirstColumnIsTheChildsNone`, not the `KeepTogether` test the plan named, because the engine relaxes every element on a page whose content is `None` from a source that doesn't keep together. What a user sees is the error, so `AnElementWiderThanAColumnIsNamed` was added: a block 300 wide in columns 240 wide throws "Page 1 > Content > Columns > Wide: it can never fit. The space is 240 x 120 pt, and it needs 300 x 10 pt." The mutant, run again, fails it.
  - **The mutants,** each restored by a reverse edit and touched before the next, run against the 29 tests of `ColumnsTests` and `ColumnsPagingTests`:

    | Mutant | Failed |
    | --- | --- |
    | The trial draws with the real page | 2: `OnlyTheRealDrawRecords` and `ReplaysCarryNoSink` |
    | The log keeps the real page | 1: `ReplaysCarryNoSink` |
    | The replay uses the page being measured | 2: `AReplayTellsEachPartThePageItWasDrawnOn` and `AKeepTogetherTallerThanAColumnSplitsAtTheTopOfTheNextPage` |
    | Measuring doesn't put the child back | 16, among them `MeasuringLeavesTheChildWhereItStood` and `TheChildFillsEachColumnInTurn` |
    | The kept result ignores the size | 1: `MeasuringAgainAtTheSamePageAndSizeDrawsNothing` |
    | Drawing uses the height the last measure was given | 2: `ItDrawsInTheSizeItIsGivenNotTheOneItMeasured` and `UnderAutoHeightAShortChildStaysInTheFirstColumn` |
    | Nothing in the first column is `None` from `Columns` | 1: `NothingInTheFirstColumnIsTheChildsNone`. Run again with the added test, `AnElementWiderThanAColumnIsNamed` fails too |
    | The second column leaves out the gap | 10, among them `TheChildFillsEachColumnInTurn` |
  - **The suite:** 3,693 of 3,693 in Release, with no warnings. The twelve gate files keep their hashes.
- **Task 2, the fluent API, and documents** (`5fdd046`):
  - **Red:** the build failed, because `IContainer` has no `Columns`.
  - **What was built:** `ColumnsNode`, and `Columns(count, gap = 0)` and `Columns(count, gap, unit)` on `IContainer`, with XML docs that state FL-01. `PublicApi.txt` gained exactly the two members.
  - **The fifty-page flow:** paragraphs of 40 numbered words, found while building by a throwaway search: 579 paragraphs fill 49 pages, and 580 fill 50. `AFiftyPageFlowKeepsEveryWordInOrder` pins 580.
  - **Green:** `ColumnsDocumentTests`, `ContainerExtensionsTests`, `HiddenContentDocumentTests`, `AutoHeightDifferentialTests` and `PublicApiTests`, 144 of 144. The differential test's new tree, `Columns(2, 10)` around the "blocks" and "paragraphs" trees, lays out the same with and without `AutoHeight` at every maximum from 140 to 900.
  - **Rulings:**
    - **`OnlyChildTests`** doesn't fail when `OnlyChild` returns null, as the plan expected. It checks only that an element with one child overrides `OnlyChild`, which the mutant still does. The "Columns" cases of `HiddenContentDocumentTests` catch it.
    - **Three document tests didn't replay.** With 80, 80 and 100 items, page 2's items ended in its first column, so its measure drew no trial, and put nothing back. The replay mutant survived the `ShowWhen` test. `AShowWhenInColumnsIsDecidedOnThePageItIsDrawnOn` and `SectionsHeadingsAndLinksInColumnsAreRecordedOnce` now have 120 items, and `ATallyInColumnsIsCountedOnce` 130, so page 2 runs into its second column and replays page 1. The tally test now expects 72 and 58.
    - **The log's mutant** survived every document test: a replay on page 1's real context records page 1's sections, headings, links and tallies again, which the recorders don't count twice. A diagnostic would be reported twice. So `AKeepTogetherTallerThanAColumnIsReportedOnce` gains items 51 to 150 after the `KeepTogether`, which carry the flow into page 3's second column, and page 3's measure replays page 2.
  - **The mutants,** run the same way against `ColumnsDocumentTests`, `HiddenContentDocumentTests` and `OnlyChildTests`:

    | Mutant | Failed |
    | --- | --- |
    | `OnlyChild` returns null | 4: the "Columns" cases of the heading, section, tally and link tests of `HiddenContentDocumentTests` |
    | `ShowsPageCount` returns false | 1: `APageCountInColumnsCountsThePages` |
    | The replay uses the page being measured | `AKeepTogetherTallerThanAColumnIsReportedOnce`, and, with 120 items, `AShowWhenInColumnsIsDecidedOnThePageItIsDrawnOn` |
    | The trial draws with the real page | 2: `AKeepTogetherTallerThanAColumnIsReportedOnce` and `ATallyInColumnsIsCountedOnce` |
    | The log keeps the real page | none at first; with the flow carried to page 3, `AKeepTogetherTallerThanAColumnIsReportedOnce` |
  - **The time a 50-page flow takes** (ruling 13), from a throwaway test, deleted after: one warm-up, then five runs of each, in Release, on Windows, on the development machine:

    | Flow | Median | Runs |
    | --- | --- | --- |
    | The 580 paragraphs in `Columns(2, 12)`, 50 pages | 185 ms | 160, 175, 185, 231 and 359 ms |
    | The same paragraphs in a `Column`, the full width | 90 ms | 68, 89, 90, 100 and 103 ms |
    | The first 290 paragraphs in `Columns(2, 12)` | 54 ms | 36, 52, 54, 57 and 66 ms |

    Twice the paragraphs take 3.4 times as long, as the spec's risk expects, since each page draws the content again from its start.
  - **The suite:** 3,710 of 3,710 in Release, with no warnings. The twelve gate files keep their hashes.
- **Task 3, the records:** this log; the plan; #187's last CI run, in the P3.20 log; and the 0.10.0 index's rows for #178 and #179.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `4b17ac5..954aeb9`.
  - **What it verified,** in a worktree of its own:
    - the suite, 3,710 of 3,710 in Release, and the twelve gate files' hashes;
    - nine scratch probes, all passing:
      - a table of 300 rows with a header, in `Columns(2, 12)` over 5 pages: each row once and in order, with a header at the top of each column;
      - `PageNumberOf`, page components and a section, over 3 pages;
      - a long flow under `AutoHeight`: pages of 300, 300 and 200, every item once;
      - `Columns` in a `Row`'s flex item and in a table cell, and `ShrinkToFit` and `TurnLeft` around `Columns`: every word once, in order;
      - `Columns` in a header, with page numbers and the page count, right on all 6 pages;
      - a contents list inside `Columns`, whose entries match the outline;
      - columns inside columns, with a `ShowWhen`, tallies and a `KeepTogether`: every item in order, the tallies adding up, and one `KeepTogetherBroken`;
    - a mutant whose `Reset` keeps the log: 6 of the 40 tests of the `Columns` classes fail;
    - timings, three runs each: 8 pages of flat columns in 57 to 70 ms, 15 pages in 115 to 166 ms, 103 pages in 463 to 529 ms; columns inside columns, 10 pages in 73 to 108 ms and 19 pages in 272 to 294 ms; the 50-page flow with a page-count footer, which adds layout passes, in 269 to 302 ms.
  - **Critical:** none. **Important:** none.
  - **Rulings on what the reviewer set aside:**
    - **Balanced columns, elements that span them, rules between them and uneven widths** are the spec's non-goals.
    - **The cost that grows with the square of the pages** is the spec's accepted risk, measured above.
    - **The plan's reading of FL-01's line on `AutoHeight`** (ruling 9) was approved with the plan, and a short flow stays in the first column, as FL-01 says.
    - **A `ShowWhen`'s condition and a page component's `Compose` run more often** in columns, during trials and replays. This follows from the spec's approach A, and components are documented as stateless.
    - **`Columns` throws in a `Row`'s `Auto` item and in a line of text,** as FL-01's limits say.
    - **A gap that leaves a column no room** gives "it can never fit" without naming the gaps, as a padding's does (L-06; ruling 2).
    - **`Columns(1)`'s `Partial` names `Columns` as its source,** not the child. The layout is the child's own, as `OneColumnIsTheChildAlone` checks; only the error for a child that splits without drawing names `Columns`.
    - **A destination in the second column** carries only its top, as every destination of the library does.
  - **Minors, for the maintainer:**
    1. **Ruling 8 can leave much of a page empty.** A `KeepTogether` taller than a column, reached at the top of a later column, ends the page's columns, so a flat flow leaves a column empty, and columns inside columns more: in the reviewer's probe, page 2 held 54 of the 144 items it has room for. CSS relaxes it at the top of the next column. The public docs say only that a `KeepTogether` that doesn't fit moves to the next column.
    2. **The reason given above for the log's mutant is wrong.** The tally recorder sums every call. A replay that adds to page 1's tallies goes unread because the engine copies each page's amounts right after laying the page out. The navigation recorder does keep each place once. The conclusions stand.
    3. **Cases only the reviewer's probes cover:** columns inside columns with a `ShowWhen`, tallies and a `KeepTogether`; a table with a header in columns; `Columns` in a `Row`'s flex item and in a table cell; `ShrinkToFit` and `TurnLeft` around `Columns`; `Columns` in a header with page numbers; a contents list in columns; and `PageNumberOf` and page components in columns.
- **CI** on pull request [#188](https://github.com/Maviray/pdf/pull/188). Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49763399275](https://github.com/Maviray/pdf/actions/runs/49763399275) | `a83b8e0` | Build passed, restoring veraPDF and Mustang from the cache: 3,736 of 3,736, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,867,224, table 322,564,064, catalogue 617,818,600. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes |
