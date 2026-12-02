# Release 0.2.0: E-invoices

**Status:** released 2026-12-02 as [v0.2.0](https://github.com/Maviray/pdf/releases/tag/v0.2.0) from [#66](https://github.com/Maviray/pdf/pull/66), updated 2026-12-02.

Release 0.2.0 carries the first part of phase P2 of the [design document](../../design/Maviray.Pdf-Design-Document.md): PDF/A and e-invoices. Work items are GitHub issues in the milestone [v0.2.0](https://github.com/Maviray/pdf/milestone/2).

| Work item | Scope | Status |
| --- | --- | --- |
| P2 e-invoices spec | Design of P2 E-invoices and its five work items | Approved, 2026-12-01, merged in [#55](https://github.com/Maviray/pdf/pull/55). Design: [P2 E-invoices](specs/2026-11-30-p2-e-invoices-design.md) |
| [#56](https://github.com/Maviray/pdf/issues/56) P2.1 | XMP metadata | Merged 2026-12-01 in [#61](https://github.com/Maviray/pdf/pull/61). Plan: [issue 56](plans/2026-12-01-issue-56-xmp-metadata.md). Log: [issue 56](execution-logs/2026-12-01-issue-56-xmp-metadata.md) |
| [#57](https://github.com/Maviray/pdf/issues/57) P2.2 | PDF/A-2b | Merged 2026-12-01 in [#62](https://github.com/Maviray/pdf/pull/62). Plan: [issue 57](plans/2026-12-01-issue-57-pdfa-2b.md). Log: [issue 57](execution-logs/2026-12-01-issue-57-pdfa-2b.md) |
| [#58](https://github.com/Maviray/pdf/issues/58) P2.3 | Attachments and PDF/A-3b | Merged 2026-12-01 in [#63](https://github.com/Maviray/pdf/pull/63). Plan: [issue 58](plans/2026-12-01-issue-58-attachments.md). Log: [issue 58](execution-logs/2026-12-01-issue-58-attachments.md) |
| [#59](https://github.com/Maviray/pdf/issues/59) P2.4 | E-invoices | Merged 2026-12-01 in [#64](https://github.com/Maviray/pdf/pull/64). Plan: [issue 59](plans/2026-12-01-issue-59-e-invoices.md). Log: [issue 59](execution-logs/2026-12-01-issue-59-e-invoices.md) |
| [#60](https://github.com/Maviray/pdf/issues/60) P2.5 | E-invoice gate | Merged 2026-12-01 in [#65](https://github.com/Maviray/pdf/pull/65). Plan: [issue 60](plans/2026-12-01-issue-60-e-invoice-gate.md). Log: [issue 60](execution-logs/2026-12-01-issue-60-e-invoice-gate.md) |

Before the release:

- **Done, 2026-12-02:** the Factur-X values of the spec (E-06) are compared with the ZUGFeRD 2.5.2 / Factur-X 1.09.2 specification. They match: see [Compared with ZUGFeRD 2.5.2](#compared-with-zugferd-252).
- **Done, 2026-12-02:** `main` is merged into `release/v0.2.0` with the strategy `ours`, because the 0.1.0 release and its back-merges were squash-merged. The tree is unchanged, and the pull request into `main` has no conflicts.
- **Not run:** the [viewer check](../../qa/checklists/viewer-check.md). 0.2.0 was released without it. The released gate files are those of CI run [46803695925](https://github.com/Maviray/pdf/actions/runs/46803695925), and the writer is deterministic. So a later run whose files have these SHA-256 values covers 0.2.0:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`
  - `InvoiceGatePassesEveryCheck.pdf`: `ca0e31f060134ddf1df80c1b98d2005df41c6fe6cf896b82bc4a1e8990e08373`
  - `EInvoiceGatePassesEveryCheck.pdf`: `a42122aa4fcd87afa8b12dc3e60dc753ff704cf5c765f374a07ad4be8f2c5729`

## Compared with ZUGFeRD 2.5.2

On 2026-12-02 the values of E-06 were compared with the ZUGFeRD 2.5.2 / Factur-X 1.09.2 package from FeRD, and with the file the e-invoice gate writes. Every value matches. Factur-X hasn't changed this part since 1.08. Chapters are those of `0_FACTUR-X_1.09.2_EN.pdf`, and the code lists are on the sheet "Codelists for Hybrid" of `1_FACTUR-X 1.09.2 - EN FR.xlsx`. The package is behind FeRD's download form, so it isn't in the repository.

| Value | The specification | Maviray.Pdf |
| --- | --- | --- |
| Guideline identifier (BT-24) | Its description in the profile tables, and each profile's schematron | The same five, compared exactly |
| `fx:ConformanceLevel` | The code list: `MINIMUM`, `BASIC WL`, `BASIC`, `EN 16931`, `EXTENDED`, and `XRECHNUNG`. `COMFORT` is for Order-X | The first five |
| `/AFRelationship` | 6.2.2: `Data` for MINIMUM and BASIC WL. For the others `Alternative` in Germany, and `Alternative`, `Source` or `Data` in France | `Data`, and `Alternative` |
| The attached XML | 6.2: always `factur-x.xml`, apart from XRECHNUNG, and always `text/xml`. `/Params` should hold `/ModDate`. 6.2.1: it belongs to the whole document | The same |
| `fx:DocumentType`, `fx:DocumentFileName`, `fx:Version` | 6.3.1 and the code lists: `INVOICE`, `factur-x.xml`, `1.0` | The same |
| The extension schema | 6.3.1: `Factur-X PDFA Extension Schema`, `urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#`, prefix `fx` | The same |
| The PDF | Chapter 6: PDF/A-3, at any level | PDF/A-3b |

Four things in the package differ from the specification's text or go beyond it. None of them changes the library:

- **BR-HYBRID-04** gives the schema's URI without `:invoice`. Chapter 6.3.1, the package's sample metadata and every conforming example include it.
- **The 53 example PDFs of BASIC, EN 16931 and EXTENDED** don't follow chapter 6. 51 of them have no `fx:` properties, two write `EN16931` without the space, and all use `Data` and claim PDF/A-3u. The examples of MINIMUM, BASIC WL and XRECHNUNG follow it.
- **The schematrons also accept the ZUGFeRD 2.0 identifiers,** such as `urn:zugferd.de:2p0:basic`. The library refuses them. The specification's text names only the five above, and ZUGFeRD 2.0 has metadata of its own (6.3.2), which the library doesn't write.
- **The package's sample describes the four properties at more length** than the library does. The specification doesn't fix that text.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for one work item, one plan per issue.
- `execution-logs/`: what happened when a plan was carried out.
