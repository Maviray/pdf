# Release 0.10.0: Transformations and layouts

**Status:** being released from `release/v0.10.0`, updated 2026-12-17.

Release 0.10.0 is the fourth part of phase P3 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It rotates, turns, scales, flips, moves and shrinks content, and holds it to an aspect ratio. It rounds the corners of borders and backgrounds, and casts soft shadows. It gives a page set a background and a foreground over the whole page, and pages as tall as their content. It flows content through columns, and wraps items from line to line. It also closes the review minors that 0.7.0 and 0.8.0 left open. Work items are GitHub issues in the milestone v0.10.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P3 transformations and layouts spec | Design of 0.10.0 and its seven work items | Approved, 2026-12-14, in [#174](https://github.com/Maviray/pdf/pull/174), merged as `110ab69`. Its CI run [49416042944](https://github.com/Maviray/pdf/actions/runs/49416042944) passed, and the run on its CI record, [49416914274](https://github.com/Maviray/pdf/actions/runs/49416914274), on `97a6019`, passed too. Design: [P3 Transformations and layouts](specs/2026-12-14-p3-transformations-layouts-design.md) |
| [#175](https://github.com/Maviray/pdf/issues/175) P3.17 | Review minors | Merged, 2026-12-15, in [#182](https://github.com/Maviray/pdf/pull/182) as `255ff6f`, with the review's minors fixed in the same pull request. Plan: [issue 175](plans/2026-12-15-issue-175-review-minors.md). Log: [issue 175](execution-logs/2026-12-15-issue-175-review-minors.md) |
| [#176](https://github.com/Maviray/pdf/issues/176) P3.18 | Transformations | Merged, 2026-12-15, in [#183](https://github.com/Maviray/pdf/pull/183) as `c1a0d32`, with the review's minors fixed in the same pull request. Plan: [issue 176](plans/2026-12-15-issue-176-transformations.md). Log: [issue 176](execution-logs/2026-12-15-issue-176-transformations.md) |
| [#177](https://github.com/Maviray/pdf/issues/177) P3.19 | Corners and shadows | Merged, 2026-12-15, in [#184](https://github.com/Maviray/pdf/pull/184) as `40687a8`. The review's minors merged, 2026-12-15, in [#185](https://github.com/Maviray/pdf/pull/185) as `57cdb71`. Plan: [issue 177](plans/2026-12-15-issue-177-corners-shadows.md). Log: [issue 177](execution-logs/2026-12-15-issue-177-corners-shadows.md) |
| [#178](https://github.com/Maviray/pdf/issues/178) P3.20 | Page layers and growing pages | Merged, 2026-12-16, in [#186](https://github.com/Maviray/pdf/pull/186) as `b24488e`. The review's minors merged, 2026-12-16, in [#187](https://github.com/Maviray/pdf/pull/187) as `4b17ac5`. Plan: [issue 178](plans/2026-12-16-issue-178-page-layers-growing-pages.md). Log: [issue 178](execution-logs/2026-12-16-issue-178-page-layers-growing-pages.md) |
| [#179](https://github.com/Maviray/pdf/issues/179) P3.21 | Columns | Merged, 2026-12-16, in [#188](https://github.com/Maviray/pdf/pull/188) as `a3c7b0b`. The review's minors merged, 2026-12-16, in [#189](https://github.com/Maviray/pdf/pull/189) as `84944e6`. Plan: [issue 179](plans/2026-12-16-issue-179-columns.md). Log: [issue 179](execution-logs/2026-12-16-issue-179-columns.md) |
| [#180](https://github.com/Maviray/pdf/issues/180) P3.22 | Wrap | Merged, 2026-12-16, in [#190](https://github.com/Maviray/pdf/pull/190) as `c78779e`. The review's minors merged, 2026-12-16, in [#191](https://github.com/Maviray/pdf/pull/191) as `4545d77`. Plan: [issue 180](plans/2026-12-16-issue-180-wrap.md). Log: [issue 180](execution-logs/2026-12-16-issue-180-wrap.md) |
| [#181](https://github.com/Maviray/pdf/issues/181) P3.23 | 0.10.0 gate | Merged, 2026-12-16, in [#192](https://github.com/Maviray/pdf/pull/192) as `cd66fb5`. The review's minors merged, 2026-12-17, in [#193](https://github.com/Maviray/pdf/pull/193) as `0f8f4e7`. Plan: [issue 181](plans/2026-12-16-issue-181-gate.md). Log: [issue 181](execution-logs/2026-12-16-issue-181-gate.md) |

Before the release:

- **Done, 2026-12-17:** `release/v0.10.0` is cut from `develop` at `0f8f4e7`. `main` is an ancestor of `develop`, so no merge of `main` is needed. `next-version` is 0.10.0 already.
- **Done, 2026-12-17:** the README's status names the transformations, rounded corners and shadows, page layers and growing pages, columns and wraps, as RG-03 asks. It cites the design document's draft v0.17.
- **Not run yet:** the [viewer check](../../qa/checklists/viewer-check.md), on the layout sampler, with its check 8. The ten other gate files, the navigation sampler and the paragraph sampler keep the SHA-256 values that [0.9.0's check](../../qa/reports/2026-12-14-viewer-check-run.md) passed, so its verdicts cover them.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
