# P2.5 E-invoice gate: execution log

Issue [#60](https://github.com/Maviray/pdf/issues/60). Plan: [2026-12-01-issue-60-e-invoice-gate.md](../plans/2026-12-01-issue-60-e-invoice-gate.md).

The branch `feature/60-e-invoice-gate` is cut from `develop` at `9e34404`, the merge of #64.

## 2026-12-01

- **Baseline:** Debug 1,781 passed and 1 skipped, with poppler first on `PATH`.
- **Planning.** A throwaway gate passed, and showed that Mustang's verdict and profile aren't enough: with a second invoice of the same profile in the file it said `valid` three times, and had read the other one. The plan's rulings 1 and 2 change E-09 and E-10.
- **Task 1, the data and the XML** (`f97d802`):
  - **ruling:** a unit price keeps up to four decimals, where the plan gives amounts two;
  - **ruling, reversed by the review:** the buyer's contact was written as it is printed, with `z. Hd.`;
  - 24 of 24 mutants failed a test.
- **Task 2, the XML Mustang reads** (`2aa1c0d`):
  - **ruling:** `Mustang.CheckXml` is a method of its own, because extracting takes half a second and validating four;
  - Mustang's extraction exits with 0 also when there is no XML, and copies a file that isn't a PDF. So only the bytes it writes count, and only after the validation;
  - 10 of 10 mutants failed a test.
- **Task 3, the gate** (`844e777`):
  - **ruling:** inside a cell the space is optional in the pattern of an item's line. pdftotext's layout mode drops the one of `7 %`, which its raw mode and PDFium read. The review showed that the risk is wider than this ruling said, see below;
  - **ruling:** `InvoiceChecks` asserts that there are fonts before it looks at each of them. An empty list passed L-17's gate;
  - **ruling:** the plain invoice is saved as `PlainInvoice.pdf`, because `Poppler.Render` deletes old renders by the start of the file's name;
  - 32 of 32 faults failed the e-invoice gate, each at the check meant for it: 13 in the library, 18 in the XML and 1 on a page. 12 of 12 faults failed L-17's gate after its checks moved. Of the image comparison's mutants, 3 of 5 failed a test, and the other two change nothing that can be seen;
  - **a miss:** the plan lists a fault in the gate itself, the plain render taken from the e-invoice's file. It wasn't tried, and it passed.
- **Task 4, the checklist** (`8f1dfd8`):
  - **ruling:** the invoice's own snippet is corrected as well. With a wrong path it had nothing to look for and printed `Exact`.
- **The library:** nothing in `src/` changed. The gate found no fault there, and neither did the review.
- **Whole-branch review** by a fresh reviewer: ready to merge with fixes, with no critical, three important and eight minor findings.
  - It tried about 70 faults, 27 of them in `src/` against the whole suite. It ran the gate under five cultures, on 4 and on 2 processors, and in a path with a blank, an umlaut and parentheses. It found the XML correct with Mustang's notices on and with factur-x, and the plain invoice unchanged.
  - **Fixed** (`0256953`), each with a test that failed first or a fault that passed before:
    - **"Byte for byte" was only tested with XML that couldn't show a difference.** A byte-order mark, CR LF, indentation or a line end at the end of the XML could have been lost without any test noticing. Nine forms are tested now, and one with the validators. The library was right.
    - **The e-invoice was compared with the plain invoice by its pixels only.** A crop box, a user unit, invisible text, an empty Info dictionary, lost metadata and a lost language all passed the whole suite. `EInvoiceComparison` compares the files themselves. **Ruling:** it is a class with tests of its own, because in the gate the two are always the same, so only such tests can show that it fails. The gate's missed fault fails now.
    - **A space without a character passed every test.** pdftotext makes the spaces from the gaps. PDFium would have copied `MavirayGmbH RechnungRE-2026-0042`. Both gates now read the fonts' maps.
    - **Regraded as important:** lines that the pages print in addition; amounts with more decimals, which the gate rounded; the contact's name and the payment terms in the XML; 60 seconds for an external tool, which a busy machine can exceed (180 now, **without a test**); and the checklist's snippets, whose wording for Acrobat is from general knowledge, because Acrobat wasn't run.
  - **Faults after the fixes:** 30 of 30 new ones fail, the reviewer's surviving ones among them, and the 44 earlier ones still do. 20 of 20 mutants of `EInvoiceComparison` fail a test, one of them after its test was replaced.
  - **Deferred minors:**
    - L-17's gate writes the invoice twice in the same second, so a creation date from the clock in the test document passes it. The e-invoice gate notices one;
    - a unit printed as another one with the same code, such as `Heft` as `Stk.`, and another telephone number of the seller pass both gates. The XML has neither.
  - **Not explained:** one unnamed failure in one of the reviewer's runs, with several suites running at once. It passed when repeated. Another was a timeout of 60 seconds under 24 parallel tests on 4 processors.
  - **Rulings on what the reviewer set aside:**
    - determinism across platforms: the plan wants no stored hash, and the file is compared with CI's below;
    - other versions of poppler, and Linux: CI runs them;
    - `TheCultureDoesntMatter` fails with invariant globalization, as `SavesAreIdentical` does: only the text tests run that way (T-01);
    - a fault that changes the plain and the e-invoice's pages alike: the layout and text tests own it;
    - no BIC, seller contact, trade register or electronic address in the XML: XRechnung and Peppol ask for them, EN 16931 doesn't;
    - no delivery date on the pages, check digits of the VAT number, the bank's name against the IBAN: synthetic data, and E-10 freezes the pages;
    - foreign entries of the catalog: the whole catalog is compared now;
    - time zones: the gate's date has a fixed offset, and other tests cover zones;
    - 20 more images in CI's artifact: they compress well and expire after 14 days;
    - what a person sees in Acrobat, Chrome and Firefox: the release check.
- **Checked once, on the final files:**
  - **The plain invoice** is byte for byte that of `9e34404`.
  - **factur-x 7.10** reads the file name, the flavor, the level and 381,375 bytes of XML, and its schema accepts them.
  - **The XML** agrees in all 6,604 elements with the one a Python script made for the spec phase, from the same data and independently of this code.
  - **PDFium** (159.0.8149.0), Chrome's engine, draws ten pages with the same pixels as the plain invoice's at 100 dpi, and as a control no page is like the next. It finds one attachment, `factur-x.xml`, with the XML's bytes.
  - **The checklist's snippets:** 18 cases in PowerShell 7.7 and 5.1, with the clipboard replaced by a function. None prints a wrong `Exact`.
  - **Debug and Release** write the same file, 64,470 bytes.
- **Spec:** E-09 takes the extraction. E-10 takes the lines, the comparison of the files, the spaces, and what the checklist counts. The release index names the viewer check.
- **Full suite** after the fixes: Release 1,854 of 1,854; Debug 1,853 passed and 1 skipped; the text tests without ICU 306 of 306. It takes 42 to 50 seconds, where it took 33.
- **CI** on `df73f0f`, [run 46676754956](https://github.com/Maviray/pdf/actions/runs/46676754956): 1,854 of 1,854 tests passed with none skipped, and without ICU the text tests passed 306 of 306. Its files, written on Linux and checked with poppler 26.01.0 and qpdf 12.3.2, are byte for byte those written on Windows: the e-invoice, its XML and its text, and the five plain gate files. The e-invoice has the SHA-256 `a42122aa4fcd87afa8b12dc3e60dc753ff704cf5c765f374a07ad4be8f2c5729`. The PR is [#65](https://github.com/Maviray/pdf/pull/65).
