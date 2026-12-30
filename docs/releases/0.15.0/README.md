# Release 0.15.0: Accessible PDFs

**Status:** in progress, updated 2026-12-30.

Release 0.15.0 is the first part of phase P5 of the [design document](../../design/Maviray.Pdf-Design-Document.md). One setting makes a document accessible: the file carries tags that say what each part is and in which order to read it, and it conforms to PDF/UA-1, the standard for accessible PDF. The library works out the tags itself, and saving fails while something is missing that a program can check. It also adds a list element, and removes the dark line around transparent PNGs. Work items are GitHub issues in the milestone v0.15.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P5 accessible PDF spec | Design of 0.15.0 and its six work items | In review, 2026-12-30, in [#267](https://github.com/Maviray/pdf/pull/267), whose CI run [52849646247](https://github.com/Maviray/pdf/actions/runs/52849646247) passed. Design: [P5 accessible PDF](specs/2026-12-30-p5-accessible-pdf-design.md) |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
