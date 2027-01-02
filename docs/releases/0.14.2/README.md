# Release 0.14.2: Fixes for lost content

**Status:** released 2027-01-02, as `v0.14.2`, from [#293](https://github.com/Maviray/pdf/pull/293), updated 2027-01-02.

Release 0.14.2 changes nothing in the API. It fixes five faults in the layout: content that was lost without an error, and documents that failed where they could be drawn. All five are in 0.14.1 too. They were found during the work on [0.15.0](../0.15.0/README.md), and are brought over from `develop`, without the list element, which comes with 0.15.0. Their records, with the CI runs and the random tests, are in [0.15.0's index on `develop`](https://github.com/Maviray/pdf/blob/develop/docs/releases/0.15.0/README.md).

| Work item | Scope | Status |
| --- | --- | --- |
| [#278](https://github.com/Maviray/pdf/issues/278) bug | A centred column that fails the document at a page end | Merged into `develop`, 2027-01-01, in [#282](https://github.com/Maviray/pdf/pull/282). Here as `a68de8a` |
| [#280](https://github.com/Maviray/pdf/issues/280) bug | A row's `Auto` item that loses content over a page end | Merged into `develop`, 2027-01-01, in [#283](https://github.com/Maviray/pdf/pull/283). Here as `8537d7c` |
| [#281](https://github.com/Maviray/pdf/issues/281) bug | A `ShrinkToFit` that loses content, or fails, at the size it measured | Merged into `develop`, 2027-01-01, in [#284](https://github.com/Maviray/pdf/pull/284). Here as `db47b83` |
| [#285](https://github.com/Maviray/pdf/issues/285) bug | A wrap item or an element in a line of text that loses what is below a turned wrap | Merged into `develop`, 2027-01-02, in [#287](https://github.com/Maviray/pdf/pull/287). Here as `f6c75c5` and `578207b`, whose tests leave out the list element |
| [#286](https://github.com/Maviray/pdf/issues/286) bug | A `ShrinkToFit` that is higher in its own width than it measured, so the item below it is lost | Merged into `develop`, 2027-01-02, in [#290](https://github.com/Maviray/pdf/pull/290). Here as `5ca4f21` |
| Documents | The documents, the plugin's skill and the licence's clause 10.4 speak of other PDF libraries in general | Merged into `develop`, 2027-01-02, in [#292](https://github.com/Maviray/pdf/pull/292). Here as `af18370` |

Before the release:

- **Done, 2027-01-02:** `release/v0.14.2` is cut from `main` at `862c972`, and not from `develop`, which has the list element already. The code differs from `develop`'s only by that element. `next-version` was 0.14.2 on it.
- **Known:** a build of the release branch itself would have been called 0.15.0-rc.N, as with 0.14.1, since GitVersion raises the minor version on a release branch. The merge into `main` gives 0.14.2 all the same, as a merge commit and as a squash, tried in a copy of the repository. So no package was published from the branch by hand.
- **Done, 2027-01-02:** the README and `docs/README.md` name 0.14.2 as the published release, and the skill's table of versions has a row for it.
- **Done, 2027-01-02:** the Release suite passes 7,267 of 7,269 on Windows, and skips the two that run on Linux only. Built as version 0.14.2, it passes 7,260, and also skips the seven that compare hashes of a development build's files.
- **No viewer check is needed.** Every gate file keeps the SHA-256 value that it had in 0.14.1, so the earlier verdicts cover them all.
- **Merged into `main`, 2027-01-02,** as `e906298`, from [#293](https://github.com/Maviray/pdf/pull/293), whose tree is `79ba365`'s. Its CI run, [53241230767](https://github.com/Maviray/pdf/actions/runs/53241230767), on `79ba365`, passed 7,295 of 7,295, with none skipped, and 558 of 558 without ICU. The allocation guard was within its ceilings: invoice 1,246,856 bytes, report 142,000,280, table 328,594,120, catalogue 617,947,120. Every gate file has its expected SHA-256 value. *Test as a release build* passed 7,262 of 7,269, and skipped the seven that compare pinned hashes. No fuzz run started, since no font or image parser changes.
- **Released, 2027-01-02:** the publish run, [53242294087](https://github.com/Maviray/pdf/actions/runs/53242294087), computed `0.14.2`, passed its tests, 7,262 of 7,269, and tagged `v0.14.2` on `e906298`. It pushed the packages to GitHub Packages and made the GitHub release, with `Maviray.Pdf.0.14.2.nupkg`, `Maviray.Pdf.Fonts.Default.0.14.2.nupkg`, `Maviray.Pdf.Fonts.System.0.14.2.nupkg`, `Maviray.Pdf.Hyphenation.0.14.2.nupkg` and `Maviray.Pdf.Images.0.14.2.nupkg`.

## For the release notes

- **Content no longer goes missing without an error** in these layouts:
  - a row's `Auto` item that goes on over a page end ([#280](https://github.com/Maviray/pdf/issues/280));
  - a `ShrinkToFit` under an alignment, in a row's `Auto` item or inside another `ShrinkToFit`, and the item below it ([#281](https://github.com/Maviray/pdf/issues/281), [#286](https://github.com/Maviray/pdf/issues/286));
  - what comes below a turned `Wrap`, row, table or contents, or a stretched image, in a wrap's item or in a line of text, and the text beside a turned picture in a row ([#285](https://github.com/Maviray/pdf/issues/285)).
- **Documents that failed are now drawn:** a centred or right-aligned column with a row, table or wrap of fixed widths at a page end ([#278](https://github.com/Maviray/pdf/issues/278)), and a `ShrinkToFit` around a row or table wider than its space ([#281](https://github.com/Maviray/pdf/issues/281)).
- **Some of these layouts look different:** the content that was lost takes its place, a `ShrinkToFit` can have another scale, and a row that lost content can have a few empty lines below it. Other documents are drawn as before.
- **A few unusual layouts now give an error** where they were drawn before, such as an empty turned `AspectRatio` box that is too wide for its column, in a wrap's item. The error names the element that doesn't fit.
- **The API doesn't change.**

## After the release

- **The back-merge into `develop`** keeps `develop`'s code and tests, which have the same fixes and the list element, and its `next-version`, 0.15.0. Four files conflicted: `GitVersion.yml`, the skill's table of versions, `Column.cs` and `OwnHeightDocumentTests.cs`. [#294](https://github.com/Maviray/pdf/pull/294) brought it, merged 2027-01-02 as `d3e64b0`. Its CI run [53281079878](https://github.com/Maviray/pdf/actions/runs/53281079878), on `b41a06b`, passed 7,369 of 7,369 and 558 of 558 without ICU, and the allocation guard was within its ceilings: invoice 1,246,912 bytes, report 142,084,872, table 328,769,576, catalogue 617,957,384. Every gate file keeps its SHA-256 value.

## Layout

- `README.md`: this index. The fixes need no designs or plans of their own. The specs that they amend have dated lines.
