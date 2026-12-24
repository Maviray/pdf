# Release 0.13.0: Image downsampling

**Status:** in progress, updated 2026-12-24.

Release 0.13.0 is the second part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds a setting, off unless set, that scales down each image drawn at more than 1.5 times a target resolution, so a file holds the pixels its pages can show. A JPEG is decoded and encoded again as a JPEG, by a decoder and an encoder of the library's own, and a PNG stays lossless. A colour profile is used only when it has the tags that draw its colours. Work items are GitHub issues in the milestone v0.13.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 image downsampling spec | Design of 0.13.0 and its five work items | In review, 2026-12-24, in [#230](https://github.com/Maviray/pdf/pull/230), whose CI run [51514371345](https://github.com/Maviray/pdf/actions/runs/51514371345) passed. Design: [P4 image downsampling](specs/2026-12-24-p4-image-downsampling-design.md) |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
