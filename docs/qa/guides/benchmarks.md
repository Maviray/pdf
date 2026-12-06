# Benchmarks

Status: 2026-12-06

The design document's four benchmark scenarios are built with the library and with PDFsharp/MigraDoc, and measured by BenchmarkDotNet. A guard in CI keeps the library's allocations under ceilings. The decisions behind them are BM-01 to BM-04 in the [P3 kerning, ligatures and benchmarks spec](../../releases/0.7.0/specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md).

## What is measured

| Scenario | The library's document | MigraDoc's |
| --- | --- | --- |
| `invoice` | One page: a header, two addresses, 12 items in a table, three totals and a footer | The same, the addresses in a table without borders |
| `report` | 100 pages of justified German prose, each paragraph tallying its words, with `Seite n von N` and the running total of words in the footer | The same paragraphs, with the page fields only: MigraDoc has no tally. Its page count is its own |
| `table` | 5,000 rows of five columns across pages, the header repeated | The same, with `HeadingFormat` |
| `catalogue` | 50 pages of four images in a 2 × 2 grid, with captions. 20 distinct images, each placed 10 times | The same, as a table on each page. MigraDoc reads the PNGs from `generated-images` in the build output |

The images are 1200 × 900 pixels. Ten are JPEGs, committed with the script that made them, `benchmarks/Maviray.Pdf.Benchmarks/Images/make_jpegs.py`. Ten are PNGs, made in code. PDFsharp-MigraDoc stays at 6.2.4, its last MIT release: from 6.5.0 it is licensed AGPL-3.0, and a test fails if the version moves past 6.2.

## Running the benchmarks

From the repository root, in Release, with nothing else running:

```bash
dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks
dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks -- --filter "*.Maviray"
dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks -- sizes
```

- **The first** measures every scenario with both libraries: each scenario's mean time and allocated bytes. It takes about 13 minutes. BenchmarkDotNet runs the benchmarks in this program's own process, in-process, because its separate build of the project fails. It writes its reports to `BenchmarkDotNet.Artifacts/`, which git ignores. The program exits with 1 if BenchmarkDotNet refuses the run or a benchmark fails, so a script sees it.
- **The second** passes BenchmarkDotNet's own arguments on; this one measures the library only. `*Maviray*` would match the MigraDoc benchmarks too, whose namespace holds the name.
- **Compare a full run only with a full run.** In-process, the benchmarks share one process and its garbage collector, so a filtered run's times aren't comparable to a full run's.
- **The third** prints each scenario's file size for both libraries.

A run's report goes to `docs/qa/reports/YYYY-MM-DD-benchmark-run.md`. It records:
- the machine, the OS, the CPU, and the .NET and package versions;
- each scenario's time, allocations and size for both libraries;
- where MigraDoc's scenario differs from the library's.

**Timings are compared only on one machine.** A different machine, or another load on it, changes them. So a new machine starts with a baseline of its own. The baseline and the targets of P3's gate come from the maintainer's development machine: the [baseline](../reports/2026-12-06-benchmark-run.md) on 0.6.0's engine, and the [run after shaping](../reports/2026-12-06-benchmark-run-after-shaping.md), which P3's targets in the design document come from. Measure what a change costs with both runs in one session, as the second report does.

## The allocation guard

```bash
dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks -- guard
```

- **What it does:** each of the library's scenarios runs twice to warm up, then three times. The most bytes one run allocated, on any thread of the process, is compared with the scenario's ceiling in `benchmarks/allocation-ceilings.json`.
- **What fails:** a scenario over its ceiling, a scenario without one, and a ceiling that no scenario has, such as one left behind by a rename. The failures end with a pointer to this guide.
- **Where it fails:** in CI, which sets `CI` to `true`, the build step *Check the benchmark scenarios' allocations* fails, and each failure shows as an error annotation on the pull request's checks. The step runs after the tests, whenever the build passed, so it and they never hide each other's results. On a developer's machine the guard prints the same lines, and passes: allocations differ a little between platforms and runtimes, and the ceilings come from CI.

## Setting a ceiling

A ceiling is the figure CI measured, times 1.1, rounded up to a whole byte.

1. **Run CI.** The guard step's log prints each scenario's figure. A new scenario fails there with its figure and "no ceiling".
2. **Write the ceiling** into `benchmarks/allocation-ceilings.json`, and push.
3. **Raising a ceiling** for a change that allocates more is done in that change's pull request. Its execution log says why the change needs the bytes.
4. **Lowering a ceiling** is done the same way, when a change makes a scenario allocate 5% or more below the figure its ceiling came from: the new ceiling is CI's new figure times 1.1. Otherwise the saving becomes headroom, and a later change could spend it unnoticed.
