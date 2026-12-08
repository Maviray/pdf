# #135 P3.7 Headings and bookmarks: execution log

Issue [#135](https://github.com/Maviray/pdf/issues/135). Plan: [2026-12-07-issue-135-headings.md](../plans/2026-12-07-issue-135-headings.md).

- **Approval:** the maintainer approved the plan on 2026-12-07 ("approved").
- **The branch:** `feature/135-headings`, cut from `develop` at `913fe50`, P3.6's merge.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.

## 2026-12-07

- **Task 1, headings and bookmarks** (`f4a557c`):
  - **Red:** the build failed on `Heading` and `HeadingElement`. Before that, the Write tool turned the test's `\u2028` into a raw line separator, and the build failed on the string; the escape was put back.
  - **Green:** with the section, link, API and pass tests, 73 of 73.
  - **A ruling:** a title's line breaks become spaces through `string.ReplaceLineEndings(" ")`. That also counts U+000C FORM FEED, beyond ruling 1's six. It is one call, with the rule .NET uses everywhere. The cost: a form feed in a title reads as a space.
  - **A note:** the argument test is three, `ALevelOutsideOneToSixIsRefused`, `ABlankTitleIsRefused` and `ANullTitleIsRefused`, with the plan's cases.
- **Task 2, sections, page components and PDF/A** (`53a2515`):
  - **Red:** as planned, the chained-section test failed on `/Dest`, and the two page component tests on three bookmarks.
  - **A note:** `HeadingsAndLinksNest`'s boxes are 50 × 10 pt. With no width, as the plan had them, a link covers nothing and writes no annotation, as LK-02 says.
  - **Green:** 63 of 63, `ConformanceVeraPdfTests.ADocumentWithBookmarksPasses` among them, for PDF/A-2b and 3b.
  - **The suite:** 2,892 of 2,892 in Release. The ten gate files keep their hashes.
- **The review,** by one fresh reviewer, of the whole branch:
  - **What it verified:**
    - the Release suite, 2,892 of 2,892, and the gate files' hashes;
    - the outline's links and counts against ISO 32000's 12.3.3, with a script of its own;
    - five probes that pass: a heading in a table's repeated header, in a layer, with layout passes, a chained heading in a page component, and six levels;
    - the plan's five Review Focus cases.
  - **Critical, fixed: a heading inside another heading's content came before it.** `BoundsCanvas` passed inner headings on at once, and the outer heading reported itself after its child had drawn. So `Heading("A")` around `Heading("B", 2)` gave B, then A, both at the top.
    - **The fix** (`1a979c3`): `BoundsCanvas` holds the headings drawn inside it, as it holds link areas, and `Flush` writes them after the element's own. `HeadingElement` reports itself before flushing.
    - **The tests,** red then green: `AHeadingInsideAnotherFollowsIt`, and `AChaptersSubheadingsNestUnderItAcrossPages`, whose first spacer, 750 pt, couldn't fit; 725 pt keeps S2 on page 2.
  - **Important, fixed: `Heading("T").Section("x").ShowWhen(_ => false)` wrote a bookmark whose destination didn't exist.** The heading checked only its direct child, here the section.
    - **The fix** (`1a979c3`): a heading looks through a chained section to the content both mark. So does a section through a chained heading: in the other order, `Section("y").Heading("U").ShowWhen(_ => false)` wrote a destination for hidden content.
    - **The test:** `AHiddenHeadingChainedWithItsSectionHasNoBookmark`, red then green for the first order. Its second order came with the fix, and was checked as a mutant: without the section's look-through, it fails with destination `y`.
  - **After the fixes:** the Release suite passes 2,895 of 2,895, and the ten gate files keep their hashes.
  - **Rulings on what the reviewer set aside:**
    - **The allocation guard** wasn't run by the reviewer. A document without headings gains one null field per recorder and page writer, and one empty list per document. CI checks the ceilings.
    - **A page component whose heading's title changes per page** gives one bookmark per page, by ruling 2. No one marks a running `Page n` as a heading.
    - **Two headings of one title and level in one page component** merge, as ruling 2 says.
    - **A title over 32,767 bytes** isn't refused: no real title is that long.
    - **`Section("x").Link(…).Heading("T")`** isn't a direct chain, so its bookmark has an explicit destination, at the same place the section has.
    - **The contents page and `PageNumberOf`** are P3.8's, and the design document's amendments shipped in #133.
    - **`SectionNode` setting `HeadingNode.Section`** stays, as ruling 4 has it: correct, and idempotent.
  - **Minors, for the maintainer:**
    - A hidden child one wrapper down, `Heading("Hidden").Padding(5).ShowWhen(_ => false)`, still gets a bookmark. That is P3.6's and `Tally`'s rule of the direct child. Widen it for all three, or document it?
    - `PdfNavigation.Outline` walks `/First` and `/Next` only, so no test checks `/Parent`, `/Prev` and `/Last`. The reviewer's script found them right.
    - `OutlineWriter` finds each item among its siblings with `IndexOf`, quadratic in a level's siblings, and makes one list per heading.
    - `LineBreaksInATitleAreSpaces` doesn't cover CR, U+0085 or U+2029.
- **Task 3, the records:** this log, the release index's rows for #134, merged in #139, and #135, and #139's last CI run in #134's log.
- **CI** on pull request [#140](https://github.com/Maviray/pdf/pull/140):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47855970641](https://github.com/Maviray/pdf/actions/runs/47855970641) | `4f1455c` | Build passed: 2,921 of 2,921, 389 of 389 without ICU, and the allocation guard within its ceilings: invoice 1,216,824 bytes, report 141,838,304, table 320,124,288, catalogue 617,914,888 |
  | [47857174839](https://github.com/Maviray/pdf/actions/runs/47857174839) | `3b8faf3` | Build passed, on the CI record. Merged on 2026-12-07 as `97106b9`, whose tree is `3b8faf3`'s |
- **The minors:** the maintainer merged #140 without taking up the review's four minors, so they stay deferred.
