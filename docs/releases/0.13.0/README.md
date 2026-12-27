# Release 0.13.0: Image downsampling

**Status:** in progress, updated 2026-12-26.

Release 0.13.0 is the second part of phase P4 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It adds a setting, off unless set, that scales down each image drawn at more than 1.5 times a target resolution, so a file holds the pixels its pages can show. A JPEG is decoded and encoded again as a JPEG, by a decoder and an encoder of the library's own, and a PNG stays lossless. A colour profile is used only when it has the tags that draw its colours. Work items are GitHub issues in the milestone v0.13.0, created once the spec is approved.

| Work item | Scope | Status |
| --- | --- | --- |
| P4 image downsampling spec | Design of 0.13.0 and its five work items | Approved, 2026-12-24, in [#230](https://github.com/Maviray/pdf/pull/230), merged as `da84696`. Its CI run [51514371345](https://github.com/Maviray/pdf/actions/runs/51514371345) passed, and the run on its CI record, [51515503025](https://github.com/Maviray/pdf/actions/runs/51515503025), on `ee8fca3`, passed too. Design: [P4 image downsampling](specs/2026-12-24-p4-image-downsampling-design.md) |
| [#231](https://github.com/Maviray/pdf/issues/231) P4.5 | Profiles' tags | Merged, 2026-12-24, in [#236](https://github.com/Maviray/pdf/pull/236) as `295f35a`. The review's minors merged, 2026-12-25, in [#237](https://github.com/Maviray/pdf/pull/237) as `31dc759`. Plan: [issue 231](plans/2026-12-24-issue-231-profile-tags.md). Log: [issue 231](execution-logs/2026-12-24-issue-231-profile-tags.md) |
| [#232](https://github.com/Maviray/pdf/issues/232) P4.6 | The JPEG decoder | Merged, 2026-12-25, in [#238](https://github.com/Maviray/pdf/pull/238) as `2a4de80`. The review's minors merged, 2026-12-25, in [#239](https://github.com/Maviray/pdf/pull/239) as `dbcd1f8`. Plan: [issue 232](plans/2026-12-25-issue-232-jpeg-decoder.md). Log: [issue 232](execution-logs/2026-12-25-issue-232-jpeg-decoder.md) |
| [#233](https://github.com/Maviray/pdf/issues/233) P4.7 | The JPEG encoder | Merged, 2026-12-26, in [#240](https://github.com/Maviray/pdf/pull/240) as `7c1f314`. The review's minors merged, 2026-12-26, in [#241](https://github.com/Maviray/pdf/pull/241) as `443d31a`. Plan: [issue 233](plans/2026-12-25-issue-233-jpeg-encoder.md). Log: [issue 233](execution-logs/2026-12-25-issue-233-jpeg-encoder.md) |
| [#234](https://github.com/Maviray/pdf/issues/234) P4.8 | Downsampling | Merged, 2026-12-26, in [#242](https://github.com/Maviray/pdf/pull/242) as `c5c03e0`. The review's minors merged, 2026-12-26, in [#243](https://github.com/Maviray/pdf/pull/243) as `ab67104`. Plan: [issue 234](plans/2026-12-26-issue-234-downsampling.md). Log: [issue 234](execution-logs/2026-12-26-issue-234-downsampling.md) |
| [#235](https://github.com/Maviray/pdf/issues/235) P4.9 | The 0.13.0 gate | In review, 2026-12-26, in [#244](https://github.com/Maviray/pdf/pull/244). Plan: [issue 235](plans/2026-12-26-issue-235-gate.md). Log: [issue 235](execution-logs/2026-12-26-issue-235-gate.md) |

## For the release notes

- **Images can be scaled down to the resolution that their pages need.** `SettingsBuilder.DownsampleImages(resolution, quality)` scales down each image that is drawn at more than 1.5 times the resolution, a JPEG as a JPEG and a PNG losslessly. A test picture of 12 megapixels, drawn 8 cm wide, takes 18 KB at 150 pixels per inch instead of 3 MB; a photo takes more or less, by its detail. An image that can't be scaled is written as it is, with an `ImageNotDownsampled` diagnostic. It is off unless set ([#234](https://github.com/Maviray/pdf/issues/234)).
- **A colour profile without the tags that draw its colours is ignored.** 0.12.0 embedded it; now the image is drawn in its device colours, with a `ColorProfileIgnored` diagnostic that names the tag, and PDF/A refuses a CMYK JPEG whose profile has no `A2B0` ([#231](https://github.com/Maviray/pdf/issues/231)).

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
