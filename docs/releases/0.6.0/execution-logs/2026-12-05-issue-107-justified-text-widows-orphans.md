# P2.19 Justified text, widows and orphans: execution log

Issue [#107](https://github.com/Maviray/pdf/issues/107). Plan: [2026-12-05-issue-107-justified-text-widows-orphans.md](../plans/2026-12-05-issue-107-justified-text-widows-orphans.md).

The maintainer approved the plan on 2026-12-05. The branch `feature/107-justify-widows-orphans` is cut from `d33b201`, the head of the spec's pull request [#106](https://github.com/Maviray/pdf/pull/106), which wasn't merged yet. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-05

- **Task 1, justification in the text engine** (`0ec3589`):
  - **Red:** a build failure on `TextAlignment.Justify`. Then 6 of 11 tests failed on offsets and extra advances. The five cases that stay left already held.
  - **The fill:** preparation marks each cluster that can stretch (a lone U+0020 or U+00A0) and each word (a drawn cluster that isn't a space). A justified line's spaces between its first and last word share the extra width, after their glyphs.
  - **Mutants:** 6 of 6 failed a test:
    - the last line justified;
    - a line that ends at a required break justified;
    - a leading space given a share;
    - U+00A0 not stretched, and U+202F stretched;
    - the line's `Width` reported as the available width.
  - **Corrected before the commit:** the test file first held its no-break and soft hyphen characters raw. The repository's source rule wants escapes in the text tests.
- **Task 2, widow and orphan control** (`cf6fe38`):
  - **Red:** a build failure on the constructor. Then 8 of 11 tests failed on the lines each page holds.
  - **The element:** one method, `Placed`, trims the lines that fit by TX-03's rule, for `Measure`, `Draw` and PDF/A's missing-glyph check alike. `KeepsTogether` is true unless both counts are 1, so the paging loop's relax loop relaxes it where a page can place nothing.
  - **Mutants:** 3 of 4 failed a test:
    - the rule applied on a page that relaxes it;
    - `KeepsTogether` always false;
    - `Draw` drawing the untrimmed count.

    The fourth, `r − k <= widows` for `<`, is equivalent: when r − k equals the widows, r − widows is k.
  - **Ruling:** `TextElementTests.TheTooWideCheckCountsOnlyTheLinesThatFit` pinned a split that leaves one line. It checks the too-wide check, not splitting, so it passes `orphans: 1, widows: 1`, as the plan's ruling 8 says. No other test pinned a lone line.
- **Task 3, the fluent API** (`2129189`):
  - **Red:** a build failure on the three methods.
  - **The public API grows by exactly** `TextBuilder.Justify()`, `Orphans(int lines)` and `Widows(int lines)`.
  - **The document tests,** on A4 with Noto Sans at 10 pt, show:
    - a justified German paragraph copying out with each space once, by `pdftotext`;
    - every line but the last ending within 0.5 pt of the right margin, by `pdftotext -bbox`;
    - a paragraph that 0.5.0 split four and one now split three and two, and `Orphans(1).Widows(1)` splitting as before.
  - **Mutants:** 3 of 3 failed a test:
    - `Justify()` setting `Left`;
    - `TextNode` passing the defaults;
    - the check accepting 0.
  - **The Release suite,** with every validator required, passed 2,446 of 2,446.
- **GT-01:** the seven gate files keep their 0.5.0 SHA-256 values, so widow and orphan control moved no line in them:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de5…`;
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac5…`;
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4…`;
  - `InvoiceGatePassesEveryCheck.pdf`: `25c3d2ce…`;
  - `EInvoiceGatePassesEveryCheck.pdf`: `930f0d7e…`;
  - the image sampler: `a9d5ee43…`;
  - the composition sampler: `061ee31c…`.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, two important and six minor.
  - **It confirmed** GT-01's hashes, rebuilt on its own, and the five Review Focus items, by probes:
    - copying out with single spaces, in `pdftotext`'s default and `-raw` modes;
    - text under `AlignRight().MaxWidth(300)`, `AlignCenter()`, and in a Row's Auto and Flex items;
    - a line ending at a drawn soft hyphen, at the column's edge;
    - a table and a Row that would leave a lone line moving whole, and relaxing on a page that can place nothing;
    - `Draw` taking the count that `Measure` gave, at another width.
- **Fixed** (`37c9498`):
  - **An underline that ended at a stretched space stopped short of the space's share.** TX-02 says decorations run across the stretched spaces. The reviewer graded it minor. It is re-graded important, because an underlined phrase ending in a space showed a stub under a wide gap.
    - **Red, then green:** `AnUnderlineEndingAtAStretchedSpaceCoversItsShare`. The width was 12.5, and should be 15.
  - **`Widows` alone was never tested,** and passing the two counts the wrong way round to the element passed every test.
    - **Red, then green:** `ThreeWidowsCarryThreeLines`, as an element test and a document test. The swap now fails them.
  - **The `AlignRight` test didn't reach the refill at the text's own width:** `Width(300)` gives the text 300 pt in both passes.
    - **Red, then green:** the test now uses `MaxWidth(300)`, and checks one shared left edge.
  - **The Release suite** passed 2,449 of 2,449, with the gate hashes unchanged.
- **Rulings on what the reviewer set aside:**
  - **A split justified paragraph under an Align is filled at each page part's own measured width,** so its left edge can move from page to page. Align draws its child at its measured size, as it does for left-aligned text. A fixed `Width` keeps the edge.
  - **`pdftotext`'s default mode can break a very loose justified line into one word per line.** That is poppler's column detection, and the content stream is right. The tests compare words, and P2.23's sampler must too, or use `-raw`.
  - **Only spaces between words stretch,** as the plan's ruling 3 says.
  - **A count larger than the paragraph,** such as `Widows(10)` on five lines, pushes it to the next page, where it relaxes and splits, as TX-03 and TB-08 have it.
  - **Relaxing every element,** TB-08's fallback, lifts widow control for every Text on that page.
  - **Widow control could keep a page-count document from settling.** CO-04's cap and error report that, and nothing here exercises it.
  - **Copying out in Acrobat, Chrome and Firefox** is the viewer check's (GT-02).
- **Deferred minors:**
  - internal docs still name only KeepTogether and RequireSpace as keeping content together: `Element.KeepsTogether`, `PageContext.Relaxes` and `Table.NoRoom`. The summaries of `TextElement` and `TextNode` don't mention TX-03;
  - `Measure` runs `Count` twice when the rule trims to nothing, only to decide whether to report the size needed;
  - `Orphans` and `Widows` check their argument before whether the text is built, while the alignments check the state first;
  - no test pins a trailing U+00A0 left out of the share, a justified line across two spans, or an aligned refill that adds lines.
- **Pull request** [#112](https://github.com/Maviray/pdf/pull/112) into `develop`.
  - **CI** run [47574177164](https://github.com/Maviray/pdf/actions/runs/47574177164), on `2d0c6be`, passed 2,449 of 2,449, and the text tests without ICU 318 of 318. Its seven gate files have the 0.5.0 SHA-256 values on Linux too.
  - **The spec's pull request** [#106](https://github.com/Maviray/pdf/pull/106) was squash-merged as `e81c2f5`, with its tree equal to `d33b201`. `develop` was merged into the branch. The 0.6.0 index, which both sides had added, took the branch's version, and the merged tree equals `2d0c6be`'s, so the run covers it.
