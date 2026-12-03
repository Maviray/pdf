# P2.14 Invoice gate with a logo: execution log

Issue [#86](https://github.com/Maviray/pdf/issues/86). Plan: [2026-12-03-issue-86-invoice-gate-logo.md](../plans/2026-12-03-issue-86-invoice-gate-logo.md).

The maintainer approved the plan on 2026-12-03. The branch `feature/86-invoice-gate-logo` is cut from `develop` at `0bad9f7`, which holds P2.11 to P2.13. The plan's values were measured on a throwaway copy before it was written. It was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-03

- **Task 1, the logo in the header** (`e67f2f3`):
  - **Red as planned:** both gates failed on the listing, which found no image where 20 lines were expected.
  - **Green:** all 63 tests in `Maviray.Pdf.Tests.Invoice` pass, veraPDF and Mustang among them. The logo is drawn at 96 × 32 pt, from x 442.5827 to the right margin, at the top of the header.
  - **The word check,** against `pdftotext -bbox` of the invoice at `0bad9f7`: 5,836 words on the ten pages.
    - 5,796 keep their boxes exactly.
    - The other 40 are `Rechnung`, `RE-2026-0042`, `Rechnungsdatum:` and `24.11.2026` on each page. They are exactly 132 pt further left, at the same heights.
    - Nothing else differs.
  - **Mutants:** 6 of 6 failed the invoice gate:
    - the `/SMask` reference dropped;
    - the soft mask inverted;
    - `Stretch` in place of `Contain`;
    - the logo first in the Row;
    - the logo on page 1 only;
    - a box 40 pt tall.

    The inverted mask didn't build at first (CS8602), and was rerun with `mask!`.
  - **Rulings:**
    - **`InvoiceLogo` came with the failing checks,** because they read its pixels and its PNG. The header came in Step 2.
    - **`InvoiceLogo.Png()` is a method that returns a copy,** because the analyzers refuse an array property.
    - **Each gate saves its own copy of the logo for Pillow.** The two gate classes run in parallel.
    - **`Poppler.RenderPage` names its file `<name>@<dpi>dpi-p<page>.ppm`,** outside the `<name>-*.ppm` that `Render` reads back.
    - **The listing's 144 ppi isn't asserted.** `PdfImageReport` doesn't parse it, and the render pins the drawn size, to about 1 pt (see the deferred minors).
    - **The plan's two alpha mutants were run in the library,** `PngImage` and `PngDecoder`, and not in the logo. Pillow reads the same logo, so a change to the logo changes both sides of the comparison.
- **Task 2, the image sampler in the viewer check** (`c1814e4`):
  - **The checklist** names `ImageSamplerTests/EachImageRendersAsPillowReadsIt.pdf`, describes its five pages image by image, and gives it a section in the report template.
  - **The description was checked** against renders of pages 2 and 4: every image is in its order and colours.
  - **L-17** gets its dated line pointing to IM-11.
  - **Ruling:** Task 2 landed as two commits. The checklist came before the review, and these records after it, so they could record it.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, two important and six minor.
  - **What it reproduced:**
    - the hashes and the word check;
    - 63 of 63 invoice tests with veraPDF and Mustang;
    - the image objects before the metadata in both files, at offsets 40 and 432 against 53,822, so `EInvoiceComparison.CheckFile` still compares them byte for byte.
  - **It also read the sampler's description** against `ImageSamplerTests` and `make_images.py`.
- **Fixed, test first** (`9b5bfcf`):
  - **The gates couldn't see a lost page group.** poppler draws a soft mask on white the same without `/Group`, and veraPDF doesn't ask for it in a file with an output intent. A writer that gave the group only to the page that first draws the logo passed the whole suite.
    - **Fix:** both gates check `/Group` in each of the ten page dictionaries.
    - **Red, then green:** that mutant, in `ContentStreamBuilder`, passed both gates before the fix and fails both after. Dropping every group fails too.
  - **The comparison with Pillow sat in the middle of `InvoiceChecks.Check`,** so a machine without Pillow skipped most of the e-invoice gate.
    - **Fix:** it is `InvoiceChecks.CheckLogoAgainstPillow` now, which each gate runs last, before only veraPDF and Mustang.
    - **Red, then green:** Python was taken off `PATH`, and the attachment's name was changed in `FacturXProfile`. Before the fix, the e-invoice gate ended as skipped. After it, the gate fails.
  - **The checklist's CMYK hint was wrong.** A viewer that reads the CMYK inverted shows four quadrants close to black, not red, green, blue and white. Pillow's inverted reading is black in all four, and so is poppler's with `/Decode` taken out. The line on images running together now says that smoothing between an image's own quadrants is fine.
    - **Ruling:** both were minor in the review. They became important because they mislead the person doing the check, the second into a wrong verdict.
- **Rulings on what the reviewer set aside:**
  - **The Linux hashes** come from the pull request's CI run.
  - **`CONTRIBUTING.md` doesn't list Pillow,** and hasn't since P2.11. That is left for 0.4.0's release docs. Since the fix, a contributor without Pillow loses only the comparisons with Pillow.
  - **CI's poppler** may list the soft mask differently. The run shows it, and the check fails loudly if it does.
  - **No library unit test covers a reused image's group.** The gates' new check covers it, and names the page that fails.
  - **The two renders at 144 dpi** add about 12 MB to the `generated-pdfs` artifact.
- **Deferred minors:**
  - **The logo's position and size are pinned only to about 1 pt.** The uniform neighbourhoods and the logo's transparent border hide a shift of up to 2 device pixels.
  - **Only the total of compared pixels, 7,356, is asserted,** not its breakdown by kind.
  - **`Poppler.RenderPage`** doesn't delete an old `.ppm` first, and has no self-test of its failure path, as `Render` has.
  - **Two checklist phrasings:**
    - "the image viewers differ most on" reads awkwardly;
    - the sampler's size isn't given in inches.
  - **`InvoiceChecks`' summary** has a line of 146 characters.
- **The suite** on `9b5bfcf`, in Release with every validator required: 2,329 of 2,329.
- **The gate hashes,** locally:
  - **unchanged,** as in the [0.3.0 index](../../0.3.0/README.md):
    - hello-world `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`;
    - fonts `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`;
    - text `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`.
  - **new, with the logo:**
    - `InvoiceGatePassesEveryCheck.pdf` is `d2af5e50dff9960046d71b71a8ab29fa854ec2bb3b9e4ad063c2f2ad8fdc28c6`;
    - `EInvoiceGatePassesEveryCheck.pdf` is `364a879d4536c7d6f427471d5312a5af75087f67a5fee56e7101732054e4965a`.
- **Pull request [#91](https://github.com/Maviray/pdf/pull/91)** into `develop`.
  - **Build run [47118416092](https://github.com/Maviray/pdf/actions/runs/47118416092)** on `5a2d5f9` passed 2,329 of 2,329 tests in Release, and the text tests without ICU 306 of 306. Both invoice gates passed, which is #86's done-when. CI's poppler lists the soft mask under its image's object number too.
  - **Its five gate files have the hashes above,** the same on Linux as on Windows. So the logo's streams are the same on both platforms.
