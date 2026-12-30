# Viewer check run, 2026-12-30

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [52770993427](https://github.com/Maviray/pdf/actions/runs/52770993427), commit `fc79966`, on `release/v0.14.0`, the head of release pull request [#265](https://github.com/Maviray/pdf/pull/265). Checked by the maintainer.

In this artifact, 0.13.0's gate files have the SHA-256 values that earlier checks passed: the ten other gate files and the navigation sampler [0.8.0's check](2026-12-08-viewer-check-run.md), the paragraph sampler [0.9.0's](2026-12-14-viewer-check-run.md), the layout sampler [0.10.0's](2026-12-17-viewer-check-run.md), the font sampler [0.11.0's](2026-12-21-viewer-check-run.md), the colour sampler and the invoice with object streams [0.12.0's](2026-12-24-viewer-check-run.md), and the downsampling sampler [0.13.0's](2026-12-27-viewer-check-run.md). So their verdicts cover them. Only the file that joins the check in 0.14.0, the image formats sampler, is checked here.

## Image formats sampler

`ImageFormatsSamplerTests/TheImageFormatsSamplerPassesItsChecks.pdf`, SHA-256 `b19e27c32e5b377806cfb22cad20f4b560835c8a2d67c030dbb1bfe46502c22b`.

**Result:** passed, as the maintainer reported it ("looks good. proceed").

**Gate:** pass, on the maintainer's report.

Notes:
- **How the result came in:** the maintainer reported the check as passed, as a whole, before #265's merge. Which viewers were used, their versions, the verdict of each check and what the copies gave weren't reported, so the checklist's table isn't filled in.
- **What the maintainer was asked to check:** in Acrobat, Chrome and Firefox, that the file opens cleanly, that each picture looks right at 100% and at 400%, and that no transparent picture has a dark line on the yellow ground; and in Acrobat, that the text copies as `Exact`.
- **The samples,** in the same CI run: each image stored without loss equals its file, and each lossy one differs from it by at most 2.1 levels of 255 on average (`TheImageFormatsSamplerPassesItsChecks.differences.txt`).
