# Viewer check run, 2026-12-06

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run
[47638396766](https://github.com/Maviray/pdf/actions/runs/47638396766), commit `3e21915`, on `release/v0.6.0`. Checked by Yan Doldonov on Windows 11 Pro 10.0.26300.

## Hello-world file

`HelloWorldTests/HelloWorldPassesEveryValidator.pdf`, SHA-256 `78781de50b2d642e193bc2f7137289bd9456b8f8e390c81232db93ee71da8ccd`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## Fonts file

`FontsGateTests/FontsGatePassesEveryValidator.pdf`, SHA-256 `90b7fac59e9cb4e9bb8c72fc2dc8d4d3fd1e3bc53c7ca19d8c7290b4e8ad7d4f`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## Text file

`TextGateTests/TextGatePassesEveryCheck.pdf`, SHA-256 `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## Invoice file

`InvoiceGateTests/InvoiceGatePassesEveryCheck.pdf`, SHA-256 `25c3d2ce92a107cde2f1707e8d22e01f6e969b2d8b4326ce8b48abf188ee9733`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## E-invoice file

`EInvoiceGateTests/EInvoiceGatePassesEveryCheck.pdf`, SHA-256 `930f0d7e18b1a7d92ddaf614a1a157e978ceb4ffb9c74be7125bdd472a661290`. Its XML, `EInvoiceGatePassesEveryCheck.xml`, SHA-256 `b4ea530e7a56f2a41b461583dc15bf65565142d8fa791d8394e14e485847ffe9`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | PDF/A bar (Acrobat) | Attachment: listed, saved exactly, opened (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | yes | listed, saved exactly | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | n/a | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | n/a | n/a | pass |
| macOS Preview | | | | | n/a | n/a | n/a | not checked, no Mac used |

## Image sampler

`ImageSamplerTests/EachImageRendersAsPillowReadsIt.pdf`, SHA-256 `a9d5ee43bee7abe5c690b77a45a506c9fe34a98c6b341b42aa077a030d33c9e7`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | n/a | pass |
| macOS Preview | | | | n/a | not checked, no Mac used |

## Composition sampler

`CompositionSamplerTests/TheCompositionSamplerPassesItsChecks.pdf`, SHA-256 `061ee31c9bd732c4aacbd3f4f6728b8a411f5f0fb2829119ea46e7942783395a`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | n/a | pass |
| macOS Preview | | | | n/a | not checked, no Mac used |

## Typography sampler

`TypographySamplerTests/TheTypographySamplerPassesItsChecks.pdf`, SHA-256 `a3cc5705e0822fac8f447a7cfbf56beaa4e7a28d70f9c2ef177e82c5538504e6`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly (page 1) | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## Canvas sampler

`CanvasSamplerTests/TheCanvasSamplerPassesItsChecks.pdf`, SHA-256 `f272e754181688dbb11834fdc3f0162fd2a779be0a0d6350b9f55087f9d06458`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | n/a | pass |
| macOS Preview | | | | n/a | not checked, no Mac used |

**Gate:** pass, for each of the nine files: Acrobat Reader, Chrome and Firefox all pass each one.

Notes:
- **How the results came in:** the maintainer reported them in summary. All nine files opened in Acrobat Reader, Chrome and Firefox and looked right. Every copy-out snippet printed `Exact`, the typography sampler's page 1 among them. Acrobat never asked to save a file. The e-invoice's PDF/A bar and attachment columns are filled from that summary. Opening the attachment wasn't reported, and the checklist doesn't fail a file for it.
- **Versions:** read from the installed programs on the machine the check ran on.
- **Hashes:** the seven files of 0.5.0 have the SHA-256 values its release index lists, so this run is also 0.5.0's viewer check, which was owed.
