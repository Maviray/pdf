# Release 0.3.0: Tables

**Status:** in progress, updated 2026-12-02.

Release 0.3.0 carries the second part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): tables and keep-together. Work items become GitHub issues when the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P2 tables spec | Design of P2 Tables and its four work items | Proposed, 2026-12-02. Design: [P2 Tables](specs/2026-12-02-p2-tables-design.md) |

Before the release:

- The [viewer check](../../qa/checklists/viewer-check.md) is run on the gate files, the invoice and the e-invoice with their tables among them.
- `main` is merged into `release/v0.3.0` before its pull request is opened, unless `main` is an ancestor of `develop` by then, because the 0.2.0 release and its back-merge were squash-merged.

## Layout

- `specs/`: designs for this release.
