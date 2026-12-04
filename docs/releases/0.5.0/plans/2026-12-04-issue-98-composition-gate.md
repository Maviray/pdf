# P2.18 Composition gate: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the driving invoice carries its subtotal from page to page, `Zwischensumme` at the end of every page but the last and `Übertrag` at the start of every page but the first, checked against sums computed from its data. A composition sampler covers what the invoice doesn't.

**Architecture:**
- **`InvoiceDocument`** tallies every item's amount. Its table gains a header row holding `Übertrag` and a footer row holding `Zwischensumme`: page components under page conditions (CO-11). The items stand 2 pt apart instead of 3, so the invoice still runs to 10 pages.
- **`InvoiceChecks`** gains CO-11's checks, so both invoice gates run them. The e-invoice gate also compares the rows with sums of its XML's line totals.
- **`CompositionSamplerTests`** builds a four-page document with every kind of composition CO-11 lists, and checks its text, its passes and its render.
- **The library doesn't change.**

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler, Pillow, veraPDF and Mustang in the gates.

**Spec:** [P2 Composition](../specs/2026-12-03-p2-composition-design.md), decision CO-11, with CO-10's hashes; L-17 of the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), E-10 of the [e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md), TB-10 of the [tables spec](../../0.3.0/specs/2026-12-02-p2-tables-design.md) and IM-11 of the [images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md). Work item [#98](https://github.com/Maviray/pdf/issues/98). Branch `feature/98-composition-gate`, cut from `develop` at `5731a39`, the merge of P2.17 (#101).

## Global Constraints

- **The invoice is built only through the public API** (L-17). Its data doesn't change, so the e-invoice's XML and amounts stay as they are.
- **Every check of L-17, E-10, TB-10 and IM-11 still holds,** with PDF/A-3b, veraPDF, Mustang and no diagnostic. Only the items on each page change, as CO-11 allows.
- **Nothing under `src/` changes.** So the hello-world, fonts and text gate files keep the SHA-256 values of the [0.4.0 index](../../0.4.0/README.md) (CO-10). The invoice and e-invoice files get new values, and the log records them with the sampler's.
- **The process rules hold:** one type per file, and tests first. Each task ends with one commit, subject `#98 <summary>`, and the records are the last commit.

## Rulings made while planning

Each value below was measured on a throwaway copy of `5731a39`.

1. **The rows** (CO-11), in `InvoiceDocument.Items`:
   - **The tally:** each item's amount cell is wrapped in `Tally(InvoiceDocument.SubtotalKey, item.Net)`, with `SubtotalKey = "net"`.
   - **`Übertrag`:** a second header row, one cell over all seven columns: `header.Cell(columnSpan: 7).ShowWhen(page => !page.IsFirst).Component(new InvoiceSubtotalRow("Übertrag", throughThisPage: false))`.
   - **`Zwischensumme`:** the table's footer row, built the same way with `ShowWhen(page => !page.IsLast)` and `throughThisPage: true`.
   - **`InvoiceSubtotalRow(string label, bool throughThisPage) : IPageComponent`,** in its own file. It composes `PaddingTop(2).Row(...)`: the label flush right in a `Flex` item, and in a `Fixed(70)` item, flush right, `InvoiceAmounts.Format(page.TallyBefore(key) + (throughThisPage ? page.Tally(key) : 0))`. The width 70 is that of the amount column, so both amounts end at the table's right edge. Both rows use the items' regular weight.
2. **The items stand 2 pt apart, not 3:** each item cell's `PaddingTop(3)` becomes `PaddingTop(2)`.
   - At 3 pt the invoice runs to 11 pages.
   - At 2.5 pt it runs to 11 too. The first pass doesn't know the last page, so page 10 shows its `Zwischensumme` then, and the totals no longer fit below it. The next pass ends the same way, so the invoice would settle at 11 pages.
   - At 2 pt it runs to 10 pages: items 1–37 on page 1, 41 items on each of pages 2 to 9, and items 366–385 on page 10.
   - **The subtotals:**

     | Page | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
     | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
     | Subtotal (€) | 12.111,00 | 24.679,20 | 37.616,00 | 50.167,20 | 62.902,00 | 75.608,50 | 90.861,30 | 103.438,60 | 116.019,40 |

     Page 10's `Übertrag` (116.019,40 €), plus items 366–385, makes the net amount of 122.279,80 €.
