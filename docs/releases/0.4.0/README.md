# Release 0.4.0: Images

**Status:** in progress, updated 2026-12-03.

Release 0.4.0 carries the third part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): JPEG and PNG images, and the fuzzing of the library's parsers. Work items become GitHub issues when the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P2 images spec | Design of P2 Images and its four work items | Proposed, 2026-12-03. Design: [P2 Images](specs/2026-12-03-p2-images-design.md) |

Before the release:

- The [viewer check](../../qa/checklists/viewer-check.md) is run on the gate files and the image sampler, the invoice and the e-invoice with their logo among them.
- `main` is merged into `release/v0.4.0` before its pull request is opened, unless `main` is an ancestor of `develop` by then, because the 0.3.0 release and its back-merge were squash-merged.

## Layout

- `specs/`: designs for this release.
