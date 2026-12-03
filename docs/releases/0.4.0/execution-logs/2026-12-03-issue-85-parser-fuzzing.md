# P2.13 Parser fuzzing: execution log

Issue [#85](https://github.com/Maviray/pdf/issues/85). Plan: [2026-12-03-issue-85-parser-fuzzing.md](../plans/2026-12-03-issue-85-parser-fuzzing.md).

The maintainer approved the plan on 2026-12-03. The branch `feature/85-parser-fuzzing` is cut from `develop` at `6ee557f`, which holds P2.12. The plan was built in one session. One fresh reviewer read the whole branch after Task 3, before the pull request's hour-long run, as the plan orders.

## 2026-12-03

- **Task 1, the harness and its targets** (`f54f113`):
  - **The spike** (ruling 1) ran on Windows, with .NET SDK 10.0.404:
    - SharpFuzz.CommandLine 2.3.0 instrumented the Release `Maviray.Pdf.dll`.
    - `libfuzzer-dotnet-windows.exe` from release `v2025.05.02.0904` ran the `png` target for 61 s on four PNGs. It made 1,966,788 runs, 32,242 a second. The features grew from 1,539 to 2,915 and the corpus from 4 to 344 files. No finding.
  - **The harness:** `tests/Maviray.Pdf.Fuzz`, with SharpFuzz 2.3.0 in `Directory.Packages.props` and `InternalsVisibleTo Maviray.Pdf.Fuzz` in the library. `FuzzTargets.cs` is linked into the test project. `DamagedFontTests` calls `FuzzTargets.ExerciseFont`, so there is one copy of the font exercise.
  - **Rulings:**
    - `FuzzTargets` is internal, because `ExerciseFont` takes the internal `TrueTypeFont`.
    - `Names` is a read-only list, because the analyzers refuse a mutable static array.
    - **CI downloads the release's prebuilt `libfuzzer-dotnet-ubuntu` and checks its SHA-256,** where plan ruling 2 built it from source with clang. Upstream builds it from that source.
  - **The suite:** 2,306 tests pass, with veraPDF and Mustang. Three Release-only tests are skipped in Debug.
- **Task 2, the corpus and its replay** (`3dea6b2`):
  - **The corpus** holds 12 seeds in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/<target>`:
    - the damage tests' files;
    - three real JPEGs;
    - a PNG whose zlib header asks for a preset dictionary.
  - **`FuzzCorpusTests`:**
    - checks the seeds against their builders, and writes them when `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`;
    - replays every file against the contract;
    - keeps every file within the driver's 1 MiB.
  - **Rulings:**
    - The plan counted 14 seeds, but its own list makes 12.
    - `.gitattributes` marks the corpus binary, because most of its files have no extension.
  - **The suite:** 2,320 tests pass, with veraPDF and Mustang.
- **Task 3, the workflow** (`720f5fe`): `.github/workflows/fuzz.yml`. actionlint 1.7.12 passes it.
  - **Rulings:**
    - Pull requests are fuzzed only into `develop` or `main`, as `build.yml` checks.
    - The SharpFuzz tool's version is read from `Directory.Packages.props`, so the package and the tool have one pin.
    - **The harness's heap is limited to 2 GiB** with `DOTNET_GCHeapHardLimit`. The driver forks the harness (`libfuzzer-dotnet.cc` at the tag), so libFuzzer's `-rss_limit_mb` measures only the driver. Memory outside .NET's heap, zlib's among it, isn't counted.
    - **A manual run's minutes must be 1 to 300,** and the job times out after 80 minutes on a pull request and 330 otherwise. libFuzzer reads `-max_total_time=0` as no limit.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, three important and six minor.
  - **What it checked:**
    - the workflow against the source of the driver at its tag, of SharpFuzz 2.3.0 and of libFuzzer: the output path, the apphost, the flags, and the exit codes of a crash, a dead harness and a hang;
    - the driver's SHA-256, on its own download;
    - a mutation run in an export of the head.
- **Fixed, test first:**
  - **The image targets ignored the documented exceptions from the write as well as from the read** (`69a8c50`). IM-09 accepts an image only when it is read and its document written.
    - **Fix:** `Accepted(read, write)` lets only the read refuse a file. The read is `RasterImage.Read`, as the call does it, and the call then reads the file again.
    - **Red, then green:** `AFileThatIsReadMustBeWritten` and `AFileThatIsntReadIsRefusedAndNotWritten`.
  - **The targets' tests couldn't tell an accepted file from a refused one** (`69a8c50`). A `png` target that skipped its CRC repair passed them, and so did image targets that refused every file.
    - **Fix:** `Run` and `ExerciseFont` return whether the file was accepted. The tests assert it.
    - **Red, then green:** 7 tests failed on the new signatures with the old behaviour, then 24 of 24 passed.
    - **Mutants:** 5 of 5 failed a test:
      - the CRC repair skipped;
      - every image refused;
      - every font refused;
      - the subset skipped;
      - the write's exceptions caught.
  - **The font seeds left out the test fonts** that IM-09 names (`9295de3`).
    - **Fix:** the four Noto Sans files join the font corpus, checked byte for byte against the files `TestFonts` reads. Git stores each as the same blob.
    - **Red, then green:** `TheSeedsAreTheBuildersFiles` failed on the missing `seed-noto-sans-regular.ttf`.
    - **Measured** in two 60-second runs of the `font` target on Windows:
      - with the Noto fonts, the features grew from 1,026 to 2,349, at 1,673 runs a second, and the driver used 153 MB;
      - with the two small seeds alone, they grew from 710 to 2,178, at 28,740 runs a second.
    - **Ruling:** all four styles, as the spec says. If the hour-long run shows the driver running out of memory, the corpus keeps Regular only.
- **Rulings on what the reviewer set aside:**
  - **Tuning the fuzzing** with dictionaries, `-fork`, or a corpus kept from run to run: IM-09 asks for coverage-guided runs of set lengths.
  - **Parsing the written PDF again** in the image targets: IM-09 says "written", and the damage tests already check a sample with qpdf.
  - **Memory outside .NET's heap** isn't counted: Task 3's ruling.
  - **`InternalsVisibleTo Maviray.Pdf.Fuzz`:** plan ruling 4. It isn't a security boundary.
  - **The fuzz job isn't a required check:** a repository setting, as IM-09 wants.
  - **The Linux run** is the pull request's (plan ruling 1).
- **Deferred minors:**
  - The paths filter leaves out `Directory.Packages.props` and `global.json`, so a SharpFuzz upgrade isn't fuzzed until a parser changes or the weekly run comes. `HARNESS_OUTPUT` names `net10.0`.
  - The corpus replay doesn't time a file against IM-09's 10 seconds.
  - The CRC walk is written twice, in `TestPngBuilder` and in `FuzzTargets.WithRightCrcs`.
  - The harness can't replay one file on its own. The driver and the corpus test can, and the [fuzzing guide](../../../qa/guides/fuzzing.md) says so.
  - A manual run of 0 minutes runs for 30.
  - The weekly and the manual runs on `main` share one concurrency group, so one cancels the other.
- **The suite** on `9295de3`, with veraPDF and Mustang: 2,326 tests pass. Three Release-only tests are skipped in Debug. The five gate files keep the SHA-256 values of the 0.3.0 index.
- **The guide's commands were tried on Windows** on an export with a finding planted in it. The driver replayed the file, printed the exception and exited with 77. `-minimize_crash=1` cut the file from 107 bytes to the 4 that set the finding off.
- **Pull request [#90](https://github.com/Maviray/pdf/pull/90)** into `develop`, with the plan committed first (`ec67ed6`). That ordering is a ruling, because the pull request opens before the records.
  - **Build run [47090010335](https://github.com/Maviray/pdf/actions/runs/47090010335)** on `ec67ed6` passed 2,329 of 2,329 tests in Release, and the text tests without ICU 306 of 306.
  - **Fuzz run [47090010519](https://github.com/Maviray/pdf/actions/runs/47090010519)** on `ec67ed6` ran each target for an hour on Linux, side by side, after the driver passed its hash check. **No finding.** That is P2.13's done-when (Task 4).

    | Target | Runs | Runs a second | Features | Corpus at the end | Driver's memory |
    | --- | --- | --- | --- | --- | --- |
    | `font` | 7,138,287 | 1,982 | 1,026 → 3,184 | 534 files, 178 MB | 220 MB |
    | `jpeg` | 54,901,460 | 15,246 | 1,312 → 2,389 | 341 files, 50 KB | 28 MB |
    | `png` | 124,614,385 | 34,605 | 1,745 → 3,563 | 466 files, 115 KB | 28 MB |

    The driver's memory stayed far below its 2,048 MB, so the four Noto Sans seeds stay. The grown corpora aren't kept: the committed corpus holds the seeds and the findings.
- **The records** (Task 5): this log, the [fuzzing guide](../../../qa/guides/fuzzing.md), `guides/` in the [docs layout](../../../README.md), and the release index, where #85 is in review and #84 is merged in #89.
