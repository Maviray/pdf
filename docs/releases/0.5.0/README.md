# Release 0.5.0: Composition

**Status:** being released from `release/v0.5.0`, updated 2026-12-05.

Release 0.5.0 carries the fourth part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): components, page conditions, tallies and layers, and with them the driving invoice's running subtotal. Work items are GitHub issues in the milestone [v0.5.0](https://github.com/Maviray/pdf/milestone/5).

| Work item | Scope | Status |
| --- | --- | --- |
| P2 composition spec | Design of P2 Composition and its four work items | Approved, 2026-12-03, in [#94](https://github.com/Maviray/pdf/pull/94). Design: [P2 Composition](specs/2026-12-03-p2-composition-design.md) |
| [#95](https://github.com/Maviray/pdf/issues/95) P2.15 | Components and page conditions | Merged, 2026-12-04, in [#99](https://github.com/Maviray/pdf/pull/99). Plan: [issue 95](plans/2026-12-03-issue-95-components-page-conditions.md). Log: [issue 95](execution-logs/2026-12-03-issue-95-components-page-conditions.md) |
| [#96](https://github.com/Maviray/pdf/issues/96) P2.16 | Tallies | Merged, 2026-12-04, in [#100](https://github.com/Maviray/pdf/pull/100). Plan: [issue 96](plans/2026-12-04-issue-96-tallies.md). Log: [issue 96](execution-logs/2026-12-04-issue-96-tallies.md) |
| [#97](https://github.com/Maviray/pdf/issues/97) P2.17 | Layers | Merged, 2026-12-04, in [#101](https://github.com/Maviray/pdf/pull/101), with its docs follow-up in [#103](https://github.com/Maviray/pdf/pull/103). Plan: [issue 97](plans/2026-12-04-issue-97-layers.md). Log: [issue 97](execution-logs/2026-12-04-issue-97-layers.md) |
| [#98](https://github.com/Maviray/pdf/issues/98) P2.18 | Composition gate | Merged, 2026-12-04, in [#102](https://github.com/Maviray/pdf/pull/102). Plan: [issue 98](plans/2026-12-04-issue-98-composition-gate.md). Log: [issue 98](execution-logs/2026-12-04-issue-98-composition-gate.md) |

Before the release:

- **Done, 2026-12-05:** `main` is merged into `release/v0.5.0` with the strategy `ours`, because the 0.4.0 release and its back-merge were squash-merged. The tree is unchanged.
- **Done, 2026-12-05:** the README's status names components, page conditions, tallies and layers, and its planned API is unchanged (CO-12). The design document is draft v0.10 throughout.
- **Later, at the maintainer's decision of 2026-12-04:** the [viewer check](../../qa/checklists/viewer-check.md) is run on the gate files, the image sampler and the composition sampler from the release pull request's CI run, the invoice and the e-invoice with their subtotal rows among them.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
