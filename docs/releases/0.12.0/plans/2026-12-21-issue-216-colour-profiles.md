# P4.2 Colour profiles from images: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the ICC profile a JPEG or PNG carries reaches the PDF as an `ICCBased` colour space, once for each distinct profile; a profile that can't be used is ignored with a `ColorProfileIgnored` diagnostic, and its image is written as in 0.11.0; PDF/A accepts a CMYK JPEG with a usable profile (NA-01's diagnostic, IC-01 to IC-05).

**Architecture:**
- **`IccProfile`** checks a profile's bytes against IC-02 and the limit, and holds a usable one with its digest and number of components.
- **The readers** find the profile as they walk the file: `JpegImage` joins the `ICC_PROFILE` segments, `PngImage` inflates the first `iCCP` chunk. `RasterImage` carries the usable profile, or why it was ignored.
- **`ImageResources`** writes each distinct profile once, before the first image that uses it, and the image names it in its `/ColorSpace`.
- **`ConformanceRules`** accepts a CMYK JPEG that has a profile, and **`ImageElement`** reports an ignored profile, at the image's first draw, through `DiagnosticSink`.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, veraPDF and poppler, as the suite already runs them; SharpFuzz and libFuzzer, through the existing harness.

**Spec:** [P4 object streams, colour profiles and CMYK](../specs/2026-12-21-p4-object-streams-colour-design.md):
- NA-01's diagnostic, IC-01 to IC-05;
- RG-01, and RG-02's items on the damage tests and the fuzz seeds;
- the work item's row, the test profiles under Work items, and the risks of a CMYK profile the repository may hold and of large profiles.

