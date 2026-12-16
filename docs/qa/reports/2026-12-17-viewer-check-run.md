# Viewer check run, 2026-12-17

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [49930553122](https://github.com/Maviray/pdf/actions/runs/49930553122), commit `e5e5382`, on `release/v0.10.0`, the head of release pull request [#194](https://github.com/Maviray/pdf/pull/194). Checked by the maintainer.

In this artifact, the ten other gate files and the navigation sampler have the SHA-256 values [0.8.0's check](2026-12-08-viewer-check-run.md) passed, and the paragraph sampler the value [0.9.0's check](2026-12-14-viewer-check-run.md) passed, so their verdicts cover them. Only the layout sampler, new in 0.10.0, is checked here.

## Layout sampler

`LayoutSamplerTests/TheLayoutSamplerPassesItsChecks.pdf`, SHA-256 `9c8edf841e529e682877cf97febe4f5d1e19f53b60f66c1983fbb7e3ff64ede4`.

**Result:** passed, as the maintainer reported it ("viewer check confirmed - all looks good").

**Gate:** pass, on the maintainer's report.

Notes:
- **How the result came in:** the maintainer reported the check as a whole, with #194's merge. Which viewers were used, their versions, and the verdict of each check weren't reported, so the checklist's table isn't filled in.
- **The rotated link and the mirrored text:** where each viewer makes the rotated link clickable, and what it copies of the mirrored text, weren't reported. Check 8 records them only, and the check passes either way.
