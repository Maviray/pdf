# Release 0.14.1: A Claude Code plugin

**Status:** released 2026-12-31, as `v0.14.1`, from [#276](https://github.com/Maviray/pdf/pull/276), updated 2026-12-31.

Release 0.14.1 changes nothing in the API. It adds a public plugin for Claude Code, whose skill tells an agent how to use the library: what to set up, a whole invoice to start from, the rules that surprise a new user, and a page for each area. It also carries the fix for the dark line around transparent PNGs, which was made as the first work item of [0.15.0](../0.15.0/README.md). The release leaves `develop` before the rest of 0.15.0 is merged. Work items are GitHub issues in the milestone [v0.14.1](https://github.com/Maviray/pdf/milestone/16).

| Work item | Scope | Status |
| --- | --- | --- |
| [#264](https://github.com/Maviray/pdf/issues/264) P5.1 | The dark line around transparent PNGs | Merged, 2026-12-31, in [#273](https://github.com/Maviray/pdf/pull/273) as `aec0cae`. Its CI runs, design, plan and log are in [0.15.0's folder](../0.15.0/README.md) |
| [#274](https://github.com/Maviray/pdf/issues/274) | The Claude Code plugin | Merged, 2026-12-31, in [#275](https://github.com/Maviray/pdf/pull/275) as `2acc322`. The Build run [52939028580](https://github.com/Maviray/pdf/actions/runs/52939028580) on `2cd0663` passed: 7,054 of 7,054 and 558 of 558 without ICU, the allocations invoice 1,246,744 bytes, report 142,059,096, table 328,565,192, catalogue 617,945,992, and every gate file with its hash. The run on its CI record, [52940564522](https://github.com/Maviray/pdf/actions/runs/52940564522) on `29105b4`, passed too, with the same counts and hashes, and the allocations invoice 1,246,744 bytes, report 142,101,496, table 328,587,176, catalogue 617,937,600. Design: [Claude Code plugin](specs/2026-12-31-claude-code-plugin-design.md). Plan: [issue 274](plans/2026-12-31-issue-274-claude-code-plugin.md). Log: [issue 274](execution-logs/2026-12-31-issue-274-claude-code-plugin.md) |

Before the release:

- **Done, 2026-12-31:** `release/v0.14.1` is cut from `develop` at `2acc322`, before the rest of 0.15.0. `main` is an ancestor of `develop`, so no merge of `main` is needed. `next-version` was 0.14.1 on it, since `develop`'s 0.15.0 would make the merge into `main` release 0.15.0.
- **Known:** a build of the release branch itself would have been called 0.15.0-rc.N, since GitVersion raises the minor version on a release branch, and 0.14.1 is the first patch release. The merge into `main` gives 0.14.1 all the same, as a merge commit and as a squash, tried in a copy of the repository. So no package was published from that branch by hand.
- **Done, 2026-12-31:** the README has the section "Claude Code skills" and a row for the plugin's folder, as SK-11 asks. It cites the design document's draft v0.23.
- **Done, 2026-12-31:** the [viewer check](../../qa/checklists/viewer-check.md), on the seven of its files that #264 changes, which the maintainer reported as passed: [report](../../qa/reports/2026-12-31-viewer-check-run.md). They are the invoice, with and without object streams, the e-invoice, and the image, navigation, paragraph and downsampling samplers, from the `generated-pdfs` artifact of #276's CI run. The other files keep the SHA-256 values that passed, so the earlier verdicts cover them: the image formats sampler [0.14.0's](../../qa/reports/2026-12-30-viewer-check-run.md), the colour sampler [0.12.0's](../../qa/reports/2026-12-24-viewer-check-run.md), the font sampler [0.11.0's](../../qa/reports/2026-12-21-viewer-check-run.md), the layout sampler [0.10.0's](../../qa/reports/2026-12-17-viewer-check-run.md), and the rest [0.8.0's](../../qa/reports/2026-12-08-viewer-check-run.md).
- **Merged into `main`, 2026-12-31,** as `862c972`, from [#276](https://github.com/Maviray/pdf/pull/276), whose tree is `8454851`'s.
  - Its CI run, [52945236294](https://github.com/Maviray/pdf/actions/runs/52945236294), on `8454851`, passed 7,054 of 7,054, with none skipped, and 558 of 558 without ICU. The allocation guard was within its ceilings: invoice 1,246,744 bytes, report 142,055,664, table 328,827,200, catalogue 617,957,016. *Test as a release build* passed 7,021 of 7,028. The seven tests it skipped compare pinned hashes, which only a development build gives.
  - Its fuzz run, [52945236293](https://github.com/Maviray/pdf/actions/runs/52945236293), passed for six of the seven targets, an hour each. The WebP job didn't end after its hour, and was stopped at the workflow's limit of 80 minutes, without a log. So its cause isn't known. The library, the harness and the workflow are byte for byte those of `1fa9650`, on which WebP passed its hour in the run [52875931712](https://github.com/Maviray/pdf/actions/runs/52875931712), as it did in the run before that. A second attempt of the job, on the same commit, passed on 2026-12-31: 1,861,583 inputs in an hour, and nothing found. Why the first one didn't end stays unknown.
- **Released, 2026-12-31:** the publish run, [52957101218](https://github.com/Maviray/pdf/actions/runs/52957101218), computed `0.14.1`, passed its tests, 7,021 of 7,028, and tagged `v0.14.1` on `862c972`. It pushed the packages to GitHub Packages and made the GitHub release, with `Maviray.Pdf.0.14.1.nupkg`, `Maviray.Pdf.Fonts.Default.0.14.1.nupkg`, `Maviray.Pdf.Fonts.System.0.14.1.nupkg`, `Maviray.Pdf.Hyphenation.0.14.1.nupkg` and `Maviray.Pdf.Images.0.14.1.nupkg`. Milestone v0.14.1 is closed.
- **Back-merged:** [#277](https://github.com/Maviray/pdf/pull/277) brings the release into `develop` and sets `next-version` to 0.15.0 again. Its CI run [52959677409](https://github.com/Maviray/pdf/actions/runs/52959677409), on `2247efe`, passed 7,054 of 7,054 and 558 of 558 without ICU, and the allocation guard was within its ceilings: invoice 1,246,744 bytes, report 142,057,064, table 328,586,016, catalogue 617,929,456. Every gate file keeps its SHA-256 value. Merged 2026-12-31 as `e624e73`.

## For the release notes

- **A plugin for Claude Code, `maviray-pdf`,** teaches an agent how to use the library: the set-up, a whole invoice, the common mistakes, and a page for each area. The README says how to install it ([#274](https://github.com/Maviray/pdf/issues/274)).
- **A transparent PNG no longer gets a faint dark or coloured line at its edge** when a viewer scales it. No visible pixel changes, but a PDF with such a PNG gets other bytes, and can grow: flat drawings with smooth edges took 80 to 97 percent more, and a photo's cut-out 1.7 percent ([#264](https://github.com/Maviray/pdf/issues/264)).
- **The API doesn't change.**

## After the release

- [Maviray/claude-plugins#7](https://github.com/Maviray/claude-plugins/pull/7), into that repository's `develop`, lists the plugin there, as SK-12 says. It was opened on 2026-12-31 and merged on 2027-01-02, and [#8](https://github.com/Maviray/claude-plugins/pull/8) took it to `main` the same day.
- **SK-12's check passed on 2027-01-02.** The plugin was installed from the public list, and its pages are those of v0.14.1. In a scratch project that references the library, "Add an invoice PDF export to this project." and "Our customers want to download their invoices as a file they can print. Show me the code for it." each made Claude load the skill.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
