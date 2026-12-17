# Release 0.11.0: CFF fonts, collections and system fonts

**Status:** in progress, updated 2026-12-17.

Release 0.11.0 is the fifth and last part of phase P3 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It reads OpenType fonts with CFF outlines, and embeds them as subsets of the glyphs a document uses. It registers a face of a font collection by its index, and lists a file's faces. Its new package, `Maviray.Pdf.Fonts.System`, finds the fonts installed on Windows, macOS and Linux, and registers a family by its name. It checks P3's gate: the four benchmark scenarios meet their targets. Work items are GitHub issues in the milestone v0.11.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P3 CFF fonts, collections and system fonts spec | Design of 0.11.0 and its five work items | In review, 2026-12-17, in [#196](https://github.com/Maviray/pdf/pull/196), whose CI run [49944012451](https://github.com/Maviray/pdf/actions/runs/49944012451) passed. Design: [P3 CFF fonts, collections and system fonts](specs/2026-12-17-p3-cff-collections-system-fonts-design.md) |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
