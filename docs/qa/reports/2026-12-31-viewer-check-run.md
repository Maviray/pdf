# Viewer check run, 2026-12-31

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [52945236294](https://github.com/Maviray/pdf/actions/runs/52945236294), commit `8454851`, on `release/v0.14.1`, the head of release pull request [#276](https://github.com/Maviray/pdf/pull/276). Checked by the maintainer.

Release 0.14.1 changes how a transparent PNG is written ([#264](https://github.com/Maviray/pdf/issues/264)), and with it the files that hold one. Those seven are checked here. The other files have the SHA-256 values that earlier checks passed, so their verdicts cover them: the image formats sampler [0.14.0's check](2026-12-30-viewer-check-run.md), the colour sampler [0.12.0's](2026-12-24-viewer-check-run.md), the font sampler [0.11.0's](2026-12-21-viewer-check-run.md), the layout sampler [0.10.0's](2026-12-17-viewer-check-run.md), and the rest [0.8.0's](2026-12-08-viewer-check-run.md).

## The files

| File | SHA-256 | Result |
| --- | --- | --- |
| `InvoiceGateTests/InvoiceGatePassesEveryCheck.pdf` | `0274b2d2cc08d9058e2408fc225d29126b0cbec8d0f8ac28dd4466539419b273` | passed |
| `InvoiceGateTests/InvoiceGateWithObjectStreamsPassesEveryCheck.pdf` | `7401bd0a616c01175eb9d54df75d4fb5a5cd021899a0684b45bf7499899e641a` | passed |
| `EInvoiceGateTests/EInvoiceGatePassesEveryCheck.pdf` | `4f61858ae61f190b5a86747d2811d0bd66ea14c9c550bb7c1549445e5d2a884d` | passed |
| `ImageSamplerTests/EachImageRendersAsPillowReadsIt.pdf` | `b6cf1196a700ea46ba2f8de563bcd7462e8cdcc342b38282c658bc3b319618c8` | passed |
| `NavigationSamplerTests/TheNavigationSamplerPassesItsChecks.pdf` | `22853e7facaf6acdf6817744758b5d9ec6556c4d680fa0377b9fa69b4e030531` | passed |
| `ParagraphSamplerTests/TheParagraphSamplerPassesItsChecks.pdf` | `7bd9fd0bb2a41eca79f1932cbb1b83d6eaa4824d457024505fdf00ca9e695b19` | passed |
| `DownsamplingSamplerTests/TheDownsamplingSamplerPassesItsChecks.pdf` | `6383b513cd4eed7b09b345393483da4fbd03dd22e7e2af64165639e64088d9b9` | passed |

**Gate:** pass, on the maintainer's report.

Notes:
- **How the result came in:** the maintainer was asked whether the seven files look right, and said yes, before #276's merge. Which viewers were used, their versions and the verdict of each check weren't reported, so the checklist's tables aren't filled in.
- **What the maintainer was asked to check:** in Acrobat, Chrome and Firefox, at 100% and at 400%, that the transparent pictures have no dark or coloured line around them and no box behind them: the logo on the invoices' pages, on the navigation sampler's page 6 and the paragraph sampler's page 3, the image sampler's pages 4 and 5, and the two oval pictures on the downsampling sampler's page 1. The checks of the text, the links and the bookmarks weren't asked for again, since #264 changes nothing but these pictures.
