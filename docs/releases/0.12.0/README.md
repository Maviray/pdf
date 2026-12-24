# Release 0.12.0: Object streams, colour profiles and CMYK

**Status:** released 2026-12-24, as `v0.12.0`, from [#227](https://github.com/Maviray/pdf/pull/227), updated 2026-12-24.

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
- **Done, 2026-12-24:** the [viewer check](../../qa/checklists/viewer-check.md), on the colour sampler, with its check 10, and on the invoice written with object streams, which the maintainer reported as passed: [report](../../qa/reports/2026-12-24-viewer-check-run.md). Its files are from the `generated-pdfs` artifact of #227's CI run, [51456663632](https://github.com/Maviray/pdf/actions/runs/51456663632), on `2c5bb2e`.
  - The colour sampler, `TheColourSamplerPassesItsChecks.pdf`, has the SHA-256 value `b57d4bf11bfc3df8417f3ed6e4e75d4e1431b4534f95954b6b9ed29e3f18d789`, and the invoice with object streams, `InvoiceGateWithObjectStreamsPassesEveryCheck.pdf`, `d3585bb053c852756d5fd67451e0a40d2d8f8ed0a069c42e7d01daf9bf0ddbf3`, as in the local run.
  - 0.11.0's fourteen gate files keep the SHA-256 values that earlier checks passed, so their verdicts cover them: the font sampler [0.11.0's](../../qa/reports/2026-12-21-viewer-check-run.md), the layout sampler [0.10.0's](../../qa/reports/2026-12-17-viewer-check-run.md), the paragraph sampler [0.9.0's](../../qa/reports/2026-12-14-viewer-check-run.md), and the ten other gate files and the navigation sampler [0.8.0's](../../qa/reports/2026-12-08-viewer-check-run.md).
- **Merged into `main`, 2026-12-24,** as `0cf16e8`, from [#227](https://github.com/Maviray/pdf/pull/227), whose tree is `2c5bb2e`'s.
  - Its CI run, [51456663632](https://github.com/Maviray/pdf/actions/runs/51456663632), on `2c5bb2e`, passed 4,674 of 4,674, with none skipped, and 556 of 556 without ICU. The allocation guard was within its ceilings: invoice 1,246,488 bytes, report 142,085,200, table 328,512,896, catalogue 617,932,704. Its fuzz run, [51456663666](https://github.com/Maviray/pdf/actions/runs/51456663666), passed for fonts, PNG and JPEG. PDFium's record gives 0 for every image of the colour sampler and of its PDF/A-2b version.
  - GitVersion 6.8.2 gave `0.12.0-rc.67` on `release/v0.12.0`, and `0.12.0` on `main` after either a merge commit or a squash.
- **Released, 2026-12-24:** the publish run, [51467982028](https://github.com/Maviray/pdf/actions/runs/51467982028), computed `0.12.0`, passed its tests, 4,643 of 4,648, and tagged `v0.12.0` on `0cf16e8`. The five tests it skipped compare pinned hashes, which only a development build gives ([#147](https://github.com/Maviray/pdf/issues/147)), as in 0.11.0's run. It pushed the packages to GitHub Packages and made the GitHub release, with `Maviray.Pdf.0.12.0.nupkg`, `Maviray.Pdf.Fonts.Default.0.12.0.nupkg`, `Maviray.Pdf.Fonts.System.0.12.0.nupkg` and `Maviray.Pdf.Hyphenation.0.12.0.nupkg`. Milestone v0.12.0 is closed.
- **Back-merged:** [#228](https://github.com/Maviray/pdf/pull/228) brings the release into `develop` and raises `next-version` to 0.13.0. Its CI run [51469417031](https://github.com/Maviray/pdf/actions/runs/51469417031), on `a4df9ce`, passed 4,674 of 4,674 and 556 of 556 without ICU, and the allocation guard was within its ceilings: invoice 1,246,488 bytes, report 142,023,560, table 328,826,888, catalogue 617,932,544. The run on its CI record, [51470975543](https://github.com/Maviray/pdf/actions/runs/51470975543), on `9655fc6`, passed too: 4,674 of 4,674 and 556 of 556 without ICU, and the allocation guard was within its ceilings: invoice 1,246,488 bytes, report 141,997,208, table 328,567,488, catalogue 617,919,336.

## For the release notes

- **`Color` is no longer an unmanaged type.** It holds a reference, for its CMYK values, so code that uses it as a type argument under an `unmanaged` constraint, in `stackalloc` or through a pointer no longer compiles ([#217](https://github.com/Maviray/pdf/issues/217)).

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