3. **`InvoiceChecks` gains check 8, CO-11's rows.** `PageItems` becomes `[(1, 37), (38, 78), (79, 119), (120, 160), (161, 201), (202, 242), (243, 283), (284, 324), (325, 365), (366, 385)]`, and a new `Subtotals` holds ruling 2's nine amounts, as the checklist states them. On each page of the physical-layout text, `Zwischensumme` and `Übertrag` lines are matched by `^ *(Zwischensumme|Übertrag) +([\d.]+,\d\d) *€ *\r?$`:
   - **The sums come from the data:** for page n, the sum of `Net` over the items up to the last position printed on that page, formatted, equals `Subtotals[n - 1]`.
   - **`Zwischensumme`:** pages 1 to 9 have exactly one line, with `Subtotals[n - 1]`, after the page's last item and before the bank line. Page 10 has none.
   - **`Übertrag`:** pages 2 to 10 have exactly one line, with `Subtotals[n - 2]`, after the headings and before the first item. Page 1 has none.
   - **The net amount:** the last `Übertrag`, plus the amounts of page 10's items, is `invoice.Net`, which page 10 prints after `Nettobetrag`.
   - **Flush right:** by `Poppler.Words`, the `€` on each row's line ends within 0.5 pt of the rightmost `€` on its page, the items' amounts.
   - **No empty row where a row is hidden:** by `Poppler.Words`, page 1's first item stands less than one item row (14 pt) below the bottom of its headings, and page 10's `Nettobetrag` less than one item row below its last item.
4. **The e-invoice gate:**
   - **`OtherLines`** leaves out the rows' lines too, so its checks of page 1, pages 2 to 9 and page 10 keep their lists.
   - **A new `CheckSubtotals(root, pages)`** compares the rows with sums of the XML's `LineTotalAmount`, over the positions printed up to each page. Page 1 has `[Zwischensumme s1]`, pages 2 to 9 `[Übertrag s(n-1), Zwischensumme s(n)]`, and page 10 `[Übertrag s9]`. So the pages print the sums the XML implies.
5. **`TheTotalsMoveToTheNextPageWhole` takes 402 items, not 392.** They put 37 items on page 10, where the totals' first line fits but not all four, so the totals move to page 11 whole. The test also asserts:
   - page 10 ends with its `Zwischensumme`, the sum of all 402 items, because it isn't the last page;
   - page 11 has no `Übertrag`, because the table isn't on it.

   At 401 items the totals fit on page 10, and at 406 page 10 is full of items.
