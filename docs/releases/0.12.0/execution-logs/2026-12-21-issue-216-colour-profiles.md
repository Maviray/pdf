# #216 P4.2 Colour profiles: execution log

Issue [#216](https://github.com/Maviray/pdf/issues/216). Plan: [2026-12-21-issue-216-colour-profiles.md](../plans/2026-12-21-issue-216-colour-profiles.md).

- **Approval:** the maintainer approved the plan on 2026-12-21 ("yes").
- **The branch:** `feature/216-colour-profiles`, cut from `develop` at `42cf9a2`, the merge of [#220](https://github.com/Maviray/pdf/pull/220).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `42cf9a2`, in Release: 4,413 tests, 4,411 passed and 2 skipped on Windows, `FontCatalogTests`' `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The fourteen gate files match 0.11.0's hashes, and the sixteen files with object streams match #215's.
- **The test profiles,** from [Compact ICC Profiles](https://github.com/saucecontrol/Compact-ICC-Profiles) at commit `bdd84663061bc4ae95ca70decff54f581e27f702`, under CC0 1.0, with the project's licence beside them as `LICENSE`:

  | File | Bytes | Version | Class | Space | SHA-256 |
  | --- | ---: | --- | --- | --- | --- |
  | `DisplayP3-v2-micro.icc` | 456 | 2.1 | `mntr` | `RGB ` | `cdb9ed06df5cc3be0c24f097407a490daee8ffce764fa8ff1dd66c8b5a591eb7` |
  | `DisplayP3-v4.icc` | 480 | 4.2 | `mntr` | `RGB ` | `cb51de38e482ee974c0c76b9689e16aad04bad16e226fed2f30c842d15ff3a3d` |
  | `sGrey-v4.icc` | 360 | 4.2 | `mntr` | `GRAY` | `00c0f94e09127520a17dc0e1d9264b5702081d96dbdb1549ee88e3631ce42a9d` |
  | `CGATS001Compat-v2-micro.icc` | 8,464 | 2.1 | `scnr` | `CMYK` | `73e1ba37d2bad5bab2a964f40a9eed96209666efc067c3322626214bbef234a0` |
  | `LICENSE` | 6,552 | | | | `469d87b5fa48f8aaf69e25f4fcac3a309c97dbb7d561b917638abdb640e004d9` |

## 2026-12-21

- **Task 1, checking a profile, and the test profiles** (`2a3ebd0`):
  - **Red:** the build failed, because there is no `IccProfile`.
  - **What was built:** `IccProfile.Check(byte[], int, out string?)`, which keeps a profile of at most 16 MiB whose header gives its length, has `acsp`, is of version 2 or 4, of class `scnr`, `mntr`, `prtr` or `spac`, with an XYZ or Lab connection space and the image's colour space, and whose tag table and tags lie within it, sums taken as `long`. Otherwise it gives the first problem, in the plan's words. The test profiles and `TestProfileBuilder`, a 164-byte profile whose every field a setter can change.
  - **Green:** `IccProfileTests`, 19 of 19, and `TestProfilesTests`, 5 of 5. The library's own `sRGB.icc` passes the check too.
  - **The mutants,** each restored from a copy and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | Version 5 is accepted | `OtherVersionsAreIgnored` |
    | The limit is checked with `>=` | `TheLimitIs16MiB` |
    | A tag's end is added as `uint` | `ATagThatRunsPastTheEndIsIgnored` |
  - **Rulings:**
    - **`ATagTableThatRunsPastTheEndIsIgnored` uses a count of 3, not 2:** two entries end at byte 156 of the 164, inside the profile. Three end at 168. Cost if wrong: none.
    - **The licence keeps its LF line endings,** pinned in `.gitattributes`, and `TestProfilesTests` pins its length and SHA-256, as the DejaVu and Noto licences are. The plan copies it unchanged, which `core.autocrlf` would undo. Cost if wrong: one line of `.gitattributes` and one test row.
  - **The suite:** 4,437 in Release, 4,435 passed and 2 skipped. The fourteen gate files keep their hashes, and the sixteen files with object streams theirs.

- **Task 2, a JPEG's profile** (`7f63979`):
  - **Red:** the build failed, because `JpegImage` has no `Profile`, `IgnoredProfileReason` or `Format`.
  - **What was built:** `RasterImage` carries the profile, the reason it was ignored and the format's name. `JpegImage` keeps the range of each `APP2` that starts with `ICC_PROFILE` and a zero byte, on either side of the frame, and leaves it out of `Data`. At `EOI` the chunks make one profile when each has its 14 bytes, every count is the same and at least 1, there are that many, and their sequence numbers are 1 to the count, each once. They are joined in sequence order and checked.
  - **Green:** `JpegProfileTests`, 12 of 12, `JpegImageTests`, 50 of 50, and `RasterImageTests`, 1 of 1.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | The chunks are joined in file order | `ChunksAreJoinedInSequenceOrder` |
    | A repeated sequence number is allowed | `IncompleteChunksAreIgnored` for "chunk 2 twice" |
    | The `APP2` segments are copied into `Data` | 10 of `JpegProfileTests`' 12, `AProfileInOneSegmentIsKept` among them |
  - **The suite:** 4,449 in Release, 4,447 passed and 2 skipped. The gate files and the files with object streams keep their hashes.

- **Task 3, a PNG's profile** (`a42944d`):
  - **Red:** 19 of `PngProfileTests`' 20 failed; `APngWithoutAProfileHasNone` passed.
  - **What was built:** `PngImage` reads the first `iCCP` chunk. One after `PLTE` or `IDAT`, one with a wrong CRC, or one whose name, method or zlib data is damaged gives its reason, and a second `iCCP` gives "it has a second iCCP chunk" while the first one's profile is still used. The profile is inflated into a buffer that doubles from 64 KiB, to one byte past the 16 MiB limit at most. `PngRows.HasZlibHeader` is the zlib header's test, which the image data's check now calls.
  - **Green:** `PngProfileTests`, 20 of 20, `PngImageTests`, 94 of 94, and `PngTimingTests`, 2 of 2. The 256 MiB of zeros in a few hundred kilobytes of zlib data are refused as larger than 16 MiB, under 64 MiB allocated.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | A misplaced chunk is used | `AnIccpChunkAfterPlteIsIgnored`, and 2 more |
    | Inflating has no limit | `AProfileThatInflatesPastTheLimitIsIgnoredWithoutInflatingIt`, on its allocation: 1,342,244,824 bytes |
    | A second chunk replaces the first | `ASecondIccpChunkIsIgnored` |

    The third was first written as `if (false)`, which doesn't compile with warnings as errors; it ran as the line that marks the first chunk seen, removed.
  - **Rulings:**
    - **A PNG's profile is inflated and checked where its `iCCP` chunk is read,** where `IHDR` is known, not in `Finish`. Checked in `Finish`, a second chunk's reason would come before the first chunk's own problem, and hide it. Cost if wrong: only which reason a file with two bad chunks gives.
    - **`IgnoredProfileReason` can sit beside a used profile,** for a second `iCCP` chunk alone, as ruling 5 and `ASecondIccpChunkIsIgnored` have it. The diagnostic then names what was ignored. Cost if wrong: one diagnostic for such files.
  - **The suite:** 4,469 in Release, 4,467 passed and 2 skipped. The gate files and the files with object streams keep their hashes.

- **Task 4, profiles in the PDF** (`aa9e7f9`):
  - **Red:** the build failed, because `ImageResources` has no `UseProfile`.
  - **What was built:** `ImageResources.UseProfile` writes a profile's stream the first time its digest is seen, with `/N` and `/Alternate`, compressed at the document's level, and gives the same object after that. `Use` reserves the image's object, writes its profile the first time it is seen, then writes the image, which names the profile: `[/ICCBased n 0 R]` for a JPEG, with its `/Decode` and `/DecodeParms` as before, and for a PNG, as a palette's base too. A soft mask stays grey.
  - **Green:** `ImageResourcesTests`, 2 of 2, `ImageProfileTests`, 15 of 15, `ImageTests`, 6 of 6, `ImageSamplerTests`, 12 of 12, `JpegXObjectTests`, 4 of 4, and `PngXObjectTests`, 35 of 35. The first run of `PopplerFindsTheProfiles` failed in the tests' own reader of `pdfimages`' listing: it gives a fractional resolution, 0.484, for a 4 x 4 image across the page, which `Poppler.ReadImages` parses as a whole number. The test's PNGs are now 100 x 100.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | Profiles are told apart by their images | `ImagesThatShareAProfileShareItsStream` |
    | A palette's base stays `/DeviceRGB` | `APalettePngIndexesItsProfile` |
    | A CMYK JPEG with a profile drops its `/Decode` | `ACmykJpegKeepsItsDecodeAndAnRgbJpegItsColorTransform` |
  - **Ruling:** `JpegXObjectTests` and `PngXObjectTests` call `Write` themselves, so they pass `null` for the profile. The plan's file list missed them. Cost if wrong: none.
  - **The suite:** the first run failed `CffFontProgramTests.BuildingCopiesTheGlyphsOnce`, whose build allocated 117,584 bytes against a floor of 120,177. No CFF code changed on the branch, its class passed three times alone, and the suite's second run passed: 4,485 in Release, 4,483 passed and 2 skipped. The gate files and the files with object streams keep their hashes. The test subtracts two allocation measurements, so it can fail by chance; it is left for the maintainer.

- **Task 5, PDF/A and the diagnostic** (`4fab826`):
  - **Red:** the build failed, because there is no `DiagnosticKind.ColorProfileIgnored`.
  - **What was built:**
    - PDF/A refuses a CMYK JPEG only when it has no usable profile, with ruling 7's message;
    - `DiagnosticKind.ColorProfileIgnored`, 4, and `DiagnosticSink.ColorProfileIgnored`, once for each image file, which `ImageElement` calls in the render pass where it draws the image;
    - both `Image` calls' docs say a profile goes into the PDF once, and one that can't be used is left out with the diagnostic;
    - the API listing gains `  ColorProfileIgnored = 4`, and nothing else.
  - **Green:** `PublicApiTests`, 4 of 4, `ColorProfileDiagnosticTests`, 5 of 5, `ConformanceTests`, 60 of 60, and `ConformanceVeraPdfTests`, 33 of 33. veraPDF passes `cmyk-adobe.jpg` with the CMYK press profile as PDF/A-2b and as PDF/A-3b, and a page of a grey and an RGB JPEG, a palette PNG and a transparent RGB PNG, each with a profile, as PDF/A-2b.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | The refusal ignores `Profile` | `ACmykJpegWithAProfileIsAccepted`, both cases |
    | The sink doesn't keep the digests it reported | `AnIgnoredProfileIsReportedOnceAtItsFirstDraw` |
  - **Rulings:**
    - **`ACmykJpegWithAProfileIsAccepted` and `ImagesWithProfilesPassVeraPdf` are in `ConformanceVeraPdfTests`,** not `ConformanceTests`, whose summary says it needs no tool. Cost if wrong: the tests' file only.
    - **`ColorProfileIgnored`'s docs add "A PNG's second `iCCP` chunk is reported too, and its first one's profile used."** to the plan's text, whose "drawn in its device colours" isn't true of that case. Cost if wrong: one sentence of docs.
  - **The suite:** 4,495 in Release, 4,493 passed and 2 skipped. The gate files and the files with object streams keep their hashes.

- **Task 6, damage and fuzzing** (`8a8e9af`):
  - **Red:** `FuzzCorpusTests.TheSeedsAreTheBuildersFiles` failed alone, as the plan expected, because the four seeds were missing. The damage tests' new kinds, `rgb with profile` and `grey with profile`, `EveryChangeInsideTheProfileChangesOnlyItsUse` in each class, and `TheImageTargetsAcceptADamagedProfile` passed from the start: the readers already keep the contract, and the mutant below shows that the fuzz targets' check catches a reader that doesn't.
  - **What was built:** the image fuzz targets check a profile they keep again, and throw `InvalidOperationException` when it is over 16 MiB or fails the check. The four seeds, written by the seed test: `jpeg/seed-rgb-with-profile`, 346 bytes, `jpeg/seed-cmyk-with-press-profile.jpg`, 8,989, `png/seed-grey-with-profile`, 182, and `png/seed-palette-with-display-p3`, 424. The fuzzing guide's contract says a profile is never why an image is refused, its seeds list gains them, and its status is 2026-12-21.
  - **Green:** `DamagedJpegTests`, 9 of 9, `DamagedPngTests`, 9 of 9, `FuzzTargetsTests`, 28 of 28, and `FuzzCorpusTests`, 32 of 32, the four seeds' replay among them. The solution and the fuzz harness build with no warning.
  - **The mutant:** the JPEG reader keeps its joined chunks without `IccProfile.Check`. `TheImageTargetsAcceptADamagedProfile` failed: "the image keeps a colour profile of 164 bytes that IccProfile.Check doesn't keep".
  - **Rulings:**
    - **`TheImageTargetsAcceptADamagedProfile` changes the profile's byte 36, its `acsp`, not byte 40.** Byte 40 is the platform, which IC-02 doesn't check, so the profile would stay usable, and the mutant above would pass. Cost if wrong: none.
    - **Each damage class gains `ProfiledFile(byte[])`,** which builds its kind with a given profile, so the fuzz test can damage the profile itself; a PNG's is compressed in the file. Cost if wrong: one helper each.
  - **The suite:** 4,506 in Release, 4,504 passed and 2 skipped. The gate files and the files with object streams keep their hashes.

- **Task 7, the records:** this log; #215's log, whose #220 CI table gains the run on its CI record; and the release index, whose #215 row says the review's minors merged in #220, and which gains a row for #216.

## 2026-12-22

- **The final review,** by one fresh reviewer on the whole branch, `42cf9a2..ef4f747`. It read the diff against the spec's IC-01 to IC-05, NA-01 and RG-01 and the plan's rulings, and ran the branch's eleven new or changed test classes, 128 of 128. The fourteen gate files and the sixteen files with object streams keep their hashes. Its probes, deleted since:
  - **one PDF/A-2b page of eleven images, each with a profile:** PNGs of 16 bits in colour types 0, 2, 4 and 6, a grey PNG with alpha, a palette PNG and a grey PNG with `tRNS`, an interlaced RGB PNG, a grey PNG of 4 bits, `cmyk-adobe.jpg` with the CMYK press profile, and `rgb.jpg` with the library's sRGB profile. veraPDF and qpdf pass it, poppler and PDFium render it without a complaint, `pdfimages` lists all eleven as `icc` or `index`, and no diagnostic is raised;
  - **a first `iCCP` chunk with a wrong CRC, then a good one:** no profile, and the CRC's reason;
  - **a version 4 profile whose minor version byte is `0xF0` or `0xFF`:** veraPDF passes it;
  - **a profile with no tags:** IC-02, veraPDF, qpdf and PDFium pass it; poppler can't build a transform from it, and draws the image in its `/Alternate` space;
  - **one `Document` saved twice:** the ignored profile is reported once in each save, as the other diagnostics are.

  Its verdict: ready to merge.
  - **Critical:** none.
  - **Important:** none.
  - **The plan's Review Focus 1 can't occur as written:** an `iCCP` chunk is out of place when it comes after `PLTE` or `IDAT`, so any chunk after it is out of place too. What `AnIccpChunkAfterAMisplacedOneIsNotUsed` pins is that the first chunk's reason is kept; minor 4 names the case it meant.
  - **Rulings on what the reviewer set aside:**
    - **A profile whose header and tag table are whole, but which lacks the tags a colour engine needs,** is used, as IC-02 doesn't interpret tags. veraPDF passes it, and poppler falls back on `/Alternate`, which draws the image as 0.11.0 did. Whether IC-02 should ask for the tags of the profile's class and space, `A2B0` or the matrix and curves, is a question for the maintainer, for P4.4 or later.
    - **A profile whose header gives a size other than its length is ignored,** as IC-02 says and as libpng does. The image is drawn as in 0.11.0, with the diagnostic.
    - **Profiles of version 4.3 and 4.4 are used in PDF/A,** where ISO 19005-2 names ICC specifications up to version 4.2. IC-02 says 2 or 4, and veraPDF accepts any version below 5.
    - **A CMYK `ICCBased` space's `/Alternate /DeviceCMYK` in PDF/A** is the alternate ISO 32000-1 describes for four components, and veraPDF passes it.
    - **PNG's `cICP` chunk, which outranks `iCCP` in PNG's third edition,** isn't read: colour from PNG's other chunks is outside the spec.
    - **An image profile that is the output intent's sRGB is written twice,** at most about 2.5 KB: IC-03 shares profiles among images.
    - **A document saved twice reports twice:** each save has its own sink, as L-14 has it for every diagnostic.
    - **The diagnostic gives the size in pixels as stored,** before an Exif rotation, as the CMYK refusal's message does.
    - **The JPEG reader keeps every `ICC_PROFILE` segment's range before it checks the count,** with no stop past 255. The ranges take at most about half the file's size, within the fuzz contract.
    - **The renders beside Pillow and LittleCMS, and the viewer check,** are P4.4's gate.
    - **The Fuzz runs** wait on the pull request's CI.
    - **The index names this pull request as #221,** written before it existed, as #215's row named #219.
    - **`CffFontProgramTests.BuildingCopiesTheGlyphsOnce`'s one failure,** in Task 4's first suite run, is outside this branch.
  - **Minors, for the maintainer:**
    1. **`ImageElement` builds its element path on every draw in the render pass,** though it reports only for an image whose profile was ignored. `TextElement` and `KeepTogether` build theirs only when they report. The catalogue's 200 images allocate about 100 to 200 KB more, within the allocation guard's ceiling.
    2. **PDF/A's refusal of a CMYK JPEG that carries a profile doesn't say why the profile can't be used.** The message says it "has no usable colour profile", and by IC-05 a refused image raises no diagnostic. The reason could be added to the message.
    3. **`RasterImage.IgnoredProfileReason`'s doc says it is null "when it has none or it is used",** which Task 3's ruling makes untrue for a PNG's second `iCCP` chunk.
    4. **No test pins that only a PNG's first `iCCP` chunk can give the profile:** a first chunk in place with a wrong CRC, then a good one. The code gives no profile and the CRC's reason, as the reviewer's probe showed.
    5. **`SettingsBuilder.Conformance`'s list of what saving refuses doesn't name a CMYK JPEG.** It didn't before this branch either; the refusal is now of one without a usable profile.

- **CI** on pull request [#221](https://github.com/Maviray/pdf/pull/221). It changes `src/Maviray.Pdf/Imaging`, the fuzz harness and its corpus, so Fuzz runs with Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50924725994](https://github.com/Maviray/pdf/actions/runs/50924725994) | `676f7c5` | Build passed, restoring veraPDF and Mustang from the cache: 4,532 of 4,532, none skipped, so `ANamedPipeDoesntHoldUpTheSearch` and `LinksToFilesAreRead` ran and passed; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,226,288 bytes, report 141,744,032, table 322,326,312, catalogue 618,053,616. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams #215's |
  | [50924725832](https://github.com/Maviray/pdf/actions/runs/50924725832) | `676f7c5` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 23:24 UTC on 2026-12-21 to 00:25 UTC, with no finding |
  | [50935128606](https://github.com/Maviray/pdf/actions/runs/50935128606) | `ff968f3` | Build passed, on the CI record: 4,532 of 4,532, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,226,288 bytes, report 141,839,824, table 322,536,376, catalogue 618,057,640 |
  | [50935128557](https://github.com/Maviray/pdf/actions/runs/50935128557) | `ff968f3` | On the CI record. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 00:27 to 01:28 UTC, with no finding |

- **The review's minors, fixed** at the maintainer's request ("yes", to fixing them in a follow-up pull request once #221 merged), after [#221](https://github.com/Maviray/pdf/pull/221) merged as `8c1feb6`, on `feature/216-review-minors`, cut from that merge. The baseline is #221's: the tree of `8c1feb6` is that of `ff968f3`, which differs from the tree Task 7's suite ran on, `ef4f747`'s, only in this log and the index, and there the suite gave 4,506 in Release, 2 skipped.
  - **The element path** (minor 1, `3506caa`). `ImageElement` builds "Page n > path" only for an image whose profile is ignored, the only kind the sink reports.
    - **Red:** `ADrawWithNoIgnoredProfileAllocatesNothing` draws an image without a profile twice, on a render pass with a sink, and the second draw allocated 56 bytes: the string "Page 1 > Image". Like the other allocation tests, it is skipped in a build without optimization.
    - **Green:** `ImageElementTests`, 11 of 11, and `ColorProfileDiagnosticTests`, 5 of 5, which pin that an ignored profile is still reported, with its path.
    - **Ruling:** an image whose profile is ignored still builds its path at each draw, and the sink keeps the first. Such images are rare, and a flag on the element, as `TextElement` has, wouldn't stop a second element that draws the same file. Cost if wrong: one string for each draw of such an image.
  - **The CMYK refusal's reason** (minor 2, `feedb94`). When PDF/A refuses a CMYK JPEG whose profile is ignored, the message adds "The colour profile it carries is ignored:" and the reason, as the diagnostic gives it, before what to do. A CMYK JPEG with no profile keeps its message, and IC-04's words stay in both.
    - **Red:** `ACmykJpegWithoutAUsableProfileIsRefused` now expects "The colour profile it carries is ignored: the profile is for RGB colours, and the image's are CMYK.", and failed for PDF/A-2b and PDF/A-3b.
    - **Green:** `ConformanceTests`, 60 of 60, with `PdfARefusesACmykJpeg` unchanged, and `ColorProfileDiagnosticTests`, 5 of 5.
    - **Ruling:** the last sentence still says to "give it a colour profile", IC-04's words, where the image carries one that is ignored, as the sentence before it says. Cost if wrong: a reader may take it that a profile is missing; the words can change without changing what is refused.
  - **`IgnoredProfileReason`'s doc** (minor 3, `a5e822d`) says why a profile the file carries is ignored, or null when none is, and that a PNG with a second `iCCP` chunk has both: its first chunk's `Profile`, and the second's reason. `ASecondIccpChunkIsIgnored` already pins that. The library builds with no warning.
  - **A sound `iCCP` chunk after one with a wrong CRC** (minor 4, `37fbd88`). `AnIccpChunkAfterOneWithAWrongCrcIsNotUsed` gives no profile, and the first chunk's reason, "its iCCP chunk has a wrong CRC". It passed before and after, as the code already did so.
    - **The mutant,** a first chunk with a wrong CRC that doesn't count as seen, so that the second gives the profile, failed it alone of `PngProfileTests`' 21. The file was restored from a copy, and touched.
  - **`SettingsBuilder.Conformance`'s list** (minor 5, `f4edf84`) of what saving refuses with an `InvalidOperationException` before anything is written now names a CMYK JPEG without a usable colour profile. The library builds with no warning.
  - **The suite:** 4,508 in Release, 4,506 passed and the same 2 skipped on Windows, with no warnings: the baseline's 4,506 and 2 new tests. The solution builds with no warnings. The fourteen gate files keep 0.11.0's hashes, and the sixteen files with object streams #215's.

- **CI** on pull request [#222](https://github.com/Maviray/pdf/pull/222). It changes `src/Maviray.Pdf/Imaging`, so Fuzz runs with Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51012764301](https://github.com/Maviray/pdf/actions/runs/51012764301) | `03e486d` | Build passed, restoring veraPDF and Mustang from the cache: 4,534 of 4,534, none skipped, #221's 4,532 and the 2 new tests; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,226,288 bytes, report 141,780,032, table 322,449,048, catalogue 617,830,392. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams #215's |
  | [51012764291](https://github.com/Maviray/pdf/actions/runs/51012764291) | `03e486d` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 08:38 to 09:39 UTC on 2026-12-22, with no finding |
  | [51024939610](https://github.com/Maviray/pdf/actions/runs/51024939610) | `0fb4d3c` | Build passed, on the CI record: 4,534 of 4,534, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,226,288 bytes, report 141,746,592, table 322,288,096, catalogue 617,830,616. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams #215's |
  | [51024939520](https://github.com/Maviray/pdf/actions/runs/51024939520) | `0fb4d3c` | On the CI record. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 09:41 to 10:42 UTC, with no finding |
