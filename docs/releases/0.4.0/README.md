# Release 0.4.0: Images

**Status:** being released from `release/v0.4.0`, updated 2026-12-03.

Release 0.4.0 carries the third part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): JPEG and PNG images, and the fuzzing of the library's parsers. Work items are GitHub issues in the milestone [v0.4.0](https://github.com/Maviray/pdf/milestone/4).

| Work item | Scope | Status |
| --- | --- | --- |
| P2 images spec | Design of P2 Images and its four work items | Approved, 2026-12-03, in [#82](https://github.com/Maviray/pdf/pull/82). Design: [P2 Images](specs/2026-12-03-p2-images-design.md) |
| [#83](https://github.com/Maviray/pdf/issues/83) P2.11 | Image and JPEG | Merged, 2026-12-03, in [#87](https://github.com/Maviray/pdf/pull/87), and its review's minors fixed after it. Plan: [issue 83](plans/2026-12-03-issue-83-image-and-jpeg.md). Log: [issue 83](execution-logs/2026-12-03-issue-83-image-and-jpeg.md) |
| [#84](https://github.com/Maviray/pdf/issues/84) P2.12 | PNG | Merged, 2026-12-03, in [#89](https://github.com/Maviray/pdf/pull/89). Plan: [issue 84](plans/2026-12-03-issue-84-png.md). Log: [issue 84](execution-logs/2026-12-03-issue-84-png.md) |
| [#85](https://github.com/Maviray/pdf/issues/85) P2.13 | Parser fuzzing | Merged, 2026-12-03, in [#90](https://github.com/Maviray/pdf/pull/90); its hour-long fuzz runs left no finding. Plan: [issue 85](plans/2026-12-03-issue-85-parser-fuzzing.md). Log: [issue 85](execution-logs/2026-12-03-issue-85-parser-fuzzing.md). Guide: [fuzzing](../../qa/guides/fuzzing.md) |
| [#86](https://github.com/Maviray/pdf/issues/86) P2.14 | Invoice gate with a logo | Merged, 2026-12-03, in [#91](https://github.com/Maviray/pdf/pull/91). Plan: [issue 86](plans/2026-12-03-issue-86-invoice-gate-logo.md). Log: [issue 86](execution-logs/2026-12-03-issue-86-invoice-gate-logo.md) |

Before the release:

- **Done, 2026-12-03:** `main` is merged into `release/v0.4.0` with the strategy `ours`, because the 0.3.0 release and its back-merge were squash-merged. The tree is unchanged, and the pull request into `main` has no conflicts.
- **Done, 2026-12-03:** the README's planned API shows its logo again, as the design document's example does, and its note no longer says that images come later (IM-12). Its code compiles against 0.4.0, with stand-ins for its variables. `CONTRIBUTING.md` lists Pillow with the other validators, and points to the [fuzzing guide](../../qa/guides/fuzzing.md).
- **Open:** the [viewer check](../../qa/checklists/viewer-check.md) is run on the five gate files and the image sampler from the release pull request's CI run. The invoice and the e-invoice have their logo.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
