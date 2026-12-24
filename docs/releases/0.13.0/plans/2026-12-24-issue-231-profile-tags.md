# P4.5 Profiles' tags: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a colour profile is used only when its tag table has the tags that draw its colours, each of a type ICC.1 allows for it; one without them is ignored, with a `ColorProfileIgnored` diagnostic that names the tag, and its image is written as in 0.11.0 (IC-06).

**Architecture:**
- **`IccProfile.Check`** gains IC-06's check after every check of IC-02. Both readers, `JpegImage` and `PngImage`, already go through it, so the diagnostic (IC-05), PDF/A's refusal of a CMYK JPEG without a usable profile (IC-04) and the fuzz targets' second check follow without a change of their own.
- **The test builder's profile** gets the one tag IC-06 accepts for every colour space, `A2B0`, so a profile it builds is kept, as it is today, and each setter still damages exactly what it names. Two fuzz seeds built from it are written again.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, veraPDF and poppler, as the suite already runs them; Pillow's LittleCMS 2.19 as an outside check only.

**Spec:** [P4 image downsampling](../specs/2026-12-24-p4-image-downsampling-design.md):
- IC-06, which replaces "Its tags aren't interpreted" in IC-02 of the [P4 object streams, colour profiles and CMYK spec](../../0.12.0/specs/2026-12-21-p4-object-streams-colour-design.md); IC-02 to IC-05 of that spec still hold;
- RG-01;
- P4.5's row under Work items, and the risk "Profiles that IC-06 now ignores".

