# Release 0.9.0: Hyphenation, paragraphs and spans

**Status:** in progress, updated 2026-12-10.

Release 0.9.0 is the third part of phase P3 of the [design document](../../design/Maviray.Pdf-Design-Document.md). It hyphenates text in German, English, Russian and Turkish, with the patterns in a package of their own. It gives one text spaced and indented paragraphs, a line limit with an ellipsis, and elements set in its lines. It gives spans superscript and subscript, a background, and styled underlines and strikethroughs. Work items are GitHub issues in the milestone v0.9.0.

| Work item | Scope | Status |
| --- | --- | --- |
| P3 hyphenation, paragraphs and spans spec | Design of 0.9.0 and its six work items | Approved, 2026-12-08, in [#150](https://github.com/Maviray/pdf/pull/150), merged as `d1057e3`. Its CI run [48092379633](https://github.com/Maviray/pdf/actions/runs/48092379633) passed, and the run on its CI record, [48093847769](https://github.com/Maviray/pdf/actions/runs/48093847769), on `d90e573`, passed too. Design: [P3 Hyphenation, paragraphs and spans](specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md) |
| [#151](https://github.com/Maviray/pdf/issues/151) P3.11 | Hyphenation | Merged, 2026-12-09, in [#157](https://github.com/Maviray/pdf/pull/157); its review's minors fixed after it. Plan: [issue 151](plans/2026-12-08-issue-151-hyphenation.md). Log: [issue 151](execution-logs/2026-12-08-issue-151-hyphenation.md) |
| [#152](https://github.com/Maviray/pdf/issues/152) P3.12 | The hyphenation patterns package | Not started |
| [#153](https://github.com/Maviray/pdf/issues/153) P3.13 | Span features | Not started |
| [#154](https://github.com/Maviray/pdf/issues/154) P3.14 | Paragraph features | Not started |
| [#155](https://github.com/Maviray/pdf/issues/155) P3.15 | Inline elements | Not started |
| [#156](https://github.com/Maviray/pdf/issues/156) P3.16 | 0.9.0 gate | Not started |
| [#159](https://github.com/Maviray/pdf/issues/159) bug | CI's validator install, while Ubuntu's snapshot archive answers with errors | Merged, 2026-12-09, in [#160](https://github.com/Maviray/pdf/pull/160), as `c48a525`, whose tree is `55304ce`'s. The archive failed #158's CI-record run four times, before any test ran. The install now retries each download and each apt command, and skips the indexes it doesn't read. To fit the retries, the build's time limit rises from 15 minutes to 30, and the publishing's from 20 to 35. #160's first run, [48366712063](https://github.com/Maviray/pdf/actions/runs/48366712063), on `9282613`, was cancelled at the old 15-minute limit: the archive was down for all five updates. Its CI run [48370706547](https://github.com/Maviray/pdf/actions/runs/48370706547), on `55b9576`, passed on its second attempt, after two updates and three installs: 3,082 of 3,082, 438 of 438 without ICU, and the allocation guard within its ceilings. The run on its CI record, [48385988096](https://github.com/Maviray/pdf/actions/runs/48385988096), on `55304ce`, passed too, its install recovering from seven apt errors: 3,082 of 3,082, 438 of 438 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,963,496, table 322,623,632, catalogue 617,932,120 |
| [#161](https://github.com/Maviray/pdf/issues/161) bug | CI's validator install, while Ubuntu's snapshot archive is down | In review, 2026-12-10, in [#162](https://github.com/Maviray/pdf/pull/162). #160's retries couldn't get through an outage of more than a day. The install now takes its 19 packages from Ubuntu's archive, each pinned to the version the snapshot archive held at its date, and goes to the snapshot archive only for a version that has left Ubuntu's archive. The [rendering spec](../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md) gains VR-05, which replaces VR-02's source of the packages. Its CI run [48600065257](https://github.com/Maviray/pdf/actions/runs/48600065257), on `9e55f36`, passed: the install took 56 s, with all 19 packages from Ubuntu's archive at the versions of the runs before; 3,082 of 3,082, 438 of 438 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,980,304, table 322,447,184, catalogue 617,931,808 |

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
