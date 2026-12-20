# Viewer check run, 2026-12-21

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [50681289541](https://github.com/Maviray/pdf/actions/runs/50681289541), commit `0472a20`, on `release/v0.11.0`, the head of release pull request [#212](https://github.com/Maviray/pdf/pull/212). Checked by the maintainer.

In this artifact, the ten other gate files and the navigation sampler have the SHA-256 values [0.8.0's check](2026-12-08-viewer-check-run.md) passed, the paragraph sampler the value [0.9.0's check](2026-12-14-viewer-check-run.md) passed, and the layout sampler the value [0.10.0's check](2026-12-17-viewer-check-run.md) passed, so their verdicts cover them. Only the font sampler, new in 0.11.0, is checked here.

## Font sampler

`FontSamplerTests/TheFontSamplerPassesItsChecks.pdf`, SHA-256 `b454ce06c85ee1e24d730da9828be3e0e858ba32fe44886faf3227e8f1bab58d`.

**Result:** passed, as the maintainer reported it ("viewer text went very nice. all looks cool").

**Gate:** pass, on the maintainer's report.

Notes:
- **How the result came in:** the maintainer reported the check as a whole, after #212's merge, with a screenshot of page 2 in one viewer. Which viewers were used, their versions, and the verdict of each check weren't reported, so the checklist's table isn't filled in.
- **The screenshot:** page 2 is as the checklist describes it. The two collection lines are bold, the first in DejaVu Sans and the second in Noto Serif. Under `The same text in CFF and TrueType`, the two columns stand side by side, the left in Noto Serif and the right in Noto Sans, each under its bold label, with the same words. The left one splits `Liefer-`, and the right one `An-` and `Ar-`.
- **The columns' copied text:** whether Acrobat copied page 2's columns exactly, or missed their strings, wasn't reported. Check 9 records a miss there and passes either way.
