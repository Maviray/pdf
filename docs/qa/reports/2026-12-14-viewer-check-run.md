# Viewer check run, 2026-12-14

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [49369080275](https://github.com/Maviray/pdf/actions/runs/49369080275), commit `edce5b4`, on `release/v0.9.0`, the head of release pull request [#172](https://github.com/Maviray/pdf/pull/172). Checked by the maintainer.

The ten other gate files and the navigation sampler have, in this artifact, the SHA-256 values [0.8.0's check](2026-12-08-viewer-check-run.md) passed, so its verdicts cover them. Only the paragraph sampler, new in 0.9.0, is checked here.

## Paragraph sampler

`ParagraphSamplerTests/TheParagraphSamplerPassesItsChecks.pdf`, SHA-256 `fe0e956ff0edab06976f66621e1021581a83f44536889de3bc9f7705439e3733`.

**Result:** passed, as the maintainer reported it ("checked viewer. looks ok").

**Gate:** pass, on the maintainer's report.

Notes:
- **How the result came in:** the maintainer reported the check as a whole, after #172 merged. Which viewers were used, their versions, and the verdict of each check weren't reported, so the checklist's table isn't filled in.
- **The hyphenated words:** what the snippet printed wasn't reported. Check 7 records it only, and the check passes either way.