6. **The composition sampler,** `CompositionSamplerTests.TheCompositionSamplerPassesItsChecks`. Its components are private nested classes, as in `TallyDocumentTests`.
   - **The page:** pages of 420 × 600 pt with margins of 30, and Noto Sans at 10 pt with `LineHeight(1.2)`, so lines of 12 pt.
   - **The header** is a Column of three items:
     - a page component, `Header component: page {n} of {N}`;
     - an item of `Height(12)` holding a Row: `ShowWhen(IsFirst)` `Letterhead: first page only` on the left, and `ShowWhen(Number % 2 == 0)` `Header: even page` flush right. Its fixed height keeps the header the same on every page, so the watermark below it can't move (ruling 7);
     - `ShowWhen(Count >= 3).Height(36)` `Header: a document of three pages or more`. The condition records every `(Number, Count)` it is asked with.
   - **The footer** is a Column:
     - a page component, `Footer component: a={Tally("a")} b={Tally("b")}`, written with the invariant culture;
     - `ShowWhen(!IsLast)` `Footer: continued on the next page`.
   - **The content** is `Layers`: a layer `Background(#EEF2F7)`, then the main layer, then a layer `PaddingTop(180).AlignCenter()` holding `SAMPLE` at 60 pt in `#C8C8C8`, then a layer `AlignBottom().AlignRight()` holding a page component, `Layer component: page {n}`.
   - **The main layer** is a Column with `Spacing(6)`:
     1. `Components`, bold;
     2. a static component `Stamp: approved`, twice;
     3. a component whose content is a 1 pt black border, a padding of 4, `Frame around a component:`, and the stamp component;
     4. a page component, `Content component: page {n} of {N}`;
     5. `ShowWhen(IsFirst)` `Content: first page`;
     6. `ShowWhen(IsLast)` `Early item for the last page`;
     7. `ShowWhen(Number % 2 == 0)` `Early item for an even page`;
     8. `Tallies`, bold;
     9. `Tally("a", 10m)` on one paragraph of 40 sentences, `Split01 paragraph tallied as a, ten, on the page of its last part.` to `Split40 …`;
     10. `ShowWhen(IsFirst).Tally("a", 1000m)` `Hidden tally of a thousand`;
     11. `Tally("b", 2m)` `Tally b of two, on the page where a's paragraph ends`;
     12. `Table`, bold;
     13. a table with columns `Fixed(60)` and `Flex()`:
         - header rows: one cell over both columns, `ShowWhen(Number % 2 == 0)` `Table header: even page`; then `Row` and `Note`, bold;
         - 62 body rows, `Row 01` to `Row 62`, each with `a table row`;
         - a footer row over both columns: `ShowWhen(!IsLast)` `Table footer: the table goes on`;
     14. `ShowWhen(IsLast)` `Content: last page`.
   - **Its four pages:**

     | Page | Present | Absent |
     | --- | --- | --- |
     | 1 | `Header component: page 1 of 4`, `Letterhead: first page only`, the count line, `Components`, `Stamp: approved` 3 times, `Frame around a component:`, `Content component: page 1 of 4`, `Content: first page`, `Split01` to `Split30`, `Layer component: page 1`, `Footer component: a=0 b=0`, `Footer: continued on the next page`, `SAMPLE` | `Header: even page`, `Early item`, `Hidden tally`, `Table` |
     | 2 | `Header component: page 2 of 4`, `Header: even page`, the count line, `Split31` to `Split40`, `Tally b of two…`, `Table header: even page`, `Row 01` to `Row 22`, `Table footer: the table goes on`, `Layer component: page 2`, `Footer component: a=10 b=2`, `Footer: continued…`, `SAMPLE` | `Letterhead`, `Hidden tally`, `Content: last page` |
     | 3 | `Header component: page 3 of 4`, the count line, `Row 23` to `Row 58`, `Table footer: the table goes on`, `Layer component: page 3`, `Footer component: a=0 b=0`, `Footer: continued…`, `SAMPLE` | `Letterhead`, `Header: even page`, `Table header: even page` |
     | 4 | `Header component: page 4 of 4`, `Header: even page`, the count line, `Table header: even page`, `Row 59` to `Row 62`, `Content: last page`, `Layer component: page 4`, `Footer component: a=0 b=0`, `SAMPLE` | `Table footer`, `Footer: continued` |

   - **The passes:** the first pass shows each page its own number, so only page 3 has the tall line, and the pass ends with 3 pages. The second pass gives every page the line, and ends with 4. The third ends with 4 too. So the counts page 1's condition was asked with, with repeats in a row left out, are `[1, 3, 4]`: the sampler settles only in its third layout pass.
