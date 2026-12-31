# #268 P5.2 The list element: execution log

Issue [#268](https://github.com/Maviray/pdf/issues/268). Plan: [2026-12-31-issue-268-list-element.md](../plans/2026-12-31-issue-268-list-element.md).

- **Approval:** the maintainer approved the plan on 2026-12-31, for local commits.
- **The branch:** `feature/268-list-element`, cut from `develop` at `e624e73`, the merge of [#277](https://github.com/Maviray/pdf/pull/277).
- **How it was built:** a throwaway draft gave the plan its figures, and the worktree was then reset. The new tests failed first. One fresh reviewer read the whole branch at the end.
- **The baseline** on `e624e73`, in Release on Windows: 7,028 tests, 7,026 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The gate files have 0.14.1's hashes, 20 of 20 and 22 of 22.

## 2026-12-31

- **Task 1, the element** (`e434c49`):
  - **Red:** with an API that does nothing, 37 of the 44 new cases fail. The other seven pin what a list refuses at the call, which the stub did already, or what shows nothing.
  - **What was built:** `ListElement`, a `Column` whose items are `ListItem`s that share one `ListMarkers`; `ListBuilder` and `IContainer.List`; and `PageLabel.Written`, which both errors about numbers use.
  - **Green:** 96 of 96 in the seven classes.
  - **The mutants:** 24, all caught.
  - **The suite:** 7,072 tests, 7,070 passed and the same 2 skipped. The gate files keep their hashes.
  - **Looked at** in poppler and PDFium: bullets, numbers in five formats, nested lists, and an item that goes on over a page break.
- **Task 2, the skill** (`9178745`): red first, `EverySampleIsShown`, and then 88 of 88 in the 13 classes of the skill.

## After the tasks, 2026-12-31

- **The final review,** by a fresh reviewer for the whole branch, at `9178745`: nothing critical, three important findings and one minor one.
  - **What it ran,** on its own copy: about 5,700 random documents, each laid out once with lists and once with columns whose items are padded by the indent, compared call by call; 5,000 checks of the element contract; and the numbers' order, nesting, page feet, columns, tables, headers and errors. Seven documents differed, all by the first two findings.
  - **The three findings are fixed** in `cc718ca`, each with tests that failed first, 13 cases. Two more came with them: a list in a page header, and a centred list in the comparison of pages with and without `AutoHeight`.
    - **A list that a centred or an `Auto` place makes as wide as its items could fail the document at a page's foot.** Where only an item without a size fitted there, the list was 0 wide on that page, and the next item threw for its indent. It now moves on. A space that is really narrower than the indent is still refused, with the same words, once the item starts a page.
    - **An item without height lost its width,** so a list of one empty row and one short text, in such a place, was drawn narrower than the row needs, and failed. It keeps the width now, and the same rule as in a column holds: a list drawn at the size it measured lays out as in the whole space.
    - **A font that isn't registered was reported at `Page 1 > Text`** where the markers use it. The path is now `Page 1 > Content > List > Item 1 > Marker > Text`.
  - **The reviewer's random comparison,** run again on the fix: 5,728 documents with 22,392 pages, and no difference.
  - **The mutants again:** 32 now, with eight for the fixes, all caught.
  - **The minor one is fixed too,** as the maintainer decided on 2026-12-31: the skill didn't say that a list's text size belongs around the list, with `DefaultTextStyle`. Set on each item's text, it leaves the markers at the size outside, and their baselines apart.
- **What the reviewer left to judge stands,** by these rulings:
  - **A marker can stand alone** beside content that takes height but shows nothing, such as `Padding(5)` around something hidden. A column has a gap there too. Cost if wrong: a number that seems to belong to nothing, until the caller puts `ShowWhen` outside the padding.
  - **A marker in another size than its item's text isn't on that text's baseline.** LS-01 says that it stands at the item's top. Cost if wrong: large markers beside small text look low or high.
  - **`ShrinkToFit` around a list that is narrower than its indent can fail,** where a text in it gets less than a character's width at one of the scales it tries. It does the same around a padding that is too wide. Cost if wrong: an error instead of a small list.
  - **`Indent(0)` gives the default indent,** by the plan's ruling 1, as any indent does that the widest marker doesn't fit in. Cost if wrong: a caller who wants no indent at all gets one, which shows at once.
  - **3,999 numbers in letters need an indent of 1,447 points,** since the longest one has 154 letters, so such a list is refused. Page numbers are written the same way (PN-01). Cost if wrong: none known, since nobody reads such a number.
  - **The README doesn't name the list yet.** It changes on the release branch only.
- **Two calls of the fix itself:**
  - **A narrow space is reported by the page, not by the item.** A row throws at once. An item can't, because it can't tell a narrow space from a list that is only drawn narrower on this page. Cost if wrong: in a page header the error says that the header must fit in full, and gives the two widths in place of the sentence about the indent.
  - **Content is asked at a width of 1,000,000 points where the indent doesn't fit,** and no longer at an infinite one, which `Columns` refuses. Cost if wrong: none known, since no page is that wide.
- **An older fault, seen in the review and not changed here:** a column that is centred, set right or in an `Auto` item fails the document where a page ends between a short text and a row of fixed widths. On that page the column is as wide as the text, and asks the row again at that width. A list inherits this from `Column`. It has an issue of its own, [#278](https://github.com/Maviray/pdf/issues/278).
- **The suite,** with the fixes: 7,088 tests, 7,086 passed and the same 2 skipped, so 7,114 are expected on Linux. The gate files keep their hashes, 20 of 20 and 22 of 22, and the build has no warning.
- **After the minor one** (`c9dd236`): the 13 classes of the skill and the two of the list pass, 139 of 139, and the solution builds with no warning.

- **CI** on pull request [#279](https://github.com/Maviray/pdf/pull/279): the Build run [52985182454](https://github.com/Maviray/pdf/actions/runs/52985182454), on `c9dd236`, passed with 7,114 of 7,114 and none skipped. The files in its `generated-pdfs` artifact have the hashes of the local ones, 20 of 20 and 22 of 22. No fuzz run starts, since no parser changes. The run of the commit that records this is in the [release index](../README.md).
