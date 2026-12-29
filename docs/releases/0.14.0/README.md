# Release 0.14.0: Image formats

**Status:** in progress, updated 2026-12-29.

Release 0.14.0 is the third and last part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds an optional package, `Maviray.Pdf.Images`, which reads WebP, GIF, BMP and TIFF files with decoders of the library's own. One call at startup switches it on, and `Image` then takes every format. A lossy WebP is written as a JPEG, or without loss when the document asks for it, and any page of a TIFF can be drawn. It ends with P4's gate: every sample passes qpdf and veraPDF with object streams on, which stay off unless set. Work items are GitHub issues in the milestone v0.14.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 image formats spec | Design of 0.14.0 and its six work items | Approved, 2026-12-27, in [#249](https://github.com/Maviray/pdf/pull/249), merged as `f736fcb`. Its CI run [52096528019](https://github.com/Maviray/pdf/actions/runs/52096528019) passed, and the run on its CI record, [52097247020](https://github.com/Maviray/pdf/actions/runs/52097247020), on `97c70f1`, passed too. Design: [P4 image formats](specs/2026-12-27-p4-image-formats-design.md) |
| [#250](https://github.com/Maviray/pdf/issues/250) P4.10 | The images package, GIF and BMP | Merged, 2026-12-27, in [#256](https://github.com/Maviray/pdf/pull/256) as `789dd48`. For the release: the root README lists the package. Plan: [issue 250](plans/2026-12-27-issue-250-images-package.md). Log: [issue 250](execution-logs/2026-12-27-issue-250-images-package.md) |
| [#251](https://github.com/Maviray/pdf/issues/251) P4.11 | WebP, lossless | Merged, 2026-12-28, in [#257](https://github.com/Maviray/pdf/pull/257) as `c442856`. Plan: [issue 251](plans/2026-12-28-issue-251-webp-lossless.md). Log: [issue 251](execution-logs/2026-12-28-issue-251-webp-lossless.md) |
| [#258](https://github.com/Maviray/pdf/issues/258) bug | A word wider than its line, cut too early under negative letter spacing | Merged, 2026-12-28, in [#259](https://github.com/Maviray/pdf/pull/259) as `5a9329d`. The random round trip found it, with `SEED=1804234159`: where letter spacing is more negative than a glyph is wide, a longer piece of a word can be narrower than a shorter one, and text that doesn't kern was cut at the first piece that doesn't fit. Every cut now takes the most that fits, by the bound that kerned text had. [T-09](../0.1.0/specs/2026-11-23-p1-text-design.md) and [KL-04](../0.7.0/specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md) have a dated line. That seed and 127 others pass, and every gate file keeps its hash. Its CI run [52393338361](https://github.com/Maviray/pdf/actions/runs/52393338361), on `305cb72`, passed: 5,833 of 5,833, none skipped; 558 of 558 without ICU; the allocation guard within its ceilings; and the same gate files. The run on its CI record, [52394603757](https://github.com/Maviray/pdf/actions/runs/52394603757), on `2ec9dea`, passed too, with the same counts |
| [#252](https://github.com/Maviray/pdf/issues/252) P4.12 | WebP, lossy, and `ExactPixels` | Merged, 2026-12-29, in [#260](https://github.com/Maviray/pdf/pull/260) as `473f54f`. Plan: [issue 252](plans/2026-12-28-issue-252-webp-lossy.md). Log: [issue 252](execution-logs/2026-12-28-issue-252-webp-lossy.md) |
| [#253](https://github.com/Maviray/pdf/issues/253) P4.13 | TIFF: scans and design exports, any page, and the pages left out reported | Merged, 2026-12-29, in [#261](https://github.com/Maviray/pdf/pull/261) as `9820b9f`. Plan: [issue 253](plans/2026-12-28-issue-253-tiff.md). Log: [issue 253](execution-logs/2026-12-29-issue-253-tiff.md) |
| [#254](https://github.com/Maviray/pdf/issues/254) P4.14 | TIFF, fax and JPEG | In review, 2026-12-29, in [#262](https://github.com/Maviray/pdf/pull/262). Plan: [issue 254](plans/2026-12-29-issue-254-tiff-fax-jpeg.md). Log: [issue 254](execution-logs/2026-12-29-issue-254-tiff-fax-jpeg.md) |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
