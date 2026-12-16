# #175 P3.17 Review minors: execution log

Issue [#175](https://github.com/Maviray/pdf/issues/175). Plan: [2026-12-15-issue-175-review-minors.md](../plans/2026-12-15-issue-175-review-minors.md).

- **Approval:** the maintainer approved the plan on 2026-12-15 ("yes. go ahead").
- **The branch:** `feature/175-review-minors`, cut from `develop` at `110ab69`, the merge of the spec in [#174](https://github.com/Maviray/pdf/pull/174).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `110ab69`, in Release: 3,341 of 3,341, none skipped. The twelve gate files match 0.9.0's hashes.

## 2026-12-15

- **Task 1, hidden content through single-child elements** (`54a92db`):
  - **Red:** of `HiddenContentDocumentTests`' 65 cases, 54 failed and 11 passed, as the plan expected:
    - the four theories failed but for `DefaultTextStyle` in each, which builds no element, and the two chained cases today's check finds: `Section` in the heading theory and `Heading` in the section theory;
    - the five cases of a hidden child among several passed, as pins;
    - Review Focus 1 to 4 failed. The link and page-number tests didn't throw, the header heading was bookmarked on page 1, and the contents page listed `Hidden`.
  - **A ruling:** **the theories name their files short,** as `Link-Padding.pdf` or `Several-Column.pdf`. At the full test name, the path of `Link-DefaultTextStyle` passed Windows' 260 characters in this worktree, and qpdf couldn't open it.
  - **What was built:**
    - `Element.OnlyChild`, null by default, which `Align`, `Background`, `Border`, `Padding`, `SizeLimit`, `KeepTogether`, `RequireSpace`, `LinkElement`, `SectionElement`, `HeadingElement`, `Tally` and `ShowWhen` override with their child;
    - `ShowWhen.HidesContent`, which goes down that chain and is true at the first `ShowWhen` that hides;
    - the four elements ask it in place of their direct-child checks, and `HeadingElement.Child`, `SectionElement.Child` and `Unchained` went;
    - their summaries, and `Tally`'s public one, state the new rule.
  - **Green:** 65 of 65.
  - **The mutants,** each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | `Column` gives its first item as `OnlyChild`, and `Slot` its child | The Column case of `AHiddenChildAmongSeveralLeavesTheHeading`, on its bookmark; three other tests crashed on other columns |
    | `ShowWhen.OnlyChild` removed | The `ShowWhen` case of each of the four theories |
  - **The suite:** 3,406 of 3,406 in Release. The twelve gate files keep their hashes.
- **Task 2, the outline in linear time** (`31144bd`):
  - **The test,** `EveryBookmarkLinksToItsParentSiblingsAndChildren`, reads every entry's links through `PdfNavigation.OutlineLinks` and the new `PdfOutlineLinks`. It passed on the old writer, as a pin.
  - **A ruling:** **the first mutant swaps `/Prev` and `/Next`,** in place of "`/Prev` is the next sibling". Every `/Prev` in the test is on a last sibling, which has no next sibling.
  - **The mutants of the old writer,** each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | `/Prev` and `/Next` swapped | The new test, and five older heading tests |
    | `/Last` the first child | The new test only |
    | No `/Parent` on a top item | The new test only |
  - **What was built:** `OutlineWriter` notes each item's index among its siblings in `position` as it adds the item, and `IndexOf` went.
  - **Green:** `HeadingDocumentTests`, 25 of 25. The suite: 3,407 of 3,407 in Release. The twelve gate files keep their hashes, the navigation sampler's outline among them.
- **Task 3, the missing tests** (`d0a12fd`):
  - **The tests:** `LineBreaksInATitleAreSpaces` gained CR, U+0085 and U+2029, written as escapes by script, and `ALargePngWithABadZlibHeaderIsntZlibData` is ruling 7's PNG. Both passed at once, as pins.
  - **A ruling:** **"both files are ASCII" was checked as "no non-ASCII line added".** `HeadingDocumentTests.cs` already had two non-ASCII lines on `110ab69`, in a title test this item doesn't touch.
  - **The mutants,** each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | A title's line endings replaced as CR LF and LF only | The CR, U+0085, U+2028 and U+2029 cases |
    | `PngRows`' row bound above `CheckZlibHeader` | The new PNG test, with "ends before its last row" |
  - **The suite:** 3,411 of 3,411 in Release. The twelve gate files keep their hashes.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `110ab69..d0a12fd`.
  - **What it verified,** in a worktree of its own:
    - the suite, 3,411 of 3,411 in Release, and the twelve gate files' hashes;
    - `HidesContent` returns true wherever the old checks did, and false with no `ShowWhen` in the chain or one that shows, so RG-01's bytes hold by construction;
    - it asks no condition in a new state: each caller measures its child first, and that already reaches every `ShowWhen` in the chain. The layout passes reset the tree, so no trial draw leaves one left out early;
    - by probes: content that splits, with its tally on its last page; a heading in a table's header row, hidden on page 1, bookmarked on page 2; a content component, passed through; a `KeepTogether` moved to a page where it is hidden;
    - `Slot` always sits under an element of several children, a contents entry or a page part, so it never stands in a chain of one child;
    - each of the twelve overrides turns a case of the theories red when removed;
    - `position` equals the old `IndexOf` for every sequence of levels.
  - **Critical:** none.
  - **Important, fixed:** **the outline test had no middle sibling** (`62490b5`). Each sibling group held two items or one, so no entry had both a `/Prev` and a `/Next`, and a `/Prev` of the first sibling passed every test. Only the navigation sampler's hash changed, and that is compared by hand.
    - **Red:** the test gains H, at level 2 after G, so D has E, F and H. The reviewer's mutant, `/Prev` the first sibling, fails it, and so does the plan's first mutant, `/Prev` the next sibling, which can now be written.
    - **Green:** 28 of 28 in `HeadingDocumentTests` on the clean writer. The suite, 3,411 of 3,411 in Release; the twelve gate files keep their hashes.
  - **Rulings on what the reviewer set aside:**
    - **A Column, Row, Table, Layers or Text of one child still ends the search.** The spec names them as ending it.
    - **A border, background, padding or size limit around hidden content still draws** its box or takes its space. The spec lists these wrappers, and what they draw is unchanged from 0.9.0.
    - **No timing test for the outline** (ruling 5). The structure test, now with a middle sibling, and the navigation sampler's hash pin the output.
    - **Only `Tally`'s public summary states the rule.** `Heading`, `Section` and `Link` already say that content never drawn has no bookmark or place.
    - **A deeper `ShowWhen`'s condition is asked once more per draw.** `ShowWhen`'s summary already says a condition keeps no state and may be asked several times.
    - **Form feed and U+000B in a title are untested.** MN-03 names CR, CR LF, U+0085, U+2028 and U+2029.
    - **`OutlineLinks`, like `Outline`, would loop on a `/Next` cycle.** The writer can't make one.
    - **`HeadingDocumentTests.cs` keeps its two non-ASCII lines,** as Task 3's ruling says.
  - **Minors, for the maintainer:**
    - **`Element.OnlyChild`'s summary** says it is null for an element that holds none or several, but `Slot` and `PageComponent` hold one and return null too, by ruling 3.
    - **A `ShowWhen` inside a page component under a heading still gives a bookmark,** by ruling 3. `Tally`'s public summary, "through containers that hold one child", could be read as taking in a page component.
    - **Nothing makes P3.18, P3.19 and P3.21's new elements join the search.** Their issues say they do; a test that reflects over the elements holding one child, or a line in each plan adding the new elements to `Wrappers`, would hold them to it.
- **Task 4, the records:** this log; the plan, with a correction to Task 2's mutants; the spec's status line, approved in #174; and the 0.10.0 index's rows for the approved spec and #175 to #181.
- **The review's minors, fixed** at the maintainer's request, the same day:
  - **`Element.OnlyChild`'s summary** names the two elements that hold one child and still end the search, `Slot` and `PageComponent`, with ruling 3's reasons.
  - **`Tally`'s public summary** says that a condition inside a page component hides only the content, as one inside a Column does. `ATallyAroundAPageComponentWhoseContentIsHiddenStillAdds` pins it: a tally of 5 around a page component whose text is hidden, and one of 2 beside it, print `n=7`.
  - **`OnlyChildTests`** reflects over the elements of the library. Each one with a single field of type `Element` must override `OnlyChild`, unless it is `Slot` or `PageComponent`, and no other element may. P3.18's transforms, P3.19's corner radius and shadow, and P3.21's columns fail it until they join the search.
  - **Both tests passed at once, as pins.** The mutants, each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | `Align`'s `OnlyChild` removed | `OnlyChildTests`, naming `Align` |
    | `Column` gives its first item as `OnlyChild` | `OnlyChildTests`, naming `Column` |
    | `PageComponent` gives its child as `OnlyChild` | `OnlyChildTests`, naming `PageComponent`, and the page-component test, which printed `n=2` |
  - **The suite:** 3,413 of 3,413 in Release. The twelve gate files keep their hashes.
- **CI** on pull request [#182](https://github.com/Maviray/pdf/pull/182). Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49426675382](https://github.com/Maviray/pdf/actions/runs/49426675382) | `37678b5` | Build passed, restoring veraPDF and Mustang from `develop`'s cache: 3,437 of 3,437, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,847,840, table 322,275,880, catalogue 617,838,656. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes, so RG-01 holds on Linux too |
  | [49428246337](https://github.com/Maviray/pdf/actions/runs/49428246337) | `0f68a8d` | Build passed: 3,437 of 3,437, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,826,256, table 322,535,320, catalogue 617,828,664 |
  | [49488831354](https://github.com/Maviray/pdf/actions/runs/49488831354) | `d324b1c` | Build passed, after the fixed minors, restoring veraPDF and Mustang from the cache: 3,439 of 3,439, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,813,496, table 322,538,896, catalogue 617,826,104. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes |
  | [49489661496](https://github.com/Maviray/pdf/actions/runs/49489661496) | `49f8d11` | Build passed, on the CI record: 3,439 of 3,439, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,841,368, table 322,535,136, catalogue 617,851,472 |
