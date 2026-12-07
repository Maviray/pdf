# Release 0.7.0: Kerning, ligatures and benchmarks

**Status:** in progress, updated 2026-12-07.

Release 0.7.0 starts phase P3 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It benchmarks four scenarios against PDFsharp/MigraDoc, with a baseline and a guard on allocations, and kerns and ligates text, on by default. Work items are GitHub issues in the milestone [v0.7.0](https://github.com/Maviray/pdf/milestone/7).

| Work item | Scope | Status |
| --- | --- | --- |
| P3 kerning, ligatures and benchmarks spec | Design of 0.7.0 and its five work items | Approved, 2026-12-06, in [#120](https://github.com/Maviray/pdf/pull/120). Design: [P3 Kerning, ligatures and benchmarks](specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md) |
| [#121](https://github.com/Maviray/pdf/issues/121) P3.1 | Benchmarks | Merged, 2026-12-06, in [#126](https://github.com/Maviray/pdf/pull/126). Plan: [issue 121](plans/2026-12-06-issue-121-benchmarks.md). Log: [issue 121](execution-logs/2026-12-06-issue-121-benchmarks.md). Guide: [benchmarks](../../qa/guides/benchmarks.md). Baseline: [benchmark run](../../qa/reports/2026-12-06-benchmark-run.md) |
| [#122](https://github.com/Maviray/pdf/issues/122) P3.2 | OpenType layout tables | Merged, 2026-12-06, in [#127](https://github.com/Maviray/pdf/pull/127). Plan: [issue 122](plans/2026-12-06-issue-122-opentype-tables.md). Log: [issue 122](execution-logs/2026-12-06-issue-122-opentype-tables.md) |
| [#123](https://github.com/Maviray/pdf/issues/123) P3.3 | Kerning | Merged, 2026-12-06, in [#128](https://github.com/Maviray/pdf/pull/128). Plan: [issue 123](plans/2026-12-06-issue-123-kerning.md). Log: [issue 123](execution-logs/2026-12-06-issue-123-kerning.md) |
| [#124](https://github.com/Maviray/pdf/issues/124) P3.4 | Ligatures | Merged, 2026-12-06, in [#129](https://github.com/Maviray/pdf/pull/129). Plan: [issue 124](plans/2026-12-06-issue-124-ligatures.md). Log: [issue 124](execution-logs/2026-12-06-issue-124-ligatures.md) |
| [#125](https://github.com/Maviray/pdf/issues/125) P3.5 | 0.7.0 gate | Merged, 2026-12-07, in [#130](https://github.com/Maviray/pdf/pull/130). Plan: [issue 125](plans/2026-12-06-issue-125-gate.md). Log: [issue 125](execution-logs/2026-12-06-issue-125-gate.md). Benchmarks after shaping: [benchmark run](../../qa/reports/2026-12-06-benchmark-run-after-shaping.md) |
| [#131](https://github.com/Maviray/pdf/issues/131) | Bug: the PNG reader allocated a row before reading its data, found by #130's fuzz run | Merged, 2026-12-07, in [#132](https://github.com/Maviray/pdf/pull/132). Plan: [issue 131](plans/2026-12-07-issue-131-png-row-memory.md). Log: [issue 131](execution-logs/2026-12-07-issue-131-png-row-memory.md) |

**The release waits,** at the maintainer's call of 2026-12-07: every work item is merged, and [0.8.0](../0.8.0/README.md) started first. Whether 0.7.0 ships alone, from `develop` at `2abf9af`, or with 0.8.0, is decided later.

Before the release:

- The [viewer check](../../qa/checklists/viewer-check.md) is run on every gate document, the shaping sampler among them.
- `main` is an ancestor of `develop`, since 0.6.0's release and back-merge were merged with merge commits. Check it again at the cut: if it no longer holds, `main` is merged into `release/v0.7.0` with the strategy `ours`.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
