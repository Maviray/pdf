# P3.1 Benchmarks: execution log

Issue [#121](https://github.com/Maviray/pdf/issues/121). Plan: [2026-12-06-issue-121-benchmarks.md](../plans/2026-12-06-issue-121-benchmarks.md). Guide: [benchmarks](../../../qa/guides/benchmarks.md). Baseline: [benchmark run, 2026-12-06](../../../qa/reports/2026-12-06-benchmark-run.md).

The maintainer approved the plan on 2026-12-06. The branch `feature/121-benchmarks` is cut from the spec's branch at `0b3334f`, while #120 waits for its merge. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-06

- **Task 1, the library's scenarios** (`3a09ae9`):
  - **Red:** the four tests failed on qpdf, against scenarios that returned empty arrays.
  - **Green:** 4 of 4, in Release, with qpdf required.
  - **Mutants:** 3 of 3 failed a test:
    - the catalogue placing 19 distinct images;
    - the report ten paragraphs shorter;
    - the table's header made a first body row.
  - **Ruling: the report has 664 paragraphs.** Counts from 660 to 667 make exactly 100 pages: 659 gives 99, and 668 gives 101. So the plan's mutant "one paragraph fewer" became "ten fewer", since one fewer fails only at the range's lower edge. The count stays fixed, so later runs measure the same text. The cost: P3.5's kerning may change the page count, which P3.5 then records.
  - **Ruling: the catalogue's mutant places 19 images,** not the plan's "each image's bytes made again". The library shares an image by its content's digest, so new bytes of the same image are still embedded once, and that mutant can't fail. No cost.
  - **Ruling: a minimal `Program.cs` came in Task 1.** The project is an Exe, which needs an entry point to build. No cost.
  - **Ruling: the table's test also checks its header on the last page,** which the plan's header mutant needed. No cost.
  - **Ruling: CI's step for the text engine without ICU names `--project tests/Maviray.Pdf.Tests`.** With a second test project in the solution, a filtered run over the solution exits 8, "Zero tests ran", for the project with no text tests. No cost: the text tests are all in the main project.
  - **The JPEGs:** ten of 1200 × 900, made by `make_jpegs.py` with Pillow 13.0.0, 603,370 bytes in all.
  - **From the root,** as CI runs it: the suite passed 2,564 of 2,564, and the step without ICU 331 of 331.
- **Task 2, the MigraDoc scenarios** (`c8b3176`):
  - **Red:** the four scenario tests failed against empty arrays. The version test passed.
  - **Green:** 9 of 9.
  - **Ruling: MigraDoc's documents are checked with `Qpdf.CheckStructure`,** not `Qpdf.Check`. PDFsharp 6.2.4 writes Flate streams that qpdf decodes with the warning "input stream is complete but output may still be valid", and exits 3. It does so even on the invoice, which has no images. The structure check parses every object, without decoding streams. No cost: MigraDoc's documents are references for timing, not output this repository vouches for.
- **Task 3, BenchmarkDotNet, the guard and CI** (`2922e77`):
  - **Red:** a build failure on the guard's types.
  - **Green:** 18 of 18.
  - **The guard locally:** it printed the four figures with no ceiling, and exited 0. With `CI=true` it exited 1.
- **Task 4, the ceilings and the baseline** (`27d9a14`, `5e9d4f8`, `d990d16`):
  - **Ruling: the benchmarks run in-process.** BenchmarkDotNet's default toolchain builds its own copy of the project, and that build fails with MSB3030, copying `Maviray.Pdf.Fonts.Default.dll` from the intermediate folder it sets. The cost: the benchmarks share one process, so they are less isolated. A full run compares with a full run, as the guide says.
  - **CI runs** on draft pull request [#126](https://github.com/Maviray/pdf/pull/126):

    | Run | Commit | Result |
    | --- | --- | --- |
    | [47646590954](https://github.com/Maviray/pdf/actions/runs/47646590954) | `2922e77` | The suite passed 2,578 of 2,578. The guard failed, as planned, with no ceilings, giving the figures: invoice 1,147,776, report 133,034,576, table 300,257,784 and catalogue 617,564,576 bytes. The step without ICU was skipped, after the guard's |
    | [47647078780](https://github.com/Maviray/pdf/actions/runs/47647078780) | `5e9d4f8`, the ceilings | Passed: 2,578 of 2,578, the guard within its ceilings with the same figures within 0.02%, and 331 of 331 without ICU |
    | [47649871646](https://github.com/Maviray/pdf/actions/runs/47649871646) | `07935ea`, with the review's fixes and the records | Passed: 2,579 of 2,579, the guard within its ceilings, and 331 of 331 without ICU |
    | [47650328175](https://github.com/Maviray/pdf/actions/runs/47650328175) | `c3881d7`, the CI record | Passed: 2,579 of 2,579, the guard within its ceilings, and 331 of 331 without ICU |
    | [47651814770](https://github.com/Maviray/pdf/actions/runs/47651814770) | `75f2816`, the fixed minors | Passed: 2,586 of 2,586, 331 of 331 without ICU, then the guard within its ceilings. The `generated-pdfs` artifact was 45,786,754 bytes, against 93,710,856 before |

  - **The ceilings** are CI's figures times 1.1, rounded up: invoice 1,262,554, report 146,338,034, table 330,283,563 and catalogue 679,321,034 bytes.
  - **The baseline,** on 0.6.0's engine, took 12 minutes 51 seconds on the maintainer's machine. The library's time, against MigraDoc's:

    | Scenario | Maviray.Pdf | MigraDoc |
    | --- | --- | --- |
    | Invoice | 1.144 ms | 3.320 ms |
    | Report | 155.8 ms | 206.6 ms |
    | Table | 763.6 ms | 1,391.3 ms |
    | Catalogue | 1,755.5 ms | 7,700.4 ms |

    The library allocates less in each scenario. MigraDoc's table file is smaller, 84% of the library's. The report has about 507 words a page, 50,747 in all, more than the spec's "about 450".
  - **Ruling: the records follow the final review,** as P2.22's and P2.23's did. No cost.
- **GT-01:** no file under `src/` changed, and the nine gate files keep 0.6.0's SHA-256 values: `78781de5…`, `90b7fac5…`, `58c1f7f4…`, `25c3d2ce…`, `930f0d7e…`, `a9d5ee43…`, `061ee31c…`, `a3cc5705…` and `f272e754…`.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, three important and eight minor.
  - **It confirmed:**
    - BM-01 to BM-04, and the plan's five Review Focus items. PDFsharp 6.5.0's assembly is version 6.5.0.0, so the pin's test bites.
    - Each ruling above.
    - The ceilings' arithmetic.
    - The tally's total of 50,747 words.
- **Fixed** (`856dece`):
  - **MigraDoc's catalogue left its ten PNGs, about 23 MB, in a new folder of `%TEMP%` in every process.** They now go to `generated-images` in the build output.
    - **Red:** `TheCatalogueWritesItsImagesUnderTheBuildOutput` found them in `%TEMP%\maviray-pdf-benchmarks\<pid>`.
    - **Green:** they are written once for every process, and again only when they differ.
  - **The report's test didn't check the running total its name promises.** It now checks that page 100 holds all 50,747 words. The new assertion failed under the mutant "the footer shows the page's own tally", and passes on the code.
  - **The guide's filter** `*Maviray*` matched MigraDoc's benchmarks too. It is now `*.Maviray`, checked with `--list flat`. The guide also no longer says that BenchmarkDotNet uses a process of its own.
  - **The suite** from the root passed 2,579 of 2,579, and the guard passed locally.
- **Rulings on what the reviewer set aside,** each standing:
  - the library's own allocations, which P3.5's targets address;
  - PDFsharp's Flate streams;
  - the cause of BenchmarkDotNet's MSB3030;
  - the benchmark tests running one at a time, for PDFsharp's global fonts;
  - the PNGs' bytes per platform, since sizes and times are compared on one machine;
  - duplicate keys in the ceilings file;
  - the usings inside the namespace;
  - long lines;
  - 507 words a page against the spec's "about 450", which the maintainer may ask to change;
  - the 100-page assertion, which P3.5 updates, keeping 664 paragraphs.
- **Deferred minors,** all fixed later, as below:
  - **The guard step's place:** it runs before the step without ICU, so a guard failure skips that unrelated step.
  - **One thread only:** `GC.GetAllocatedBytesForCurrentThread` counts the calling thread. `GC.GetTotalAllocatedBytes(precise: true)` would keep counting work moved to other threads.
  - **Ceilings only go up:** the guide says how to raise a ceiling, not to lower one after an optimisation.
  - **No pointers to the guide:** `CONTRIBUTING.md` doesn't point to it, and the guard's failures neither name it nor make an `::error::` annotation.
  - **The baseline report's small inaccuracies:**
    - the tables run to 99 pages here and 97 in MigraDoc;
    - MigraDoc's report has 95 pages;
    - a MB is 1,048,576 bytes;
    - "within rounding" is within about 0.06%;
    - the ratio column is BenchmarkDotNet's mean of ratios.
  - **The `generated-pdfs` artifact** grows by about 48 MB a run, with the benchmark tests' documents.
  - **The publish workflow,** which has write permissions, now restores and builds the benchmark project's 26 more packages. They are all MIT, pinned, and from nuget.org.
  - **Nits:**
    - the test project gets the pinned Pkcs only through the benchmark project;
    - the guide's "a test fails if the version moves" should say "moves past 6.2";
    - `AllocationGuardTests` names its files from a randomised hash;
    - `Program` returns 0 when BenchmarkDotNet reports failed benchmarks.
- **The records** (`07935ea`): this log, the plan and the release index.
- **The deferred minors, fixed** at the maintainer's request, one commit each:
  - **Every thread** (`961072c`): the guard measures with `GC.GetTotalAllocatedBytes(precise: true)`.
    - **Red:** `AllocationsOnAnotherThreadAreCounted` counted 224 bytes of a 1,000,000-byte array made on another thread.
    - **Green:** 10 of 10.
    - The local figures moved by under 0.1%, so the ceilings stand.
  - **Pointers to the guide** (`f545bde`): the failures end with `See docs/qa/guides/benchmarks.md for how a ceiling is set.` Where `GITHUB_ACTIONS` is true, each failure is an `::error title=Allocation guard::` annotation.
    - **Red:** a build failure on `WriteFailures` and `Guide`.
    - **Green:** 14 of 14. A test checks that the guide exists.
    - **End to end,** with the invoice's ceiling set to 1,000: with `CI` and `GITHUB_ACTIONS` true, the guard printed the annotation and exited 1. Without them, it printed `Failed:` and exited 0.
  - **The exit code** (`ef50a67`): `BenchmarkExitCode.Of` gives 1 when BenchmarkDotNet refused the run or a benchmark failed. The tests run a benchmark that throws and one that passes, in-process, with a dry job, no log file, and the power plan left alone.
    - **Red:** against a stub that returned 0, `AFailedBenchmarkExitsWithOne` failed.
    - **Green:** 2 of 2, in Release and in Debug.
    - `--list flat` still exits 0. So does a filter that matches nothing, since BenchmarkDotNet then runs nothing and reports no failure.
  - **Stable names, and Pkcs** (`1d7b1fa`):
    - the guard tests' files are named by their content's SHA-256, so two runs leave the same 5 files, where 45 had piled up;
    - the benchmark tests' project references Pkcs 10.0.15 itself, and it resolves as a top-level package.
  - **The guard's place, and the artifact** (`28ac7cf`): the guard step runs last, after the step without ICU, whenever the build passed. The `generated-pdfs` artifact leaves out `tests/Maviray.Pdf.Benchmarks.Tests/**`.
  - **The publish workflow** (`ec735ab`): before the restore, it drops the benchmark projects from its copy of the solution, with `dotnet sln Maviray.Pdf.slnx remove`.
    - **Checked** on a throwaway worktree, with the workflow's commands: three projects restored, the build had no warnings, 2,560 tests were found, and both packages packed.
    - Its first real run is 0.7.0's release.
  - **The docs** (`75f2816`): the baseline report, the guide and `CONTRIBUTING.md`, as the minors list them.
    - **The guide's rule for lowering a ceiling** is my call: lower it when a change allocates 5% or more below the figure the ceiling came from.
  - **Checks:** the benchmark tests passed 26 of 26 in Release, with qpdf required. actionlint passes both workflows, apart from not knowing the runner label `ubuntu-26.04`.
  - **CI,** run [47651814770](https://github.com/Maviray/pdf/actions/runs/47651814770):
    - the suite passed 2,586 of 2,586, and the step without ICU 331 of 331;
    - the guard then ran last, within its ceilings;
    - the artifact shrank by 47.9 MB, to 45,786,754 bytes.
