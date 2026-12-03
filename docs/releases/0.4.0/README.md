# Release 0.4.0: Images

**Status:** released 2026-12-03 as [v0.4.0](https://github.com/Maviray/pdf/releases/tag/v0.4.0) from [#92](https://github.com/Maviray/pdf/pull/92), updated 2026-12-03.

Release 0.4.0 carries the third part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): JPEG and PNG images, and the fuzzing of the library's parsers. Work items are GitHub issues in the milestone [v0.4.0](https://github.com/Maviray/pdf/milestone/4).

| Work item | Scope | Status |
| --- | --- | --- |
| P2 images spec | Design of P2 Images and its four work items | Approved, 2026-12-03, in [#82](https://github.com/Maviray/pdf/pull/82). Design: [P2 Images](specs/2026-12-03-p2-images-design.md) |
| [#83](https://github.com/Maviray/pdf/issues/83) P2.11 | Image and JPEG | Merged, 2026-12-03, in [#87](https://github.com/Maviray/pdf/pull/87), and its review's minors fixed after it. Plan: [issue 83](plans/2026-12-03-issue-83-image-and-jpeg.md). Log: [issue 83](execution-logs/2026-12-03-issue-83-image-and-jpeg.md) |
| [#84](https://github.com/Maviray/pdf/issues/84) P2.12 | PNG | Merged, 2026-12-03, in [#89](https://github.com/Maviray/pdf/pull/89). Plan: [issue 84](plans/2026-12-03-issue-84-png.md). Log: [issue 84](execution-logs/2026-12-03-issue-84-png.md) |
| [#85](https://github.com/Maviray/pdf/issues/85) P2.13 | Parser fuzzing | Merged, 2026-12-03, in [#90](https://github.com/Maviray/pdf/pull/90); its hour-long fuzz runs left no finding. Plan: [issue 85](plans/2026-12-03-issue-85-parser-fuzzing.md). Log: [issue 85](execution-logs/2026-12-03-issue-85-parser-fuzzing.md). Guide: [fuzzing](../../qa/guides/fuzzing.md) |
| [#86](https://github.com/Maviray/pdf/issues/86) P2.14 | Invoice gate with a logo | Merged, 2026-12-03, in [#91](https://github.com/Maviray/pdf/pull/91). Plan: [issue 86](plans/2026-12-03-issue-86-invoice-gate-logo.md). Log: [issue 86](execution-logs/2026-12-03-issue-86-invoice-gate-logo.md) |

Before the release:

- **Done, 2026-12-03:** `main` is merged into `release/v0.4.0` with the strategy `ours`, because the 0.3.0 release and its back-merge were squash-merged. The tree is unchanged, and the pull request into `main` has no conflicts.
- **Done, 2026-12-03:** the README's planned API shows its logo again, as the design document's example does, and its note no longer says that images come later (IM-12). Its code compiles against 0.4.0, with stand-ins for its variables. `CONTRIBUTING.md` lists Pillow with the other validators, and points to the [fuzzing guide](../../qa/guides/fuzzing.md).
- **Not run:** the [viewer check](../../qa/checklists/viewer-check.md). 0.4.0 was released without it, at the maintainer's decision, as 0.2.0 and 0.3.0 were. The released gate files are those of CI run [47156842426](https://github.com/Maviray/pdf/actions/runs/47156842426), on `b042dbb`, which passed 2,329 of 2,329 tests, and the text tests without ICU 306 of 306. The writer is deterministic, so a later run whose files have these SHA-256 values covers 0.4.0:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`
  - `InvoiceGatePassesEveryCheck.pdf`: `d2af5e50dff9960046d71b71a8ab29fa854ec2bb3b9e4ad063c2f2ad8fdc28c6`
  - `EInvoiceGatePassesEveryCheck.pdf`: `364a879d4536c7d6f427471d5312a5af75087f67a5fee56e7101732054e4965a`
  - the image sampler, `EachImageRendersAsPillowReadsIt.pdf`: `a9d5ee43bee7abe5c690b77a45a506c9fe34a98c6b341b42aa077a030d33c9e7`

  The invoice and the e-invoice have their logo now. Neither file, nor the sampler, has been looked at in a viewer.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
