# #137 P3.9 Page numbering and labels: execution log

Issue [#137](https://github.com/Maviray/pdf/issues/137). Plan: [2026-12-08-issue-137-numbering.md](../plans/2026-12-08-issue-137-numbering.md).

- **Approval:** the maintainer approved the plan on 2026-12-08 ("approved. go ahead").
- **The branch:** `feature/137-numbering`, cut from `develop` at `10cf5bf`, the merge of P3.8's minors.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `10cf5bf`, in Release: 2,934 of 2,934.

## 2026-12-08

- **Task 1, the formats, runs and the numbers on the page** (`f4e919d`):
  - **Red:** the build failed on `NumberFormat`.
  - **A ruling:** `NumberFormat.Decimal` carries a `SuppressMessage` for CA1720, which the recommended analyzers raise for a member named after a type. NV-01 fixes the name, and PDF's page labels call the style decimal. It is the repo's first suppression, on that member only.
  - **A test's fix:** the document tests' first draft used `PageSize.A6`, which the library doesn't have. They use 300 × 300 pt pages.
  - **Green:** with the engine tests, 62 of 62.
  - **The suite:** 2,968 in Debug, none failing, and the 8 that run only in Release skipped.
- **Task 2, `PageNumberOf` and the contents in their page's format** (`f5d7d55`):
  - **Red:** the build failed on `LabelOf`. With only the recorder's two methods in place, the three tests showed positions: `2` for `ii`, and `4` for the body's `2`.
  - **A ruling:** `ContentsEntryTests` didn't change, though the plan listed it. It builds its entries through the contents element, so the entry's new argument never reaches it.
  - **Green:** 41 of 41, with the contents entries' tests.
  - **The suite:** 2,972 in Debug, none failing.
- **Task 3, the page labels** (`69dd316`):
  - **Red:** the build failed on `Pdfium.PageLabels`. With only the tool in place, five tests failed for the reasons planned: the catalog had no `/PageLabels`, PDFium read empty labels, and no page was labelled. `ADocumentWithoutPageNumbersHasNoPageLabels`, `WithoutARestartNoPageIsLabelled` and veraPDF's test passed at once: they pin RG-01 and PDF/A across the change.
  - **Green:** 59 of 59, veraPDF's among them, for PDF/A-2b and 3b.
  - **The suite:** 2,981 of 2,981 in Release. The ten gate files keep their hashes.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `10cf5bf..69dd316`.
  - **What it verified,** in worktrees of its own:
    - the Release suite, 2,982 of 2,982, with a byte probe of its own;
    - three documents without restarts, using a contents page, linked `PageNumberOf` spans, sections, headings on three levels, `PageCount` across three sets, a page condition, a page component and a tally, have the same SHA-256 at `10cf5bf` and `69dd316`;
    - a Roman contents page that grows to three pages and pushes the body settles: PDFium reads `i` to `iv`, then `1` to `31`, the front matter's footers read `i of iv` to `iv of iv`, and the contents lists `Foreword iv` and `H1 2` to `H30 31`;
    - a limit error throws before its page begins, in the first layout pass, so `Save` writes nothing;
    - all five styles read back in PDFium, `/R` from 4 as `IV`, `V`, and `/a` from 26 as `z`, `aa`, and `qpdf --check` is clean.
  - **Critical:** none.
  - **Important:** none.
  - **The executor's rulings:** it agreed with both, the suppression on `NumberFormat.Decimal` and `ContentsEntryTests` left unchanged.
  - **Rulings on what the reviewer set aside:**
    - **A run that starts within a page or two of 3,999 or `int.MaxValue`** can throw in the first layout pass, whose layout may have more pages than the settled one. PN-01 says a page past the limit throws, and the case is contrived.
    - **In a document without layout passes,** a limit error throws in the render pass, after the pages before it were written to the stream. That is L-04's rule for every render-pass error.
    - **A page condition's even and odd pages** follow the run, not the position, as PN-02 chose and books do.
    - **With a restart, every set's last page is compared,** not only where runs end, as ruling 6 says. It may cost one more pass in a rare layout.
    - **Letters count `aa`, `bb`,** not `aa`, `ab`, as PN-01 and PDF's page labels count.
    - **An internal `PageLabel` of number 0** throws when written. No path builds one.
    - **The navigation sampler, the viewer check and the design document's amendments** are P3.10's and the docs pull request's.
  - **Minors, for the maintainer:**
    - `PageBuilder.PageNumbers`' doc doesn't say that the viewer's page box shows the same labels, as the plan's ruling 10 asked.
    - **Letters have no limit, and an extreme start is costly.** With `UpperLetters` and a `PageNumber()` footer, a start of 50,000,000 takes 3.0 s and allocates 1.9 GB; `int.MaxValue - 1` takes 138.8 s and 85.6 GB, before the footer's fit error. Ruling 2 named only the fit error as the cost.
    - **Test gaps,** where the reviewer's probes show the code right: no document test writes `/R` or `/a` and reads it back; no test covers `PageCount` across a run that continues into a set without `PageNumbers`; and no test covers ruling 6's message when restarts alone compare the sets' last pages.
    - **Doc wording:** `PageInfo.Count` and `TextBuilder.PageCount` say "the last page before the next restart", which misreads for the last run; `Diagnostic.ElementPath` and `LayoutException.ElementPath` don't say that a path's `Page n` is the position, not the label.
- **Task 4, the records:** this log, the release index's row for #137, and #142's CI run in #136's log. #142 merged before its CI record was pushed.
- **CI** on pull request [#143](https://github.com/Maviray/pdf/pull/143):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47976102788](https://github.com/Maviray/pdf/actions/runs/47976102788) | `a0297e3` | Build passed: 3,007 of 3,007, 389 of 389 without ICU, and the allocation guard within its ceilings: invoice 1,217,808 bytes, report 141,788,000, table 320,292,216, catalogue 617,891,608 |
  | [47976906090](https://github.com/Maviray/pdf/actions/runs/47976906090) | `a670ac1` | Build passed, on the CI record. Merged on 2026-12-08 as `f0c2a3a`, whose tree is `a670ac1`'s |

## 2026-12-08, the minors

- **The request:** after merging #143, the maintainer asked for letters to end at 3,999, and for the test gaps and the doc wording to be fixed as the executor sees fit. The branch is `fix/137-review-minors`, cut from `develop` at `f0c2a3a`.
- **The fixes** (`4cad77d`, `67ebcf0`, `72ce62b`):
  - **Letters end at 3,999,** as Roman numerals do.
    - The spec gains PN-04, which replaces PN-01's letters. PN-01's letters bullet gets a dated line pointing to it.
    - `PageLabel.Cap` and `IsCapped` replace `MaxRoman`. A label past the cap throws in either format, and the engine's error names the format: `Page 2: the page would be number 4000, and letters end at 3999.`
    - **Red, then green:** `ANumberPastThreeThousandNineHundredNinetyNineThrows`, for the two letter formats, and `ALetterNumberPastThreeThousandNineHundredNinetyNineThrows`. Its footer shows no number: in letters, 3,999 is `u` written 154 times, as `LettersRunToThreeThousandNineHundredNinetyNine` pins.
  - **`PageNumbers`' doc** says the file's page labels carry the same numbers, so a viewer's page box shows what the page shows, as the plan's ruling 10 asked. `NumberFormat`'s letters say they end at 3,999.
  - **The test gaps.** Each test passed at once, since the code was right, and failed under a mutation of the code it guards:
    - `UpperRomanAndLowerLettersAreLabelled` writes `/R` from 4 and `/a` from 26, and reads `IV`, `V`, `z` and `aa` from PDFium and the footers. It fails when the writer writes `/r` and `/A`.
    - `APageCountCountsTheSetsItsRunContinuesInto` reads `i of iii` to `iii of iii` across a set that continues the front matter, then `1 of 2`. It fails when a run's count stops at the end of the page's own set.
    - `WithARestartASetWhoseLastPageSwingsIsNamed` has no page information. One run swings between two pages and one, and the next between two and three, so the count stays 4. It expects `the last page of page set 1 keeps changing the layout: the passes ended it on pages 2, 1 and 2.` It fails when the passes compare the sets' last pages only with page information.
  - **The doc wording:**
    - `PageInfo.Count` and `TextBuilder.PageCount` say the run ends where the next restart begins, or with the document.
    - `Diagnostic.ElementPath` and `LayoutException.ElementPath` say a path's page is its position in the document, whatever number it shows.
- **The suite:** Release, 2,990 of 2,990, and the ten gate files keep their hashes.
- **The records:** this section, #143's last CI run in the table above, and the release index's rows for the spec and #137.
- **CI** on pull request [#144](https://github.com/Maviray/pdf/pull/144):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [48023921809](https://github.com/Maviray/pdf/actions/runs/48023921809) | `846b23d` | Build passed: 3,016 of 3,016, 389 of 389 without ICU, and the allocation guard within its ceilings: invoice 1,217,808 bytes, report 141,789,256, table 320,509,552, catalogue 617,875,520 |
  | [48024715700](https://github.com/Maviray/pdf/actions/runs/48024715700) | `c57bc14` | Build passed, on the CI record: 3,016 of 3,016, 389 of 389 without ICU, and the allocation guard within its ceilings: invoice 1,217,808 bytes, report 141,822,704, table 320,460,792, catalogue 617,891,608. Merged on 2026-12-08 as `3ed5f61`, whose tree is `c57bc14`'s |
