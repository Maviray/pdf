# Release 0.12.0: Object streams, colour profiles and CMYK

**Status:** in progress, updated 2026-12-23.

Release 0.12.0 is the first part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds a setting that packs a file's small objects into object streams, indexed by a cross-reference stream. It embeds the ICC profile a JPEG or PNG carries, so the image is drawn in its own colours, and PDF/A accepts a CMYK JPEG that has one. It adds CMYK colours, given in percent. It starts P4's gate: every gate file is also written with object streams on. Work items are GitHub issues in the milestone v0.12.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 object streams, colour profiles and CMYK spec | Design of 0.12.0 and its four work items | Approved, 2026-12-21, in [#214](https://github.com/Maviray/pdf/pull/214), merged as `183b487`. Its CI run [50704540631](https://github.com/Maviray/pdf/actions/runs/50704540631) passed, and the run on its CI record, [50705320591](https://github.com/Maviray/pdf/actions/runs/50705320591), on `bd07cb9`, passed too. Design: [P4 object streams, colour profiles and CMYK](specs/2026-12-21-p4-object-streams-colour-design.md) |
| [#215](https://github.com/Maviray/pdf/issues/215) P4.1 | Object streams | Merged, 2026-12-21, in [#219](https://github.com/Maviray/pdf/pull/219) as `53ef146`. The review's minors merged, 2026-12-21, in [#220](https://github.com/Maviray/pdf/pull/220) as `42cf9a2`. Plan: [issue 215](plans/2026-12-21-issue-215-object-streams.md). Log: [issue 215](execution-logs/2026-12-21-issue-215-object-streams.md) |
| [#216](https://github.com/Maviray/pdf/issues/216) P4.2 | Colour profiles | Merged, 2026-12-22, in [#221](https://github.com/Maviray/pdf/pull/221) as `8c1feb6`. The review's minors merged, 2026-12-22, in [#222](https://github.com/Maviray/pdf/pull/222) as `db5dfcd`. Plan: [issue 216](plans/2026-12-21-issue-216-colour-profiles.md). Log: [issue 216](execution-logs/2026-12-21-issue-216-colour-profiles.md) |
| [#217](https://github.com/Maviray/pdf/issues/217) P4.3 | CMYK colours | Merged, 2026-12-22, in [#223](https://github.com/Maviray/pdf/pull/223) as `4c692fd`. The review's minors merged, 2026-12-22, in [#224](https://github.com/Maviray/pdf/pull/224) as `769d400`. Plan: [issue 217](plans/2026-12-22-issue-217-cmyk-colours.md). Log: [issue 217](execution-logs/2026-12-22-issue-217-cmyk-colours.md) |
| [#218](https://github.com/Maviray/pdf/issues/218) P4.4 | The 0.12.0 gate | Merged, 2026-12-22, in [#225](https://github.com/Maviray/pdf/pull/225) as `7b6364c`. The review's minors are in review, 2026-12-23, in [#226](https://github.com/Maviray/pdf/pull/226). Plan: [issue 218](plans/2026-12-22-issue-218-gate.md). Log: [issue 218](execution-logs/2026-12-22-issue-218-gate.md) |

## For the release notes

- **`Color` is no longer an unmanaged type.** It holds a reference, for its CMYK values, so code that uses it as a type argument under an `unmanaged` constraint, in `stackalloc` or through a pointer no longer compiles ([#217](https://github.com/Maviray/pdf/issues/217)).

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
