# Viewer check run, 2026-12-08

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run [48047605656](https://github.com/Maviray/pdf/actions/runs/48047605656), commit `60131d8`, on `release/v0.8.0`. Checked by Yan Doldonov on Windows 11 Pro 10.0.26300.

The hello-world file, the fonts file and the image sampler have the SHA-256 values [0.6.0's check](2026-12-06-viewer-check-run.md) passed, so its verdicts cover them. The other eight are below: six changed with 0.7.0's kerning and ligatures, and the shaping and navigation samplers are new. The run covers 0.7.0's check, which was owed, since 0.7.0's work ships in 0.8.0.

## Text file

`TextGateTests/TextGatePassesEveryCheck.pdf`, SHA-256 `9ac593269d2de048b493b5f7701e30f3e4c31fb51fe510974eb7ebccaf4c6743`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## Invoice file

`InvoiceGateTests/InvoiceGatePassesEveryCheck.pdf`, SHA-256 `7245e7bc09027068f59093487411ed89bc7835461d74510731a2aa2cc4988205`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## E-invoice file

`EInvoiceGateTests/EInvoiceGatePassesEveryCheck.pdf`, SHA-256 `a0f9b9953a1f41d1b9343d77199de7a09b0fe44b63b041241ce8a7e6ef62e84b`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | PDF/A bar (Acrobat) | Attachment: listed, saved exactly, opened (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | yes | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | n/a | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | n/a | n/a | pass |
| macOS Preview | | | | | n/a | n/a | n/a | not checked, no Mac used |

## Composition sampler

`CompositionSamplerTests/TheCompositionSamplerPassesItsChecks.pdf`, SHA-256 `2c20282eaa057bbbc52fbe4252dc00d72aa197cc192829bb1f36151cb59e7da3`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | n/a | pass |
| macOS Preview | | | | n/a | not checked, no Mac used |

## Typography sampler

`TypographySamplerTests/TheTypographySamplerPassesItsChecks.pdf`, SHA-256 `cc3692fb9b0ba6ba269f5f3f88f140130c643ab65c45fbd183404b98ed26f9dc`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly (page 1) | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## Canvas sampler

`CanvasSamplerTests/TheCanvasSamplerPassesItsChecks.pdf`, SHA-256 `d0e5788d03cf52b66551d230c6a73d5b4e3c6e5dc101ad5acbac18db3f2ed125`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | n/a | pass |
| macOS Preview | | | | n/a | not checked, no Mac used |

## Shaping sampler

`ShapingSamplerTests/TheShapingSamplerPassesItsChecks.pdf`, SHA-256 `5dac983b781866cce46b88c68c67fd2c6196a40537e022f6f69a56ccc7ec3020`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly (page 1) | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac used |

## Navigation sampler

`NavigationSamplerTests/TheNavigationSamplerPassesItsChecks.pdf`, SHA-256 `31658a95044dfae36e3617ed4d6249badfecb45dd911254fd5823df1f6351f46`.

| Viewer | Version | Opens cleanly | Looks right | Bookmarks (opened by itself?) | Page labels (shown?) | Links | Named destination | Overlap: link followed | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | right; opening by itself not reported | right where shown; whether shown not reported | yes | not reported | not reported | yes | pass |
| Google Chrome | 158.0.8127.108 | yes | yes | right; opening by itself not reported | right where shown; whether shown not reported | yes | not reported | not reported | n/a | pass |
| Mozilla Firefox | 161.0.1 | yes | yes | right; opening by itself not reported | right where shown; whether shown not reported | yes | not reported | not reported | n/a | pass |
| macOS Preview | | | | | | | | | n/a | not checked, no Mac used |

**Gate:** pass, for each of the eight files: Acrobat Reader, Chrome and Firefox all pass each one.

Notes:
- **How the results came in:** the maintainer reported that all eight files passed, after #146 merged. The columns are filled from that summary. Four of the navigation sampler's items are recorded only, and pass either way (check 6): whether the bookmarks panel opened by itself, whether the page box showed labels, whether `#nameddest=terms` worked, and which overlapping link each viewer followed. Their details weren't reported.
- **Versions:** read from the installed programs on the machine the check ran on. They are the versions of 0.6.0's run.
- **Other files in the artifact:** two test files outside the check were opened too.
  - `EmbeddedFontValidationTests/ACharacterTheFontLacksStillCopiesOut.pdf` shows a box for `中`, as the test means it to: Noto Sans has no such glyph.
  - `EmbeddedFontValidationTests/AWholeFontIsEmbeddedButNotSubset.pdf` makes Acrobat report that it can't extract the font `TestFont-Regular`. That font is the tests' own synthetic one, embedded whole as the library embeds a font that forbids subsetting. OTS finds its `maxp` wrong: `maxZones` is 0, and glyph 0 has more points than `maxPoints`.
  - Neither file is a gate file, so neither counts here.
