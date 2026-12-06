# Release 0.6.0: Text, canvas and rendering checks

**Status:** being released from `release/v0.6.0`, updated 2026-12-06.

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
- **Not run yet:** the [viewer check](../../qa/checklists/viewer-check.md), on every gate document, the typography and canvas samplers among them. It is the last part of P2's gate (GT-02). The 0.5.0 check is still owed, and a 0.6.0 run covers every 0.5.0 file that kept its hash.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
