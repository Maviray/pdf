# P2.18 Composition gate: execution log

Issue [#98](https://github.com/Maviray/pdf/issues/98). Plan: [2026-12-04-issue-98-composition-gate.md](../plans/2026-12-04-issue-98-composition-gate.md).

The maintainer approved the plan on 2026-12-04. The branch `feature/98-composition-gate` is cut from `develop` at `5731a39`, the merge of P2.17. The plan was built in one session, with one fresh reviewer for the whole branch at the end. Its values were measured on throwaway copies while planning: the item padding, the subtotals, the 402 items, and the sampler's pages and passes.

## 2026-12-04

- **Task 1, the invoice's subtotal rows** (`632c486`):
  - **Red:** both gates failed on the items on each page. `TheTotalsMoveToTheNextPageWhole` failed on items on page 11.
  - **Green:** the 63 tests in `Maviray.Pdf.Tests.Invoice`, with veraPDF and Mustang required. The e-invoice gate skips without them.
  - **Mutants:** 6 of 6 failed a test:
    - `Zwischensumme` without the sum of the pages before;
    - `Übertrag` with its own page's sum;
    - the condition `!IsLast` left out;
    - the condition `!IsFirst` left out;
    - the tally on the unit price;
    - the row's amount not flush right.

    An extra mutant, a hidden `Übertrag` row that keeps its height, fails on the items on page 1 first, so the check for gaps is a backstop.
  - **Ruling:** the totals test failed on items on page 11, not on its page count as the plan said. At 3 pt the 402 items run to page 11 too, so the red was still the missing layout.
- **Task 2, the composition sampler** (`b83d8de`):
  - **Red:** `TheCompositionSamplerPassesItsChecks` failed on its page count, 1 instead of 4, against a stub of one empty page. `ALastPageFooterThatPushesTheLastLineOverNeverSettles` passed at once, as the plan said: it pins CO-04's existing message.
  - **Mutants:** 5 of 5 failed a test:
    - the watermark centred in the content area: its box differs on page 4;
    - the header row without its fixed height: page 3 holds row 59;
    - the background over the main layer: page 1 shows no content;
    - the count condition at 4;
    - `b` tallied on page 1.
  - **Ruling:** the main layer's method is `MainLayer`, because a static method named `Main` trips CS0028, the entry point check.
- **Whole-branch review** by a fresh reviewer: ready to merge after two documentation fixes, with no critical finding, two important and five minor.
  - **It measured the five Review Focus items:**
    - the gap below the headings on page 1, 8.75 pt, and below the last item on page 10, 13.75 pt, against about 23 and 28 pt if a hidden row kept its space;
    - the 402-item invoice: page 10 ends with `Zwischensumme 125.775,70 €`, and page 11 has the totals and no `Übertrag`.
  - **It confirmed** that a watermark under the main layer fails the check of its pixels: 285 against 1,101.
- **Fixed** (`bb5faf9`), in documentation only, so no test can show the red. The suite ran again after the fixes.
  - **The viewer checklist** said every file is A4, and gave the composition sampler a text-copy column with no check behind it. It now gives the sampler's size, 420 × 600 pt, and what "looks right" means for it. It checks the sampler by its look only, as it does the image sampler.
  - **CO-07's watermark paragraph** was false where the header's or footer's height changes from page to page. A dated note says that the watermark stands still only while they keep their heights.
- **Rulings on what the reviewer set aside:**
  - **The public `Layers` docs' caveat** stays out of this branch, which changes nothing under `src/`. It joins P2.17's deferred minor about the docs.
  - **The 402-item invoice settles at 11 pages.** The first pass shows page 10 its `Zwischensumme`, and page 10 then never becomes the last page. That is CO-04's design.
  - **A table that starts after page 1** would show `Übertrag 0,00 €` on its first page. Conditions on an element's own first appearance are a CO-11 non-goal, and the invoice's table starts on page 1.
  - **The render's thresholds on Linux** are left to the pull request's CI run.
  - **The sampler crosses each kind of condition with each place,** not every pair. The invoice's `Übertrag` covers a condition on the first page in a table row.
  - **`InvoiceSubtotalRow`'s 70 pt amount box** would wrap amounts of €100 million or more. The data is far below that.
- **Deferred minors:**
  - **The check for a gap on page 10** has 0.25 pt of headroom: 13.75 pt against 14.
  - **`TheTotalsMoveToTheNextPageWhole`'s comment** doesn't say that it also pins CO-04's first pass.
  - **The sampler's page 4** doesn't list `Letterhead` as absent.
  - **The sampler asserts no determinism,** unlike the other gates.
  - **The two gates' class summaries** don't mention the subtotal rows.
- **The suite** on `bb5faf9`, in Release with every validator required: 2,415 of 2,415.
- **The gate files,** against the [0.4.0 index](../../0.4.0/README.md):
  - hello-world `78781de5…`, fonts `90b7fac5…` and text `58c1f7f4…`, unchanged;
  - the invoice, now `25c3d2ce92a107cde2f1707e8d22e01f6e969b2d8b4326ce8b48abf188ee9733`;
  - the e-invoice, now `930f0d7e18b1a7d92ddaf614a1a157e978ceb4ffb9c74be7125bdd472a661290`;
  - the composition sampler, `061ee31c9bd732c4aacbd3f4f6728b8a411f5f0fb2829119ea46e7942783395a`.
- **P2.17's CI record** missed #101's merge by seconds, so this branch carries it into [P2.17's log](2026-12-04-issue-97-layers.md).
- **Pull request [#102](https://github.com/Maviray/pdf/pull/102)** into `develop`.
  - **Build run [47311813148](https://github.com/Maviray/pdf/actions/runs/47311813148)** on `96f3136` passed 2,415 of 2,415 tests in Release, and the text tests without ICU 306 of 306. Both invoice gates and the sampler passed, which is #98's done-when.
  - **Its gate files and the sampler** have the SHA-256 values above, the same on Linux as on Windows, so the render's thresholds hold on Linux's poppler too.
