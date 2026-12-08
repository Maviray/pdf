# Release 0.6.0: Text, canvas and rendering checks

**Status:** released 2026-12-06 as [v0.6.0](https://github.com/Maviray/pdf/releases/tag/v0.6.0) from [#118](https://github.com/Maviray/pdf/pull/118), updated 2026-12-06. P2 is complete: its gate passed in CI and in the viewer check.

Release 0.6.0 carries the last part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): justified text, widow and orphan control, font fallback, the vector canvas, and the rendering checks that P2's gate asks for. With it, P2 is complete. Work items are GitHub issues in the milestone [v0.6.0](https://github.com/Maviray/pdf/milestone/6).

| Work item | Scope | Status |
| --- | --- | --- |
| P2 text, canvas and rendering spec | Design of the rest of P2 and its five work items | Approved, 2026-12-05, in [#106](https://github.com/Maviray/pdf/pull/106). Design: [P2 Text, canvas and rendering checks](specs/2026-12-05-p2-text-canvas-rendering-design.md) |
| [#107](https://github.com/Maviray/pdf/issues/107) P2.19 | Justified text, widows and orphans | Merged, 2026-12-05, in [#112](https://github.com/Maviray/pdf/pull/112). Plan: [issue 107](plans/2026-12-05-issue-107-justified-text-widows-orphans.md). Log: [issue 107](execution-logs/2026-12-05-issue-107-justified-text-widows-orphans.md) |
| [#108](https://github.com/Maviray/pdf/issues/108) P2.20 | Font fallback | Merged, 2026-12-05, in [#113](https://github.com/Maviray/pdf/pull/113). Plan: [issue 108](plans/2026-12-05-issue-108-font-fallback.md). Log: [issue 108](execution-logs/2026-12-05-issue-108-font-fallback.md) |
| [#109](https://github.com/Maviray/pdf/issues/109) P2.21 | Vector canvas | Merged, 2026-12-06, in [#115](https://github.com/Maviray/pdf/pull/115). Plan: [issue 109](plans/2026-12-06-issue-109-vector-canvas.md). Log: [issue 109](execution-logs/2026-12-06-issue-109-vector-canvas.md) |
| [#110](https://github.com/Maviray/pdf/issues/110) P2.22 | Rendering checks | Merged, 2026-12-06, in [#116](https://github.com/Maviray/pdf/pull/116). Plan: [issue 110](plans/2026-12-06-issue-110-rendering-checks.md). Log: [issue 110](execution-logs/2026-12-06-issue-110-rendering-checks.md). Guide: [rendering checks](../../qa/guides/rendering-checks.md) |
| [#111](https://github.com/Maviray/pdf/issues/111) P2.23 | P2 gate | Merged, 2026-12-06, in [#117](https://github.com/Maviray/pdf/pull/117). Plan: [issue 111](plans/2026-12-06-issue-111-p2-gate.md). Log: [issue 111](execution-logs/2026-12-06-issue-111-p2-gate.md) |

Before the release:

- **Done, 2026-12-06:** `main` is merged into `release/v0.6.0` with the strategy `ours`, because the 0.5.0 release and its back-merge were squash-merged. The tree is unchanged.
- **Done, 2026-12-06:** the README's "Getting started" shows justified text, fallback fonts and a canvas, compiled in `ReadmeExampleTests` as the first example is (GT-03).
- **Done, 2026-12-06:** the README's status says that 0.6.0 completes P2, and its roadmap and non-goals follow the design document's draft v0.12. `CONTRIBUTING.md` names pypdfium2 among the validators to install.
- **Done, 2026-12-06:** the [viewer check](../../qa/checklists/viewer-check.md) passed, on every gate document, the typography and canvas samplers among them, in Acrobat Reader, Chrome and Firefox: [report](../../qa/reports/2026-12-06-viewer-check-run.md). It is the last part of P2's gate (GT-02), so P2's gate passes. It is 0.5.0's owed check too. The files checked are those of CI run [47638396766](https://github.com/Maviray/pdf/actions/runs/47638396766), on `3e21915`, which passed 2,560 of 2,560 tests, and the text tests without ICU 331 of 331. The writer is deterministic, so a later run whose files have these SHA-256 values covers 0.6.0. The first seven are 0.5.0's values, unchanged, so the same run covers 0.5.0 too:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`
  - `InvoiceGatePassesEveryCheck.pdf`: `25c3d2ce92a107cde2f1707e8d22e01f6e969b2d8b4326ce8b48abf188ee9733`
  - `EInvoiceGatePassesEveryCheck.pdf`: `930f0d7e18b1a7d92ddaf614a1a157e978ceb4ffb9c74be7125bdd472a661290`
  - the image sampler, `EachImageRendersAsPillowReadsIt.pdf`: `a9d5ee43bee7abe5c690b77a45a506c9fe34a98c6b341b42aa077a030d33c9e7`
  - the composition sampler, `TheCompositionSamplerPassesItsChecks.pdf`: `061ee31c9bd732c4aacbd3f4f6728b8a411f5f0fb2829119ea46e7942783395a`
  - the typography sampler, `TheTypographySamplerPassesItsChecks.pdf`: `a3cc5705e0822fac8f447a7cfbf56beaa4e7a28d70f9c2ef177e82c5538504e6`
  - the canvas sampler, `TheCanvasSamplerPassesItsChecks.pdf`: `f272e754181688dbb11834fdc3f0162fd2a779be0a0d6350b9f55087f9d06458`

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
