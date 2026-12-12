# #152 P3.12 The hyphenation patterns package: execution log

Issue [#152](https://github.com/Maviray/pdf/issues/152). Plan: [2026-12-12-issue-152-hyphenation-patterns-package.md](../plans/2026-12-12-issue-152-hyphenation-patterns-package.md).

- **Approval:** the maintainer approved the plan on 2026-12-12 ("lets go with your recommendation"). That chose ruling 1's release: hyph-utf8's release of 2026-02-21, commit `f813b21e7f3e7f6db811cac5899423b3607ad053`, which has no tag.
- **The branch:** `feature/152-hyphenation-patterns-package`, cut from `develop` at `a2d3d25`, the merge of [#158](https://github.com/Maviray/pdf/pull/158).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `a2d3d25`, in Release: 3,061 of 3,061.

## 2026-12-12

- **Task 1, the package and `RegisterDefaultPatterns`** (`15fb78d`):
  - **Red:** the build failed on `DefaultHyphenationPatterns` and `RegisterDefaultPatterns`.
  - **A ruling:** `ThePackagesGermanPatternsHyphenateADocument` sets its span to 20 pt.
    - **Why:** at the document tests' 30 pt, `Zahlungsbedingungen` is wider than the 260 pt line. So one word split twice, as `Zah‐`, `lungsbedingun‐` and `gen`. Both splits fell at the word's points, but the plan's check took the middle line's last word for a prefix.
    - **The effect:** at 20 pt each word fits a line whole, so every split is the ordinary kind the plan meant.
  - **The public API listing** was written with the test's write variable. The write also rewrote the other two listings with LF line endings and no other change, so both were restored.
  - **Green:** 41 of 41, with `HyphenationDocumentTests` and `PublicApiTests`.
  - **The mutants,** each restored and touched before the next:
    - "American English registered as `en-US`": 5 tests failed, `TheFiveLanguagesAreRegistered` for `en` among them;
    - "`FromTex` on every call": `EveryRegistryGetsTheSameObjects` and `ManyThreadsShareOneSet` failed;
    - "a byte added to `hyph-tr.tex`": `TheResourcesAreTheRecordedFiles` failed for it.
  - **The suite:** 3,094 of 3,094 in Release. `git diff --stat a2d3d25 -- src/Maviray.Pdf` is empty.
  - **The staged files:** each pattern file's blob in git is the downloaded file's, byte for byte.
- **A fix after Task 1** (`569930b`): the new tests held their sample words and the soft hyphen as characters, which the editor had made of the escapes typed. They are escaped now, as every test source is. The two test classes passed again, 38 of 38.
- **Task 2, packing, the notices and CI's list of packages** (`15aea14`):
  - **Red:**
    - `ThePackagesPack` failed on the hyphenation package's dependency, `9.9.9-pack` without its brackets;
    - `EachFileHasItsSection` failed for all five files, for want of their sections.
  - **A test's fix:** `NoticesTests` first collapsed whitespace with a generated regex, which needs a `partial` class. It splits on whitespace instead, as the repository has no partial classes.
  - **Green:** 6 of 6.
  - **The mutants,** each restored and touched before the next:
    - "the pin target removed": `ThePackagesPack` failed;
    - "the Turkish section without its LPPL address": `EachFileHasItsSection` failed for `hyph-tr.tex`.
  - **actionlint** reports only that it doesn't know the runner label `ubuntu-26.04`. It reports the same on `develop`, and nothing else on either.
  - **The suite:** 3,099 of 3,099 in Release, with every validator and none skipped. The ten gate files and the navigation sampler keep their hashes.
- **Task 3, the times, the spec and the records:**
  - **The times,** from a throwaway test in Release, which wasn't committed. Each of five processes ran it alone, so its call was the first in the process:

    | Step | Time | Allocated |
    | --- | --- | --- |
    | The first `RegisterDefaultPatterns()`, which reads and checks the five files | 28.9 to 34.2 ms | 11,942,888 bytes |
    | The German table's first build | 13.2 to 14.0 ms | 13,193,600 bytes |
    | The other four tables' first builds, together | 14.4 to 25.7 ms | 6,924,672 bytes |
    | A second call, on a new registry | 0.002 to 0.004 ms | 536 bytes |

    The first call's time includes compiling the reader's code. No benchmark target covers these times.
  - **RG-01's comparison:** the Release suite ran on `a2d3d25` too, 3,061 of 3,061, and each PDF both runs write was compared.
    - 355 of the 359 are the same. 241 are byte for byte, and 114 differ only in their dates, IDs and XMP UUIDs, which change with each run.
    - The other four come from theories that save every case under one file name, so the case that runs last wins: `EachProfileIsWritten`, `TheXmlIsByteForByteTheCallers`, `WebAddressesAreWrittenInAscii` and `VeraPdfRejectsAnIncompleteAttachment`.
    - The one new PDF is `ThePackagesGermanPatternsHyphenateADocument`'s.
  - **The spec:** HY-03 names a release by its date and its commit, and its status line says so.
  - **The records:**
    - this log, with the plan;
    - the release index's rows for #151 and #152;
    - #158's CI-record run in the #151 log.
