# Release 0.1.0: Foundations and MVP layout

**Status:** released 2026-11-30 as [v0.1.0](https://github.com/Maviray/pdf/releases/tag/v0.1.0) from [#52](https://github.com/Maviray/pdf/pull/52), updated 2026-11-30.

Release 0.1.0 carries phases P0 and P1 of the [design document](../../design/Maviray.Pdf-Design-Document.md). P0 has no public API, so 0.1.0 is the first release with one. Work items are GitHub issues in the milestone [v0.1.0](https://github.com/Maviray/pdf/milestone/1).

| Work item | Scope | Status |
| --- | --- | --- |
| P0 spec | Design of P0 Foundations and its five work items | Approved, 2026-11-19. Design: [P0 Foundations](specs/2026-11-19-p0-foundations-design.md) |
| [#9](https://github.com/Maviray/pdf/issues/9) P0.1 | PDF object model and serialization | Merged 2026-11-19 in [#14](https://github.com/Maviray/pdf/pull/14). Plan: [issue 9](plans/2026-11-19-issue-9-pdf-object-model.md). Log: [issue 9](execution-logs/2026-11-19-issue-9-pdf-object-model.md) |
| [#10](https://github.com/Maviray/pdf/issues/10) P0.2 | Streaming file writer, checked by qpdf and poppler | Merged 2026-11-19 in [#15](https://github.com/Maviray/pdf/pull/15). Plan: [issue 10](plans/2026-11-19-issue-10-streaming-file-writer.md). Log: [issue 10](execution-logs/2026-11-19-issue-10-streaming-file-writer.md) |
| [#11](https://github.com/Maviray/pdf/issues/11) P0.3 | Content-stream builder, with rectangles | Merged 2026-11-19 in [#16](https://github.com/Maviray/pdf/pull/16). Plan: [issue 11](plans/2026-11-19-issue-11-content-stream-builder.md). Log: [issue 11](execution-logs/2026-11-19-issue-11-content-stream-builder.md) |
| [#12](https://github.com/Maviray/pdf/issues/12) P0.4 | Helvetica text | Merged 2026-11-19 in [#17](https://github.com/Maviray/pdf/pull/17). Plan: [issue 12](plans/2026-11-19-issue-12-helvetica-text.md). Log: [issue 12](execution-logs/2026-11-19-issue-12-helvetica-text.md) |
| [#13](https://github.com/Maviray/pdf/issues/13) P0.5 | Hello-world gate and the first viewer check | Merged 2026-11-19 in [#18](https://github.com/Maviray/pdf/pull/18). The viewer check by hand passed on 2026-11-30: [report](../../qa/reports/2026-11-30-viewer-check-run.md). Plan: [issue 13](plans/2026-11-19-issue-13-hello-world-gate.md). Log: [issue 13](execution-logs/2026-11-19-issue-13-hello-world-gate.md). Checklist: [viewer check](../../qa/checklists/viewer-check.md) |
| P1 fonts spec | Design of P1 Fonts and its four work items | Approved, 2026-11-20. Design: [P1 Fonts](specs/2026-11-20-p1-fonts-design.md) |
| [#20](https://github.com/Maviray/pdf/issues/20) P1.1 | TrueType parser | Merged 2026-11-23 in [#24](https://github.com/Maviray/pdf/pull/24). Plan: [issue 20](plans/2026-11-20-issue-20-truetype-parser.md). Log: [issue 20](execution-logs/2026-11-20-issue-20-truetype-parser.md) |
| [#21](https://github.com/Maviray/pdf/issues/21) P1.2 | TrueType subsetter | Merged 2026-11-23 in [#25](https://github.com/Maviray/pdf/pull/25). Plan: [issue 21](plans/2026-11-23-issue-21-truetype-subsetter.md). Log: [issue 21](execution-logs/2026-11-23-issue-21-truetype-subsetter.md) |
| [#22](https://github.com/Maviray/pdf/issues/22) P1.3 | Embedded TrueType fonts in the PDF | Merged 2026-11-23 in [#26](https://github.com/Maviray/pdf/pull/26). Plan: [issue 22](plans/2026-11-23-issue-22-embedded-truetype-fonts.md). Log: [issue 22](execution-logs/2026-11-23-issue-22-embedded-truetype-fonts.md) |
| [#23](https://github.com/Maviray/pdf/issues/23) P1.4 | Fonts gate | Merged 2026-11-23 in [#27](https://github.com/Maviray/pdf/pull/27). Plan: [issue 23](plans/2026-11-23-issue-23-fonts-gate.md). Log: [issue 23](execution-logs/2026-11-23-issue-23-fonts-gate.md). Checklist: [viewer check](../../qa/checklists/viewer-check.md) |
| P1 text spec | Design of P1 Text and its four work items | Approved, 2026-11-23, merged in [#28](https://github.com/Maviray/pdf/pull/28). Design: [P1 Text](specs/2026-11-23-p1-text-design.md) |
| [#30](https://github.com/Maviray/pdf/issues/30) P1.5 | Unicode data and NFC | Merged 2026-11-24 in [#40](https://github.com/Maviray/pdf/pull/40). Plan: [issue 30](plans/2026-11-23-issue-30-unicode-data-nfc.md). Log: [issue 30](execution-logs/2026-11-23-issue-30-unicode-data-nfc.md) |
| [#31](https://github.com/Maviray/pdf/issues/31) P1.6 | Line breaking | Merged 2026-11-30 in [#41](https://github.com/Maviray/pdf/pull/41). Plan: [issue 31](plans/2026-11-23-issue-31-line-breaking.md). Log: [issue 31](execution-logs/2026-11-23-issue-31-line-breaking.md) |
| [#32](https://github.com/Maviray/pdf/issues/32) P1.7 | Text layout | Merged 2026-11-30 in [#42](https://github.com/Maviray/pdf/pull/42). Plan: [issue 32](plans/2026-11-23-issue-32-text-layout.md). Log: [issue 32](execution-logs/2026-11-23-issue-32-text-layout.md) |
| [#33](https://github.com/Maviray/pdf/issues/33) P1.8 | Text gate | Merged 2026-11-30 in [#43](https://github.com/Maviray/pdf/pull/43). Plan: [issue 33](plans/2026-11-24-issue-33-text-gate.md). Log: [issue 33](execution-logs/2026-11-24-issue-33-text-gate.md) |
| P1 layout spec | Design of P1 Layout and fluent API and its six work items | Approved, 2026-11-23, merged in [#29](https://github.com/Maviray/pdf/pull/29). Design: [P1 Layout](specs/2026-11-23-p1-layout-design.md) |
| [#34](https://github.com/Maviray/pdf/issues/34) P1.9 | Layout engine and canvas | Merged 2026-11-30 in [#44](https://github.com/Maviray/pdf/pull/44). Plan: [issue 34](plans/2026-11-24-issue-34-layout-engine-canvas.md). Log: [issue 34](execution-logs/2026-11-24-issue-34-layout-engine-canvas.md) |
| [#35](https://github.com/Maviray/pdf/issues/35) P1.10 | Containers | Merged 2026-11-30 in [#45](https://github.com/Maviray/pdf/pull/45). Plan: [issue 35](plans/2026-11-24-issue-35-containers.md). Log: [issue 35](execution-logs/2026-11-24-issue-35-containers.md) |
| [#36](https://github.com/Maviray/pdf/issues/36) P1.11 | Text element, styles and fonts | Merged 2026-11-30 in [#46](https://github.com/Maviray/pdf/pull/46). Plan: [issue 36](plans/2026-11-24-issue-36-text-element-styles-fonts.md). Log: [issue 36](execution-logs/2026-11-24-issue-36-text-element-styles-fonts.md) |
| [#37](https://github.com/Maviray/pdf/issues/37) P1.12 | Fluent API, settings and metadata | Merged 2026-11-30 in [#47](https://github.com/Maviray/pdf/pull/47). Plan: [issue 37](plans/2026-11-24-issue-37-fluent-api.md). Log: [issue 37](execution-logs/2026-11-24-issue-37-fluent-api.md) |
| [#38](https://github.com/Maviray/pdf/issues/38) P1.13 | Default fonts package | Merged 2026-11-30 in [#48](https://github.com/Maviray/pdf/pull/48). Plan: [issue 38](plans/2026-11-24-issue-38-default-fonts-package.md). Log: [issue 38](execution-logs/2026-11-24-issue-38-default-fonts-package.md) |
| [#39](https://github.com/Maviray/pdf/issues/39) P1.14 | Invoice gate | Merged 2026-11-30 in [#49](https://github.com/Maviray/pdf/pull/49). Plan: [issue 39](plans/2026-11-24-issue-39-invoice-gate.md). Log: [issue 39](execution-logs/2026-11-24-issue-39-invoice-gate.md) |

macOS Preview wasn't checked for 0.1.0, because no Mac was available. The [viewer check report](../../qa/reports/2026-11-30-viewer-check-run.md) records it as not checked.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for one work item, one plan per issue.
- `execution-logs/`: what happened when a plan was carried out.
