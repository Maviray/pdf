# P3.1 Benchmarks: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the design document's four benchmark scenarios, built with the library and with PDFsharp/MigraDoc, measured by BenchmarkDotNet on demand, with a baseline on 0.6.0's engine and an allocation guard in CI.

**Architecture:**
- **`benchmarks/Maviray.Pdf.Benchmarks`**, a console project in the solution, holds:
  - the scenarios for both libraries, and their inputs;
  - the BenchmarkDotNet class;
  - two modes of its own: `guard`, which CI runs, and `sizes`.
- **`tests/Maviray.Pdf.Benchmarks.Tests`** checks the scenarios' documents and the guard's comparison.
- **A step of the build workflow** runs the guard against `benchmarks/allocation-ceilings.json`.
- **The library doesn't change.**

**Tech Stack:** .NET 10, C#; BenchmarkDotNet 0.15.8; PDFsharp-MigraDoc 6.2.4; xUnit v3 on Microsoft.Testing.Platform; qpdf; Pillow, once, for the JPEGs.

**Spec:** [P3 Kerning, ligatures and benchmarks](../specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md), decisions BM-01 to BM-04. Work item [#121](https://github.com/Maviray/pdf/issues/121). Branch `feature/121-benchmarks`, cut from the spec's branch at `0b3334f`; `develop` is merged in once #120 merges.

## Global Constraints

- **Benchmark tools are tooling.** BenchmarkDotNet and PDFsharp/MigraDoc live in the benchmark project and its tests, never in a package. Both projects have `IsPackable` false, so the XML-docs step's `dotnet pack` skips them.
- **Nothing under `src/` changes.** So the gate files keep their hashes.
- **The process rules hold:** one type per file, tests first, `TreatWarningsAsErrors`. Each task ends with one commit, subject `#121 <summary>`, and the records are the last commit.

## Rulings made while planning

Each value below was measured on a throwaway copy of `0b3334f`.

1. **PDFsharp-MigraDoc is pinned to 6.2.4, its last MIT release.**
   - 6.5.0, the latest, is AGPL-3.0-only. The spec's "(MIT)" holds only at 6.2.4.
   - 6.2.4 targets `net10.0`, and was published on 2026-01-06.
   - `Directory.Packages.props` says why next to the pin, so no update moves it.
2. **`System.Security.Cryptography.Pkcs` is pinned to 10.0.15,** published 2026-11-10, as a direct reference of both projects.
   - MigraDoc 6.2.4 brings 8.0.1, which has two advisories: GHSA-2fmv-rv2c-59x7 (moderate) and GHSA-846f-f764-76mx (high). Restore warns NU1902 and NU1903, which `TreatWarningsAsErrors` makes errors.
   - Both are fixed from 10.0.13.
3. **The versions:** BenchmarkDotNet 0.15.8 (MIT), published 2025-11-30.
4. **Allocations are steady.**
   - The invoice allocated 843,656 bytes on each of ten runs, in two processes.
   - A 330-paragraph justified report varied by 0.06%, between 102,406,752 and 102,471,032 bytes.
   - MigraDoc's invoice allocated 1,803,712 bytes after its first run.

   So BM-04's ceiling of CI's figure plus 10% holds, and the guard takes the largest of three runs, after two warm-up runs.
5. **The images** (BM-01's catalogue), 20 distinct:
   - **10 JPEGs,** each 1200 × 900 at quality 80, committed under `benchmarks/Maviray.Pdf.Benchmarks/Images/`. `make_jpegs.py` beside them made them with Pillow, from smooth gradients and ellipses, image n shifting each by n. Measured: about 60 KB each, 0.6 MB in all. Busier content made 230 KB.
   - **10 PNGs,** RGB 8-bit, 1200 × 900, made in code by `ScenarioImages.Png(int n)` from the same kind of pattern, with `ZLibStream`.
   - For MigraDoc, which reads image files, the setup writes the PNGs to a temporary folder.
6. **PDFsharp's fonts:**
   - `NotoFontResolver : PdfSharp.Fonts.IFontResolver` returns Noto Sans's four faces, by bold and italic.
   - It reads them from the build output: the project links `src/Maviray.Pdf.Fonts.Default/Fonts/*.ttf` as content.
   - `GlobalFontSettings.FontResolver` is set once, in `MigraDocScenarios`' static constructor.
   - `Unit` exists in both libraries, so MigraDoc's is written as `MigraDoc.DocumentObjectModel.Unit`.
7. **The scenarios,** each `public static byte[] X()` on `LibraryScenarios` and on `MigraDocScenarios`, with `X` one of `Invoice`, `Report`, `Table` and `Catalogue`. The library's documents are built with `Deterministic()` and Noto Sans, from one `FontRegistry` kept for the process:
   - **`Invoice`:** one A4 page:
     - the header `Rechnung RE-2026-0042`;
     - two addresses side by side;
     - a table with the columns `Pos.`, `Beschreibung`, `Menge`, `Einzelpreis` and `Betrag`, and 12 items;
     - three total lines;
     - the footer `Seite n von N`.
   - **`Report`:** exactly 100 A4 pages:
     - justified paragraphs of German prose, about 450 words a page;
     - the header `Jahresbericht 2026`;
     - a footer page component, `Seite {n} von {N} · {TallyBefore + Tally} Wörter`, where each paragraph tallies its word count under `words`. That is the running page total.

     Task 1 sets the paragraph count that makes 100 pages. MigraDoc has no tally, so its footer has the page fields only, and its report may run to another page count.
   - **`Table`:** 5,000 rows, with the columns `Nr.`, `Artikel`, `Menge`, `Preis` and `Summe`. The header row repeats on every page: the library's `Header`, and MigraDoc's `HeadingFormat`.
   - **`Catalogue`:** exactly 50 A4 pages:
     - four images a page, in a 2 × 2 grid;
     - each with the caption `Artikel nnn`;
     - the 20 images in turn, so each is placed 10 times.
8. **The program's modes:**
   - `dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks` runs BenchmarkDotNet, and passes any arguments on.
   - **`ScenarioBenchmarks`:**
     - `[MemoryDiagnoser]`;
     - `[ParamsAllValues] public Scenario Scenario`, an enum of the four;
     - `[Benchmark(Baseline = true)] byte[] Maviray()` and `[Benchmark] byte[] MigraDoc()`.
   - **`-- guard`:** for each scenario of the library, two warm-up runs, then the largest allocation of three runs, measured by `GC.GetAllocatedBytesForCurrentThread`. It compares them with the ceilings, and prints a line for each.
     - When `CI` is `true` and anything fails, it exits 1. Otherwise it exits 0.
     - A scenario with no ceiling fails with its figure, so the first CI run gives the figures to approve, as P2.22's renders did.
   - **`-- sizes`:** prints each scenario's file size for both libraries, for the reports.
9. **`AllocationGuard.Failures(IReadOnlyDictionary<string, long> allocated, IReadOnlyDictionary<string, long> ceilings)`** returns one line for each scenario that is over its ceiling or has none, and for each ceiling that no scenario has.
   - `"{scenario}: {allocated:N0} bytes, over its ceiling of {ceiling:N0}"`;
   - `"{scenario}: {allocated:N0} bytes, and no ceiling"`;
   - `"{name}: a ceiling of {ceiling:N0}, and no such scenario"`.

   `AllocationCeilings.Read(string path)` reads `{ "invoice": n, … }` with System.Text.Json. A ceiling is CI's figure times 1.1, rounded up.
10. **The tests' project** links the main test project's `Validation/ExternalTool.cs`, `ToolResult.cs` and `Qpdf.cs`, so qpdf runs, and skips, as everywhere else.
    - Page counts come from `qpdf --show-npages`.
    - It runs its tests one at a time, because PDFsharp's font settings are global.
11. **The baseline run** is made on the maintainer's development machine, Windows 11, where the later run in P3.5 is made too. Its report is `docs/qa/reports/<date>-benchmark-run.md`.

## Review Focus

1. **An update of PDFsharp-MigraDoc past 6.2.4** would bring an AGPL dependency into the repository. A test pins the referenced assembly's version to 6.2 and names the licence (Task 2).
2. **A ceiling that no scenario has,** left behind when a scenario is renamed, should fail, not pass silently. The guard reports it (Task 3).
3. **The guard on a developer's machine** prints and passes, so a figure from another platform never blocks a local run. In CI it fails (Task 3).
4. **The catalogue's images:** each distinct image is embedded once by the library. A test counts 20 image XObjects in its file (Task 1).
5. **A benchmark that returns nothing** lets the JIT drop the work. Each `[Benchmark]` returns the document's bytes (Task 3).

---

### Task 1: The project, the inputs and the library's scenarios

**Files:**
- Create:
  - `benchmarks/Directory.Build.props`, with the test props' settings except `IsTestProject`;
  - `benchmarks/Maviray.Pdf.Benchmarks/Maviray.Pdf.Benchmarks.csproj`;
  - `LibraryScenarios.cs`, `Scenario.cs`, `ScenarioImages.cs`, `ScenarioText.cs`, `WordCountFooter.cs`;
  - `Images/make_jpegs.py`, and `Images/catalogue-01.jpg` to `catalogue-10.jpg`;
  - `tests/Maviray.Pdf.Benchmarks.Tests/Maviray.Pdf.Benchmarks.Tests.csproj`, `LibraryScenarioTests.cs` and `xunit.runner.json`.
- Modify: `Maviray.Pdf.slnx`, which gains both projects; `Directory.Packages.props`, as rulings 1 to 3 say.

- [ ] **Step 1: the failing tests,** in `LibraryScenarioTests`:
  - each scenario passes `Qpdf.Check`;
  - the page counts: `Invoice` 1, `Report` 100, `Catalogue` 50, `Table` above 1;
  - `Report`'s last page holds `Seite 100 von 100`;
  - `Table`'s last page holds `5000`;
  - `Catalogue`'s file holds 20 objects matching `/Subtype /Image`.

  Each scenario returns an empty array at first.
  - **Expected:** each fails, on qpdf or on its count.
- [ ] **Step 2: the inputs and the scenarios,** as rulings 5 and 7 say. Then measure the report's paragraph count for 100 pages, and record it.
- [ ] **Step 3: the tests pass,** in Release, with qpdf required.
- [ ] **Step 4: mutants,** each failing a test:
  - the catalogue makes each image's bytes again for every placement, so the library can't share them;
  - the report has one paragraph fewer than Step 2's count;
  - the table's header isn't repeated.
- [ ] **Step 5:** commit `#121 add the library's benchmark scenarios`.

### Task 2: The MigraDoc scenarios

**Files:**
- Create: `MigraDocScenarios.cs`, `NotoFontResolver.cs`, in the benchmark project; `MigraDocScenarioTests.cs`, in the tests.

- [ ] **Step 1: the failing tests,** in `MigraDocScenarioTests`:
  - each scenario passes `Qpdf.Check`;
  - `Invoice` has 1 page, and `Catalogue` 50;
  - `typeof(PdfSharp.Pdf.PdfDocument).Assembly.GetName().Version` is 6.2, with the message: `PDFsharp-MigraDoc stays at 6.2: from 6.5.0 it is licensed AGPL-3.0`.
  - **Expected:** the scenario tests fail.
- [ ] **Step 2: the scenarios and the resolver,** as rulings 6 and 7 say. Where MigraDoc can't do what the library's scenario does, a comment says so, for the report.
- [ ] **Step 3: the tests pass.** Commit `#121 add the MigraDoc scenarios`.

### Task 3: BenchmarkDotNet, the guard and CI

**Files:**
- Create:
  - in the benchmark project: `Program.cs`, `ScenarioBenchmarks.cs`, `AllocationGuard.cs`, `AllocationCeilings.cs`;
  - `benchmarks/allocation-ceilings.json`, as `{}` at first;
  - `tests/Maviray.Pdf.Benchmarks.Tests/AllocationGuardTests.cs`;
  - `docs/qa/guides/benchmarks.md`.
- Modify: `.github/workflows/build.yml`.

- [ ] **Step 1: the failing tests,** in `AllocationGuardTests`:
  - over a ceiling: `"invoice: 1,000 bytes, over its ceiling of 900"`;
  - under it: no line;
  - no ceiling: `"table: 5,000 bytes, and no ceiling"`;
  - a ceiling left from a renamed scenario: `"tables: a ceiling of 5,500, and no such scenario"`;
  - `AllocationCeilings.Read` reads each scenario's number, and a file that isn't an object of numbers throws `InvalidDataException`, naming the file.
  - **Expected:** a build failure on the new types.
- [ ] **Step 2: the types and the modes,** as rulings 8 and 9 say.
- [ ] **Step 3: the tests pass.** `dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks -- guard` prints four lines with no ceiling, and exits 0 locally.
- [ ] **Step 4: the workflow step** `Check the benchmark scenarios' allocations`, after `Test`:
  - `dotnet run -c "$CONFIGURATION" --no-build --project benchmarks/Maviray.Pdf.Benchmarks -- guard`, with `CI` as GitHub sets it;
  - a comment naming BM-04.
- [ ] **Step 5: the guide:**
  - how to run the benchmarks, the guard and the sizes;
  - that timings are compared only on one machine;
  - how a ceiling is set or raised: from CI's figure, plus 10%, with the reason in the log.
- [ ] **Step 6:** commit `#121 benchmark the scenarios, and guard their allocations in CI`.

### Task 4: Ceilings from CI, and the baseline

**Files:**
- Modify: `benchmarks/allocation-ceilings.json`
- Create: `docs/qa/reports/<date>-benchmark-run.md`

- [ ] **Step 1:** push, and open a draft pull request into `develop`.
  - **Expected:** the guard step fails with the four scenarios' figures and no ceilings. Everything else passes.
- [ ] **Step 2:** commit the ceilings, each CI's figure times 1.1, rounded up, as `#121 set the allocation ceilings from CI`, and push.
  - **Expected:** the run passes.
- [ ] **Step 3: the baseline,** on 0.6.0's engine, which this branch still is.
  - Run `dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks`, and `-- sizes`.
  - The report records: the machine, OS, CPU, .NET and package versions; each scenario's mean time, allocations and file size for both libraries; and where MigraDoc's scenario differs.
- [ ] **Step 4:** commit `#121 record the benchmark baseline`.

### Task 5: Records

**Files:**
- Create: `docs/releases/0.7.0/execution-logs/<date>-issue-121-benchmarks.md`
- Modify: `docs/releases/0.7.0/README.md`

- [ ] **The index:** #121 in review, with its plan and log.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the CI runs and the ceilings;
  - the baseline's figures, in short;
  - the gate files' unchanged hashes;
  - the review.
- [ ] **Commit** `#121 record P3.1`, with this plan. Mark the pull request ready, and record its CI run.
