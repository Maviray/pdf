# P2.13 Parser fuzzing: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The TrueType, JPEG and PNG parsers are fuzzed, coverage-guided, by SharpFuzz and libFuzzer. A workflow fuzzes them on every pull request that changes a parser and every week. Every finding replays in each build.

**Architecture:**
- **`tests/Maviray.Pdf.Fuzz`,** a console project outside the solution and never packed, holds the harness. `Program` hands libFuzzer's bytes to `FuzzTargets`, which applies IM-09's contract.
- **The test project links `FuzzTargets.cs` as source,** so its corpus replay applies the same contract without referencing SharpFuzz.
- **The workflow** builds the harness, instruments `Maviray.Pdf.dll` with SharpFuzz, builds the `libfuzzer-dotnet` driver from source, and runs the three targets side by side.

**Tech Stack:** .NET 10, C#, xUnit v3; SharpFuzz and its `SharpFuzz.CommandLine` tool; libFuzzer through `libfuzzer-dotnet`; GitHub Actions on Ubuntu.

**Spec:** [P2 Images](../specs/2026-12-03-p2-images-design.md), decision IM-09's fuzzing and corpus, for fonts, JPEG and PNG, and the risk "SharpFuzz on .NET 10". Work item [#85](https://github.com/Maviray/pdf/issues/85). Branch `feature/85-parser-fuzzing`, cut from `develop` at `6ee557f`, which holds P2.12.

## Global Constraints

- **SharpFuzz and libFuzzer are test-time only, like qpdf and veraPDF:**
  - the library references no package (NFR-01);
  - the fuzz project is never packed and isn't in `Maviray.Pdf.slnx`, so `dotnet test`, CI's build and the packages never see it.
- **IM-09's contract:** a file is accepted, or refused with `InvalidDataException` or `NotSupportedException`. Anything else is a finding: another exception, a stack overflow, more than 10 seconds or 2 GB on one file.
  - For an image, accepted means that the call reads it and a one-page document that draws it is written.
  - For a font, it means that `TrueTypeFont.Load`, every lookup and a subset of the glyphs it maps work (F-02).
- **The `png` target puts every chunk's CRC right before it reads,** so the fuzzer gets past them.
- **The workflow** (`.github/workflows/fuzz.yml`, Linux):
  - **When it runs:** on each pull request that changes a parser, the fuzz project or the workflow, for an hour per target; and weekly and by hand, 30 minutes per target by default. Those two run only from `main`.
  - **What a finding does:** it fails the run, with its input as an artifact.
  - **Not required:** the job isn't a required check.
- **The corpus** lives in the test project, one folder per target: the seeds and every finding, minimised. A test replays every file in every build. A finding is fixed test first.
- **One commit per task,** with the subject `#85 <summary>`. The records are the last commit.

## Rulings made while planning

