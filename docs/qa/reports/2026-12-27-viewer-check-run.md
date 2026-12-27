# Viewer check run, 2026-12-27

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [52030857353](https://github.com/Maviray/pdf/actions/runs/52030857353), commit `30e05db`, on `release/v0.13.0`, the head of release pull request [#245](https://github.com/Maviray/pdf/pull/245). Checked by the maintainer.

In this artifact, 0.12.0's sixteen gate files have the SHA-256 values that earlier checks passed: the ten other gate files and the navigation sampler [0.8.0's check](2026-12-08-viewer-check-run.md), the paragraph sampler [0.9.0's](2026-12-14-viewer-check-run.md), the layout sampler [0.10.0's](2026-12-17-viewer-check-run.md), the font sampler [0.11.0's](2026-12-21-viewer-check-run.md), and the colour sampler and the invoice with object streams [0.12.0's](2026-12-24-viewer-check-run.md). So their verdicts cover them. Only the file that joins the check in 0.13.0, the downsampling sampler, is checked here.

## Downsampling sampler

`DownsamplingSamplerTests/TheDownsamplingSamplerPassesItsChecks.pdf`, SHA-256 `5da0b7e98c3bb7e7e85cd21175f53ae211cb8f32df3e017209317b2df0c7c5d9`. The file to compare it with, `TheDownsamplingSamplerPassesItsChecks-without.pdf`, has the SHA-256 value `01eed2370182190390cf96cce2da03a9af8a8592e0d1cccd5686f953b493f858`.

**Result:** passed, as the maintainer reported it ("did the check all looks fine").

**Gate:** pass, on the maintainer's report.

Notes:
- **How the result came in:** the maintainer reported the check as passed, as a whole, before #245's merge. Which viewers were used, their versions, the verdict of each check and what the copies gave weren't reported, so the checklist's table isn't filled in.
- **What check 11 records:** what shows at 400%, and what the viewers other than Acrobat copy, pass either way. Neither was reported.
- **The samples,** in the same CI run: each scaled PNG is the exact area average of its file, with no difference. A scaled JPEG differs from its average by its compression, by 0.9 to 3.0 levels of 255 on average (`TheDownsamplingSamplerPassesItsChecks.differences.txt`).
