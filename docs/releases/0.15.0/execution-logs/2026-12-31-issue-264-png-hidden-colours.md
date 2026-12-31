# #264 P5.1 The dark line around transparent PNGs: execution log

Issue [#264](https://github.com/Maviray/pdf/issues/264). Plan: [2026-12-30-issue-264-png-hidden-colours.md](../plans/2026-12-30-issue-264-png-hidden-colours.md).

- **Approval:** the maintainer approved the plan on 2026-12-31, and the milestone v0.15.0 with the issues #268 to #272 for the release's other work items. The approval covered local commits. The maintainer was asked again before the push, and said yes the same day.
- **The branch:** `feature/264-png-hidden-colours`, cut from `develop` at `a6762a3`, the merge of [#267](https://github.com/Maviray/pdf/pull/267).
- **How it was built:** a throwaway draft gave the plan its figures, and the worktree was then reset. The new tests failed first. One fresh reviewer read the whole branch at the end.
- **The baseline** on `a6762a3`, in Release on Windows: 6,875 tests, 6,873 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The gate files have 0.14.0's hashes, 20 of 20 and 22 of 22.

## 2026-12-31

- **Task 1, one piece of code for both** (`56b8e29`): `HiddenColours` moved into the core, with a method for samples of any size, which `TiffPixels` uses in place of its own copy. The 125 tests of the TIFF images, the hidden colours and the image formats sampler pass, and the sampler's files keep their hashes.

- **Task 2, the rule for PNGs** (`98d8890`):
  - **Red:** without the rule, 33 of the 66 new cases fail: `EachHiddenPixelTakesTheNearestColour` for all 30 kinds of PNG, `NoFormatLeavesAFringe("png")`, and both cases of `AScaledLogoHasNoFringe`. The other 33 pin what must not change.
  - **What was built:** `PngImage.Decode` fills in the hidden colours. An image that hides nothing is passed over, in the package's formats too. With it, the 23 older cases failed that the plan lists, and they pin the new rule now.
  - **Green:** 238 of 238 in the nine classes. The five that use Pillow pass with 12.1.1 too, 98 of 98.
  - **The mutants:** 9, all caught.
  - **The suite,** on the same code: 6,941 tests in Release on Windows, 6,939 passed and the same 2 skipped, so 6,967 are expected on Linux. The build has no warning.
  - **The allocation guard** is within its ceilings: invoice 1,246,776, report 142,206,400, table 328,855,032 and catalogue 617,929,432 bytes.

- **Task 3, the documents** (`ee0992a`): the viewer check no longer expects a dark edge in either file of the downsampling check. DS-06 of the P4 downsampling spec has a note on the memory, and IM-13 no longer names the colour sampler.

## The files that changed

The other 13 of the 20 gate files, and 14 of the 22 with object streams, keep 0.14.0's hashes (RG-01).

| File | Bytes before | Bytes now | SHA-256 now |
| --- | --- | --- | --- |
| Invoice | 57,005 | 56,927 | `0274b2d2cc08d9058e2408fc225d29126b0cbec8d0f8ac28dd4466539419b273` |
| Invoice, object streams | 53,325 | 53,244 | `7401bd0a616c01175eb9d54df75d4fb5a5cd021899a0684b45bf7499899e641a` |
| E-invoice | 69,843 | 69,765 | `4f61858ae61f190b5a86747d2811d0bd66ea14c9c550bb7c1549445e5d2a884d` |
| E-invoice, object streams | 65,877 | 65,801 | `7ee78489e3aa2970bcbf47501b9b660141795f93018f34aea743137d0b4e1b2f` |
| Image sampler | 29,802 | 30,172 | `b6cf1196a700ea46ba2f8de563bcd7462e8cdcc342b38282c658bc3b319618c8` |
| Image sampler, object streams | 27,642 | 28,027 | `8fd65b3bbd39e63d5dc5424a0319118fc135d6daa7546e37a98c5afbda01394a` |
| Image sampler, PDF/A-2b, object streams | 28,966 | 29,336 | `ad8507aa54f7484e1682d7c628aca96bd7f63d9ece2ee990a5cdd1f44e6b6cd7` |
| Navigation sampler | 50,808 | 50,730 | `22853e7facaf6acdf6817744758b5d9ec6556c4d680fa0377b9fa69b4e030531` |
| Navigation sampler, object streams | 32,160 | 32,081 | `21763befe5792d14698ca4c9ffda8a624cf78a5ec9445362b6f22376a0641131` |
| Paragraph sampler | 33,573 | 33,495 | `7bd9fd0bb2a41eca79f1932cbb1b83d6eaa4824d457024505fdf00ca9e695b19` |
| Paragraph sampler, object streams | 31,531 | 31,451 | `a8705e36c999d67f9a9172a7aecd65877aca22d9e144a0e24e722ca742e6906b` |
| Downsampling sampler | 485,490 | 489,968 | `6383b513cd4eed7b09b345393483da4fbd03dd22e7e2af64165639e64088d9b9` |
| Downsampling sampler, object streams | 483,580 | 488,060 | `6cd20aa33b50f9ca2b7975c87eb460165a06fa19b1d3cc140aebac36ae855d2e` |
| Downsampling sampler, PDF/A-2b | 488,256 | 492,734 | `d0bae87dd873883de1585c7d35c9672bc264cc65530fb15f890fd098eb87157c` |
| Downsampling sampler, PDF/A-2b, object streams | 486,215 | 490,692 | `aa158958d51c680ffcc4cbfd1a58608fc50cc7fe7e6eab5dc20542d0455ee541` |

**The time,** measured on the draft, whose code is the same: a PNG of 4.3 megapixels with transparent parts takes 42 to 86 ms longer to write, and an opaque one under 1 ms. The largest transparent PNG, 238 megapixels from 29 KB, is written in 5.4 s, with 507,549,904 bytes allocated.

## After the tasks, 2026-12-31

- **The final review,** by a fresh reviewer for the whole branch, at `ee0992a`: nothing critical or important, and four minors.
  - **What it ran,** on its own copy: 900 random PNGs of every kind, checked by code that shares nothing with the library's; the largest sizes of every kind; and five kinds scaled down with and without the rule. No visible pixel and no mask differs.
  - **Ruling: the review ran before the push,** where the plan had it after the renders. So a fix could not make them out of date. Cost if wrong: the reviewer didn't see the approved renders, which were compared one by one in Task 4.
  - **The four minors** went to the maintainer, who asked for all of them on 2026-12-31. They are fixed in `1fb7255`:
    - **The plan said that the rule runs once for each image.** With `DownsampleImages` it runs twice, since the image is decoded again to compare the two sizes.
    - **No document said that a file can grow.** IM-13 does now. Three pictures of flat discs and dots, 1,500 by 1,500 pixels with smooth edges, took 80 to 97 percent more bytes: 30 to 59 KB, 79 to 142 KB and 382 to 691 KB. A photo's cut-out took 1.7 percent more. The reviewer's pictures grew by 4 to 45 percent.
    - **`HiddenColours.Spread` didn't say which pixels it can take:** whole bytes, or one channel of 1, 2 or 4 bits. No reader makes others.
    - **The timing test stopped before the compression.** It writes the image as a document does now.
  - **What the reviewer left to judge stands,** by these rulings:
    - **A pixel with an alpha of 1 or 2 keeps its colour,** also where that is dark. IM-13 is about fully transparent pixels. Cost if wrong: a file whose encoder rounds such colours badly keeps a trace of the line.
    - **Beyond about 80 pixels any visible colour will do,** as IM-13 says, and a scaled image's hidden pixel has the average of colours that are filled in already (DS-03). Cost if wrong: none known.
    - **The colours that a PNG hides are no longer in the PDF,** as 0.14.0 decided for the other formats. Cost if wrong: a program that takes the image out and drops its mask sees other colours there.
    - **The XML docs of `Image` don't mention the rule,** and didn't for the other formats. Cost if wrong: a caller who wonders finds it in the spec only.
    - **The PNG fuzz target has no limit on pixels.** Its files stay under 4,096 bytes. Cost if wrong: one red fuzz run, and then the limit that the other formats have.

- **Task 4, the renders** (`e595e40`): the first CI build, on `1fb7255`, failed as expected. Six tests failed, one for each document with approved renders that hold a transparent PNG, and exactly the plan's 50 pages differ: 20 of the invoice, 20 of the e-invoice, four of the image sampler, and two each of the navigation, paragraph and downsampling samplers. Every difference lies in a transparent picture's box, such as the logo's on the invoice, and the fringe is gone there. The maintainer allowed the push of the approved pages on 2026-12-31. The 50 pages are the build's own, from its `generated-pdfs` artifact.

- **The suite,** after the minors and with the approved pages: the same counts, 6,939 of 6,941 passed and the same 2 skipped. The changed files have the hashes above, and the others keep theirs. The three classes that the minors touch pass, 85 of 85, and the solution builds with no warning.

- **CI** on pull request [#273](https://github.com/Maviray/pdf/pull/273):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [52865281278](https://github.com/Maviray/pdf/actions/runs/52865281278) | `1fb7255`, with the minors | Build failed as expected: 6,961 of 6,967, with the 50 pages above. None skipped, and the allocation guard within its ceilings: invoice 1,246,744 bytes, report 142,151,920, table 328,836,984, catalogue 617,962,136. The files in its `generated-pdfs` artifact have the hashes of the local ones, 20 of 20 and 22 of 22 |
  | [52865281245](https://github.com/Maviray/pdf/actions/runs/52865281245) | `1fb7255` | Fuzz, stopped by the next push |

  The runs of the later commits are in the [release index](../README.md).