1. **The spike runs on Windows first, and CI decides.** Task 1 instruments the library and runs the `png` target for 60 seconds locally, with the release's Windows driver, for a quick answer. If SharpFuzz can't instrument or run a .NET 10 assembly, the plan stops and the maintainer chooses (the spec's risk). Linux is proven by the pull request's own run.
2. **The driver is built from source in CI,** `libfuzzer-dotnet.cc` at tag `v2025.05.02.0904`, with clang, as SharpFuzz's docs give. A pinned tag needs no guess at a release asset's name. The Windows spike downloads that release's `libfuzzer-dotnet-windows.exe`.
3. **The package and the tool are pinned** to one version, the latest stable when Task 1 runs. SharpFuzz is a `PackageVersion` in `Directory.Packages.props`, which the library still doesn't use.
4. **`FuzzTargets` uses the library's internals** (`TrueTypeFont`, `FontSubsetter`, `Crc32`), so `Maviray.Pdf.csproj` adds `InternalsVisibleTo Maviray.Pdf.Fuzz`. That changes no public API and no output.
5. **The font target exercises the font as `DamagedFontTests` does:** every lookup up to U+02FF and U+1F600, the mappings, each glyph's header and components, and a subset of every glyph. A glyph's own `InvalidDataException` is documented, per glyph. That is a copy of the test's `Exercise`, made public in `FuzzTargets`, and `DamagedFontTests` then calls it, so there is one copy.
6. **The seeds come from the damage tests' builders,** through a test that writes them when `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true` and otherwise checks them byte for byte, as `PublicApiTests` does with its listing:
   - `DamagedJpegTests`' three files, and `grey.jpg`, `progressive.jpg` and `cmyk-adobe.jpg`;
   - `DamagedPngTests`' three files, and a PNG whose zlib header asks for a preset dictionary (the P2.12 review);
   - `DamagedFontTests`' two fonts.

   The damage tests' `FileOf` and `FontOf` become `internal static`.
7. **The corpus is read from the source tree,** as the test images are, not copied to the output.

## Review Focus

1. **Tiny inputs:** each target given 0 bytes, 1 byte, or 7 or 8 bytes of a signature only swallows the documented exception and returns (Task 1).
2. **The `png` target's CRC repair:** on a chunk whose length runs past the end, it leaves the rest as it is, and doesn't throw (Task 1).
3. **A font whose glyph is damaged** while its tables load: the glyph's `InvalidDataException` is documented, and the target goes on to the subset (Task 1).
4. **The size of a corpus file:** no file is larger than the driver's 1 MiB, or the CI run would refuse it (Task 2).
5. **The paths filter:** a change to any parser file triggers the pull request's run. That covers `src/Maviray.Pdf/Fonts/**`, `src/Maviray.Pdf/Imaging/**`, the fuzz project, the corpus and the workflow (Task 3).

---

### Task 1: The fuzz project, its targets, and the spike

**Files:**
- Create: `tests/Maviray.Pdf.Fuzz/Maviray.Pdf.Fuzz.csproj`, `Program.cs`, `FuzzTargets.cs`
- Modify: `Directory.Packages.props`, `src/Maviray.Pdf/Maviray.Pdf.csproj`, `tests/Maviray.Pdf.Tests/Maviray.Pdf.Tests.csproj` (the link), `tests/Maviray.Pdf.Tests/Fonts/DamagedFontTests.cs`
- Test: `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`

**Interfaces, produced:**
- `public static class FuzzTargets` in namespace `Maviray.Pdf.Fuzz`, with:
  - `static readonly string[] Names = ["font", "jpeg", "png"]`;
  - `static void Run(string target, ReadOnlySpan<byte> data)`, which applies the contract. It returns on success or on a documented exception, and anything else escapes. An unknown target throws `ArgumentException`;
  - `static void ExerciseFont(TrueTypeFont font)` (ruling 5);
  - `static byte[] WithRightCrcs(ReadOnlySpan<byte> png)`.
- `Program.Main(string[] args)` takes a target name, then calls `Fuzzer.LibFuzzer.Run(data => FuzzTargets.Run(target, data))`.
- **The project** inherits `tests/Directory.Build.props`, and overrides:
  - `OutputType Exe`, `IsTestProject false` and `IsPackable false`;
  - a reference to `Maviray.Pdf` and the `SharpFuzz` package;
  - `TreatWarningsAsErrors` stays.

- [ ] **Step 1: the failing tests** (`FuzzTargetsTests`).
  - `EachTargetAcceptsItsKind`: the `jpeg` target and `grey.jpg`, the `png` target and a built PNG, and the `font` target and a `TestFontBuilder` font. Each returns.
  - `EachTargetSwallowsTheDocumentedExceptions` (theory, each target): it returns for 0 bytes, 1 byte, and the first 7 and 8 bytes of its seed.
  - `ThePngTargetPutsTheCrcsRight`: a built PNG with every CRC wrong is drawn. Without the repair, reading it throws `InvalidDataException`.
  - `TheCrcRepairLeavesAChunkThatRunsPastTheEnd`: `WithRightCrcs` of a PNG whose second chunk's length runs past the end returns the input unchanged from that chunk on, and doesn't throw.
  - `AFontWithADamagedGlyphIsExercisedToItsSubset`: `TestFontBuilder` with a composite glyph whose component points past the glyph count; `ExerciseFont` returns.
  - `AnUnknownTargetThrows`.
- [ ] **Step 2:** run `dotnet test --project tests/Maviray.Pdf.Tests --filter-class "Maviray.Pdf.Tests.Fuzz.FuzzTargetsTests"`. Expected: the build fails without `FuzzTargets`.
- [ ] **Step 3: implement.**
  - The image targets build `Document.Create(page: Width(100).Height(100).Image(data, ImageFit.Contain)).ToBytes()`, as the damage tests do.
  - `DamagedFontTests` calls `FuzzTargets.ExerciseFont`.
  - The tests pass. Then the suite.
- [ ] **Step 4: the spike** (ruling 1), in the scratchpad, never committed:
  1. `dotnet build tests/Maviray.Pdf.Fuzz -c Release`.
  2. `dotnet tool install SharpFuzz.CommandLine --version <pinned> --tool-path <scratch>/tools`.
  3. `sharpfuzz <fuzz output>/Maviray.Pdf.dll`.
  4. Download `libfuzzer-dotnet-windows.exe` from release `v2025.05.02.0904`.
  5. Run `libfuzzer-dotnet-windows.exe --target_path=<fuzz output>/Maviray.Pdf.Fuzz.exe --target_arg=png -max_total_time=60 -timeout=10 -rss_limit_mb=2048 <a copy of the PNG seeds>`.

  **Expected:** libFuzzer reports coverage (`cov:` growing) and `Done N runs`. If instrumenting or running fails on .NET 10, stop and ask the maintainer. The log records the versions and the output's last lines.
- [ ] **Step 5:** commit `#85 add the fuzz harness and its targets`.

### Task 2: The corpus and its replay

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fuzz/Corpus/font/`, `jpeg/` and `png/`, with their seeds; `tests/Maviray.Pdf.Tests/Fuzz/FuzzCorpus.cs`, which finds the folder as `TestImages` does
- Modify: `DamagedJpegTests.cs`, `DamagedPngTests.cs` and `DamagedFontTests.cs`, whose builders become `internal static`
- Test: `tests/Maviray.Pdf.Tests/Fuzz/FuzzCorpusTests.cs`

**Interfaces:**
- Consumes: `FuzzTargets` from Task 1.
- Produces: `FuzzCorpus.Folder(string target)` and `FuzzCorpus.Files(string target)`.

- [ ] **Step 1: the failing tests.**
  - `TheSeedsAreTheBuildersFiles`: each seed of ruling 6, as the file `seed-<name>` in its target's folder, equals its builder's bytes. With `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true` it writes them first.
  - `EveryFileKeepsTheContract` (theory over every file of every folder, named by target and file): `FuzzTargets.Run(target, bytes)` throws nothing.
  - `EveryFileFitsTheDriver`: every file is at most 1,048,576 bytes.
- [ ] **Step 2:** run them. Expected: the seeds are missing. Then run them once with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, read `git status` (14 files, all small), and run again. Expected: they pass.
- [ ] **Step 3:** the suite. Commit `#85 add the fuzz corpus and its replay`.

### Task 3: The workflow

**Files:**
- Create: `.github/workflows/fuzz.yml`

**The workflow:**
- **Triggers:**
  - `pull_request` with `paths`: `src/Maviray.Pdf/Fonts/**`, `src/Maviray.Pdf/Imaging/**`, `tests/Maviray.Pdf.Fuzz/**`, `tests/Maviray.Pdf.Tests/Fuzz/**` and `.github/workflows/fuzz.yml`;
  - `schedule` weekly, Sunday 03:00 UTC;
  - `workflow_dispatch` with an input `minutes`, default 30.
- **The duration:** 60 minutes per target on a pull request, otherwise the input or 30.
- **The job,** `ubuntu-latest`, with a matrix over `font`, `jpeg` and `png` and `fail-fast: false`. Its steps:
  1. Check out, and set up .NET 10 as `build.yml` does.
  2. `dotnet build tests/Maviray.Pdf.Fuzz -c Release`.
  3. Install `SharpFuzz.CommandLine` at the pinned version, and instrument the output's `Maviray.Pdf.dll`.
  4. Fetch `libfuzzer-dotnet.cc` at the tag, and build it with `clang -fsanitize=fuzzer`.
  5. Copy the target's corpus folder to a work folder.
  6. Run the driver with `--target_path` (the harness's apphost), `--target_arg=<target>`, `-max_total_time`, `-timeout=10`, `-rss_limit_mb=2048` and `-artifact_prefix=findings/`, then the work folder.
  7. On failure, upload `findings/` as the artifact `fuzz-findings-<target>`.
- **Permissions:** `contents: read`.

- [ ] **Step 1:** write the workflow. Read it against each line above, and against Review Focus 5.
- [ ] **Step 2:** commit `#85 fuzz the parsers in CI`.

### Task 4: The hour-long run and its findings

- [ ] **Step 1:** push, and open the pull request into `develop`. The fuzz workflow starts on its own: the branch changes the fuzz project and the workflow.
- [ ] **Step 2:** read the run.
  - **Without findings,** go to Task 5.
  - **With findings,** for each one:
    - download its input and minimise it with the driver's `-minimize_crash=1`;
    - add it to its corpus folder as `finding-<target>-<short description>`. `EveryFileKeepsTheContract` fails: that is red;
    - fix the parser; green;
    - run the suite, and commit `#85 fix <what>`, one commit per finding.
  - Push. The workflow runs again.
- [ ] **Step 3:** repeat until one run, an hour per target, leaves no finding open. That is P2.13's done-when. IM-10 holds: a font fix changes no font that loads today, so the fonts and text gate files keep their hashes.

### Task 5: Records and the guide

- [ ] **`docs/qa/guides/fuzzing.md`,** a living doc:
  - how to run a target locally, on Windows and on Linux;
  - how the workflow runs;
  - how a finding is minimised, added to the corpus and fixed test first.

  `docs/README.md`'s layout gains `guides/` under `qa/`.
- [ ] **The log,** `docs/releases/0.4.0/execution-logs/2026-12-03-issue-85-parser-fuzzing.md`: the spike's versions and output, each task, each finding, the runs and their links, the review, and the gate hashes.
- [ ] **The release index:** #85 "In review".
- [ ] **Commit** `#85 record P2.13`, and push. The final review comes before Task 4's pull request, on Tasks 1 to 3. Its fixes are made test first, and the records follow the hour-long run.
