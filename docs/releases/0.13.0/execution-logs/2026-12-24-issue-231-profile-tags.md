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
