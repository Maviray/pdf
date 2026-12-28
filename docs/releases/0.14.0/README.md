# Release 0.14.0: Image formats

**Status:** in progress, updated 2026-12-28.

Release 0.14.0 is the third and last part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds an optional package, `Maviray.Pdf.Images`, which reads WebP, GIF, BMP and TIFF files with decoders of the library's own. One call at startup switches it on, and `Image` then takes every format. A lossy WebP is written as a JPEG, or without loss when the document asks for it, and any page of a TIFF can be drawn. It ends with P4's gate: every sample passes qpdf and veraPDF with object streams on, which stay off unless set. Work items are GitHub issues in the milestone v0.14.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 image formats spec | Design of 0.14.0 and its six work items | Approved, 2026-12-27, in [#249](https://github.com/Maviray/pdf/pull/249), merged as `f736fcb`. Its CI run [52096528019](https://github.com/Maviray/pdf/actions/runs/52096528019) passed, and the run on its CI record, [52097247020](https://github.com/Maviray/pdf/actions/runs/52097247020), on `97c70f1`, passed too. Design: [P4 image formats](specs/2026-12-27-p4-image-formats-design.md) |
| [#250](https://github.com/Maviray/pdf/issues/250) P4.10 | The images package, GIF and BMP | Merged, 2026-12-27, in [#256](https://github.com/Maviray/pdf/pull/256) as `789dd48`. For the release: the root README lists the package. Plan: [issue 250](plans/2026-12-27-issue-250-images-package.md). Log: [issue 250](execution-logs/2026-12-27-issue-250-images-package.md) |
| [#251](https://github.com/Maviray/pdf/issues/251) P4.11 | WebP, lossless | In review, 2026-12-28. Plan: [issue 251](plans/2026-12-28-issue-251-webp-lossless.md). Log: [issue 251](execution-logs/2026-12-28-issue-251-webp-lossless.md) |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
