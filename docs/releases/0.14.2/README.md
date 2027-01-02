# Release 0.14.2: Fixes for lost content

**Status:** in progress, updated 2027-01-02.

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

- **Done, 2027-01-02:** `release/v0.14.2` is cut from `main` at `862c972`, and not from `develop`, which has the list element already. The code differs from `develop`'s only by that element. `next-version` is 0.14.2 on it.
- **Known:** a build of the release branch itself is called 0.15.0-rc.N, as with 0.14.1, since GitVersion raises the minor version on a release branch. The merge into `main` gives 0.14.2 all the same, as a merge commit and as a squash, tried in a copy of the repository. So no package is published from the branch by hand.
- **Done, 2027-01-02:** the README and `docs/README.md` name 0.14.2 as the published release, and the skill's table of versions has a row for it.
- **Done, 2027-01-02:** the Release suite passes 7,267 of 7,269 on Windows, and skips the two that run on Linux only. Built as version 0.14.2, it passes 7,260, and also skips the seven that compare hashes of a development build's files.
- **No viewer check is needed.** Every gate file keeps the SHA-256 value that it had in 0.14.1, so the earlier verdicts cover them all.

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

- The back-merge into `develop` keeps `develop`'s code, tests and 0.15.0 index, and sets `next-version` to 0.15.0 again.

## Layout

- `README.md`: this index. The fixes need no designs or plans of their own. The specs that they amend have dated lines.
