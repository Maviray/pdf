# Release 0.8.0: Links, bookmarks, contents and page numbering

**Status:** being released from `release/v0.8.0`, updated 2026-12-08.

Release 0.8.0 is the second part of phase P3 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It makes containers and spans links to named places and web addresses, turns headings into bookmarks and a ready-made contents page, and lets a page set restart its page numbers in other formats, with page labels to match. Work items are GitHub issues in the milestone [v0.8.0](https://github.com/Maviray/pdf/milestone/8).

0.8.0 started while 0.7.0's release waited, at the maintainer's call of 2026-12-07. On 2026-12-08 the maintainer chose to ship both in this release, so 0.8.0 is the first published release of P3, with [0.7.0](../0.7.0/README.md)'s kerning, ligatures and benchmarks.

| Work item | Scope | Status |
| --- | --- | --- |
| P3 links, bookmarks, contents and page numbering spec | Design of 0.8.0 and its five work items | Approved, 2026-12-07, in [#133](https://github.com/Maviray/pdf/pull/133); PN-04, the letters' limit, added 2026-12-08 in [#144](https://github.com/Maviray/pdf/pull/144). Design: [P3 Links, bookmarks, contents and page numbering](specs/2026-12-07-p3-navigation-design.md) |
| [#134](https://github.com/Maviray/pdf/issues/134) P3.6 | Links and sections | Merged, 2026-12-07, in [#139](https://github.com/Maviray/pdf/pull/139). Plan: [issue 134](plans/2026-12-07-issue-134-links.md). Log: [issue 134](execution-logs/2026-12-07-issue-134-links.md) |
| [#135](https://github.com/Maviray/pdf/issues/135) P3.7 | Headings and bookmarks | Merged, 2026-12-07, in [#140](https://github.com/Maviray/pdf/pull/140). Plan: [issue 135](plans/2026-12-07-issue-135-headings.md). Log: [issue 135](execution-logs/2026-12-07-issue-135-headings.md) |
| [#136](https://github.com/Maviray/pdf/issues/136) P3.8 | The contents page | Merged, 2026-12-08, in [#141](https://github.com/Maviray/pdf/pull/141); its review's minors fixed after it. Plan: [issue 136](plans/2026-12-07-issue-136-contents.md). Log: [issue 136](execution-logs/2026-12-07-issue-136-contents.md) |
| [#137](https://github.com/Maviray/pdf/issues/137) P3.9 | Page numbering and labels | Merged, 2026-12-08, in [#143](https://github.com/Maviray/pdf/pull/143); its review's minors fixed after it. Plan: [issue 137](plans/2026-12-08-issue-137-numbering.md). Log: [issue 137](execution-logs/2026-12-08-issue-137-numbering.md) |
| [#138](https://github.com/Maviray/pdf/issues/138) P3.10 | 0.8.0 gate | Merged, 2026-12-08, in [#145](https://github.com/Maviray/pdf/pull/145). Plan: [issue 138](plans/2026-12-08-issue-138-gate.md). Log: [issue 138](execution-logs/2026-12-08-issue-138-gate.md) |

Before the release:

- **Done, 2026-12-08:** `release/v0.8.0` is cut from `develop` at `3dce89a`. `main` is an ancestor of `develop`, so no merge of `main` is needed. `next-version` is 0.8.0.
- **Done, 2026-12-08:** the README's status names 0.7.0's kerning, ligatures and benchmarks, and 0.8.0's links, bookmarks, contents page and page numbering, as both specs' RG-03 ask. It cites the design document's draft v0.15, and its layout lists the benchmarks and the fuzzing harness.
- **Not run yet:** the [viewer check](../../qa/checklists/viewer-check.md), on every gate document, the shaping and navigation samplers among them. It covers 0.7.0's owed check too.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
