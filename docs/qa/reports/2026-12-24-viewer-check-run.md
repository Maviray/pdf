# Viewer check run, 2026-12-24

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [51456663632](https://github.com/Maviray/pdf/actions/runs/51456663632), commit `2c5bb2e`, on `release/v0.12.0`, the head of release pull request [#227](https://github.com/Maviray/pdf/pull/227). Checked by the maintainer.

In this artifact, 0.11.0's fourteen gate files have the SHA-256 values that earlier checks passed: the ten other gate files and the navigation sampler [0.8.0's check](2026-12-08-viewer-check-run.md), the paragraph sampler [0.9.0's](2026-12-14-viewer-check-run.md), the layout sampler [0.10.0's](2026-12-17-viewer-check-run.md) and the font sampler [0.11.0's](2026-12-21-viewer-check-run.md). So their verdicts cover them. Only the two files that join the check in 0.12.0 are checked here: the invoice written with object streams, and the colour sampler.

## Invoice file with object streams

`InvoiceGateTests/InvoiceGateWithObjectStreamsPassesEveryCheck.pdf`, SHA-256 `d3585bb053c852756d5fd67451e0a40d2d8f8ed0a069c42e7d01daf9bf0ddbf3`.

**Result:** passed, as the maintainer reported it ("done the check of both files. looks good").

**Gate:** pass, on the maintainer's report.

## Colour sampler

`ColourSamplerTests/TheColourSamplerPassesItsChecks.pdf`, SHA-256 `b57d4bf11bfc3df8417f3ed6e4e75d4e1431b4534f95954b6b9ed29e3f18d789`.

**Result:** passed, as the maintainer reported it ("done the check of both files. looks good").

**Gate:** pass, on the maintainer's report.

Notes:
- **How the result came in:** the maintainer reported both files as passed, as a whole, before #227's merge. Which viewers were used, their versions, and the verdict of each check weren't reported, so the checklist's tables aren't filled in.
- **What check 10 records:** whether the rich black swatch shows darker than `K 100`, whether the grey PNG shows its greys from a mid grey to a very light one, and whether the P3 JPEG shows otherwise than its twin pass either way. What each viewer showed wasn't reported.
- **PDFium,** in the same CI run, gives 0 for every image of the colour sampler and of its PDF/A-2b version against its sRGB reference, in `ColourSamplerTests/*.pdfium.txt`.
