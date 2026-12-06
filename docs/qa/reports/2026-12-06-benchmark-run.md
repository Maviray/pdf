# Benchmark run, 2026-12-06

Guide: [benchmarks.md](../guides/benchmarks.md). This is P3.1's baseline (spec BM-03): 0.6.0's engine, before kerning and ligatures.
- **The source:** commit `5e9d4f8` of `feature/121-benchmarks`. Nothing under `src/` differs from `develop`'s `4c896a0`.
- **Made on:** the maintainer's development machine. P3.5 runs again on the same machine, after shaping, and the P3 gate's targets come from both runs.

## Setup

| | |
| --- | --- |
| Machine | 12th Gen Intel Core i9-12900K, 3.20 GHz, 16 cores and 24 threads |
| OS | Windows 11 Pro, 10.0.26300.9974, with the power plan *High performance* during the run, as BenchmarkDotNet sets it |
| .NET | SDK 10.0.404, runtime 10.0.15, RyuJIT x86-64-v3 |
| BenchmarkDotNet | 0.15.8, the default job, in-process (`InProcessEmitToolchain`) |
| References | Maviray.Pdf as built from the source; PDFsharp-MigraDoc 6.2.4 |

## Results

Each time is the mean, with its standard deviation. Allocated is what one run allocates, in BenchmarkDotNet's MB of 1,048,576 bytes, and size is the file's. The last column is BenchmarkDotNet's ratio: the mean of the runs' ratios, so it differs a little from the ratio of the two means.

| Scenario | Maviray.Pdf: time | allocated | size | MigraDoc: time | allocated | size | Time, MigraDoc ÷ Maviray.Pdf |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Invoice | 1.144 ms ± 0.130 | 1.09 MB | 18,899 B | 3.320 ms ± 0.236 | 2.31 MB | 51,583 B | 2.94 |
| Report | 155.8 ms ± 17.7 | 126.94 MB | 316,685 B | 206.6 ms ± 28.1 | 253.19 MB | 373,973 B | 1.34 |
| Table | 763.6 ms ± 62.6 | 286.40 MB | 244,643 B | 1,391.3 ms ± 113.2 | 331.61 MB | 205,754 B | 1.83 |
| Catalogue | 1,755.5 ms ± 25.0 | 589.06 MB | 24,123,807 B | 7,700.4 ms ± 107.0 | 4,406.44 MB | 24,138,402 B | 4.39 |

- **Time and allocations:** the library is faster in every scenario, and allocates less in each.
- **File size:** MigraDoc's table is smaller, at 84% of the library's.
- **The guard in CI** measured the library's allocations on Linux:
  - run [47646590954](https://github.com/Maviray/pdf/actions/runs/47646590954): invoice 1,147,776, report 133,034,576, table 300,257,784 and catalogue 617,564,576 bytes;
  - the next run, [47647078780](https://github.com/Maviray/pdf/actions/runs/47647078780), measured the same figures within 0.02%.

  BenchmarkDotNet's figures above, on Windows, are the same within about 0.06%.

## Where the scenarios differ

- **The report:** MigraDoc has no tally, so its footer has the page fields only, and no running total of words. Its page count is its own: 95 pages, against the library's 100.
- **The invoice:** MigraDoc sets the two addresses in a table without borders. The library sets them in a row.
- **The catalogue:** MigraDoc reads images from files, so for this run the PNGs were written to a temporary folder once per process. That time isn't measured. Since `856dece` they are written to `generated-images` in the build output, and only when missing or different.
- **The table** has the same rows in both. MigraDoc sets them on 97 pages, and the library on 99.

## Notes

- **BenchmarkDotNet's warnings:** it found bimodal and multimodal distributions in three of the library's runs, and in one of MigraDoc's. It also removed a few outliers. All of these came from garbage collections in some iterations and not others.
- **Comparing:** these times hold on this machine, with nothing else running. Compare a later run's times only with a run on this machine.
