# Release 0.13.0: Image downsampling

**Status:** being released from `release/v0.13.0`, updated 2026-12-27.

Release 0.13.0 is the second part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds a setting, off unless set, that scales down each image drawn at more than 1.5 times a target resolution, so a file holds the pixels its pages can show. A JPEG is decoded and encoded again as a JPEG, by a decoder and an encoder of the library's own, and a PNG stays lossless. A colour profile is used only when it has the tags that draw its colours. Work items are GitHub issues in the milestone v0.13.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 image downsampling spec | Design of 0.13.0 and its five work items | Approved, 2026-12-24, in [#230](https://github.com/Maviray/pdf/pull/230), merged as `da84696`. Its CI run [51514371345](https://github.com/Maviray/pdf/actions/runs/51514371345) passed, and the run on its CI record, [51515503025](https://github.com/Maviray/pdf/actions/runs/51515503025), on `ee8fca3`, passed too. Design: [P4 image downsampling](specs/2026-12-24-p4-image-downsampling-design.md) |
| [#231](https://github.com/Maviray/pdf/issues/231) P4.5 | Profiles' tags | Merged, 2026-12-24, in [#236](https://github.com/Maviray/pdf/pull/236) as `295f35a`. The review's minors merged, 2026-12-25, in [#237](https://github.com/Maviray/pdf/pull/237) as `31dc759`. Plan: [issue 231](plans/2026-12-24-issue-231-profile-tags.md). Log: [issue 231](execution-logs/2026-12-24-issue-231-profile-tags.md) |
| [#232](https://github.com/Maviray/pdf/issues/232) P4.6 | The JPEG decoder | Merged, 2026-12-25, in [#238](https://github.com/Maviray/pdf/pull/238) as `2a4de80`. The review's minors merged, 2026-12-25, in [#239](https://github.com/Maviray/pdf/pull/239) as `dbcd1f8`. Plan: [issue 232](plans/2026-12-25-issue-232-jpeg-decoder.md). Log: [issue 232](execution-logs/2026-12-25-issue-232-jpeg-decoder.md) |
| [#233](https://github.com/Maviray/pdf/issues/233) P4.7 | The JPEG encoder | Merged, 2026-12-26, in [#240](https://github.com/Maviray/pdf/pull/240) as `7c1f314`. The review's minors merged, 2026-12-26, in [#241](https://github.com/Maviray/pdf/pull/241) as `443d31a`. Plan: [issue 233](plans/2026-12-25-issue-233-jpeg-encoder.md). Log: [issue 233](execution-logs/2026-12-25-issue-233-jpeg-encoder.md) |
| [#234](https://github.com/Maviray/pdf/issues/234) P4.8 | Downsampling | Merged, 2026-12-26, in [#242](https://github.com/Maviray/pdf/pull/242) as `c5c03e0`. The review's minors merged, 2026-12-26, in [#243](https://github.com/Maviray/pdf/pull/243) as `ab67104`. Plan: [issue 234](plans/2026-12-26-issue-234-downsampling.md). Log: [issue 234](execution-logs/2026-12-26-issue-234-downsampling.md) |
| [#235](https://github.com/Maviray/pdf/issues/235) P4.9 | The 0.13.0 gate | Merged, 2026-12-27, in [#244](https://github.com/Maviray/pdf/pull/244) as `517c62e`, with the review's minors fixed. Plan: [issue 235](plans/2026-12-26-issue-235-gate.md). Log: [issue 235](execution-logs/2026-12-26-issue-235-gate.md) |

Before the release:

- **Done, 2026-12-27:** `release/v0.13.0` is cut from `develop` at `517c62e`. `main` is an ancestor of `develop`, so no merge of `main` is needed. `next-version` is 0.13.0 already.
- **Done, 2026-12-27:** the README's status names downsampling, as RG-03 asks, its list of the image codecs has the JPEG decoder and encoder, and it cites the design document's draft v0.21.
- **Done, 2026-12-27:** the [viewer check](../../qa/checklists/viewer-check.md), on the downsampling sampler, with its check 11, which the maintainer reported as passed: [report](../../qa/reports/2026-12-27-viewer-check-run.md). Its file is from the `generated-pdfs` artifact of #245's CI run, [52030857353](https://github.com/Maviray/pdf/actions/runs/52030857353), on `30e05db`. `TheDownsamplingSamplerPassesItsChecks.pdf` has the SHA-256 value `5da0b7e98c3bb7e7e85cd21175f53ae211cb8f32df3e017209317b2df0c7c5d9`, as in the local run. The files of the earlier checks keep the SHA-256 values that passed, so those verdicts cover them: the colour sampler and the invoice with object streams [0.12.0's](../../qa/reports/2026-12-24-viewer-check-run.md), the font sampler [0.11.0's](../../qa/reports/2026-12-21-viewer-check-run.md), the layout sampler [0.10.0's](../../qa/reports/2026-12-17-viewer-check-run.md), the paragraph sampler [0.9.0's](../../qa/reports/2026-12-14-viewer-check-run.md), and the ten other gate files and the navigation sampler [0.8.0's](../../qa/reports/2026-12-08-viewer-check-run.md).
- **Merged into `main`, 2026-12-27,** as `53372a3`, from [#245](https://github.com/Maviray/pdf/pull/245), whose tree is `30e05db`'s.
  - Its CI run, [52030857353](https://github.com/Maviray/pdf/actions/runs/52030857353), on `30e05db`, passed 5,336 of 5,336, with none skipped, and 556 of 556 without ICU. The allocation guard was within its ceilings: invoice 1,246,664 bytes, report 142,083,552, table 328,603,088, catalogue 617,933,432. Its fuzz run, [52030857324](https://github.com/Maviray/pdf/actions/runs/52030857324), passed for fonts, PNG and JPEG.
  - GitVersion 6.8.2 gave `0.13.0-rc.78` on `release/v0.13.0`, and `0.13.0` on `main` after either a merge commit or a squash.
- **Not published by that merge.** Its publish run, [52066591614](https://github.com/Maviray/pdf/actions/runs/52066591614), computed `0.13.0` and failed at Test, so nothing was packed, published or tagged. Two of `DownsampleImagesTests`' tests, from [#234](https://github.com/Maviray/pdf/issues/234), compare pinned hashes of a development build's files, which name the package version, as in [#147](https://github.com/Maviray/pdf/issues/147). The fix goes into `main`, whose next publish run publishes 0.13.0.

## For the release notes

- **Images can be scaled down to the resolution that their pages need.** `SettingsBuilder.DownsampleImages(resolution, quality)` scales down each image that is drawn at more than 1.5 times the resolution, a JPEG as a JPEG and a PNG losslessly. A test picture of 12 megapixels, drawn 8 cm wide, takes 18 KB at 150 pixels per inch instead of 3 MB; a photo takes more or less, by its detail. An image that can't be scaled is written as it is, with an `ImageNotDownsampled` diagnostic. It is off unless set ([#234](https://github.com/Maviray/pdf/issues/234)).
- **A colour profile without the tags that draw its colours is ignored.** 0.12.0 embedded it; now the image is drawn in its device colours, with a `ColorProfileIgnored` diagnostic that names the tag, and PDF/A refuses a CMYK JPEG whose profile has no `A2B0` ([#231](https://github.com/Maviray/pdf/issues/231)).

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
