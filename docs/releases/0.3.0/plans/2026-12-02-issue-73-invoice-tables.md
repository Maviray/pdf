# P2.9 Invoice gate on tables: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the driving invoice lays its line items out as a table, with the headings as its header row and the totals kept together, and both invoice gates check that, still on 10 pages (TB-10).

**Architecture:**
- **`InvoiceDocument`** builds the items as a table of seven columns, with the headings as its header row, and wraps the totals in a `KeepTogether`. The page header loses the headings.
- **The rows are sized** so every item lands where it does today (ruling 1). The checks that pin each page's items and totals, and the viewer checklist that states them, keep their values.
- **`InvoiceChecks`** gains TB-10's checks of the headings, and both gates check that no `KeepTogetherBroken` is raised.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler, veraPDF and Mustang in the gates.

**Spec:** [P2 Tables](../specs/2026-12-02-p2-tables-design.md), decisions TB-09 and TB-10; L-17 of the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md) and E-10 of the [e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md). Work item [#73](https://github.com/Maviray/pdf/issues/73). Branch `feature/73-invoice-tables`, cut from `develop` at `32cf22b`, the merge of #76.

## Global Constraints

- The invoice is built only through the public API (L-17). Its data doesn't change, so the e-invoice's XML and amounts stay as they are (TB-10).
- Every check of L-17 and E-10 still holds, with the headings now the table's (TB-10).
- The library doesn't change, so every gate file but the two invoices keeps its SHA-256 (TB-09). The log records the hello-world, fonts and text files' values.
- Each task ends with one commit, subject `#73 <summary>`. The records are the last commit.

## Rulings made while planning

1. **Every item stays where it is.**
   - Each body cell has 3 pt of padding above it, the spacing the Column of Rows had between items.
   - The header row is the old heading block minus those 3 pt: 10 pt above the headings, then a rule of 0.75 pt with 3 pt on either side.
   - A Column adds no spacing at the top of a page, and a table row's padding comes on every page. So both layouts put each item's text at the same height. The pages keep their items, which the gate and the checklist state: 35, then 40 on each of pages 2 to 9, then 30.
2. **Seven columns, as TB-10 lists them.** Quantity and unit, today one cell, become `Menge` and `Einheit`.
   - `Menge` is flush right, and `Einheit` flush left.
   - A table has no spacing, so every cell but the first has 4 pt of padding on its left, the Row's spacing.
   - Widths: `Fixed(24)`, `Flex()`, `Fixed(38)`, `Fixed(38)`, `Fixed(66)`, `Fixed(38)` and `Fixed(70)`. That fits the bold headings, and leaves the description about 204 pt, where the longest needs about 180.
3. **The header row's rule is each header cell's bottom border.** The cells meet, so the rule runs across the table.
4. **`InvoiceDocument.Create` takes an optional diagnostics handler,** so both gates can check that no `KeepTogetherBroken` is raised.

## Review Focus

1. **A description or heading that wraps** in the narrower columns changes the pages. The gate's check of each page's first and last item would show it (Task 1).
2. **The headings on page 1** come after both addresses, and before item 1 (Task 1).
3. **Totals that don't fit below the last items** move to the next page whole, rather than split (Task 1).
4. **A viewer's copy of page 1** still holds the strings of `InvoiceGatePassesEveryCheck.txt`, now that the items are a table's cells (Task 1, by the strings pdftotext reads).
5. **The e-invoice's item lines,** which its gate reads with a pattern, still parse with the quantity and unit in two columns (Task 1).

---

### Task 1: The invoice on a table

**Files:**
- Modify: `tests/Maviray.Pdf.Tests/Invoice/InvoiceDocument.cs`, `InvoiceChecks.cs`, `InvoiceGateTests.cs`, `EInvoiceGateTests.cs`, `InvoiceDocumentTests.cs`
- Modify: `docs/qa/checklists/viewer-check.md`, and its status date

**Interfaces, produced:**
- `InvoiceDocument.Headings`: `Pos.`, `Beschreibung`, `Menge`, `Einheit`, `Einzelpreis`, `USt.` and `Betrag`.
- `InvoiceDocument.Create(InvoiceData invoice, FontRegistry fonts, byte[]? xml = null, Action<Diagnostic>? onDiagnostic = null)`.

- [ ] **Step 1: the failing checks.**
  - **`InvoiceChecks.Check`,** on each page (TB-10):
    - the heading line matches once;
    - it comes before the page's first `, Los`;
    - on page 1, it comes after the buyer's contact, the addresses' last line.
  - **Both gates** pass a list to `onDiagnostic`, and assert that it holds no `KeepTogetherBroken`.
  - **`InvoiceDocumentTests.TheTotalsMoveToTheNextPageWhole`:** `InvoiceSample.Create(392)` puts 37 items on page 10.
    - There is room for the totals' first line below them, but not all four.
    - The file has 11 pages. Page 11 holds `Nettobetrag`, both `Umsatzsteuer` lines and `Gesamtbetrag`, and no `, Los`. Page 10 has no `Nettobetrag`.
    - No diagnostic is raised.
  - **Run both gates.** Expected: they fail on the heading checks, because today's headings are in the page header, above the addresses.
- [ ] **Step 2: the table.**
  - **The header row:** each heading, in bold, has `PaddingTop(10).PaddingBottom(3).BorderBottom(0.75, Color.Black).PaddingBottom(3)` and its left padding and alignment (ruling 1).
  - **The body:** each cell has `PaddingTop(3)` and its left padding and alignment.
  - **Alignment:** `Menge`, `Einzelpreis`, `USt.` and `Betrag` are flush right in both.
  - **Outside the table:** the page header keeps the seller, the number and the date. The totals' Column is `KeepTogether().PaddingTop(6).BorderTop(...)` as before.
  - **The summaries** of `InvoiceDocument` and `InvoiceChecks` say what changed.
- [ ] **Step 3:** both gates and `InvoiceDocumentTests` pass, with `PageItems` and `Totals` unchanged. A different page item is a finding: compare row heights before changing a value.
- [ ] **Step 4: mutants,** each failing a test:
  - the headings also kept in the page header;
  - the headings as the table's first body row;
  - the totals without `KeepTogether`;
  - the rows without their 3 pt;
  - a `KeepTogether` around the whole table.
- [ ] **Step 5: the viewer checklist.**
  - **The header:** the seller, the number and the date.
  - **On every page:** the headings head the items, over a thin black rule. They come below the addresses on page 1, and at the top of the content on the other pages. `Menge` and the last three are flush right.
  - **The items:** the quantity flush right, then its unit.
  - Everything else stays as it is, with the status date 2026-12-02.
- [ ] **Step 6:** the suite, in Release with every validator required. Commit `#73 lay the invoice's items out as a table`.

### Task 2: Records

**Files:**
- Create: `docs/releases/0.3.0/execution-logs/<date>-issue-73-invoice-tables.md`
- Modify: `docs/releases/0.3.0/README.md`, `docs/releases/0.3.0/specs/2026-12-02-p2-tables-design.md`, `docs/releases/0.1.0/specs/2026-11-23-p1-layout-design.md`

- [ ] **L-17** gets one dated line pointing to TB-10:
  - the items are a table, with the headings as its header row;
  - the totals are kept together.
- [ ] **TB-10** takes rulings 1 and 2: the seven columns' widths, and items that stay where they were.
- [ ] **The index:** #72 merged, 2026-12-02, in [#76](https://github.com/Maviray/pdf/pull/76). #73 in review, linked to its plan and log.
- [ ] **The log:**
  - the commit, what differed from this plan and why, and the mutants;
  - the hello-world, fonts and text hashes against the 0.2.0 index, locally and in CI;
  - the review.
- [ ] Commit `#73 add the P2.9 plan and execution log`. Open the pull request into `develop`, and record its CI run, where both invoice gates must pass (#73's done-when).

### Task 3: Room above the addresses

*Added 2026-12-02, at the maintainer's request, after the review:* on page 1 the address labels touch the date line, at 90.74 pt both, where the old heading block stood between them.

**Ruling 5:** the addresses' 10 pt of padding moves from below them to above them. Their block keeps its height, so every item stays where ruling 1 put it. Between the addresses and the headings on page 1 there are 13 pt, the Column's 3 and the header row's 10, where there were 23.

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Validation/PdfWord.cs`, `PdftotextBboxParsingTests.cs`
- Modify: `tests/Maviray.Pdf.Tests/Validation/Poppler.cs`, `tests/Maviray.Pdf.Tests/Invoice/InvoiceDocument.cs`, `InvoiceDocumentTests.cs`

**Interfaces, produced:** `Poppler.Words(string path, int page)` runs `pdftotext -bbox` on one page, and `Poppler.ReadWords(string xhtml)` parses its output into `PdfWord(string Text, double XMin, double YMin, double XMax, double YMax)`, in points from the page's top left. The split follows `ListFonts` and `ReadFonts`.

- [ ] **Step 1: the failing tests.**
  - **`PdftotextBboxParsingTests`:** a fixed sample of two words on one page, with its DOCTYPE, parses to their texts and boxes; a word with `&amp;` comes out as `&`.
  - **`InvoiceDocumentTests.OnPage1TheAddressesStandClearOfTheDate`:** on page 1 of the invoice, the top of `Absender` is at least 10 pt below the bottom of `Rechnungsdatum:`, within 0.001 pt. Expected today: 0.
- [ ] **Step 2:** `content.Item().PaddingTop(10).Row(...)` for the addresses, where it was `PaddingBottom(10)`. The tests pass.
- [ ] **Step 3: check once that nothing else moves:** with `pdftotext -bbox`, every word of pages 1 to 10 but the addresses' has the box it had at `1d5cadb`. The log records the count.
- [ ] **Step 4:** the suite, in Release with every validator required. Commit `#73 leave room above the addresses`.
- [ ] **Step 5: the records.** The log's deferred minor becomes fixed, with the new invoice hashes from CI. The PR's description says so. Commit `#73 record the room above the addresses`.