7. **The watermark stands still only if the content area does.** On the first throwaway sampler, the watermark was 6 pt higher on page 3, because that page's header lacked a line. The content slot's area is the page less the header and footer drawn on that page (CO-07). So the header row of ruling 6 has a fixed height. The watermark hangs from the top of the content area, so the last page's shorter footer can't move it either. The log records this for the review.
8. **The sampler's checks,** in order:
   - qpdf accepts the file, and it has 4 pages.
   - Ruling 6's strings are present and absent page by page. Each `Row nn` and `Splitnn` appears once in the document, on its page, in order. On each page, the main layer's strings come in the order of its items.
   - The condition's counts are `[1, 3, 4]`, as ruling 6 says.
   - By `Poppler.Words`, `SAMPLE` has the same box on all 4 pages.
   - **The render at 72 dpi**, in the content area x 30–390 and y 90–546:
     - the commonest colour on every page is the background's, (238, 242, 247);
     - page 1 has at least 1,000 pixels of the watermark's (200, 200, 200) whose 8 neighbours are that colour too, and each is that colour on every page. That shows the watermark at the same place and over the content (1,101 were measured);
     - every page has ink with a channel under 128 in the area's top half, y 90–318, so the content is drawn over the background.
9. **A document that can't settle,** `CompositionSamplerTests.ALastPageFooterThatPushesTheLastLineOverNeverSettles`:
   - **Setup:** the sampler's page and text, a footer `ShowWhen(IsLast).Height(100)` `Closing block on the last page`, and 40 lines `Line n` as the content.
   - **Expected:** `LayoutException` with the message `Document: the page count keeps changing the layout: the passes ended with 1, 2, 1 and 2 pages.`
10. **The two-pass hidden footer of CO-11's list** shows in the sampler as a footer hidden on the last page. The sampler as a whole needs three passes, for its count condition. The two passes of a hidden footer alone are pinned by `LayoutEngineTests.AFooterHiddenOnTheLastPageSettlesInTwoPasses`.
11. **L-17 gains an amended line,** as for TB-10 and IM-11: *Amended 2026-12-04, by [P2 Composition, CO-11](../../0.5.0/specs/2026-12-03-p2-composition-design.md):* every item's amount is tallied. The table ends every page but the last with a `Zwischensumme` row, and starts every page but the first, below its headings, with an `Übertrag` row. The items stand 2 pt apart, so it still runs to 10 pages.
12. **P2.17's CI record** missed #101's merge by seconds. The records commit applies it from `p217-ci-record.patch`, which touches only P2.17's log.

## Review Focus

