# Release 0.8.0: Links, bookmarks, contents and page numbering

**Status:** released 2026-12-08, as `v0.8.0`, from [#146](https://github.com/Maviray/pdf/pull/146) and [#148](https://github.com/Maviray/pdf/pull/148), updated 2026-12-08.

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
- **Passed, 2026-12-08:** the [viewer check](../../qa/checklists/viewer-check.md), in Acrobat Reader, Chrome and Firefox, on every gate document, the shaping and navigation samplers among them: [report](../../qa/reports/2026-12-08-viewer-check-run.md). It covers 0.7.0's owed check too. The files are those of [CI run 48047605656](https://github.com/Maviray/pdf/actions/runs/48047605656), on `60131d8`, whose SHA-256 values are:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`, as at 0.6.0's check;
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`, as at 0.6.0's check;
  - `TextGatePassesEveryCheck.pdf`: `9ac593269d2de048b493b5f7701e30f3e4c31fb51fe510974eb7ebccaf4c6743`;
  - `InvoiceGatePassesEveryCheck.pdf`: `7245e7bc09027068f59093487411ed89bc7835461d74510731a2aa2cc4988205`;
  - `EInvoiceGatePassesEveryCheck.pdf`: `a0f9b9953a1f41d1b9343d77199de7a09b0fe44b63b041241ce8a7e6ef62e84b`;
  - the image sampler, `EachImageRendersAsPillowReadsIt.pdf`: `a9d5ee43bee7abe5c690b77a45a506c9fe34a98c6b341b42aa077a030d33c9e7`, as at 0.6.0's check;
  - the composition sampler, `TheCompositionSamplerPassesItsChecks.pdf`: `2c20282eaa057bbbc52fbe4252dc00d72aa197cc192829bb1f36151cb59e7da3`;
  - the typography sampler, `TheTypographySamplerPassesItsChecks.pdf`: `cc3692fb9b0ba6ba269f5f3f88f140130c643ab65c45fbd183404b98ed26f9dc`;
  - the canvas sampler, `TheCanvasSamplerPassesItsChecks.pdf`: `d0e5788d03cf52b66551d230c6a73d5b4e3c6e5dc101ad5acbac18db3f2ed125`;
  - the shaping sampler, `TheShapingSamplerPassesItsChecks.pdf`: `5dac983b781866cce46b88c68c67fd2c6196a40537e022f6f69a56ccc7ec3020`;
  - the navigation sampler, `TheNavigationSamplerPassesItsChecks.pdf`: `31658a95044dfae36e3617ed4d6249badfecb45dd911254fd5823df1f6351f46`.

  Three files kept the hashes 0.6.0's check passed, so its verdicts cover them. The other eight need the check: six changed with 0.7.0's kerning and ligatures, and the shaping and navigation samplers are new.
- **Merged into `main`, 2026-12-08,** as `9131f7c`, from [#146](https://github.com/Maviray/pdf/pull/146). Its publish run failed at Test: three tests pinned a development build's bytes, which name the package version ([#147](https://github.com/Maviray/pdf/issues/147)). Nothing was published or tagged. The fix goes into `main`, in [#148](https://github.com/Maviray/pdf/pull/148), whose next publish run publishes 0.8.0. Its CI run [48070009716](https://github.com/Maviray/pdf/actions/runs/48070009716), on `eb46a99`, passed 3,017 of 3,017, with none skipped, and 389 of 389 without ICU; the allocation guard was within its ceilings. The run on its CI record, [48071265095](https://github.com/Maviray/pdf/actions/runs/48071265095), on `e9a029b`, passed too.
- **Released, 2026-12-08:** #148 merged into `main` as `3ce6e9f`. Its publish run, [48073577001](https://github.com/Maviray/pdf/actions/runs/48073577001), tagged `v0.8.0` on it and made the GitHub release, with `Maviray.Pdf.0.8.0.nupkg` and `Maviray.Pdf.Fonts.Default.0.8.0.nupkg`. Milestones v0.7.0 and v0.8.0 are closed.
- **Back-merged:** [#149](https://github.com/Maviray/pdf/pull/149) brings the release into `develop` and raises `next-version` to 0.9.0. Its CI run [48074685103](https://github.com/Maviray/pdf/actions/runs/48074685103), on `af4178d`, passed 3,017 of 3,017 and 389 of 389 without ICU. The run on its CI record, [48075965526](https://github.com/Maviray/pdf/actions/runs/48075965526), on `8ac3d59`, passed too.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
