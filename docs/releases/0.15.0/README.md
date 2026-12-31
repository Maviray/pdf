# Release 0.15.0: Accessible PDFs

**Status:** in progress, updated 2026-12-31.

Release 0.15.0 is the first part of phase P5 of the [design document](../../design/Maviray.Pdf-Design-Document.md). One setting makes a document accessible: the file carries tags that say what each part is and in which order to read it, and it conforms to PDF/UA-1, the standard for accessible PDF. The library works out the tags itself, and saving fails while something is missing that a program can check. It also adds a list element. The fix for the dark line around transparent PNGs, its first work item, leaves earlier, in [0.14.1](../0.14.1/README.md). Work items are GitHub issues in the milestone [v0.15.0](https://github.com/Maviray/pdf/milestone/15).

| Work item | Scope | Status |
| --- | --- | --- |
| P5 accessible PDF spec | Design of 0.15.0 and its six work items | Approved and merged, 2026-12-30, in [#267](https://github.com/Maviray/pdf/pull/267) as `a6762a3`. Its CI run [52849646247](https://github.com/Maviray/pdf/actions/runs/52849646247) passed. The run on its CI record, [52851087341](https://github.com/Maviray/pdf/actions/runs/52851087341), on `5219d6e`, passed too: 6,901 of 6,901 and 558 of 558 without ICU, the allocations invoice 1,246,744 bytes, report 142,061,480, table 328,839,376, catalogue 617,937,600, and every gate file with its hash. Design: [P5 accessible PDF](specs/2026-12-30-p5-accessible-pdf-design.md) |
| [#264](https://github.com/Maviray/pdf/issues/264) P5.1 | The dark line around transparent PNGs | Merged, 2026-12-31, in [#273](https://github.com/Maviray/pdf/pull/273) as `aec0cae`, for release [0.14.1](../0.14.1/README.md). The Build run [52865281278](https://github.com/Maviray/pdf/actions/runs/52865281278), on `1fb7255`, failed on the six documents whose 50 page renders the change alters, and on nothing else: 6,961 of 6,967. With those renders approved, [52866976671](https://github.com/Maviray/pdf/actions/runs/52866976671) on `4d7c227` passed: 6,967 of 6,967 and 558 of 558 without ICU, the allocations invoice 1,246,744 bytes, report 142,174,504, table 328,851,720, catalogue 617,925,976, and every gate file with its hash. The fuzz run [52866976667](https://github.com/Maviray/pdf/actions/runs/52866976667), an hour for each of the seven targets on the same commit, found nothing. The runs on its CI record, `1fa9650`, passed too: Build [52875931589](https://github.com/Maviray/pdf/actions/runs/52875931589) with 6,967 of 6,967 and 558 of 558 without ICU, the allocations invoice 1,246,744 bytes, report 142,228,672, table 328,854,568, catalogue 617,929,152, and every gate file with its hash; and Fuzz [52875931712](https://github.com/Maviray/pdf/actions/runs/52875931712), again an hour for each of the seven targets. Plan: [issue 264](plans/2026-12-30-issue-264-png-hidden-colours.md). Log: [issue 264](execution-logs/2026-12-31-issue-264-png-hidden-colours.md) |
| [#268](https://github.com/Maviray/pdf/issues/268) P5.2 | The list element | In review, 2026-12-31. Plan: [issue 268](plans/2026-12-31-issue-268-list-element.md). Log: [issue 268](execution-logs/2026-12-31-issue-268-list-element.md) |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