Work item [#231](https://github.com/Maviray/pdf/issues/231). Branch `feature/231-profile-tags`, cut from `develop` at `da84696`, the merge of the spec in [#230](https://github.com/Maviray/pdf/pull/230). Worktree `scratchpad/w231`.

## Global Constraints

- **Nothing changes for a profile that has its tags** (RG-01). Every profile in the repository has them: the five test profiles and the writer's `sRGB.icc`, checked with `scratchpad/p231/tags.py` on `da84696`:

  | Profile | Space | Tags that draw its colours |
  | --- | --- | --- |
  | `DisplayP3-v2-micro.icc` | `RGB ` | `rXYZ`, `gXYZ`, `bXYZ` of `XYZ `; `rTRC`, `gTRC`, `bTRC` of `curv`, sharing one offset |
  | `DisplayP3-v4.icc` | `RGB ` | the same, with `para` curves |
  | `sGrey-v4.icc` | `GRAY` | `kTRC` of `para` (and `TestProfiles.LinearGrey`, its edit, keeps `para`) |
  | `CGATS001Compat-v2-micro.icc` | `CMYK` | `A2B0` of `mft2` |
  | `src/Maviray.Pdf/Writer/sRGB.icc` | `RGB ` | the matrix of `XYZ ` and three `curv` curves, sharing one offset |

  So:
  - the sixteen gate files keep the hashes in `scratchpad/p0120/expected.txt`;
  - the eighteen files with object streams keep theirs in `scratchpad/p0120/expected-os.txt`;
  - the allocation guard keeps its ceilings: no benchmark scenario draws an image with a profile.

- **The parsers' contract** (IM-09): a profile is never the reason an image is refused, and the new check reads nothing outside the profile.
- **Every message stays,** except the reasons IC-06 adds (ruling 2).
- **`PublicApi.txt` doesn't change.**
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - clean-room: ICC.1:2004-10 (ISO 15076-1), 7.3 (the tag table), 9 (the tags) and 10 (the tag types). Other readers are run only as outside checks;
  - a test's added lines stay ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`. A message with the multiplication sign, U+00D7, is written in a test as its C# escape, put in by a script, since the editor turns a typed escape into the character.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w231` and `LOGDIR` to `scratchpad/p231`. `scratchpad/p231/cls.sh <log> <Namespace.Class>...` runs classes. `scratchpad/p231/gate16.sh` and `os18.sh` compare the gate files.
- **The baseline** on `da84696`, in Release, is expected to be 4,674 tests, 4,672 passed and 2 skipped on Windows (`FontCatalogTests.LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`), as #230's CI ran 4,674. Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **Each task ends with one commit,** `#231 <summary>`. The records are the last commit.
- **Mutants** are restored from a saved copy, and the file touched, before the next.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **Where the check runs:** in `IccProfile.Check`, after every check of IC-02, so a damaged profile keeps the reason it has today, and every tag's offset and size are known to lie within the profile. The check reads the tag table once and keeps the first entry of each of the eight signatures it needs: `A2B0`, `kTRC`, `rXYZ`, `gXYZ`, `bXYZ`, `rTRC`, `gTRC` and `bTRC`.
2. **The rule, and the reasons.** A tag's type is the 4 bytes at its offset, when its size is at least 4.

   | The tag table | The profile | Reason |
   | --- | --- | --- |
   | `A2B0`, of type `mft1`, `mft2` or `mAB ` | kept, in any colour space | |
   | `A2B0`, of another type | ignored | `the profile's 'A2B0' tag is of type {type}, not 'mft1', 'mft2' or 'mAB'` |
   | `A2B0`, of fewer than 4 bytes | ignored | `the profile's 'A2B0' tag is too short to hold its type` |
   | no `A2B0`, in `CMYK` | ignored | `the profile has no 'A2B0' tag to draw its colours` |
   | no `A2B0`, in `GRAY`: `kTRC`; in `RGB `: `rXYZ`, `gXYZ`, `bXYZ`, `rTRC`, `gTRC`, `bTRC`, each of its type | kept | |
   | the first of those, in that order, missing | ignored | `the profile has no '{tag}' tag, and no 'A2B0' tag, to draw its colours` |
   | the first of those of another type | ignored | `the profile's '{tag}' tag is of type {type}, not {allowed}, and it has no 'A2B0' tag` |
   | the first of those of fewer than 4 bytes | ignored | `the profile's '{tag}' tag is too short to hold its type, and it has no 'A2B0' tag` |

   - `{type}` is written as IC-02's signatures are: in single quotes with trailing spaces trimmed when its four bytes are printable ASCII, such as `'curv'` or `'XYZ'`; otherwise `0x` and eight uppercase hex digits.
   - `{allowed}` is `'XYZ'` for the three `XYZ` tags, and `'curv' or 'para'` for the curves.
   - Types are matched byte for byte: `CURV`, or `mAB` and a zero byte, is another type.
   - The diagnostic's message is IC-05's, unchanged, with the reason after its colon.
3. **`A2B0`, when the table has one, alone decides,** for grey and RGB too: one of an allowed type keeps the profile whatever its curves, and one of another type, or too short, ignores it whatever its curves. *Why:* a colour engine draws with `A2B0` when a profile has one. Pillow's LittleCMS 2.19 refuses to build a transform from Display P3 version 2 given an `A2B0` of type `curv`, beside its whole matrix and curves (`scratchpad/p231/lcms.py`), so that profile can't draw its colours. IC-06 names `A2B0` only, so `A2B1` and `A2B2` aren't read, though LittleCMS refuses a wrong `A2B1` at relative colorimetric too.
4. **A signature the table names twice:** its first entry counts. ICC.1 7.3.1 gives each signature one entry, and the first is the one a reader finds first.
5. **A tag of fewer than 4 bytes** has no type, so nothing is read past its size. IC-02's checks let a tag of size 0 sit at the profile's last byte, and reading 4 bytes there would run past the end.
6. **The test builder.** `TestProfileBuilder` (in `tests/Maviray.Pdf.Tests/Imaging/`) keeps its setters and its 164 bytes:
   - **Its default tag** becomes `A2B0` of type `mft2`, 20 bytes at 144, which hold `mft2` and zeros: IC-06 reads nothing past the type. Every number the existing tests use, 164, 131, 168 and 150, stays true, and every profile it builds is kept, as it is on `da84696`.
   - **`Tags(params (string Signature, string Type)[] tags)`** replaces the tag table with the tags given, in order: its count is theirs, the entries follow at 132, and each tag's data is 20 bytes, its type and zeros, laid out after the table in the same order. The profile is 132 bytes and 32 for each tag, unless `Length` says otherwise.
   - **`ShareData(string signature, string with)`** gives `signature`'s entry the offset and size of `with`'s. Its own 20 bytes stay, unused. Either signature missing from the table is an `ArgumentException`.
   - `TagCount`, `Tag` (the first entry), `Length` and `Size` keep their meaning, applied after `Tags` and `ShareData`.
   - The summary says it builds a profile whose one tag, `A2B0`, IC-06 accepts in every colour space.
7. **`TestProfiles.RenameTag(byte[] profile, string tag, string to)`** returns a copy of a real profile with the signature of `tag`'s entry changed to `to`, so a test can take a tag out of a real profile. `tag` not in the table once is an `ArgumentException`.
8. **The fuzz seeds.** `jpeg/seed-rgb-with-profile` and `png/seed-grey-with-profile` are the damage tests' files, with the builder's profile, so they are written again with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, and their profiles are kept, as on `da84696`. No other corpus file changes.
9. **The docs.**
   - `IccProfile`'s summary replaces "Its tags aren't interpreted: the PDF reader does that." with: "It must also have the tags that draw its colours, each of a type ICC.1 allows for it (IC-06): `A2B0`, which decides when it is there, or else `kTRC` for grey and the matrix and curves for RGB. Only a tag's type is read."
   - `DiagnosticKind.ColorProfileIgnored`'s summary: "...or its version, class or colour space doesn't suit the image, or it lacks the tags that draw its colours."
   - The [fuzzing guide](../../../qa/guides/fuzzing.md)'s contract: a kept profile must pass the checks of IC-02 in the P4 spec and of IC-06 in the [P4 image downsampling spec](../specs/2026-12-24-p4-image-downsampling-design.md). Its status is the day of the work.
10. **The records.**
    - The index's spec row becomes `scratchpad/p230-ci-record.md`'s: "Approved, 2026-12-24, in [#230](https://github.com/Maviray/pdf/pull/230), merged as `da84696`. Its CI run [51514371345](https://github.com/Maviray/pdf/actions/runs/51514371345) passed, and the run on its CI record, [51515503025](https://github.com/Maviray/pdf/actions/runs/51515503025), on `ee8fca3`, passed too. Design: [P4 image downsampling](specs/2026-12-24-p4-image-downsampling-design.md)".
    - The spec's status becomes "approved, 2026-12-24, in [#230](https://github.com/Maviray/pdf/pull/230); no decision amended since."
    - The index gains a row for #231 only. The other four rows come with their own pull requests, as 0.12.0's did, though the record's note says all five.
    - The index gains a "For the release notes" section, before Layout: "**A colour profile without the tags that draw its colours is ignored.** 0.12.0 embedded it; now the image is drawn in its device colours, with a `ColorProfileIgnored` diagnostic that names the tag, and PDF/A refuses a CMYK JPEG whose profile has no `A2B0` ([#231](https://github.com/Maviray/pdf/issues/231))."

## Review Focus

1. **A tag of size 0 at the profile's last byte,** or of 1 to 3 bytes: ignored with its reason, and nothing is read past the profile (Task 2: `ATagTooShortForItsTypeIsIgnored`).
2. **A table that names a tag twice:** the first entry counts, in either order of a good and a bad entry (Task 2: `TheFirstEntryOfATagCounts`).
3. **A type that differs only in case or in its padding,** `CURV`, or `mAB` and a zero byte: of another type (Task 2: `TypesAreMatchedExactly`).
4. **A type that isn't printable ASCII:** shown in hex, and nothing throws (Task 2: `ATypeThatIsntTextIsShownInHex`).
5. **A real profile without one of its tags, in a document:** the image is written as without a profile, byte for byte, and reported once (Task 2: `AnImageWhoseProfileLacksATagIsWrittenAsWithout` and `AProfileWithoutItsTagsIsReported`).

---

### Task 1: The test builder's profiles

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/TestProfileBuilderTests.cs`.
- Modify: `tests/Maviray.Pdf.Tests/Imaging/TestProfileBuilder.cs`, `TestProfiles.cs` and `TestProfilesTests.cs`; `tests/Maviray.Pdf.Tests/Fuzz/Corpus/jpeg/seed-rgb-with-profile` and `png/seed-grey-with-profile`.

**Interfaces:**
- Produces: `TestProfileBuilder.Tags` and `ShareData` (ruling 6); `TestProfiles.RenameTag` (ruling 7).

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate16.sh` and `os18.sh`. Expected: 4,672 of 4,674 pass, two skipped; sixteen of sixteen gate files and eighteen of eighteen files with object streams match. The count is ledgered.
- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `TestProfileBuilderTests.TheDefaultTagIsAnA2B0` | For `GRAY`, `RGB ` and `CMYK`: 164 bytes; the size at 0 is 164; the count at 128 is 1; the entry at 132 is `A2B0`, 144, 20; bytes 144 to 147 are `mft2`, and 148 to 163 zeros |
  | `TestProfileBuilderTests.TagsAreLaidOutInTheirOrder` | `Tags(("rXYZ", "XYZ "), ("rTRC", "curv"), ("kTRC", "para"))`: 228 bytes; count 3; entries `rXYZ` 168 20, `rTRC` 188 20, `kTRC` 208 20; each type at its offset |
  | `TestProfileBuilderTests.ShareDataTakesTheOthersOffsetAndSize` | `Tags(("rTRC", "curv"), ("gTRC", "para")).ShareData("gTRC", "rTRC")`: 196 bytes; the second entry is `gTRC` 156 20; `ShareData("bTRC", "rTRC")` throws `ArgumentException` |
  | `TestProfilesTests.RenameTagChangesOneSignature` | `RenameTag(DisplayP3V2, "bTRC", "bTRX")` differs from the file only in bytes 228 to 231, which hold `bTRX`; `RenameTag(DisplayP3V2, "A2B0", "A2B1")` throws `ArgumentException` |

- [ ] **Step 2: run** `Imaging.TestProfileBuilderTests` and `Imaging.TestProfilesTests`. Expected: the build fails, because there is no `Tags`, `ShareData` or `RenameTag`.
- [ ] **Step 3: build** rulings 6 and 7.
- [ ] **Step 4: run** both classes, `Imaging.IccProfileTests`, `Imaging.DamagedJpegTests`, `Imaging.DamagedPngTests`, `Imaging.PngProfileTests` and `Fuzz.FuzzTargetsTests`. Expected: all pass.
- [ ] **Step 5: run** `Fuzz.FuzzCorpusTests`. Expected: `TheSeedsAreTheBuildersFiles` fails: `jpeg/seed-rgb-with-profile isn't its builder's file.` Then run it with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, and once more without. Expected: it passes, and `git status` shows only the two seeds of ruling 8 changed among the corpus. `scratchpad/p231/seedprof.py` shows each seed's profile with the one tag `A2B0:mft2`. The seeds' sizes are ledgered.
- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, `gate16.sh` and `os18.sh`. Expected: the baseline's count plus the new tests pass; every file matches. Then the solution's Release build. Expected: no warning.
- [ ] **Step 7: commit** `#231 give the test profiles the tag IC-06 accepts everywhere`.

### Task 2: A profile needs the tags that draw its colours

**Files:**
- Modify: `src/Maviray.Pdf/Imaging/IccProfile.cs` and `src/Maviray.Pdf/Fluent/DiagnosticKind.cs`; `docs/qa/guides/fuzzing.md`.
- Test: `tests/Maviray.Pdf.Tests/Imaging/IccProfileTests.cs`; `tests/Maviray.Pdf.Tests/Fluent/ColorProfileDiagnosticTests.cs`, `ImageProfileTests.cs` and `ConformanceTests.cs`.

**Interfaces:**
- Consumes: `TestProfileBuilder.Tags` and `ShareData`, `TestProfiles.RenameTag` (Task 1).
- Produces: IC-06 in `IccProfile.Check(byte[] bytes, int components, out string? problem)`, whose signature doesn't change.

- [ ] **Step 1: the failing tests.** In `IccProfileTests`, through its `Ignored` helper, each with ruling 2's exact reason. "The curves" below are `rXYZ`, `gXYZ`, `bXYZ` of `XYZ ` and `rTRC`, `gTRC`, `bTRC` of `curv`, with `wtpt` of `XYZ ` first.

  | Test | It checks |
  | --- | --- |
  | `TheCurvesAreEnough` | Kept: `GRAY` with `kTRC` of `curv`, and of `para`; `RGB ` with the curves, with `para` curves, and with `gTRC` alone of `para` |
  | `AnA2B0IsEnough` | Kept: each of `GRAY`, `RGB ` and `CMYK` with `Tags(("A2B0", t))`, for `t` each of `mft1`, `mft2` and `mAB ` |
  | `AnA2B0OfFourBytesIsEnough` | Kept: the default builder with `Tag("A2B0", 144, 4)` |
  | `AMissingTagIsNamed` | `GRAY` with `wtpt` alone: `kTRC`. `RGB ` with the curves less each one in turn: that one. `CMYK` with `wtpt` alone, and with `A2B1` of `mft2`: `the profile has no 'A2B0' tag to draw its colours` |
  | `ATagOfAnotherTypeIsNamed` | `RGB ` with the curves and `rXYZ` of `curv`: `the profile's 'rXYZ' tag is of type 'curv', not 'XYZ', and it has no 'A2B0' tag`. With `bTRC` of `XYZ `: `... 'bTRC' tag is of type 'XYZ', not 'curv' or 'para', ...`. `GRAY` with `kTRC` of `sf32` |
  | `TheFirstTagThatFailsIsNamed` | `RGB ` with `rXYZ` of `curv` and no `bTRC`: `rXYZ`. With no `gXYZ` and `rTRC` of `XYZ `: `gXYZ` |
  | `AnA2B0OfAnotherTypeIsNamed` | Each space with `A2B0` of `curv`, and of `mBA `: `the profile's 'A2B0' tag is of type 'curv', not 'mft1', 'mft2' or 'mAB'` |
  | `AnA2B0DecidesBesideTheCurves` | `RGB ` with the curves and `A2B0` of `curv`: ignored, the `A2B0` reason. `RGB ` with `A2B0` of `mft2`, no `gXYZ` and `rTRC` of `XYZ `: kept. `GRAY` likewise with `kTRC` |
  | `TagsThatShareTheirDataAreKept` | `RGB ` with the curves, `ShareData("gTRC", "rTRC")` and `ShareData("bTRC", "rTRC")`: kept |
  | `ATagSharingDataOfAnotherTypeIsIgnored` | `RGB ` with the curves and `ShareData("gTRC", "rXYZ")`: `the profile's 'gTRC' tag is of type 'XYZ', not 'curv' or 'para', and it has no 'A2B0' tag` |
  | `ATagTooShortForItsTypeIsIgnored` | The default `GRAY` with `Tag("A2B0", 164, 0)`, and with `Tag("A2B0", 144, 3)`: `the profile's 'A2B0' tag is too short to hold its type`. `GRAY` with `Tags(("kTRC", "curv")).Tag("kTRC", 144, 2)`: `the profile's 'kTRC' tag is too short to hold its type, and it has no 'A2B0' tag` |
  | `TheFirstEntryOfATagCounts` | `GRAY` with `kTRC` of `curv`, then `kTRC` of `XYZ `: kept. The other order: the `XYZ` reason |
  | `TypesAreMatchedExactly` | `GRAY` with `kTRC` of `CURV`: `... of type 'CURV', not 'curv' or 'para', ...`. `CMYK` with `A2B0` of `mAB` and a zero byte: `... of type 0x6D414200, not 'mft1', 'mft2' or 'mAB'` |
  | `ATypeThatIsntTextIsShownInHex` | `RGB ` with the curves and `rXYZ` of four zero bytes: `... of type 0x00000000, not 'XYZ', ...` |
  | `TheChecksOfIC02ComeFirst` | `RGB ` with `wtpt` alone and `Signature("abcd")`: the `acsp` reason. With `TagCount(13)`: the tag table's reason |
  | `ARealProfileWithoutATagIsIgnored` | `RenameTag(DisplayP3V2, "bTRC", "bTRX")`: the `bTRC` reason. `RenameTag(Cmyk, "A2B0", "A2B1")`: the `A2B0` reason. `RenameTag(Grey, "kTRC", "kTRX")`: the `kTRC` reason |

  In the documents:

  | Test | It checks |
  | --- | --- |
  | `ColorProfileDiagnosticTests.AProfileWithoutItsTagsIsReported` | A JPEG, `Jpeg(3)` with Display P3 version 2 less `bTRC`, and a grey PNG of 4 by 2 with `new TestProfileBuilder("GRAY").Tags(("wtpt", "XYZ "))`, each drawn twice: two diagnostics, in IC-05's message, whose reasons are `the profile has no 'bTRC' tag, and no 'A2B0' tag, to draw its colours` for the JPEG of 16 by 8 pixels and the same with `kTRC` for the PNG |
  | `ImageProfileTests.AnImageWhoseProfileLacksATagIsWrittenAsWithout` | As `AnImageWhoseProfileIsIgnoredIsWrittenAsWithout`, with Display P3 version 2 less `bTRC`: the document's text is the document's without profiles |
  | `ConformanceTests.ACmykJpegWhoseProfileHasNoA2B0IsRefused` | For PDF/A-2b and PDF/A-3b, the CMYK JPEG of 48 by 32 with `RenameTag(Cmyk, "A2B0", "A2B1")`: `InvalidOperationException`, with the refusal of `ACmykJpegWithoutAUsableProfileIsRefused` whose ignored reason is `the profile has no 'A2B0' tag to draw its colours`; nothing is written |

- [ ] **Step 2: run** the four classes. Expected: every test that expects IC-06 to ignore a profile fails, because the profile is kept, and the tests that expect a profile kept, or IC-02's reason, pass already.
- [ ] **Step 3: build** rulings 1 to 5, and ruling 9's docs.
- [ ] **Step 4: run** the four classes, `Imaging.JpegProfileTests`, `Imaging.PngProfileTests`, `Imaging.DamagedJpegTests`, `Imaging.DamagedPngTests`, `Fluent.ColourSamplerTests`, `Fuzz.FuzzTargetsTests` and `Fuzz.FuzzCorpusTests`. Expected: all pass. Then the solution's Release build. Expected: no warning.
- [ ] **Step 5: show the tests catch faults,** one mutant at a time, each restored before the next:
  - accept any type for `A2B0`: `AnA2B0OfAnotherTypeIsNamed` fails;
  - check the curves before `A2B0`, so whole curves keep a profile whose `A2B0` is wrong: `AnA2B0DecidesBesideTheCurves` fails;
  - read the type without the size check: `ATagTooShortForItsTypeIsIgnored` fails, with `ArgumentOutOfRangeException` for size 0 at 164;
  - keep the last entry of a signature: `TheFirstEntryOfATagCounts` fails;
  - drop `rTRC` from RGB's list: `AMissingTagIsNamed` fails.
- [ ] **Step 6: the suite and the gates.** `t35.sh task2 -c Release`, `gate16.sh` and `os18.sh`. Expected: Task 1's count plus the new tests pass; every file matches.
- [ ] **Step 7: commit** `#231 use a colour profile only when it has the tags that draw its colours`.

### Task 3: The records

**Files:**
- Create: `docs/releases/0.13.0/execution-logs/<date>-issue-231-profile-tags.md`, dated the day the work is done.
- Modify: `docs/releases/0.13.0/README.md` and `docs/releases/0.13.0/specs/2026-12-24-p4-image-downsampling-design.md`.

- [ ] **Step 1: the log,** in the 0.12.0 logs' form: each task's red and green runs; the seeds' sizes; the mutants; each ruling made while building; the suite's count and the gate comparison (RG-01).
- [ ] **Step 2: the index and the spec** (ruling 10). #231's row, "P4.5 Profiles' tags", says "In review", with links to this plan and its log. The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#231 record profiles' tags`, with this plan.
- [ ] **Step 4: CI.** The pull request changes `src/Maviray.Pdf/Imaging` and the fuzz corpus, so Build and Fuzz both run. Expected: Build passes, with the guard within its ceilings, and the sixteen gate files and the eighteen with object streams in its `generated-pdfs` artifact keep their hashes, which `p231/ciread.sh` compares; Fuzz passes for fonts, PNG and JPEG.
