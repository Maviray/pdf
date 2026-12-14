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
- **The review:** one fresh reviewer, on Opus, read the whole branch, `a2d3d25..13d9744`.
  - **What it verified,** in a worktree of its own:
    - **The files:**
      - all five match ruling 2's SHA-256 in the working tree, in git's blobs, and in fresh downloads from hyph-utf8 at `f813b21e`;
      - that commit is the release of 2026-02-21, and `CTAN-2024.12.31` is the newest tag;
      - the files hold no CR and no byte order mark.
    - **Review Focus 2,** on Windows with `core.autocrlf=true`: the checkout keeps LF, and the hash test passes. The Linux leg is the pull request's CI run.
    - **The three packages,** packed at a version of its own:
      - both add-ons depend on exactly that version of `Maviray.Pdf`;
      - each carries its XML docs;
      - the hyphenation package has no `.tex` entry, and its DLL holds each file's bytes whole;
      - the core's DLL holds no 2 KB run of any of the files, and no `\patterns{`.
    - **The notices:**
      - the MIT texts and the American English notice match their headers word for word, and so do the copyright lines;
      - the LPPL versions, "or later" and the addresses match the Russian and Turkish headers;
      - both LPPL files allow "or later", so LPPL 1.3c applies. With each file as the Work, as its header implies, clause 2 allows a complete, unmodified copy with no further condition. LPPL 1.0's "prominent file listing all the files covered" is met by the notices;
      - each file's header also travels inside the DLL, so the MIT notice goes with the binary.
    - **The pin** in `src/Directory.Build.targets` reaches only the projects under `src/`.
    - **A mutant of its own:** with the two English files swapped, `EachLanguageHyphenatesASampleWord` fails, `organisation` splitting as `or-gan-i-sa-tion`. That shows `en-GB` reaches the British file.
    - **The rulings:** the 20 pt document test, and the separate commit that escapes the test sources, are sound.
  - **Critical:** none.
  - **Important,** fixed by a test that failed first:
    - **`ManyThreadsShareOneSet` never saw the patterns' first use.** Other tests had read the files before it ran, so a cache that races, `_loaded ??= Load()`, passed it in three runs of its class. That kind of cache would let each racing registry build its own 13 MB German table, which ruling 3 prevents. The code was right; the test missed what Review Focus 4 asks for.
    - **The fix** (`1f65d8e`): the test loads a fresh copy of the package in a collectible `AssemblyLoadContext`, so the files are unread, and starts eight threads together on a barrier. `Maviray.Pdf` still comes from the default context, so the registries are the test's own type.
    - **The proof:** with the racing cache, the test failed in 2 of 2 runs, with eight sets. With the real code, it passed in 3 of 3.
  - **Rulings on what the reviewer set aside:**
    - **`en-AU`, `en-NZ`, `en-IE`, `en-ZA` and `en-IN` take the American patterns,** as HY-01 maps `en-AU` to `en`. A caller can register British patterns for such a tag after the call.
    - **`en-GB-oxendict` and `en-Latn-GB` fall back to `en`,** not `en-GB`. That is the core's lookup, the tag and then its language subtag, which P3.11 shipped.
    - **`de-1901` and `de-CH-1901` take the reformed patterns through `de`.** HY-03 fixes the five files, and other variants are a non-goal.
    - **The five registrations aren't one atomic step.** A document generated on the same registry during the call could see some languages and not others. That can happen only during setup, and one `Register` per tag is P3.11's design.
    - **A failed load is remembered for the process.** Only a broken build can fail it, and the hash and registration tests catch one.
    - **The README,** which is also the packages' NuGet readme, doesn't mention the patterns package yet. RG-03 refreshes it on the release branch.
    - **Pattern quality,** such as the American file's known `de-mo-c-rat`, is hyph-utf8's. The spec's Risks accept its points as they are.
    - **No benchmark covers the times above,** as the spec's risk says. This log records them.
  - **Minors, for the maintainer:**
    - **The package's description** says to call `RegisterDefaultPatterns()` on a registry, but a new registry does nothing until a document's settings name it. The fonts package names `FontRegistry.Default.RegisterNotoSans()`, which works as it stands.
    - **`EarlierPatternsAreReplacedAndLaterOnesWin`** checks that the caller's earlier patterns are gone, but not that the package's took their place.
- **After the fix:** 3,099 of 3,099 in Release.
- **CI** on pull request [#163](https://github.com/Maviray/pdf/pull/163):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49013252955](https://github.com/Maviray/pdf/actions/runs/49013252955) | `d4a4e8c` | Build passed, its install taking 18 s from Ubuntu's archive: 3,125 of 3,125, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,951,008, table 322,443,832, catalogue 617,932,120. `TheResourcesAreTheRecordedFiles` passed on Linux, which is Review Focus 2's other leg |
  | [49013885178](https://github.com/Maviray/pdf/actions/runs/49013885178) | `a29f2ad` | Build passed, on the CI record, its install taking 21 s from Ubuntu's archive: 3,125 of 3,125, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,972,288, table 322,498,952, catalogue 617,918,240. Merged on 2026-12-12 as `917afdc`, whose tree is `a29f2ad`'s |

## 2026-12-12, the minors

- **The request:** after merging #163, the maintainer asked for the review's two minors to be fixed in a follow-up pull request. The branch is `fix/152-review-minors`, cut from `develop` at `917afdc`.
- **The fixes:**
  - **The package's description** (`c3ab4c8`) names `HyphenationRegistry.Default.RegisterDefaultPatterns()`, the call that works as it stands, as the fonts package's description names `FontRegistry.Default.RegisterNotoSans()`. Packed, the nuspec carries the new text. No test pins a package's description, as none pins the fonts package's.
  - **`EarlierPatternsAreReplacedAndLaterOnesWin`** (`aa9c697`) checks that the package's American English patterns took the place of the caller's, with `Assert.Same` against a fresh registry's `Find("en")`. Before, it checked only that the caller's were gone.
    - **With the mutant** "the files read on every call", the old test passed and the new one failed, at that `Assert.Same`.
    - **On the real code** it passes, with its class, 31 of 31.
- **The suite:** 3,099 of 3,099 in Release. The ten gate files and the navigation sampler keep their hashes.
- **The records:** this section, #163's CI-record run in the table above, and the release index's row for #152.
- **CI** on pull request [#164](https://github.com/Maviray/pdf/pull/164):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49019898473](https://github.com/Maviray/pdf/actions/runs/49019898473) | `d89f79c` | Build passed, its install taking 20 s from Ubuntu's archive: 3,125 of 3,125, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,887,016, table 322,668,440, catalogue 617,918,944 |
  | [49020354126](https://github.com/Maviray/pdf/actions/runs/49020354126) | `5cc16c6` | Build passed, on the CI record, its install taking 37 s from Ubuntu's archive: 3,125 of 3,125, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,893,240, table 322,730,744, catalogue 617,909,824. Merged on 2026-12-12 as `d8f5d14`, whose tree is `5cc16c6`'s. Recorded in [#165](https://github.com/Maviray/pdf/pull/165), after `develop` was merged into it |
