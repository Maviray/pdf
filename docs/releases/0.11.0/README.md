# Release 0.11.0: CFF fonts, collections and system fonts

**Status:** being released from `release/v0.11.0`, updated 2026-12-20.

Release 0.11.0 is the fifth and last part of phase P3 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It reads OpenType fonts with CFF outlines, and embeds them as subsets of the glyphs a document uses. It registers a face of a font collection by its index, and lists a file's faces. Its new package, `Maviray.Pdf.Fonts.System`, finds the fonts installed on Windows, macOS and Linux, and registers a family by its name. It checks P3's gate: the four benchmark scenarios meet their targets. Work items are GitHub issues in the milestone v0.11.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P3 CFF fonts, collections and system fonts spec | Design of 0.11.0 and its five work items | Approved, 2026-12-17, in [#196](https://github.com/Maviray/pdf/pull/196), merged as `46b4bef`. Its CI run [49944012451](https://github.com/Maviray/pdf/actions/runs/49944012451) passed, and the run on its CI record, [49944967280](https://github.com/Maviray/pdf/actions/runs/49944967280), on `1766882`, passed too. Design: [P3 CFF fonts, collections and system fonts](specs/2026-12-17-p3-cff-collections-system-fonts-design.md) |
| [#197](https://github.com/Maviray/pdf/issues/197) P3.24 | Reading CFF fonts | Merged, 2026-12-17, in [#202](https://github.com/Maviray/pdf/pull/202) as `03efb62`. The review's minors merged, 2026-12-17, in [#203](https://github.com/Maviray/pdf/pull/203) as `45e0b1d`. Plan: [issue 197](plans/2026-12-17-issue-197-reading-cff-fonts.md). Log: [issue 197](execution-logs/2026-12-17-issue-197-reading-cff-fonts.md) |
| [#198](https://github.com/Maviray/pdf/issues/198) P3.25 | Embedding CFF fonts | Merged, 2026-12-18, in [#204](https://github.com/Maviray/pdf/pull/204) as `821a192`. The review's minors merged, 2026-12-18, in [#205](https://github.com/Maviray/pdf/pull/205) as `0b43754`. Plan: [issue 198](plans/2026-12-17-issue-198-embedding-cff-fonts.md). Log: [issue 198](execution-logs/2026-12-17-issue-198-embedding-cff-fonts.md) |
| [#199](https://github.com/Maviray/pdf/issues/199) P3.26 | Collections | Merged, 2026-12-19, in [#206](https://github.com/Maviray/pdf/pull/206) as `bd8bc48`. The review's minors merged, 2026-12-20, in [#207](https://github.com/Maviray/pdf/pull/207) as `0f5e89f`. Plan: [issue 199](plans/2026-12-18-issue-199-collections.md). Log: [issue 199](execution-logs/2026-12-18-issue-199-collections.md) |
| [#200](https://github.com/Maviray/pdf/issues/200) P3.27 | The system fonts package | Merged, 2026-12-20, in [#208](https://github.com/Maviray/pdf/pull/208) as `b165a3c`. The review's minors merged, 2026-12-20, in [#209](https://github.com/Maviray/pdf/pull/209) as `0999b22`. Plan: [issue 200](plans/2026-12-20-issue-200-system-fonts.md). Log: [issue 200](execution-logs/2026-12-20-issue-200-system-fonts.md) |
| [#201](https://github.com/Maviray/pdf/issues/201) P3.28 | The 0.11.0 and P3 gates | Merged, 2026-12-20, in [#210](https://github.com/Maviray/pdf/pull/210) as `ec91cae`. The review's minors merged, 2026-12-20, in [#211](https://github.com/Maviray/pdf/pull/211) as `bf366ff`. Plan: [issue 201](plans/2026-12-20-issue-201-gates.md). Log: [issue 201](execution-logs/2026-12-20-issue-201-gates.md) |

Before the release:

- **Done, 2026-12-20:** `release/v0.11.0` is cut from `develop` at `bf366ff`. `main` is an ancestor of `develop`, so no merge of `main` is needed. `next-version` is 0.11.0 already.
- **Done, 2026-12-20:** the README's status names CFF fonts, collections, the system fonts package and P3's gate, and its project table gains the package, as RG-04 asks. It cites the design document's draft v0.19, which records P3's gate as met, with RG-03's [benchmark run](../../qa/reports/2026-12-20-benchmark-run.md).
- **Done, 2026-12-20:** the spec's status says it was approved in [#196](https://github.com/Maviray/pdf/pull/196), and names the decisions amended since. It still said "in review".
- **Not run yet:** the [viewer check](../../qa/checklists/viewer-check.md), on the font sampler, with its check 9. The thirteen other gate files keep the SHA-256 values that earlier checks passed, so their verdicts cover them: the layout sampler [0.10.0's](../../qa/reports/2026-12-17-viewer-check-run.md), the paragraph sampler [0.9.0's](../../qa/reports/2026-12-14-viewer-check-run.md), and the ten other gate files and the navigation sampler [0.8.0's](../../qa/reports/2026-12-08-viewer-check-run.md).

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
