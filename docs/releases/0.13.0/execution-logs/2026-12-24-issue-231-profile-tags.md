# #231 P4.5 Profiles' tags: execution log

Issue [#231](https://github.com/Maviray/pdf/issues/231). Plan: [2026-12-24-issue-231-profile-tags.md](../plans/2026-12-24-issue-231-profile-tags.md).

- **Approval:** the maintainer approved the plan on 2026-12-24 ("yes. proceed").
- **The branch:** `feature/231-profile-tags`, cut from `develop` at `da84696`, the merge of [#230](https://github.com/Maviray/pdf/pull/230).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `da84696`, in Release: 4,648 tests, 4,646 passed and 2 skipped on Windows, `FontCatalogTests`' `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The plan expected 4,674, the count of #230's CI, which runs on Linux; as the plan says, the count Task 1 finds is the one later tasks compare with. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs.

## 2026-12-24

- **Task 1, the test builder's profiles** (`86f20f2`):
  - **Red:** the build failed, because there is no `TestProfileBuilder.Tags`, no `ShareData` and no `TestProfiles.RenameTag`.
  - **What was built:** the builder's one tag is `A2B0`, 20 bytes at 144, which hold `mft2` and zeros, so it still builds 164 bytes. `Tags` replaces the tag table, its entries from 132 and each tag's 20 bytes of data after them, in the same order; `ShareData` gives one entry another's offset and size, and a signature missing from the table is an `ArgumentException`. `TagCount`, `Tag`, `Length` and `Size` apply after both. `RenameTag` returns a copy of a real profile with one entry's signature changed, and a tag the table doesn't name exactly once is an `ArgumentException`.
  - **Green:** `TestProfileBuilderTests`, 5 of 5, and `TestProfilesTests`, 6 of 6. The builder's users pass unchanged: `IccProfileTests`, 19 of 19, `DamagedJpegTests`, 9 of 9, `DamagedPngTests`, 9 of 9, `PngProfileTests`, 26 of 26, and `FuzzTargetsTests`, 28 of 28.
  - **The fuzz seeds:** `TheSeedsAreTheBuildersFiles` failed with "jpeg/seed-rgb-with-profile isn't its builder's file." Written again with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, `FuzzCorpusTests` passes, 32 of 32, and no other corpus file changed. Each seed's profile is 164 bytes, with the one tag `A2B0` of type `mft2`. `jpeg/seed-rgb-with-profile` stays 346 bytes, and `png/seed-grey-with-profile` grows from 182 bytes to 184, as its profile is compressed.
  - **The suite:** 4,654 in Release, 4,652 passed and 2 skipped: the baseline's and 6 new tests. The gate files and the files with object streams keep their hashes. The solution builds with no warning.

- **Task 2, a profile needs the tags that draw its colours** (`2d1f494`):
  - **Red:** of `IccProfileTests`' 22 new tests, the 13 that expect a profile ignored failed, as it was kept; the 9 that expect it kept, or IC-02's reason, passed. `AProfileWithoutItsTagsIsReported` failed with no diagnostic, `AnImageWhoseProfileLacksATagIsWrittenAsWithout` with the profile written, and `ACmykJpegWhoseProfileHasNoA2B0IsRefused`, for both conformances, with no exception.
  - **What was built:** `IccProfile.Check` reads the tag table once more after IC-02's checks, and keeps the first entry of `A2B0`, `kTRC`, `rXYZ`, `gXYZ`, `bXYZ`, `rTRC`, `gTRC` and `bTRC`. A tag's type is its first 4 bytes, read only when its size is at least 4. `A2B0`, when there is one, decides: of type `mft1`, `mft2` or `mAB ` it keeps the profile, and otherwise ignores it. Without it, a CMYK profile is ignored, and a grey or RGB one needs its tags, each of its type, the first that fails named in the reason. `IccProfile`'s and `DiagnosticKind.ColorProfileIgnored`'s summaries, and the fuzzing guide's contract, say so.
  - **Green:** `IccProfileTests`, 41 of 41, `ColorProfileDiagnosticTests`, 6 of 6, `ImageProfileTests`, 17 of 17, and `ConformanceTests`, 62 of 62; and `JpegProfileTests`, 15 of 15, `PngProfileTests`, 26 of 26, `DamagedJpegTests`, 9 of 9, `DamagedPngTests`, 9 of 9, `ColourSamplerTests`, 4 of 4, `FuzzTargetsTests`, 28 of 28, and `FuzzCorpusTests`, 32 of 32. The solution builds with no warning.
  - **The mutants,** each restored from a copy and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | `A2B0` of any type is accepted | `AnA2B0OfAnotherTypeIsNamed`, for each space, `AnA2B0DecidesBesideTheCurves` and `TypesAreMatchedExactly` |
    | Whole curves keep a grey or RGB profile before `A2B0` is read | `AnA2B0DecidesBesideTheCurves`, and five tests whose tags are of another type, as the mutant reads no types |
    | A tag's type is read without the size check | `ATagTooShortForItsTypeIsIgnored`, with `ArgumentOutOfRangeException` for the tag of size 0 at 164 |
    | The last entry of a signature counts | `TheFirstEntryOfATagCounts` |
    | RGB's list leaves out `rTRC` | `AMissingTagIsNamed` |
  - **Rulings:**
    - **The check is a second pass over the tag table,** after IC-02's, keeping each of the eight signatures' first entry. The plan's ruling 1 has it read the table once, and folding it into IC-02's loop would mix the two checks. Cost if wrong: one more pass over a table of at most 1.4 million entries.
    - **Three more rows than the plan names:** `AnA2B0OfFourBytesIsEnough` runs for grey, RGB and CMYK, and `ATagTooShortForItsTypeIsIgnored` adds sizes 1 and 2 at 144 to the plan's 0 at 164 and 3 at 144, as the Review Focus names 1 to 3 bytes. Cost if wrong: none.
  - **The suite:** 4,680 in Release, 4,678 passed and 2 skipped: Task 1's and 26 new tests. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).

- **Task 3, the records:** this log, and the release index, whose spec row says the spec merged in #230, and which gains a row for #231 and a section for the release notes. The spec's status says it is approved.

- **The final review,** by one fresh reviewer on the whole branch, `da84696..b819dec`. It read the diff against the spec's IC-06 and RG-01 and the plan's rulings, the two readers that call `IccProfile.Check` and the fuzz targets' second check, and traced adversarial tag tables through the new check:
  - **a count that runs past the end** is refused by IC-02 first;
  - **an offset near 2^31 or 2^32** can't pass IC-02's check, made in 64 bits, so the cast to `int` can't truncate;
  - **a tag of fewer than 4 bytes** is never read, and one of 4 or more ends inside the profile;
  - **a tag that points into the header or the table** reads 4 bytes there, compared as a type.

  Nothing that passes IC-02 can throw, so IM-09 holds. It ran nothing: the counts, hashes and mutants are this log's. Its verdict: ready to merge.
  - **Critical:** none.
  - **Important:** none.
  - **Rulings on what the reviewer set aside:**
    - **`A2B1` and `A2B2` aren't read,** though LittleCMS refuses a wrong `A2B1` at relative colorimetric, the intent PDF gives an image by default: IC-06 names `A2B0`, and ruling 3 says so. Cost if wrong: a profile with a whole `A2B0` and a broken `A2B1` is embedded, and a viewer may fail to draw it in its colours.
    - **Nothing past a tag's type is read,** so an `A2B0` of 4 bytes, or of the wrong number of channels, keeps the profile, as IC-06 has it. Cost if wrong: such a profile is embedded, as in 0.12.0.
    - **A grey or RGB profile with a Lab connection space keeps its curves and matrix,** though ICC.1 ties them to XYZ: IC-02 accepts Lab, and IC-06's table doesn't pair the tags with a connection space. Cost if wrong: as above.
    - **`para` and `mAB ` are accepted in a profile of version 2,** where ICC.1 defines them for version 4 only: IC-06 lists the types for both versions, and colour engines read them in either. Cost if wrong: as above.
    - **A profile with whole curves and a broken `A2B0` is ignored,** though a reader of the matrix alone could draw it: ruling 3, from LittleCMS 2.19. Cost if wrong: its image is drawn in its device colours.
    - **A tag may point into the header or the tag table,** as IC-02 allows; its 4 bytes lie within the profile and are compared as a type. Cost if wrong: none.
    - **The suite runs 26 more tests on Linux than on Windows:** a property of the suite, not of this branch. Cost if wrong: none.
    - **CI** runs on the pull request, as Task 3's Step 4 says.
    - **A printer profile needs no `B2A0`:** PDF reads an image's profile from its device colours to the connection space only. Cost if wrong: none.
  - **Minors, for the maintainer:**
    1. **The fuzz corpus reaches the curves through one PNG seed only:** the builder's profiles carry `A2B0` alone, so the seeds and damage files made with it reach only that branch. Only `png/seed-palette-with-display-p3`, whose profile is compressed, reaches `kTRC` and the matrix, and no fuzz-target test has a profile that IC-06 alone ignores.
    2. **The slots of `ColourTagNames` are numbered by hand** in `ColourTagsProblem`, in the range for grey and RGB and in the test for the matrix, so reordering the array would break them silently.
    3. **The index names this pull request #236 before it exists,** and the ruling to check the number before the push is in the executor's ledger, not in this log.
    4. **`TestProfileBuilder.ShareData` names `signature`** as the parameter when `with` is the one missing, and `IccProfileTests`' `Rgb` helper throws `ArgumentOutOfRangeException` for a tag that isn't in its list.
    5. **A type of four spaces is shown as `''`,** and a quote in a type isn't escaped, by the `Signature` helper that IC-02's reasons use too.

- **CI** on pull request [#236](https://github.com/Maviray/pdf/pull/236). It changes `src/Maviray.Pdf/Imaging` and the fuzz corpus, so Fuzz runs with Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51582849831](https://github.com/Maviray/pdf/actions/runs/51582849831) | `10aa3c8` | Build passed, restoring veraPDF and Mustang from the cache: 4,706 of 4,706, none skipped, so `ANamedPipeDoesntHoldUpTheSearch` and `LinksToFilesAreRead` ran and passed; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,030,376, table 328,513,632, catalogue 617,933,448. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51582849803](https://github.com/Maviray/pdf/actions/runs/51582849803) | `10aa3c8` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 12:15 to 13:15 UTC, with no finding |
  | [51593371087](https://github.com/Maviray/pdf/actions/runs/51593371087) | `1b71ac7` | Build passed, on the CI record: 4,706 of 4,706, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,086,944, table 328,826,792, catalogue 617,923,776. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51593371146](https://github.com/Maviray/pdf/actions/runs/51593371146) | `1b71ac7` | On the CI record. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 13:19 to 14:20 UTC, with no finding |

- **The review's minors, fixed** at the maintainer's request ("yes after i merge, lets fix the minors in a follow up", on 2026-12-24), after [#236](https://github.com/Maviray/pdf/pull/236) merged as `295f35a`, on `feature/231-review-minors`, cut from that merge. The baseline is #236's: the tree of `295f35a` is that of `1b71ac7`, which differs from the tree Task 3's suite ran on, `b819dec`'s, only in this log, and there the suite gave 4,680 in Release, 2 skipped.
  - **The fuzz corpus and the targets** (minor 1, `bb7e848`). Two JPEG seeds carry profiles without `A2B0` that draw their colours with their curves. `jpeg/seed-rgb-with-matrix-profile`, 542 bytes, is "rgb with profile"'s JPEG with an RGB profile of 324 bytes: `rXYZ`, `gXYZ` and `bXYZ` of type `XYZ `, `rTRC` and `gTRC` of type `curv`, and `bTRC` of type `para`. `jpeg/seed-grey-with-curve-profile`, 410 bytes, is "grey baseline" with a grey profile of 164 bytes, whose one tag is `kTRC` of type `curv`. A JPEG holds its profile uncompressed, so the fuzzer changes these tag tables byte by byte, as it can't in the compressed `iCCP` chunk of `png/seed-palette-with-display-p3`. IC-06 keeps both profiles, as `TheCurvesAreEnough` keeps the same tags.
    - **Red:** `TheSeedsAreTheBuildersFiles` failed with "jpeg/seed-rgb-with-matrix-profile is missing." Written with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, the two files are the only change to the corpus.
    - **`TheImageTargetsAcceptAProfileWithoutItsTags`** runs the JPEG target with an RGB profile that has none of the tags that draw its colours, and the PNG target with a grey profile whose `kTRC` holds 0 bytes at the profile's end, 164. It passed before and after, as the code already ignores both profiles. The mutant that reads a tag's type without the size check failed it alone of `FuzzTargetsTests`' 29, with an `ArgumentOutOfRangeException` escaping the PNG target. The file was restored from a copy, and touched.
    - **Green:** `FuzzCorpusTests`, 34 of 34, with the two seeds replayed against the contract, and `FuzzTargetsTests`, 29 of 29.
  - **The tags found by name** (minor 2, `c89b424`). `GreyTags` and `RgbTags` list the tags that draw grey and RGB colours without `A2B0`, each in the order its absence is named, with whether it is a column of the matrix. `ColourTagsProblem` finds each one's entry, and `A2B0`'s, by its name, so the order of `ColourTagNames` no longer matters.
    - **Before:** with `kTRC` moved to the end of `ColourTagNames`, 16 of `IccProfileTests`' 42 failed.
    - **After:** `IccProfileTests`, 42 of 42, and 42 of 42 again with `ColourTagNames` in reverse: RGB's tags, then grey's, then `A2B0`. Each mutant was restored from a copy, and the file touched.
  - **Naming this pull request #236** (minor 3), a ruling made in Task 3 and recorded here: the index named #236 before the pull request existed, as the newest issue or pull request was #235. It was #235 again before the push, and the pull request was #236. Cost if wrong: an amend of the index's row before the push, as nothing had been pushed.
  - **The helpers' exceptions** (minor 4, `4326542`). `TestProfileBuilder.ShareData` names the parameter whose tag the table lacks, `signature` or `with`, and `IccProfileTests`' `Rgb` helper throws an `ArgumentException` that names the tag when asked to take out one it lacks.
    - **Red:** `ShareDataNamesTheParameterWhoseTagIsMissing` failed, expecting `with` and given `signature`, and `TheRgbHelperRefusesToTakeOutATagItLacks` failed with an `ArgumentOutOfRangeException`.
    - **Green:** `TestProfileBuilderTests`, 6 of 6, and `IccProfileTests`, 43 of 43.
  - **Signatures in hex** (minor 5, `e24df01`). A signature of spaces alone, or with a quote, is shown as its four bytes in hex, as one that isn't printable ASCII is, in IC-06's reasons and IC-02's.
    - **Red:** `ATypeOfSpacesOrWithAQuoteIsShownInHex` expected "of type 0x20202020" for a type of four spaces, and was given "of type ''".
    - **Green:** `IccProfileTests`, 42 of 42, `JpegProfileTests`, 15 of 15, `PngProfileTests`, 26 of 26, `ColorProfileDiagnosticTests`, 6 of 6, and `ImageProfileTests`, 17 of 17. The mutant without the quote check failed it alone of `IccProfileTests`' 42. The file was restored from a copy, and touched.
    - **Ruling:** hex, not an escaped quote or a run of spaces in quotes, as the helper already shows a signature that isn't text in hex; IC-02's reasons for a class or connection space of spaces change the same way. Cost if wrong: such a signature reads as hex, which still matches the profile's bytes.
  - **The suite:** 4,686 in Release, 4,684 passed and the same 2 skipped on Windows: the baseline's 4,680 and 6 new test cases, of which 2 are the new seeds' replays. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).

- **CI** on pull request [#237](https://github.com/Maviray/pdf/pull/237). It changes `src/Maviray.Pdf/Imaging` and the fuzz corpus, so Fuzz runs with Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51739595166](https://github.com/Maviray/pdf/actions/runs/51739595166) | `f10d7ff` | Build passed, restoring veraPDF and Mustang from the cache: 4,712 of 4,712, none skipped, #236's 4,706 and the 6 new test cases; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,072,736, table 328,830,296, catalogue 617,948,880. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51739595122](https://github.com/Maviray/pdf/actions/runs/51739595122) | `f10d7ff` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 06:27 to 07:28 UTC on 2026-12-25, with no finding |
  | [51747680657](https://github.com/Maviray/pdf/actions/runs/51747680657) | `f3e0ab8` | Build passed, on the CI record: 4,712 of 4,712, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,031,848, table 328,832,480, catalogue 617,932,616. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51747680687](https://github.com/Maviray/pdf/actions/runs/51747680687) | `f3e0ab8` | On the CI record. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 07:29 to 08:30 UTC on 2026-12-25, with no finding |