1. **The totals moving to page 11:** page 10 then isn't the last page, so it ends with its `Zwischensumme`, and page 11 holds the totals with no `Übertrag` (Task 1, ruling 5).
2. **The first pass shows page 10 a `Zwischensumme`:** page 10 needs room for it in that pass, or the invoice settles at 11 pages with its totals alone on page 11. Ruling 2's padding leaves that room, and the gate's 10 pages pin it (Task 1).
3. **A hidden row leaves no gap:** page 1 without `Übertrag`, and page 10 without `Zwischensumme` (Task 1, ruling 3's last check).
4. **The e-invoice's printed sums against its XML:** a reader of the XML gets the sums the pages print (Task 1, ruling 4).
5. **A watermark that moves with the header's or footer's height:** a reasonable user expects a watermark in the content slot to stay put. The sampler avoids the case, and the render pins its pixels on every page (Task 2, ruling 7). The reviewer weighs whether CO-07's watermark paragraph and the `Layers` docs need the caveat.

---

### Task 1: The invoice's subtotal rows

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Invoice/InvoiceSubtotalRow.cs`
- Modify:
  - in `tests/Maviray.Pdf.Tests/Invoice/`: `InvoiceDocument.cs`, `InvoiceChecks.cs`, `EInvoiceGateTests.cs` and `InvoiceDocumentTests.cs`;
  - `docs/qa/checklists/viewer-check.md`;
  - `docs/releases/0.1.0/specs/2026-11-23-p1-layout-design.md`.

**Interfaces, produced:** `InvoiceDocument.SubtotalKey`, and `InvoiceSubtotalRow` as ruling 1 has it.

- [ ] **Step 1: the failing checks:**
  - `InvoiceChecks`' check 8, with `PageItems` and `Subtotals` as ruling 3 has them;
  - the e-invoice gate's `CheckSubtotals` and `OtherLines`, as ruling 4 has them;
  - `TheTotalsMoveToTheNextPageWhole` with 402 items and its two new assertions, as ruling 5 has them.
  - **Expected:** both gates fail on `PageItems`. The totals test fails on its page count.
- [ ] **Step 2: the rows and the padding,** as rulings 1 and 2. The summaries of `InvoiceDocument`, `InvoiceChecks` and the gates say what changed.
- [ ] **Step 3: both gates and `Maviray.Pdf.Tests.Invoice` pass,** with no diagnostic.
- [ ] **Step 4: mutants,** each failing a test:
  - `Zwischensumme` without `TallyBefore`;
  - `Übertrag` with its own page's tally added;
  - the condition `!IsLast` left out;
  - the condition `!IsFirst` left out;
  - the tally on the unit price, not the amount;
  - the row's amount not flush right.
- [ ] **Step 5: the viewer checklist's invoice section:**
  - the new items on each page, and ruling 2's rows and amounts;
  - what to look out for: each `Übertrag` is the `Zwischensumme` of the page before. The status date becomes 2026-12-04, and the intro says that since 0.5.0 the invoice and e-invoice carry the rows.
  - L-17's amended line, ruling 11.
- [ ] **Step 6:** run the suite in Release, with every validator required. Commit `#98 carry the invoice's subtotal from page to page`.

### Task 2: The composition sampler

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fluent/CompositionSamplerTests.cs`
- Modify: `docs/qa/checklists/viewer-check.md`

- [ ] **Step 1: the failing tests,** as rulings 8 and 9, against a sampler that is one empty page.
  - **Expected:** `TheCompositionSamplerPassesItsChecks` fails on its page count. `ALastPageFooterThatPushesTheLastLineOverNeverSettles` is a new test of existing behaviour, so it passes at once. The log says so.
- [ ] **Step 2: the sampler,** as rulings 6 and 7.
- [ ] **Step 3: both tests pass,** and the file is saved as `TheCompositionSamplerPassesItsChecks.pdf`.
- [ ] **Step 4: mutants,** each failing a test:
  - the watermark `AlignMiddle()` in place of `PaddingTop(180)`. Page 4's shorter footer moves it;
  - the header row's `Height(12)` left out. Page 3's header loses a line;
  - the background layer after the main layer;
  - the count condition `Count >= 4`;
  - the tally of `b` in the main layer's first item.
- [ ] **Step 5: the sampler joins the viewer check:**
  - **The intro:** it joins the 0.5.0 release check.
  - **The files:** `CompositionSamplerTests/TheCompositionSamplerPassesItsChecks.pdf`.
  - **"What the composition sampler should look like":** the four pages as ruling 6 has them.
    - The light blue-grey content area.
    - The grey `SAMPLE` over the text, at the same place on every page.
    - The header's and footer's lines page by page.
    - **What to look out for:** the watermark doesn't move between pages. `Footer: continued on the next page` is missing on page 4 only. The tallies read `a=10 b=2` on page 2 only. No table row is missing or repeated where a page ends.
  - **The report template:** a section for it, as for the image sampler.
- [ ] **Step 6:** run the suite in Release, with every validator required. Commit `#98 add the composition sampler`.

### Task 3: Records

**Files:**
- Create: `docs/releases/0.5.0/execution-logs/<date>-issue-98-composition-gate.md`
- Modify: `docs/releases/0.5.0/README.md`, `docs/releases/0.5.0/execution-logs/2026-12-04-issue-97-layers.md`

- [ ] **P2.17's CI record:** `git apply` the patch of ruling 12.
- [ ] **The index:** #97 merged, 2026-12-04, in [#101](https://github.com/Maviray/pdf/pull/101). #98 in review, with its plan and log.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the five gate files against the [0.4.0 index](../../0.4.0/README.md): hello-world, fonts and text unchanged, and the invoice's and e-invoice's new values;
  - the sampler's value;
  - the review.
- [ ] **Commit** `#98 record P2.18`. Open the pull request into `develop`, and record its CI run. Both invoice gates and the sampler must pass there, which is #98's done-when.
