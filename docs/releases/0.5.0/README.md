# Release 0.5.0: Composition

**Status:** released 2026-12-05 as [v0.5.0](https://github.com/Maviray/pdf/releases/tag/v0.5.0) from [#104](https://github.com/Maviray/pdf/pull/104), updated 2026-12-05.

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
- **Done, 2026-12-06, with 0.6.0's files:** the [viewer check](../../qa/checklists/viewer-check.md) passed in Acrobat Reader, Chrome and Firefox ([report](../../qa/reports/2026-12-06-viewer-check-run.md)), on files with the seven SHA-256 values below. Before that, it was not run: 0.5.0 was released without it, at the maintainer's decision of 2026-12-04, to run it later, on the gate files, the image sampler and the composition sampler, the invoice and the e-invoice with their subtotal rows among them. The released files are those of CI run [47488287357](https://github.com/Maviray/pdf/actions/runs/47488287357), on `4bcd624`, which passed 2,415 of 2,415 tests, and the text tests without ICU 306 of 306. The writer is deterministic, so a later run whose files have these SHA-256 values covers 0.5.0:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`
  - `InvoiceGatePassesEveryCheck.pdf`: `25c3d2ce92a107cde2f1707e8d22e01f6e969b2d8b4326ce8b48abf188ee9733`
  - `EInvoiceGatePassesEveryCheck.pdf`: `930f0d7e18b1a7d92ddaf614a1a157e978ceb4ffb9c74be7125bdd472a661290`
  - the image sampler, `EachImageRendersAsPillowReadsIt.pdf`: `a9d5ee43bee7abe5c690b77a45a506c9fe34a98c6b341b42aa077a030d33c9e7`
  - the composition sampler, `TheCompositionSamplerPassesItsChecks.pdf`: `061ee31c9bd732c4aacbd3f4f6728b8a411f5f0fb2829119ea46e7942783395a`

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
