# Release 0.12.0: Object streams, colour profiles and CMYK

**Status:** being released from `release/v0.12.0`, updated 2026-12-23.

Release 0.12.0 is the first part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds a setting that packs a file's small objects into object streams, indexed by a cross-reference stream. It embeds the ICC profile a JPEG or PNG carries, so the image is drawn in its own colours, and PDF/A accepts a CMYK JPEG that has one. It adds CMYK colours, given in percent. It starts P4's gate: every gate file is also written with object streams on. Work items are GitHub issues in the milestone v0.12.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 object streams, colour profiles and CMYK spec | Design of 0.12.0 and its four work items | Approved, 2026-12-21, in [#214](https://github.com/Maviray/pdf/pull/214), merged as `183b487`. Its CI run [50704540631](https://github.com/Maviray/pdf/actions/runs/50704540631) passed, and the run on its CI record, [50705320591](https://github.com/Maviray/pdf/actions/runs/50705320591), on `bd07cb9`, passed too. Design: [P4 object streams, colour profiles and CMYK](specs/2026-12-21-p4-object-streams-colour-design.md) |
| [#215](https://github.com/Maviray/pdf/issues/215) P4.1 | Object streams | Merged, 2026-12-21, in [#219](https://github.com/Maviray/pdf/pull/219) as `53ef146`. The review's minors merged, 2026-12-21, in [#220](https://github.com/Maviray/pdf/pull/220) as `42cf9a2`. Plan: [issue 215](plans/2026-12-21-issue-215-object-streams.md). Log: [issue 215](execution-logs/2026-12-21-issue-215-object-streams.md) |
| [#216](https://github.com/Maviray/pdf/issues/216) P4.2 | Colour profiles | Merged, 2026-12-22, in [#221](https://github.com/Maviray/pdf/pull/221) as `8c1feb6`. The review's minors merged, 2026-12-22, in [#222](https://github.com/Maviray/pdf/pull/222) as `db5dfcd`. Plan: [issue 216](plans/2026-12-21-issue-216-colour-profiles.md). Log: [issue 216](execution-logs/2026-12-21-issue-216-colour-profiles.md) |
| [#217](https://github.com/Maviray/pdf/issues/217) P4.3 | CMYK colours | Merged, 2026-12-22, in [#223](https://github.com/Maviray/pdf/pull/223) as `4c692fd`. The review's minors merged, 2026-12-22, in [#224](https://github.com/Maviray/pdf/pull/224) as `769d400`. Plan: [issue 217](plans/2026-12-22-issue-217-cmyk-colours.md). Log: [issue 217](execution-logs/2026-12-22-issue-217-cmyk-colours.md) |
| [#218](https://github.com/Maviray/pdf/issues/218) P4.4 | The 0.12.0 gate | Merged, 2026-12-22, in [#225](https://github.com/Maviray/pdf/pull/225) as `7b6364c`. The review's minors merged, 2026-12-23, in [#226](https://github.com/Maviray/pdf/pull/226) as `5356a78`. Plan: [issue 218](plans/2026-12-22-issue-218-gate.md). Log: [issue 218](execution-logs/2026-12-22-issue-218-gate.md) |

Before the release:

- **Done, 2026-12-23:** `release/v0.12.0` is cut from `develop` at `5356a78`. `main` is an ancestor of `develop`, so no merge of `main` is needed. `next-version` is 0.12.0 already.
- **Done, 2026-12-23:** the README's status names object streams, colour profiles and CMYK colours, as RG-03 asks, and it cites the design document's draft v0.20.
- **Done, 2026-12-23:** the spec's status says it was approved in [#214](https://github.com/Maviray/pdf/pull/214), and that no decision was amended since. It still said "in review".
- **Not run yet:** the [viewer check](../../qa/checklists/viewer-check.md), on the colour sampler, with its check 10, and on the invoice written with object streams, which must look as the invoice does. 0.11.0's fourteen gate files keep the SHA-256 values that earlier checks passed, so their verdicts cover them: the font sampler [0.11.0's](../../qa/reports/2026-12-21-viewer-check-run.md), the layout sampler [0.10.0's](../../qa/reports/2026-12-17-viewer-check-run.md), the paragraph sampler [0.9.0's](../../qa/reports/2026-12-14-viewer-check-run.md), and the ten other gate files and the navigation sampler [0.8.0's](../../qa/reports/2026-12-08-viewer-check-run.md).

## For the release notes

- **`Color` is no longer an unmanaged type.** It holds a reference, for its CMYK values, so code that uses it as a type argument under an `unmanaged` constraint, in `stackalloc` or through a pointer no longer compiles ([#217](https://github.com/Maviray/pdf/issues/217)).

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
