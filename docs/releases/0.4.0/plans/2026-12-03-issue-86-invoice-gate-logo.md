# P2.14 Invoice gate with a logo: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the driving invoice carries a logo at the right of its page header: a PNG with an alpha channel, made for the tests, in a `Contain` fit. Both invoice gates check it, still on 10 pages with every item on its page. The image sampler joins the viewer check.

**Architecture:**
- **`InvoiceLogo`,** a test-side helper, draws the logo pixel by pixel and builds its PNG with `TestPngBuilder`.
- **`InvoiceDocument`'s header** becomes a Row:
  - today's header in a `Flex` item;
  - the logo in a box at the right, no taller than the header's text, so every item stays where it is.
- **`InvoiceChecks`** gains IM-11's checks: the image listing, page 1's render against Pillow, and the same logo on every page. Both gates also check that no diagnostic is raised.
- **The library doesn't change.**

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler, Pillow, veraPDF and Mustang in the gates.

**Spec:** [P2 Images](../specs/2026-12-03-p2-images-design.md), IM-11's invoice and its viewer check, and IM-10's hashes; L-17 of the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), E-10 of the [e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md) and TB-10 of the [tables spec](../../0.3.0/specs/2026-12-02-p2-tables-design.md). Work item [#86](https://github.com/Maviray/pdf/issues/86). Branch `feature/86-invoice-gate-logo`, cut from `develop` at `0bad9f7`, which holds P2.11 to P2.13.

## Global Constraints

- **The invoice is built only through the public API** (L-17). Its data doesn't change, so the e-invoice's XML and amounts stay as they are.
- **Every check of L-17, E-10 and TB-10 still holds, with its values.** That includes the items on each page, the totals, the strings page 1 copies out, PDF/A-3b, veraPDF and Mustang.
- **Nothing under `src/` changes.** So the hello-world, fonts and text gate files keep the SHA-256 values of the [0.3.0 index](../../0.3.0/README.md) (IM-10). The invoice and e-invoice files get new values, and the log records them.
- **The process rules hold:** one type per file, and tests first. Each task ends with one commit, subject `#86 <summary>`, and the records are the last commit.

## Rulings made while planning

Each value below was measured on a throwaway copy of `0bad9f7` with this header and logo. There both invoice gates and all 63 tests in `Maviray.Pdf.Tests.Invoice` passed, veraPDF and Mustang among them.

1. **The header** is `header.Item().Row(...)` with `Spacing(12)`:
   - a `Flex()` item, holding today's header as a Column: the seller and the number in one row, and the date below them;
   - `Fixed(120).Height(32).AlignRight().Image(InvoiceLogo.Png, ImageFit.Contain)`, the spec's own form.

   Where things land:
   - **The logo** is drawn at 96 × 32 pt, from x 442.5827 to the right margin at 538.5827, and from the header's top, y 56.6929, to 88.6929.
   - **The header** keeps its 34.05 pt, 21.792 for the seller's line and 12.258 for the date's. So every item stays where it is, on all ten pages.
   - **The number and the date** end at 406.5827, 132 pt further left than today. Nothing else moves.
2. **The logo,** `InvoiceLogo`, is 192 × 64 pixels, RGBA at 8 bits, without `pHYs`.
   - **How it's built:** in the test, with `TestPngBuilder.Pixels`, and not committed, as the sampler's PNGs are (P2.12 plan).
   - **What it shows:** an opaque teal disc, (0, 128, 128), of radius 30 around (31.5, 31.5). Beside it, three dark grey bars, (64, 64, 64), from x 72 to 187, on rows 8–19, 26–37 and 44–55, at alpha 255, 170 and 85. Every other pixel has alpha 0 over magenta, (255, 0, 255). It is no one's mark.
   - **What the checks rely on:**
     - a lost soft mask shows magenta;
     - partial alphas show the compositing;
     - the logo has ink near both of its ends;
     - it isn't symmetric;
     - its 3:1 shape against the box's 3.75:1 makes `Contain`, `Stretch` and `Width` each draw differently.
3. **Page 1's render** is at 144 dpi, where one logo pixel is one device pixel.
   - **Which pixels are compared:** a device pixel is compared when its centre lies in the box and maps, rounding down, to a logo pixel whose 5 × 5 neighbourhood lies inside the logo and is uniform. The box's corner, (442.5827, 56.6929) pt, is (885.1654, 113.3858) at 144 dpi.
     - At a shape's edge, poppler's Splash puts colour and mask up to a pixel apart at a fractional position. Compared everywhere, 997 of 11,280 pixels were off by up to 231 levels. P2.11 saw the same thing as a 48-pixel image drawn over 49.
     - **What remains:** 7,356 pixels: 2,304 transparent, 2,364 of the disc, and 896 of each bar.
   - **The tolerance is 1 level per channel,** IM-11's for a PNG. The worst difference measured was 0.
   - **Outside the box,** every device pixel whose centre lies 2 to 4 pixels from it is white: 1,345 pixels, all white.
4. **The listing has 20 lines:** on each page, `image 192 64 rgb 3 8 image` and `smask 192 64 gray 1 8 image`, at 144 ppi.
   - pdfimages gives a soft mask its image's object number: 4 on every line, as measured.
   - So "the same two objects on every page" is checked as one object number on all 20 lines, and two `/Subtype /Image` objects in the file.
5. **"No diagnostic is raised":** both gates assert that `seen` is empty. That takes the place of their check for `KeepTogetherBroken`, and covers it.
6. **The README is the release's work** (IM-12, "when 0.4.0 is released"). 0.3.0's README changed with its release and back-merge, #80 and #81.
7. **The sampler's file for the viewer check** is `ImageSamplerTests/EachImageRendersAsPillowReadsIt.pdf`: the file whose renders the tests compare with Pillow, with every image on its five pages.
8. **L-17 gets one dated line** pointing to IM-11, as P2.9 gave it one for TB-10. E-10 describes "the document of L-17", so it stays as it is.

## Review Focus

1. **The logo on pages 2 to 10:** only page 1 is compared with Pillow. On the other pages, the listing shows the logo, and each page's 72-dpi render of the box must equal page 1's (Task 1).
2. **A lost or inverted soft mask, or a lost page group:** the compared pixels include transparent ones and both partial alphas, and the mutants of Task 1 lose the mask and invert it.
3. **The header's height:** the items on each page are pinned. On top of that, a one-time word check compares every word of the ten pages with its box at `0bad9f7`, and the log records it (Task 1).
4. **The e-invoice with a soft mask and a page group:** veraPDF must still pass it as PDF/A-3b. `EInvoiceComparison.CheckFile` must still compare the image objects byte for byte, because they are written before the metadata (Task 1).
5. **The new hashes:** they must be the same on Windows and in CI on Linux. Otherwise the logo's streams aren't deterministic across platforms (D-08). The log records both (Task 2).

---

### Task 1: The logo in the header

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Invoice/InvoiceLogo.cs`
- Modify: `tests/Maviray.Pdf.Tests/Invoice/InvoiceDocument.cs`, `InvoiceChecks.cs`, `InvoiceGateTests.cs`, `EInvoiceGateTests.cs`
- Modify: `tests/Maviray.Pdf.Tests/Validation/Poppler.cs`
- Modify: `docs/qa/checklists/viewer-check.md`, the invoice's section and the status date

**Interfaces, produced:**
- `InvoiceLogo.Width` (192) and `InvoiceLogo.Height` (64).
- `InvoiceLogo.Pixel(int x, int y)`, which returns `(byte R, byte G, byte B, byte A)` and draws ruling 2.
- `InvoiceLogo.Png`, a `byte[]` built once from `Pixel`.
- `Poppler.RenderPage(string path, int page, int resolution)`, which returns a `PpmImage`. It runs `pdftoppm -r <resolution> -f <page> -l <page> -singlefile`, and fails on an exit code or diagnostics as `Render` does.

- [ ] **Step 1: the failing checks.**
  - **`InvoiceChecks.Check`** gains IM-11's checks:
    - **the listing:** `Poppler.ListImages` gives ruling 4's 20 lines, one object number, and the file holds two `/Subtype /Image` objects;
    - **page 1 at 144 dpi** (ruling 3):
      - every compared pixel is within 1 level per channel of `Pillow.Read` of the logo, saved with `GeneratedFiles.SaveAs(InvoiceLogo.Png, ".png", name: "InvoiceLogo")`;
      - exactly 7,356 pixels are compared;
      - the ring outside the box is white.
    - **every page's logo:** in the 72-dpi renders that check 6 already makes, the box and 2 pixels around it are the same on every page as on page 1.
  - **Both gates** assert `Assert.Empty(seen)` (ruling 5).
  - **Run both gates.** Expected: they fail on the listing, which finds no image.
- [ ] **Step 2: the logo and the header,** as rulings 1 and 2. The summaries of `InvoiceDocument` and `InvoiceChecks` say what changed.
- [ ] **Step 3: both gates and `InvoiceDocumentTests` pass,** with `PageItems` and `Totals` unchanged.
  - **The one-time word check:** with `Poppler.Words`, every word of pages 1 to 10 has the box it has at `0bad9f7`. The exceptions are `Rechnung`, the number, `Rechnungsdatum:` and the date, which are 132 pt further left. The log records the count.
- [ ] **Step 4: mutants,** each failing a test:
  - every alpha 255 (the soft mask lost);
  - every alpha inverted;
  - `Stretch` in place of `Contain`;
  - the logo's item first in the Row, at the left;
  - the logo in the content's first item, so it appears on page 1 only;
  - `Height(40)` for the box, which makes the header taller.
- [ ] **Step 5: the viewer checklist's invoice section.**
  - **The header:**
    - `Maviray GmbH` on the left;
    - `Rechnung RE-2026-0042`, with the date below it, flush right before the logo;
    - the logo at the top right, flush with the right margin: a teal disc and three dark grey bars, the lower two paler, on white.
  - **What to look out for** gains: a magenta or black box behind the logo, or bars of one shade, means the viewer lost the soft mask.
  - The intro says that the invoice and e-invoice files carry the logo since 0.4.0 (IM-11). The status date becomes 2026-12-03.
- [ ] **Step 6:** run the suite, in Release with every validator required. Commit `#86 give the invoice its logo`.

### Task 2: The sampler in the viewer check, and the records

**Files:**
- Modify: `docs/qa/checklists/viewer-check.md`, `docs/releases/0.4.0/README.md`, `docs/releases/0.1.0/specs/2026-11-23-p1-layout-design.md`
- Create: `docs/releases/0.4.0/execution-logs/<date>-issue-86-invoice-gate-logo.md`

- [ ] **The sampler joins the viewer check** (IM-11, ruling 7):
  - **The intro and the file list** name `ImageSamplerTests/EachImageRendersAsPillowReadsIt.pdf`.
  - **"What the image sampler should look like"** describes its five pages, written from `ImageSamplerTests` and `make_images.py`:
    - **pages 1 and 2:** each JPEG shows its quadrants upright, red, green, blue and yellow from the top left, and the CMYK ones cyan, magenta, yellow and black. All eight orientations look alike;
    - **page 3:** the same RGB JPEG four ways:
      - `Contain` in a 100 × 40 pt box, so 60 × 40 at the box's left;
      - `Stretch`, filling 100 × 40 and so wider than its shape;
      - `Width`, at 96 × 64;
      - its own size at 144 dpi, 24 × 16;
    - **pages 4 and 5:** the PNGs, 48 × 32 pt each and 8 to a row. Each shows quadrants of grey or colour, and where it has transparency, its quadrants fade to white at alpha 255, 170, 85 and 0.
  - **Check 2** names what to look for: images not inverted, not turned, and no box where a PNG is transparent.
  - **The report template** gains an *Image sampler* section with its SHA-256.
- [ ] **L-17's amended line:** *Amended 2026-12-03, by [P2 Images, IM-11](../../0.4.0/specs/2026-12-03-p2-images-design.md):* the page header carries a logo at its right, a test-made PNG with an alpha channel in a `Contain` fit. The number and the date stand to its left.
- [ ] **The index:**
  - #85 merged, 2026-12-03, in [#90](https://github.com/Maviray/pdf/pull/90);
  - #86 in review, linked to its plan and log.
- [ ] **The log** records:
  - the commits, what differed from this plan and why, and the mutants;
  - the word check's count;
  - the hello-world, fonts and text hashes against the 0.3.0 index;
  - the invoice and e-invoice files' new hashes, locally and in CI;
  - the review.
- [ ] **Commit** `#86 record P2.14`. Open the pull request into `develop`, and record its CI run. Both invoice gates must pass there, which is #86's done-when.
