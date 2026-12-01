# Release 0.2.0: E-invoices

**Status:** in progress, updated 2026-12-01.

Release 0.2.0 carries the first part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): PDF/A and e-invoices. Work items are GitHub issues in the milestone [v0.2.0](https://github.com/Maviray/pdf/milestone/2).

| Work item | Scope | Status |
| --- | --- | --- |
| P2 e-invoices spec | Design of P2 E-invoices and its five work items | Approved, 2026-12-01, merged in [#55](https://github.com/Maviray/pdf/pull/55). Design: [P2 E-invoices](specs/2026-11-30-p2-e-invoices-design.md) |
| [#56](https://github.com/Maviray/pdf/issues/56) P2.1 | XMP metadata | Merged 2026-12-01 in [#61](https://github.com/Maviray/pdf/pull/61). Plan: [issue 56](plans/2026-12-01-issue-56-xmp-metadata.md). Log: [issue 56](execution-logs/2026-12-01-issue-56-xmp-metadata.md) |
| [#57](https://github.com/Maviray/pdf/issues/57) P2.2 | PDF/A-2b | Merged 2026-12-01 in [#62](https://github.com/Maviray/pdf/pull/62). Plan: [issue 57](plans/2026-12-01-issue-57-pdfa-2b.md). Log: [issue 57](execution-logs/2026-12-01-issue-57-pdfa-2b.md) |
| [#58](https://github.com/Maviray/pdf/issues/58) P2.3 | Attachments and PDF/A-3b | Merged 2026-12-01 in [#63](https://github.com/Maviray/pdf/pull/63). Plan: [issue 58](plans/2026-12-01-issue-58-attachments.md). Log: [issue 58](execution-logs/2026-12-01-issue-58-attachments.md) |
| [#59](https://github.com/Maviray/pdf/issues/59) P2.4 | E-invoices | Merged 2026-12-01 in [#64](https://github.com/Maviray/pdf/pull/64). Plan: [issue 59](plans/2026-12-01-issue-59-e-invoices.md). Log: [issue 59](execution-logs/2026-12-01-issue-59-e-invoices.md) |
| [#60](https://github.com/Maviray/pdf/issues/60) P2.5 | E-invoice gate | In review, 2026-12-01, in [#65](https://github.com/Maviray/pdf/pull/65). Plan: [issue 60](plans/2026-12-01-issue-60-e-invoice-gate.md). Log: [issue 60](execution-logs/2026-12-01-issue-60-e-invoice-gate.md) |

Before the release:

- The Factur-X values of the spec (E-06) are compared with the ZUGFeRD 2.5.2 / Factur-X 1.09.2 specification.
- The [viewer check](../../qa/checklists/viewer-check.md) is run on all five gate files, the e-invoice among them.
- `main` is merged into `release/v0.2.0` before its pull request is opened, because the 0.1.0 release and its back-merges were squash-merged.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for one work item, one plan per issue.
- `execution-logs/`: what happened when a plan was carried out.
