# Release 0.3.0: Tables

**Status:** in progress, updated 2026-12-02.

Release 0.3.0 carries the second part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): tables and keep-together. Work items are GitHub issues in the milestone [v0.3.0](https://github.com/Maviray/pdf/milestone/3).

| Work item | Scope | Status |
| --- | --- | --- |
| P2 tables spec | Design of P2 Tables and its work items | Approved, 2026-12-02, merged in [#69](https://github.com/Maviray/pdf/pull/69). Design: [P2 Tables](specs/2026-12-02-p2-tables-design.md) |
| [#70](https://github.com/Maviray/pdf/issues/70) P2.6 | Table | Merged, 2026-12-02, in [#74](https://github.com/Maviray/pdf/pull/74). Plan: [issue 70](plans/2026-12-02-issue-70-table.md). Log: [issue 70](execution-logs/2026-12-02-issue-70-table.md) |
| [#71](https://github.com/Maviray/pdf/issues/71) P2.7 | Spans, header and footer | Merged, 2026-12-02, in [#75](https://github.com/Maviray/pdf/pull/75). Plan: [issue 71](plans/2026-12-02-issue-71-spans-header-footer.md). Log: [issue 71](execution-logs/2026-12-02-issue-71-spans-header-footer.md) |
| [#72](https://github.com/Maviray/pdf/issues/72) P2.8 | Keep-together | Merged, 2026-12-02, in [#76](https://github.com/Maviray/pdf/pull/76). Plan: [issue 72](plans/2026-12-02-issue-72-keep-together.md). Log: [issue 72](execution-logs/2026-12-02-issue-72-keep-together.md) |
| [#73](https://github.com/Maviray/pdf/issues/73) P2.9 | Invoice gate on tables | Merged, 2026-12-02, in [#77](https://github.com/Maviray/pdf/pull/77). Plan: [issue 73](plans/2026-12-02-issue-73-invoice-tables.md). Log: [issue 73](execution-logs/2026-12-02-issue-73-invoice-tables.md) |
| [#78](https://github.com/Maviray/pdf/issues/78) P2.10 | Relax keep-together one element at a time (TB-12) | In review, 2026-12-02. Plan: [issue 78](plans/2026-12-02-issue-78-relax-one-at-a-time.md). Log: [issue 78](execution-logs/2026-12-02-issue-78-relax-one-at-a-time.md) |

Before the release:

- The [viewer check](../../qa/checklists/viewer-check.md) is run on the gate files, the invoice and the e-invoice with their tables among them.
- `main` is merged into `release/v0.3.0` before its pull request is opened, unless `main` is an ancestor of `develop` by then, because the 0.2.0 release and its back-merge were squash-merged.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