Work item [#216](https://github.com/Maviray/pdf/issues/216). Branch `feature/216-colour-profiles`, cut from `develop` at `42cf9a2`, the merge of #215's minors in [#220](https://github.com/Maviray/pdf/pull/220). Worktree `scratchpad/w216`.

## Global Constraints

- **Nothing changes for an image without a profile** (RG-01): every file is written as on `42cf9a2`, byte for byte, and runs the same passes. No image in the repository carries a profile: a scan of all 181 JPEGs and PNGs on `42cf9a2` found no `ICC_PROFILE` segment and no `iCCP` chunk. So:
  - the fourteen gate files keep the hashes in `scratchpad/p0110/expected.txt`;
  - the sixteen files with object streams keep theirs in `scratchpad/p215/expected-os.txt`;
  - the allocation guard keeps its ceilings.
- **The parsers' contract** (IM-09): an image is accepted, or refused with `InvalidDataException` or `NotSupportedException`. A profile is never the reason an image is refused, and reading one is bounded.
- **Every other refusal keeps its message.** Only the CMYK JPEG's in PDF/A changes (ruling 7).
- **`PublicApi.txt`** gains exactly one line, `  ColorProfileIgnored = 4`, under `enum Maviray.Pdf.DiagnosticKind : int`.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - clean-room: ICC.1:2004-10 (ISO 15076-1), 7.2 (the header) and 7.3 (the tag table), and its Annex B.4 (`ICC_PROFILE` in JPEG); PNG 3rd edition, 11.3.2.4 (`iCCP`); ISO 32000-1, 8.6.5.5 (`ICCBased`). Other readers are run only as outside checks;
  - a test's added lines stay ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`.

  A message with the multiplication sign, U+00D7, is written in a test as its C# escape, put in by a script, since the editor turns a typed escape into the character.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w216` and `LOGDIR` to `scratchpad/p216`. A class is picked with `--filter-class <full name>`. `scratchpad/p216/gate14.sh` and `os16.sh`, made from `p215m`'s with the worktree `w216`, compare the gate files.
- **The baseline** on `42cf9a2`, in Release, is expected to be #220's local run: 4,413 tests, 4,411 passed and 2 skipped on Windows (`FontCatalogTests.LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`). Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **Each task ends with one commit,** `#216 <summary>`. The records are the last commit.
- **Mutants** are restored from a saved copy, and the file touched, before the next.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **The test profiles,** from the [Compact ICC Profiles](https://github.com/saucecontrol/Compact-ICC-Profiles) project, commit `bdd84663061bc4ae95ca70decff54f581e27f702`, under CC0 1.0. They go into `tests/Maviray.Pdf.Tests/Imaging/Profiles/`, with the project's `license` file beside them as `LICENSE`, unchanged:

   | File | Bytes | Version | Class | Space | SHA-256 |
   | --- | --- | --- | --- | --- | --- |
   | `DisplayP3-v2-micro.icc` | 456 | 2.1 | `mntr` | `RGB ` | `cdb9ed06df5cc3be0c24f097407a490daee8ffce764fa8ff1dd66c8b5a591eb7` |
   | `DisplayP3-v4.icc` | 480 | 4.2 | `mntr` | `RGB ` | `cb51de38e482ee974c0c76b9689e16aad04bad16e226fed2f30c842d15ff3a3d` |
   | `sGrey-v4.icc` | 360 | 4.2 | `mntr` | `GRAY` | `00c0f94e09127520a17dc0e1d9264b5702081d96dbdb1549ee88e3631ce42a9d` |
   | `CGATS001Compat-v2-micro.icc` | 8,464 | 2.1 | `scnr` | `CMYK` | `73e1ba37d2bad5bab2a964f40a9eed96209666efc067c3322626214bbef234a0` |

   The CMYK profile is a press profile: it characterises the CGATS TR 001 press condition (US web offset, SWOP). It holds only `A2B0`, a perceptual table, which a reader uses for every intent, so poppler and Pillow apply the same table in P4.4's gate. Since one was found, no profile is made for the tests (the spec's risk).
2. **`IccProfile`,** in `src/Maviray.Pdf/Imaging/IccProfile.cs`: `internal const int MaxLength = 16_777_216`; `ReadOnlyMemory<byte> Bytes`, `string Digest` (the bytes' SHA-256, in lowercase hex) and `int Components` (1, 3 or 4); and `static IccProfile? Check(byte[] bytes, int components, out string? problem)`. It returns the profile, or null with the first problem in this order, each an exact reason:

   | Check | Reason |
   | --- | --- |
   | at most `MaxLength` bytes | `the profile is larger than 16 MiB` |
   | at least 132 bytes | `the profile is damaged: it is shorter than 132 bytes` |
   | the size at byte 0 is the length | `the profile is damaged: its header gives a size of {s} bytes, and it holds {n}` |
   | `acsp` at byte 36 | `the profile is damaged: it has no 'acsp' signature` |
   | major version, byte 8, 2 or 4 | `the profile is of version {v}, and PDF reads 2 and 4` |
   | class, byte 12, `scnr`, `mntr`, `prtr` or `spac` | `the profile is of class {sig}, and an image's must be scnr, mntr, prtr or spac` |
   | connection space, byte 20, `XYZ ` or `Lab ` | `the profile's connection space is {sig}, not XYZ or Lab` |
   | colour space, byte 16, the image's | `the profile is for {space} colours, and the image's are {space}` |
   | the tag table's count and entries within the profile | `the profile is damaged: its tag table runs past its end` |
   | each tag's offset and size within the profile | `the profile is damaged: its tag {sig} runs past its end` |

   - `{s}` and `{n}` are written with `N0` in the invariant culture.
   - `{sig}` is four bytes: in single quotes, trailing spaces trimmed, when each is printable ASCII (0x20 to 0x7E), such as `'link'` or `'Lab'`; otherwise `0x` and eight uppercase hex digits.
   - `{space}` is `grey`, `RGB` or `CMYK` for `GRAY`, `RGB ` and `CMYK`, and `{sig}` for any other. The image's is `grey`, `RGB` or `CMYK` for 1, 3 or 4 components.
   - Offsets, sizes and counts are added as `long`, so none wraps.
3. **`RasterImage`** gains `IccProfile? Profile`, `string? IgnoredProfileReason` (null when the file has no profile, or its profile is used), and `abstract string Format` (`JPEG` or `PNG`). `Write` becomes `Write(PdfFileWriter file, PdfReference reference, PdfReference? profile)`. `IsCmyk`'s summary says PDF/A refuses it unless it has a usable profile (IC-04).
4. **A JPEG's profile** (IC-01). Each `APP2` whose payload starts with `ICC_PROFILE` and a zero byte is a chunk; it is still left out of `Data`. At `EOI`, if there is any chunk, the profile is used only when every chunk has at least 14 bytes, every count is the same and at least 1, there are count chunks, and their sequence numbers are 1 to count, each once. Otherwise the reason is `its ICC_PROFILE segments don't make one whole profile`. The chunks' bytes, after the 14, are joined in sequence order, then go through `IccProfile.Check` with the frame's components. A JPEG's profile can't pass the limit (255 chunks of 65,519 bytes are 16,707,345), but the check is `IccProfile`'s, shared.
5. **A PNG's profile** (IC-01). Only the first `iCCP` chunk can give one, and the first reason found stays:
   - a later `iCCP` chunk: `it has a second iCCP chunk`, and the first's profile, if usable, is still used;
   - the first after `PLTE` or `IDAT`: `its iCCP chunk comes after PLTE or IDAT`;
   - a wrong CRC: `its iCCP chunk has a wrong CRC`;
   - no zero byte after a name of 1 to 79 bytes, a compression method other than 0, a zlib header that `PngRows.HasZlibHeader` refuses, or zlib data that throws `InvalidDataException` as it inflates: `its iCCP chunk is damaged`.

   `PngRows.CheckZlibHeader`'s test becomes `internal static bool HasZlibHeader(ReadOnlySpan<byte> zlib)`, which it calls. Inflating reads at most `MaxLength + 1` bytes into a buffer that doubles from 64 KiB, so a profile past the limit stops one byte past it, and `IccProfile.Check` gives its reason. `Finish` checks the bytes with 1 component for colour types 0 and 4, and 3 for 2, 3 and 6.
6. **Writing** (IC-03). `ImageResources.Use` reserves the image's object as now, then, for an image with a profile, `UseProfile(IccProfile)`: the first time a digest is seen, it reserves an object and writes `<</N n /Alternate /DeviceGray>>`, `/DeviceRGB` or `/DeviceCMYK`, with the profile's bytes, compressed at the document's level; after that it gives the same reference. Then the image is written. A JPEG's `/ColorSpace` is `[/ICCBased r]`, with its `/Decode` and `/DecodeParms` as now. A PNG's is `[/ICCBased r]` for colour types 0, 2, 4 and 6, and `[/Indexed [/ICCBased r] n <...>]` for 3; its soft mask stays `/DeviceGray`. No `/Intent`. Shadows don't change.
7. **PDF/A** (IC-04). `ConformanceRules` refuses a CMYK image only when `Profile` is null, with: `{PDF/A-2b or PDF/A-3b} doesn't allow the CMYK JPEG of {w} U+00D7 {h} pixels: it has no usable colour profile, and PDF/A needs its colours to match the document's sRGB profile or a profile of their own. Convert the image to RGB, give it a colour profile, or leave the conformance unset.`
8. **The diagnostic** (IC-05). `DiagnosticKind.ColorProfileIgnored`, the enum's fifth member, so 4. `DiagnosticSink.ColorProfileIgnored(RasterImage image, string path, int page)` reports once for each `image.Digest`, with `The {Format} of {PixelWidth} U+00D7 {PixelHeight} pixels has a colour profile that is ignored: {IgnoredProfileReason}.` `ImageElement.Draw` calls it in the render pass, where it draws the image, when the image has a reason.
9. **The test helpers,** in `tests/Maviray.Pdf.Tests/Imaging/`:
   - `TestProfiles`: `DisplayP3V2`, `DisplayP3V4`, `Grey` and `Cmyk`, each a `byte[]` read from the source tree, as `TestImages` reads its files;
   - `TestProfileBuilder(string space)`: a 164-byte profile, version 2.1, class `mntr`, connection space `XYZ `, with one tag `wtpt` at 144 of 20 bytes, and setters `Version(byte)`, `Class(string)`, `Connection(string)`, `Signature(string)`, `Size(uint)`, `TagCount(uint)`, `Tag(string, uint offset, uint size)` and `Length(int)`, and `Build()`;
   - `ProfiledImages`: `Jpeg(byte[] jpeg, byte[] profile, int chunkSize = 65_519, int[]? order = null)` puts `APP2` chunks right after `SOI`, written in `order` when given; `IccpData(byte[] profile, string name = "ICC profile", byte method = 0)` gives an `iCCP` chunk's data, its zlib data at `SmallestSize`; `Png(byte[] png, byte[] profile)` puts that chunk right after `IHDR`.

   They make the test images with profiles from the repository's images and the builders, in memory, so this work item adds no image file but the fuzz seeds.
10. **The fuzz targets** `jpeg` and `png`, after an accepted read, check that a kept profile is at most `MaxLength` bytes and passes `IccProfile.Check` again with its components, and throw `InvalidOperationException` otherwise. A reader that keeps a profile it didn't check is a finding.
11. **The records:** the index gains a row for #216; the 0.12.0 index's #215 row and the #215 log take #220's merge and its CI record, from `scratchpad/p220-ci-record.md`.

## Review Focus

1. **A PNG whose first `iCCP` is out of place and a second is in place:** neither is used, and the reason is the first's (Task 3: `AnIccpChunkAfterAMisplacedOneIsNotUsed`).
2. **`ICC_PROFILE` segments on both sides of the frame header:** they are joined, wherever they are before `EOI` (Task 2: `ChunksOnBothSidesOfTheFrameAreJoined`).
3. **A tag whose offset and size wrap past 32 bits:** it runs past the end, not into the profile (Task 1: `ATagThatRunsPastTheEndIsIgnored`, with `0xFFFFFFF0` and 32).
4. **Two files with one profile, drawn on different pages:** one profile stream (Task 4: `ImagesThatShareAProfileShareItsStream`).
5. **Profiles with object streams on:** the profile streams stay at the top level, and qpdf passes the file (Task 4: `ProfilesStayAtTheTopLevelWithObjectStreams`).

---

### Task 1: Checking a profile, and the test profiles

**Files:**
- Create:
  - `src/Maviray.Pdf/Imaging/IccProfile.cs`;
  - in `tests/Maviray.Pdf.Tests/Imaging/`: `IccProfileTests.cs`, `TestProfiles.cs`, `TestProfilesTests.cs`, `TestProfileBuilder.cs`, and `Profiles/` with the four profiles and `LICENSE` (ruling 1).

**Interfaces:**
- Produces: `IccProfile` (ruling 2); `TestProfiles` and `TestProfileBuilder` (ruling 9).

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate14.sh` and `os16.sh`. Expected: 4,411 of 4,413 pass, two skipped, fourteen of fourteen gate files and sixteen of sixteen files with object streams match. The count is ledgered.

- [ ] **Step 1: the failing tests.**
  - **`TestProfilesTests.EachProfileIsTheOneThePlanNames`:** each file's length and SHA-256 are ruling 1's.
  - **`IccProfileTests`,** each with the exact reason of ruling 2:

    | Test | It checks |
    | --- | --- |
    | `EachTestProfileIsKept` | A theory over the four test profiles and the library's `sRGB.icc`, with 3, 3, 1, 4 and 3 components: kept, with `Components`, the same bytes, and their SHA-256 as `Digest` |
    | `TheBuiltProfileIsKept` | `TestProfileBuilder` for `GRAY`, `RGB ` and `CMYK`, with 1, 3 and 4: kept. Its tag ends at its last byte |
    | `TheLimitIs16MiB` | A built profile of 16,777,216 bytes is kept; of 16,777,217, `the profile is larger than 16 MiB` |
    | `AShortProfileIsIgnored` | 131 bytes |
    | `AWrongSizeIsIgnored` | `Size(200)`: `... gives a size of 200 bytes, and it holds 164` |
    | `AMissingSignatureIsIgnored` | `Signature("abcd")` |
    | `OtherVersionsAreIgnored` | Versions 1, 3 and 5; versions 2 and 4 are kept |
    | `OtherClassesAreIgnored` | `abst`, `link` and `nmcl`; each of the four allowed is kept |
    | `OtherConnectionSpacesAreIgnored` | `RGB `: `... connection space is 'RGB', not XYZ or Lab`; `Lab ` is kept |
    | `AProfileForAnotherColourSpaceIsIgnored` | `GRAY` for 3, `CMYK` for 1, `RGB ` for 4, and `Lab ` for 3: `the profile is for 'Lab' colours, and the image's are RGB` |
    | `ATagTableThatRunsPastTheEndIsIgnored` | `TagCount(2)`, and `TagCount(0xFFFFFFFF)` |
    | `ATagThatRunsPastTheEndIsIgnored` | `Tag("wtpt", 150, 20)`, and `Tag("wtpt", 0xFFFFFFF0, 32)` |
    | `ASignatureThatIsntTextIsShownInHex` | Class bytes `00 01 02 03`: `the profile is of class 0x00010203, ...` |

- [ ] **Step 2: run** both classes. Expected: the build fails, because there is no `IccProfile`.
- [ ] **Step 3: build** ruling 2, and copy the profiles and `LICENSE` from the download in `scratchpad/icc-dl`, checked against ruling 1's hashes. `IccProfile`'s summary names IC-02, and that tags aren't interpreted.
- [ ] **Step 4: run** both classes. Expected: all pass. Then `dotnet build -c Release` of the solution. Expected: no warning.
- [ ] **Step 5: show the tests catch faults:**
  - Version 5 is accepted. Expected: `OtherVersionsAreIgnored` fails.
  - The limit check is `>=`. Expected: `TheLimitIs16MiB` fails.
  - A tag's end is added as `uint`. Expected: `ATagThatRunsPastTheEndIsIgnored` fails.
- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, `gate14.sh` and `os16.sh`. Expected: the baseline's count plus the new tests pass, and every file matches.
- [ ] **Step 7: commit** `#216 check a colour profile's header and tag table`.

### Task 2: A JPEG's profile

**Files:**
- Modify: `src/Maviray.Pdf/Imaging/RasterImage.cs`, `JpegImage.cs` and `PngImage.cs` (the constructor's new arguments, null for now).
- Create: `tests/Maviray.Pdf.Tests/Imaging/ProfiledImages.cs` (`Jpeg`) and `JpegProfileTests.cs`.

**Interfaces:**
- Consumes: `IccProfile` (Task 1).
- Produces: `RasterImage.Profile`, `IgnoredProfileReason` and `Format` (ruling 3); `ProfiledImages.Jpeg`.

- [ ] **Step 1: the failing tests,** in `JpegProfileTests`, on `TestJpegBuilder`'s JPEGs, each checking that `Data` is the same as the file without its `APP2` segments:

  | Test | It checks |
  | --- | --- |
  | `AProfileInOneSegmentIsKept` | Display P3 v4 in one chunk: `Profile.Bytes` are the profile's; no reason; `Format` is `JPEG` |
  | `ChunksAreJoinedInSequenceOrder` | The CMYK profile in chunks of 3,000 bytes, written 3, 1, 2: the profile's bytes |
  | `ChunksOnBothSidesOfTheFrameAreJoined` | Chunk 1 before `SOF0`, chunk 2 after it |
  | `IncompleteChunksAreIgnored` | A theory: chunk 2 of 3 missing; chunk 2 twice; counts 3 and 4; count 0; a segment of 13 bytes. Each: no profile, ruling 4's reason |
  | `AnApp2OfAnotherKindIsNoProfile` | `APP2` with `FPXR\0`: no profile and no reason |
  | `TheProfileMustBeTheImagesColourSpace` | Grey, RGB and CMYK frames with the grey, Display P3 and CMYK profiles: kept; the grey frame with Display P3: `the profile is for RGB colours, and the image's are grey` |
  | `ADamagedProfileIsIgnoredAndTheImageReads` | Display P3 v2 with byte 36 changed: `the profile is damaged: it has no 'acsp' signature` |
  | `AJpegWithoutAProfileHasNone` | No profile and no reason |

- [ ] **Step 2: run** the class. Expected: the build fails, because `RasterImage` has no `Profile`.
- [ ] **Step 3: build** rulings 3 and 4 in the reader. Run the class, `JpegImageTests` and `RasterImageTests`. Expected: all pass.
- [ ] **Step 4: show the tests catch faults:**
  - Chunks are joined in file order. Expected: `ChunksAreJoinedInSequenceOrder` fails.
  - A repeated sequence number is allowed. Expected: `IncompleteChunksAreIgnored` fails for it.
  - `APP2` segments are copied into `Data`. Expected: `AProfileInOneSegmentIsKept` fails.
- [ ] **Step 5: the suite and the gates,** as Task 1's step 6.
- [ ] **Step 6: commit** `#216 read a JPEG's colour profile`.

### Task 3: A PNG's profile

**Files:**
- Modify: `src/Maviray.Pdf/Imaging/PngImage.cs` and `PngRows.cs`; `tests/Maviray.Pdf.Tests/Imaging/ProfiledImages.cs` (`IccpData`, `Png`).
- Create: `tests/Maviray.Pdf.Tests/Imaging/PngProfileTests.cs`.

**Interfaces:**
- Consumes: `IccProfile` (Task 1); `RasterImage.Profile` and `IgnoredProfileReason` (Task 2).
- Produces: `PngRows.HasZlibHeader`; `ProfiledImages.IccpData` and `Png`.

- [ ] **Step 1: the failing tests,** in `PngProfileTests`, on `TestPngBuilder`'s PNGs, each checking that `ImageData` is the same as the file without its `iCCP` chunks:

  | Test | It checks |
  | --- | --- |
  | `AnIccpChunkBeforeTheImageDataIsKept` | A theory over colour types 0, 2, 3, 4 and 6, with the grey profile for 0 and 4 and Display P3 v2 for the others: `Profile.Bytes` are the profile's; `Format` is `PNG` |
  | `AnIccpChunkAfterPlteIsIgnored` | A palette PNG with the chunk after `PLTE`: ruling 5's reason |
  | `AnIccpChunkAfterTheImageDataIsIgnored` | The chunk between `IDAT` and `IEND`: the same reason |
  | `AnIccpChunkAfterAMisplacedOneIsNotUsed` | One after `PLTE`, then a valid one after it: no profile, the misplaced one's reason |
  | `AnIccpChunkWithAWrongCrcIsIgnored` | Not refused: no profile, `its iCCP chunk has a wrong CRC` |
  | `ASecondIccpChunkIsIgnored` | A valid one, then another: the first's profile, and `it has a second iCCP chunk` |
  | `ADamagedIccpChunkIsIgnored` | A theory: a name of 0 bytes; of 80; no zero byte; method 1; zlib data `78 9C FF FF`; a header with a preset dictionary, `78 BB`. Each: `its iCCP chunk is damaged` |
  | `AProfileThatInflatesPastTheLimitIsIgnoredWithoutInflatingIt` | 268,435,456 zero bytes as the zlib data: `the profile is larger than 16 MiB`, and reading allocates under 64 MiB, measured as `RowsTheDataCantHoldAreRefusedBeforeTheyAreAllocated` measures |
  | `AProfileOfTheLimitIsKept` | A built profile of 16,777,216 bytes: kept |
  | `TheProfileMustBeTheImagesColourSpace` | Display P3 on a grey PNG: `the profile is for RGB colours, and the image's are grey` |
  | `APngWithoutAProfileHasNone` | No profile and no reason |

- [ ] **Step 2: run** the class. Expected: every test but `APngWithoutAProfileHasNone` fails: no profile is read.
- [ ] **Step 3: build** ruling 5. Run the class, `PngImageTests` and `PngTimingTests`. Expected: all pass.
- [ ] **Step 4: show the tests catch faults:**
  - A misplaced chunk is used. Expected: `AnIccpChunkAfterPlteIsIgnored` fails.
  - Inflating has no limit. Expected: `AProfileThatInflatesPastTheLimitIsIgnoredWithoutInflatingIt` fails on its allocation.
  - A second chunk replaces the first. Expected: `ASecondIccpChunkIsIgnored` fails.
- [ ] **Step 5: the suite and the gates,** as Task 1's step 6.
- [ ] **Step 6: commit** `#216 read a PNG's colour profile`.

### Task 4: Profiles in the PDF

**Files:**
- Modify: `src/Maviray.Pdf/Writer/ImageResources.cs`; `src/Maviray.Pdf/Imaging/RasterImage.cs`, `JpegImage.cs` and `PngImage.cs` (`Write`); `tests/Maviray.Pdf.Tests/Writer/ImageResourcesTests.cs`.
- Create: `tests/Maviray.Pdf.Tests/Fluent/ImageProfileTests.cs`.

**Interfaces:**
- Consumes: `RasterImage.Profile` (Tasks 2 and 3).
- Produces: `ImageResources.UseProfile(IccProfile)` and `RasterImage.Write(PdfFileWriter, PdfReference, PdfReference?)` (ruling 6).

- [ ] **Step 1: the failing tests.**
  - **`ImageResourcesTests.AProfileIsWrittenWithTheFirstImageThatUsesIt`:** two JPEGs with one profile and one without, through `Use`: closing works at once, and the file holds three images and one profile, the profile's offset before its first image's.
  - **`ImageProfileTests`,** deterministic documents with `NoCompression` unless the row says otherwise, read back with `PdfFileStructure`:

    | Test | It checks |
    | --- | --- |
    | `AJpegsProfileIsItsColourSpace` | Grey, RGB and CMYK frames with their profiles: `/ColorSpace [/ICCBased n 0 R]`, and object n is `<</N c /Alternate /DeviceX /Length l>>` whose data is the profile |
    | `ACmykJpegKeepsItsDecodeAndAnRgbJpegItsColorTransform` | `/Decode [1 0 1 0 1 0 1 0]`, and `/DecodeParms <</ColorTransform 0>>` for a JPEG that holds RGB, beside `/ICCBased` |
    | `APngsProfileIsItsColourSpace` | Colour types 0, 2, 4 and 6: `[/ICCBased n 0 R]`; for 4 and 6, the `/SMask` image's `/ColorSpace` is `/DeviceGray`, and the page's group keeps `/CS /DeviceRGB` |
    | `APalettePngIndexesItsProfile` | `[/Indexed [/ICCBased n 0 R] 3 <...>]`, with the palette's bytes |
    | `NoIntentIsWritten` | No `/Intent` in the file |
    | `ImagesThatShareAProfileShareItsStream` | Two JPEGs with one profile on two pages, and a PNG with another: two profile streams, the JPEGs naming one |
    | `AProfileIsCompressedAtTheDocumentsLevel` | With the default compression: `/Filter /FlateDecode`, inflating to the profile |
    | `AnImageWhoseProfileIsIgnoredIsWrittenAsWithout` | A JPEG and a PNG, each with a damaged profile: the same bytes as the document of the file without it |
    | `PopplerFindsTheProfiles` | `Poppler.ListImages` gives `icc` for a JPEG and an RGB PNG with profiles, and `index` for the palette PNG; `Qpdf.Check` passes |
    | `ProfilesStayAtTheTopLevelWithObjectStreams` | With `ObjectStreams()`: `Qpdf.Check` passes, and `Qpdf.CrossReference` lists each profile as uncompressed |

- [ ] **Step 2: run** both classes. Expected: the build fails, because `ImageResources` has no `UseProfile`.
- [ ] **Step 3: build** ruling 6. `ImageResources`' summary says profiles are told apart by their digests too.
- [ ] **Step 4: run** both classes, `ImageTests` and `ImageSamplerTests`. Expected: all pass.
- [ ] **Step 5: show the tests catch faults:**
  - Profiles are keyed by the image's digest. Expected: `ImagesThatShareAProfileShareItsStream` fails.
  - A palette's base stays `/DeviceRGB`. Expected: `APalettePngIndexesItsProfile` fails.
  - A CMYK JPEG with a profile drops its `/Decode`. Expected: `ACmykJpegKeepsItsDecodeAndAnRgbJpegItsColorTransform` fails.
- [ ] **Step 6: the suite and the gates,** as Task 1's step 6.
- [ ] **Step 7: commit** `#216 write each colour profile once, as its images' colour space`.

### Task 5: PDF/A and the diagnostic

**Files:**
- Modify:
  - `src/Maviray.Pdf/Fluent/ConformanceRules.cs`, `DiagnosticKind.cs` and `ContainerExtensions.cs` (both `Image` overloads' summaries);
  - `src/Maviray.Pdf/Layout/DiagnosticSink.cs`, `src/Maviray.Pdf/Elements/ImageElement.cs` and `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fluent/ConformanceTests.cs`.
- Create: `tests/Maviray.Pdf.Tests/Fluent/ColorProfileDiagnosticTests.cs`.

**Interfaces:**
- Consumes: `RasterImage.Profile`, `IgnoredProfileReason` and `Format` (Tasks 2 and 3); the writing (Task 4).
- Produces: `DiagnosticKind.ColorProfileIgnored` and `DiagnosticSink.ColorProfileIgnored` (ruling 8).

- [ ] **Step 1: the failing tests.**
  - **`ConformanceTests`:**
    - its CMYK refusal test takes ruling 7's message;
    - `ACmykJpegWithoutAUsableProfileIsRefused`: a theory over both conformances, with an ignored profile (Display P3 on the CMYK frame): ruling 7's message, nothing written;
    - `ACmykJpegWithAProfileIsAccepted`: `cmyk-adobe.jpg` with the CMYK profile, in both conformances: `VeraPdf.Check` passes, with `2b` or `3b`;
    - `ImagesWithProfilesPassVeraPdf`: in PDF/A-2b, `grey.jpg` with the grey profile, `rgb.jpg` with Display P3 v2, and a palette PNG and an RGB PNG with alpha with Display P3 v4: `VeraPdf.Check` passes.

    A veraPDF failure here is a finding against IC-03 or IC-04, brought to the maintainer before anything else changes.
  - **`ColorProfileDiagnosticTests`,** with a handler set by `OnDiagnostic`:

    | Test | It checks |
    | --- | --- |
    | `AnIgnoredProfileIsReportedOnceAtItsFirstDraw` | Three pages: none on page 1, and the JPEG with a damaged profile twice on page 2 and once on page 3: one diagnostic, `ColorProfileIgnored`, page 2, the image's element path, and ruling 8's message with the image's reason |
    | `EachFileIsReported` | Two different files, each with an ignored profile: two diagnostics, each naming its format and size |
    | `AKeptProfileIsntReported` | A JPEG with Display P3 and a JPEG without a profile: none |
    | `ARefusedCmykJpegIsntReported` | PDF/A-2b and the CMYK frame with an ignored profile: refused, and no diagnostic |
    | `TheKindIsFour` | `(int)DiagnosticKind.ColorProfileIgnored` is 4 |

  `PublicApiTests` fails until the listing has its one line.
- [ ] **Step 2: run** the three classes. Expected: the build fails, because there is no `ColorProfileIgnored`.
- [ ] **Step 3: build** rulings 7 and 8. `ColorProfileIgnored`'s XML doc: "A JPEG's or PNG's colour profile that can't be used: its pieces are incomplete, it is damaged or larger than 16 MiB, or its version, class or colour space doesn't suit the image. The image is drawn in its device colours, as if it had none. Reported once for each image file, the first time it is drawn." Both `Image` summaries gain: "A colour profile the file carries goes into the PDF with it, once however many images carry it; one that can't be used is left out, with a <see cref="DiagnosticKind.ColorProfileIgnored"/> diagnostic." The listing is written with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, then checked to differ by that line.
- [ ] **Step 4: run** the three classes. Expected: all pass. Then the solution's Release build. Expected: no warning.
- [ ] **Step 5: show the tests catch faults:**
  - The refusal ignores `Profile`. Expected: `ACmykJpegWithAProfileIsAccepted` fails.
  - The sink doesn't keep the digests it reported. Expected: `AnIgnoredProfileIsReportedOnceAtItsFirstDraw` fails.
- [ ] **Step 6: the suite and the gates,** as Task 1's step 6.
- [ ] **Step 7: commit** `#216 accept a CMYK JPEG with a profile in PDF/A, and report an ignored profile`.

### Task 6: Damage and fuzzing

**Files:**
- Create: in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/`, `jpeg/seed-rgb-with-profile`, `jpeg/seed-cmyk-with-press-profile.jpg`, `png/seed-grey-with-profile` and `png/seed-palette-with-display-p3`, written by the seed writer.
- Modify:
  - `tests/Maviray.Pdf.Tests/Imaging/DamagedJpegTests.cs` and `DamagedPngTests.cs`;
  - `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs` (ruling 10);
  - `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs` and `FuzzCorpusTests.cs`;
  - `docs/qa/guides/fuzzing.md`: the image contract gains "A profile is never the reason an image is refused: one that can't be used is ignored, and a kept one must pass IC-02.", the seeds list gains its four, and the status is the day of the work.

- [ ] **Step 1: the failing tests.**
  - **The damage tests** gain a kind each, in their theories and their seeds: `rgb with profile`, a 16 x 8 RGB JPEG with an RGB profile from `TestProfileBuilder` in two chunks, and `grey with profile`, the grey PNG with a `GRAY` one. Each class gains **`EveryChangeInsideTheProfileChangesOnlyItsUse`:** every byte of the profile's chunks or chunk data set to `0x00`, `0x7F`, `0x80` and `0xFF`, with the PNG's CRCs put right: the file reads, its `Data` or `ImageData` is the valid file's, a profile it doesn't keep has a reason, and its document writes.
  - **`FuzzTargetsTests.TheImageTargetsAcceptADamagedProfile`:** each target accepts its damage kind with byte 40 of the profile changed.
  - **`FuzzCorpusTests.Seeds()`** gains the four: the two damage kinds, `cmyk-adobe.jpg` with the CMYK profile in chunks of 4,096 bytes, and a 4 x 4 palette PNG with Display P3 v4.
- [ ] **Step 2: run** the four classes. Expected: `TheSeedsAreTheBuildersFiles` finds the seeds missing; the rest pass, as the readers already keep the contract.
- [ ] **Step 3: build** ruling 10, write the seeds with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, and update the guide.
- [ ] **Step 4: run** the four classes. Expected: all pass, the replay of the four seeds among them.
- [ ] **Step 5: show the tests catch faults:** the JPEG reader keeps its joined chunks without `IccProfile.Check`. Expected: `TheImageTargetsAcceptADamagedProfile` fails on ruling 10's check.
- [ ] **Step 6: the suite and the gates,** as Task 1's step 6.
- [ ] **Step 7: commit** `#216 damage and fuzz images with colour profiles`.

### Task 7: The records

**Files:**
- Create: `docs/releases/0.12.0/execution-logs/<date>-issue-216-colour-profiles.md`, dated the day the work is done.
- Modify: `docs/releases/0.12.0/README.md` and `docs/releases/0.12.0/execution-logs/2026-12-21-issue-215-object-streams.md`.

- [ ] **Step 1: the log,** in #215's log's form: each task's red and green runs; the mutants; each ruling made while building; the test profiles' sources and hashes; the suite's count and the gate comparison.
- [ ] **Step 2: the records of #215.** Its log's #220 CI table gains the row in `scratchpad/p220-ci-record.md`, after 50856744278's. The index's #215 row says "The review's minors merged, 2026-12-21, in [#220](https://github.com/Maviray/pdf/pull/220) as `42cf9a2`." where it says they are in review.
- [ ] **Step 3: the index.** A row for [#216](https://github.com/Maviray/pdf/issues/216), "P4.2 Colour profiles", says "In review", with links to this plan and its log. The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 4: the full suite once more,** and the gates. Expected: all pass. Then commit `#216 record colour profiles`, with this plan.
- [ ] **Step 5: CI.** The pull request changes `src/Maviray.Pdf/Imaging/**`, the fuzz harness and its corpus, so Fuzz runs beside Build. Expected: Build passes, and the fourteen gate files and the sixteen with object streams in its `generated-pdfs` artifact keep their hashes, which `p216/ciread.sh`, made from `p215/ciread.sh`, compares; Fuzz passes, each target an hour, with no finding.
