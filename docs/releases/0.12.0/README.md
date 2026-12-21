# Release 0.12.0: Object streams, colour profiles and CMYK

**Status:** in progress, updated 2026-12-21.

Release 0.12.0 is the first part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds a setting that packs a file's small objects into object streams, indexed by a cross-reference stream. It embeds the ICC profile a JPEG or PNG carries, so the image is drawn in its own colours, and PDF/A accepts a CMYK JPEG that has one. It adds CMYK colours, given in percent. It starts P4's gate: every gate file is also written with object streams on. Work items are GitHub issues in the milestone v0.12.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 object streams, colour profiles and CMYK spec | Design of 0.12.0 and its four work items | In review, 2026-12-21, in [#214](https://github.com/Maviray/pdf/pull/214), whose CI run [50704540631](https://github.com/Maviray/pdf/actions/runs/50704540631) passed. Design: [P4 object streams, colour profiles and CMYK](specs/2026-12-21-p4-object-streams-colour-design.md) |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
