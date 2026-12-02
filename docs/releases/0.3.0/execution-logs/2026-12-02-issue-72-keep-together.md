# P2.8 Keep-together: execution log

Issue [#72](https://github.com/Maviray/pdf/issues/72). Plan: [2026-12-02-issue-72-keep-together.md](../plans/2026-12-02-issue-72-keep-together.md).

The branch `feature/72-keep-together` is cut from `develop` at `9db1fc9`, the merge of #75. The plan was approved on 2026-12-02 and built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-02

- **Baseline:** not run on its own. The first full run, with Task 1's tests, had 1,974 tests: 1,973 passed and 1 was skipped, with poppler first on `PATH`.
- **Task 1, the elements** (`d4813ab`):
  - **ruling:** `RequireSpace` checks its height in its constructor too, with the message the fluent API's lengths have;
  - 11 of 21 tests passed on stubs that return the child's measurement: those where the element is its child, the element contracts, and `PageContext`'s. The mutants check them;
  - the mutants "no started flag" keep the field read, because a field that is never read doesn't compile.
- **Task 2, relaxing and the diagnostic** (`ba4ad4e`):
  - **ruling:** `EachReportsOnce` is added, and `OnARelaxedPageOneThatFitsIsNotReported` gets a third item, a `RequireSpace(900)` around a block that fits. Without them, "a diagnostic from each draw" and "`RequireSpace` raising with less than its height alone" passed every planned test. An element that has started rarely meets a relaxed page;
  - **ruling:** "relaxing that lasts past the page" ran as "every page relaxed", the smallest change that relaxes a later page;
  - the API listing's diff is `KeepTogetherBroken = 2` only.
- **Task 3, the fluent API** (`d9cdb1a`): as planned. The API listing's diff is the three methods only.
- **Mutants:** 15 of 15 failed a test: 7 in Task 1, 6 in Task 2 and 2 in Task 3.
- **Checked once:**
  - **Nothing changes without these elements.** On `d9cdb1a` and `2aeae81`, in Debug and in Release, the three gate files have the SHA-256 values of the 0.2.0 index:
    - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`
    - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`
    - `TextGatePassesEveryCheck.pdf`: `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`
  - **Trimming.** A console app published for `win-x64` with `TrimMode=full` has no warnings. It has a `RequireSpace` heading, then a `KeepTogether` taller than a page, and an `OnDiagnostic` handler. Its file of 4 pages passes qpdf, and it reported one `KeepTogetherBroken`, on page 2.
  - **Observed:** that `KeepTogether` first moved past the heading, leaving it alone on page 1, and split from page 2. TB-08 relaxes only a page where nothing has been drawn.
- **Whole-branch review** by a fresh reviewer: ready to merge with fixes. It found nothing critical, two important issues, one of them in the spec, and three minor ones. Review Focus 1 to 4 held.
  - It ran 13 probe tests in a worktree of its own.
  - **Fixed** (`2aeae81`), with tests that failed first:
    - **A `RequireSpace` that has its height, and a child that splits short of it, measured `None` at its own measured size,** which breaks L-03.
      - Rows, table rows and `Align` draw an item at its measured height. There it drew less than it measured, and could leave a page empty.
      - A table whose first row held one threw `it split across pages but drew nothing of itself on this page.`
      - Through the public API, a paragraph beside a side note started with one line on its page where eight were measured.
      - On a relaxed page, it reported itself short where it had its height. That was Review Focus 5.
      - **Ruling:** it now takes its height, up to the space, as `MinHeight` does. TB-07 says "otherwise as its child", but as its child it measured `None` at its own size.
      - `AChildThatSplitsShortOfItsHeightStillTakesIt`, `InARowOrATableCellItDrawsWhatItMeasured`, the element contract at 495 × 209 and `AMetRequireSpaceKeepsTheLinesItMeasured` failed first.
      - `AMetRequireSpaceWhoseChildStopsShortIsNotReported` and `TheHeightItTakesStaysWithinTheSpace` fail their mutants.
  - **Ruling, on the spec issue:** nested `KeepTogether`s and `RequireSpace`s all relax at once on a relaxed page.
    - So an inner one that would fit on the next page splits, with a diagnostic. `KeepTogether(Column[Lines(70), KeepTogether(Lines(10))])` gives pages of 74 and 6 lines, where 70 and 10 are possible.
    - TB-08 says "at every level of nesting at once", so the code stands, and TB-08 records the limitation.
    - The reviewer's way out is to relax the `None`'s source first, and everything only when that doesn't help. It is for the maintainer to decide.
  - **Deferred minors:**
    - the docs of `KeepTogether()` and `RequireSpace()` don't say that content no page can hold first moves past what is above it;
    - a `KeepTogether` that splits in a page header or footer is named, rather than the innermost element, in the error that it must fit in full;
    - the started flag is set even when the child's draw advanced nothing.
  - **Rulings on what the reviewer set aside:**
    - the records, TB-10, the Release and CI hashes, trimming and the validators: the records and P2.9 follow, and this log has the rest;
    - the extra measures on a relaxed page: once per element's first draw there;
    - generating one `Document` on several threads at once: elements keep state by design, which isn't new here.
- **Spec:**
  - TB-07 says what the elements' `None` carries, that the height is compared within the tolerance, and that a `RequireSpace` that has its height takes it;
  - TB-08 says how relaxing is built, when `RequireSpace` reports, the messages, and the two consequences above.
- **Full suite** on `2aeae81`, after the fix:
  - Release: 1,994 of 1,994;
  - Debug: 1,993 passed and 1 skipped;
  - the text tests without ICU: 306 of 306 in Release, and 305 passed and 1 skipped in Debug.

  The skipped test measures allocations, which it does only in an optimized build.
- **CI** on `d164262`, [run 46876968684](https://github.com/Maviray/pdf/actions/runs/46876968684): 1,994 of 1,994 tests passed with none skipped, and the text tests without ICU passed 306 of 306. In its `generated-pdfs` artifact the hello-world, fonts and text gate files have the SHA-256 values of the 0.2.0 index. The PR is [#76](https://github.com/Maviray/pdf/pull/76).
