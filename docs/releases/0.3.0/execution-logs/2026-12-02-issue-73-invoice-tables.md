# P2.9 Invoice gate on tables: execution log

Issue [#73](https://github.com/Maviray/pdf/issues/73). Plan: [2026-12-02-issue-73-invoice-tables.md](../plans/2026-12-02-issue-73-invoice-tables.md).

The branch `feature/73-invoice-tables` is cut from `develop` at `32cf22b`, the merge of #76. The plan was approved on 2026-12-02 and built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-02

- **Task 1, the invoice on a table** (`20df447`):
  - **Red as planned.** Both gates failed with `Page 1 shows the headings before the addresses.` Without `KeepTogether`, the totals split: `Nettobetrag` and `Umsatzsteuer 19 %` were on page 10 of the 392-item file.
  - **Green with every page's items and the totals unchanged:** ruling 1 held.
  - **Ruling:** the e-invoice gate reads what isn't an item from the header's date down, skipping the headings line, where it read from the headings down.
    - It assumed the headings stand above the addresses, which TB-10 moves below them on page 1.
    - It still checks that only the addresses stand above the items on page 1, and only the totals beside the items on page 10. On pages 2 to 10 it now also checks that nothing stands between the header and the headings.
  - **Ruling:** `InvoiceDocument.Create` sets its diagnostics handler only when one is given. `OnDiagnostic(null)` throws.
  - **Mutants:** 5 of 5 failed a test:
    - the headings also in the page header;
    - the headings as the table's first body row;
    - the totals without `KeepTogether`;
    - the rows without their 3 pt;
    - a `KeepTogether` around the whole table.
  - **Page 1, rendered:** the header, the addresses, the seven headings over the rule, then the items.
- **Checked once: nothing changes in the library.** On `20df447`, in Debug and in Release, the three gate files have the SHA-256 values of the 0.2.0 index:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`
- **Whole-branch review** by a fresh reviewer: ready to merge, with nothing critical or important, and four minor findings.
  - **What it ran:** the invoice tests and the whole suite with every validator, in worktrees of its own at the base and at the head.
  - **Every item stays where it was.** It compared the two invoices with `pdftotext -bbox`. All 385 items, the headings of pages 2 to 10 and the totals keep their page and their height. The longest description has 27.3 pt to spare, and the tightest heading, `Einheit`, 2.6 pt.
  - **The checks can fail.** The new checks fail when they should. Both page-1 `.txt` files are byte for byte the base's, and their strings copy out in content-stream order and in reading order.
  - **Deferred minors:**
    - on page 1 the address labels touch the date line, where the old heading block separated them. Padding of 10 above the addresses, which the reviewer tried, keeps every test green and page 1's items;
    - the gates assert no `KeepTogetherBroken`, as TB-10 says, where no diagnostic at all would also hold. They assert it after the other checks, so broken totals first fail on the page count;
    - the totals test doesn't pin its precondition, and its class's comment no longer covers it;
    - `InvoiceDocument.Create`'s body is indented under a wrapped call.
  - **Rulings on what the reviewer set aside:**
    - no automated check of the header row's rule or the columns' alignment. Neither L-17 nor TB-10 asks for one, and the viewer checklist covers them;
    - `Menge` and `Einheit` 4 pt apart: plan ruling 2;
    - the table sampler, these records, and a table's header on a page without body rows: P2.7's, and the next task.
- **Spec:**
  - L-17 has a dated line pointing to TB-10;
  - TB-10 says how every item stays where it was, and gives the columns' widths (rulings 1 and 2).
- **Viewer checklist:** it describes the table, with its status date 2026-12-02.
- **Full suite** on `20df447`:
  - Release, with every validator required: 1,995 of 1,995;
  - Debug: 1,994 passed and 1 skipped;
  - the text tests without ICU: 306 of 306 in Release.
- **CI** on `6d32a14`, [run 46887452519](https://github.com/Maviray/pdf/actions/runs/46887452519): 1,995 of 1,995 tests passed with none skipped, both invoice gates among them (#73's done-when), and the text tests without ICU passed 306 of 306. In its `generated-pdfs` artifact:
  - the hello-world, fonts and text gate files have the SHA-256 values of the 0.2.0 index;
  - `InvoiceGatePassesEveryCheck.pdf` is `20b944fa9f78817ddd532971158417ec1b92652cae97149b05558d97f6f42265`;
  - `EInvoiceGatePassesEveryCheck.pdf` is `cdd1a5b663a4e66720d945dd0f1df1df17b1a3787e1e20c9e5859ebba4ec1866`.

  The PR is [#77](https://github.com/Maviray/pdf/pull/77).
- **Task 3, room above the addresses** (`e506780`), added to the plan at the maintainer's request after the review. It fixes the review's first deferred minor.
  - **Ruling 5:** the addresses' 10 pt of padding moves from below them to above them. Their block keeps its height, so every item stays where ruling 1 put it.
  - **Red as planned:** `OnPage1TheAddressesStandClearOfTheDate` found `Absender` 0 pt below the date. Green at 10 pt.
  - **A helper:** `Poppler.Words` reads each word's box with `pdftotext -bbox`. Its parser has a test of its own, as `pdffonts`' has.
  - **Checked once: nothing else moves.** Of the 5,836 words on the 10 pages, 22 have another box than in `1d5cadb`'s file. They are the addresses' words, 10 pt lower, at the same x.
  - **Full suite** on `e506780`, Release, with every validator required: 1,997 of 1,997.
  - **CI**, [run 46920207708](https://github.com/Maviray/pdf/actions/runs/46920207708): 1,997 of 1,997, and the text tests without ICU 306 of 306. In its `generated-pdfs` artifact, the hello-world, fonts and text gate files keep the SHA-256 values of the 0.2.0 index, and the invoices change:
    - `InvoiceGatePassesEveryCheck.pdf` is `37a74f25d7adcaf2d1f7a3d55b1ef0229890fd0ed949de034126f85c4952b093`;
    - `EInvoiceGatePassesEveryCheck.pdf` is `003716e2fb1e884b2777b8c95a4f6ca6731352594205ba98be7bd59d02b817ad`.
