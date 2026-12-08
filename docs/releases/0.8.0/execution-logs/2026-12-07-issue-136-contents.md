# #136 P3.8 The contents page: execution log

Issue [#136](https://github.com/Maviray/pdf/issues/136). Plan: [2026-12-07-issue-136-contents.md](../plans/2026-12-07-issue-136-contents.md).

- **Approval:** the maintainer approved the plan on 2026-12-08 ("approved. proceed").
- **The branch:** `feature/136-contents`, cut from `develop` at `97106b9`, P3.7's merge.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.

## 2026-12-08

- **Task 1, `PageNumberOf` and the passes** (`ea66cac`):
  - **Red:** the build failed on `PageNumberOf`, `PlacedHeading`, `Known` and the page set's `listsPlaces`.
  - **A test's fix:** `APageNumberOfNameFollowsTheRule` first asserted on `Document.Create`, which composes lazily. It now calls `ToBytes`, as P3.6's name tests do.
  - **Green:** with the section, link, heading, engine and API tests, 123 of 123, and the API listing's 2.
  - **The suite:** 2,905 in Debug, none failing, and the 8 that run only in Release skipped.
- **Task 2, the contents element** (`372fb91`):
  - **Red:** the build failed on `TableOfContentsBuilder` and `TableOfContentsElement`.
  - **Rulings on the plan's tests:**
    - `AContentsTooNarrowForItsTitlesThrows` uses a 30 pt Row item, not 60 pt. At 60 pt a 12 pt title still has 29 pt after the number and four pitches, room for any one character, so nothing throws.
    - `ContentsThatPushTheBodyOnSettleWithTheNewNumbers` uses 741 pt blocks: A4's content is 741.89 pt tall.
    - `ALongContentsRunsOntoTheNextPageBetweenEntries` makes title 45 two lines long. The 44 one-line entries before it leave room for its first line only, and it starts page 2 whole. Each entry is paired with its number by position, since poppler lists a page's words block by block.
    - `SpacingGoesBetweenEntries` compares the gap with `Spacing(10)` to the gap without it. `AContentsWithoutHeadingsTakesNoSpace` checks a section's destination at the content's top, since poppler can't see a block.
  - **Green:** 32 of 32 with Task 1's tests and the API listing.
  - **The suite:** 2,923 in Debug, none failing.
- **Task 3, the links** (`8bd545f`):
  - **Red:** the three link tests found no annotation. `ADocumentWithoutContentsKeepsItsObjectNumbers` and `ADocumentWithContentsPasses` passed at once, as planned: they pin RG-01 and PDF/A across the writer's change.
  - **The pinned hash:** `HeadingsAndLinksNest`'s file, made on a worktree at `97106b9`, is `3ea18ee1…356a`. The branch made the same file after Task 2.
  - **Green:** 38 of 38, veraPDF's among them, for PDF/A-2b and 3b.
  - **The suite:** 2,929 of 2,929 in Release. The ten gate files keep their hashes.
- **The review,** by one fresh reviewer, of the whole branch:
  - **What it verified,** in worktrees of its own:
    - the Release suite with its 13 probes, 2,942 of 2,942, and the gate files' hashes;
    - that the pinned hash is what `97106b9` itself writes;
    - the plan's five Review Focus cases. For the first, a wrapped 20 pt level-1 title before a 12 pt level-2 entry: the leader and the number sit on the last baseline, and the next entry starts below the last line;
    - a contents in a page component, in a header, and in a Row's `Auto` item; a fallback font and a letter-spaced style in an entry; PDF/A with a missing glyph in a title; `PageNumberOf` in a footer's page component;
    - the 30 pt ruling: at 60 pt nothing throws, and from 40 pt down the title's error does.
  - **Critical:** none.
  - **Important, fixed: a page-information document with a heading could throw at the cap where `97106b9` generated it.** The plan's ruling 2 compared places whenever a set used page information. When CO-04's values settled only at the fourth pass, a heading's page could still differ between the third and the fourth, and the run threw `the heading 'H' keeps changing the layout`. Nothing listed the heading, so a fifth pass wasn't needed.
    - **The fix** (`a6ff7c8`): places are compared when a set lists them, or when either of the last two passes measured a contents element or a `PageNumberOf` span. Each of those marks its pass's recorder, so one a page component composes counts too. The layout passes of page-information sets still find the places. The message names places first only when they were compared.
    - **The tests:**
      - `AHeadingNothingListsDoesntHoldPageInformationBack`, the reviewer's case at the engine, red then green: 3 pages;
      - `WhatListsPlacesMarksItsPass`, red then green;
      - `AContentsAPageComponentComposesSettlesItsPlaces`, which passed before the fix and pins that a composed contents still settles. Without the contents' mark it fails, with 3 passes for 4.
    - **The plan's rulings 2 and 4** say so now.
  - **After the fix:** the Release suite passes 2,932 of 2,932, and the ten gate files keep their hashes.
  - **Rulings on what the reviewer set aside:**
    - numbers in a page's own format are P3.9's, and the navigation sampler and the viewers' handling of explicit destinations P3.10's;
    - the spec's risks estimate at least three passes for a contents; TC-02, which the code follows, says two when the list moves no page;
    - the allocation guard runs in CI. A page-information document gains one `PlaceCanvas` per layout pass;
    - right-to-left titles are the text engine's;
    - an entry taller than a page can never fit, since TC-01 never splits one;
    - a level style's underline also marks the leader, which is in the entry's style;
    - a heading hidden wherever it is drawn gets no entry, as it gets no bookmark.
  - **Minors, for the maintainer:**
    - `AWrappedTitleCarriesItsLeaderAndNumberOnItsLastLine` uses the default style and one entry. Review Focus 1 also asks for a larger level style and the next entry below the last line. The reviewer's probe shows both right, but no test pins them.
    - `ContentsEntry.Heading` is never read.
    - `PassEnd.Navigation` is always set now, so it, and the null checks on it, could be non-nullable.
    - `Heading`'s XML doc names only the bookmark, not the contents entry; `Section`'s could mention `PageNumberOf`.
    - An entry's title, leader and number share the path `Entry n > Text`, so an error from the leader or the number, such as a PDF/A font without a full stop, reads as the title's.
- **Task 4, the records:** this log, the plan's rulings 2 and 4 as the review corrected them, the release index's rows for #135, merged in #140, and #136, and #140's last CI run in #135's log, with its minors left deferred.
- **CI** on pull request [#141](https://github.com/Maviray/pdf/pull/141):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47956870876](https://github.com/Maviray/pdf/actions/runs/47956870876) | `50bf3c8` | Build passed: 2,958 of 2,958, 389 of 389 without ICU, and the allocation guard within its ceilings: invoice 1,217,560 bytes, report 141,848,584, table 320,249,816, catalogue 617,881,736 |
  | [47967717331](https://github.com/Maviray/pdf/actions/runs/47967717331) | `8d4d563` | Build passed, on the CI record. Merged on 2026-12-08 as `6c07873`, whose tree is `8d4d563`'s |

## 2026-12-08, the minors

- **The request:** after merging #141, the maintainer asked for the review's five minors in a separate pull request. The branch is `fix/136-review-minors`, cut from `develop` at `6c07873`.
- **The fixes:**
  - **An entry's parts have their own paths.** The title, the leader and the number are each adopted in a slot named `Title`, `Leader` or `Number`, so a path reads `Entry n > Leader > Text`. The full stop that measures the leader's dots is in `Leader` too. `AnEntrysPartsHaveTheirOwnPaths` was red, then green: under PDF/A, a font without a full stop is reported in `Leader`, and one without the digit in `Number`. `AContentsTitleRaisesDiagnosticsAsText` and `AContentsTooNarrowForItsTitlesThrows` expect `Title` now.
  - **The wrapped-title test** puts the title in an 18 pt level style, checks that the leader's dots sit on its 9 pt pitch, and adds a second entry, which must start below the title's last line. It passed at once, since the behaviour was right; a mutant that takes the pitch from the style where the contents stands fails it.
  - **`ContentsEntry.Heading`,** which nothing read, is gone.
  - **`PassEnd.Navigation`** is non-nullable, since every pass sets it, and the null checks on it in `PassEnd` and `LayoutEngine` are gone.
  - **The docs:** `Heading`'s summary says a contents page lists the heading, and that a chained section is where its entry points too. `Section`'s says `PageNumberOf` shows its page's number.
- **The suite:** Release, 2,934 of 2,934, and the ten gate files keep their hashes.
- **CI** on pull request [#142](https://github.com/Maviray/pdf/pull/142):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47969790538](https://github.com/Maviray/pdf/actions/runs/47969790538) | `e320dac` | Build passed: 2,960 of 2,960, 389 of 389 without ICU, and the allocation guard within its ceilings: invoice 1,217,560 bytes, report 141,867,216, table 320,237,432, catalogue 617,881,736. Merged on 2026-12-08 as `10cf5bf`, whose tree is `e320dac`'s |
