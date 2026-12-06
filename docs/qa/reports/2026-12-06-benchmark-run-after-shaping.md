# Benchmark run after shaping, 2026-12-06

Guide: [benchmarks.md](../guides/benchmarks.md). This is P3.5's run (spec BM-03): 0.7.0's engine, with kerning and ligatures on by default. The [baseline](2026-12-06-benchmark-run.md) is P3.1's, on 0.6.0's engine. P3's targets are proposed from this run, below.
- **The source:** commit `3e902c6` of `feature/125-gate`.
- **Made on:** the maintainer's development machine, as the baseline was, from 23:45 to 23:52 UTC.

## Setup

| | |
| --- | --- |
| Machine | 12th Gen Intel Core i9-12900K, 3.20 GHz, 16 cores and 24 threads |
| OS | Windows 11 Pro, 10.0.26300.9974, with the power plan *High performance* during the run, as BenchmarkDotNet sets it |
| .NET | SDK 10.0.404, runtime 10.0.15, RyuJIT x86-64-v3 |
| BenchmarkDotNet | 0.15.8, the default job, in-process (`InProcessEmitToolchain`) |
| References | Maviray.Pdf as built from the source; PDFsharp-MigraDoc 6.2.4 |

## Results

Each time is the mean, with its standard deviation. Allocated is what one run allocates, in BenchmarkDotNet's MB of 1,048,576 bytes, and size is the file's. The last column is BenchmarkDotNet's ratio.

| Scenario | Maviray.Pdf: time | allocated | size | MigraDoc: time | allocated | size | Time, MigraDoc ÷ Maviray.Pdf |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Invoice | 0.891 ms ± 0.014 | 1.15 MB | 18,928 B | 2.467 ms ± 0.123 | 2.31 MB | 51,583 B | 2.77 |
| Report | 133.8 ms ± 3.6 | 135.09 MB | 322,041 B | 131.4 ms ± 4.5 | 253.17 MB | 373,973 B | 0.98 |
| Table | 368.0 ms ± 22.4 | 302.81 MB | 245,686 B | 689.6 ms ± 50.4 | 331.59 MB | 205,754 B | 1.88 |
| Catalogue | 1,293.5 ms ± 5.2 | 589.24 MB | 24,123,807 B | 6,103.8 ms ± 37.0 | 4,394.52 MB | 24,138,402 B | 4.72 |

- **Against MigraDoc:** the library is faster in the invoice, the table and the catalogue. In the report the two are level now, since the library kerns and ligates every line and MigraDoc does neither. The library allocates less in each scenario.
- **The guard in CI** measured the library's allocations on Linux, in run [47718064439](https://github.com/Maviray/pdf/actions/runs/47718064439): invoice 1,209,232, report 141,580,848, table 317,509,816 and catalogue 617,859,888 bytes.

## Against the baseline

| Scenario | Time | Allocated | Size |
| --- | --- | --- | --- |
| Invoice | 1.144 → 0.891 ms | 1.09 → 1.15 MB, +5.5% | 18,899 → 18,928 B |
| Report | 155.8 → 133.8 ms | 126.94 → 135.09 MB, +6.4% | 316,685 → 322,041 B, +1.7% |
| Table | 763.6 → 368.0 ms | 286.40 → 302.81 MB, +5.7% | 244,643 → 245,686 B, +0.4% |
| Catalogue | 1,755.5 → 1,293.5 ms | 589.06 → 589.24 MB | the same |

- **The times aren't comparable across the two runs.** MigraDoc's own times fell by 21 to 50%: the invoice from 3.320 ms, the report from 206.6 ms, the table from 1,391.3 ms and the catalogue from 7,700.4 ms. The machine ran under more load during the baseline.
- **What shaping costs, measured in one session** with BenchmarkDotNet, the library only, its scenarios' default style switched on a throwaway copy of `3e902c6`:

  | Scenario | Shaping off | Shaping on | Change |
  | --- | --- | --- | --- |
  | Invoice | 0.856 and 0.848 ms | 0.911 and 0.903 ms | +6% |
  | Report | 113.3 and 112.0 ms | 132.7 and 133.4 ms | +17% and +19% |

  The table and the catalogue don't change. Before P3.5's Task 6a, shaping took the report from 115.1 ms to 179.4 ms, +56%.

## The anti-goal

With kerning and ligatures on, the 100-page report may take at most 25% longer than the baseline (spec BM-03). It passes both ways:
- **against the baseline's recorded 155.8 ms,** it takes 133.8 ms;
- **against the same session with shaping off,** it takes 17 to 19% longer.

## P3's targets, proposed

For each scenario (BM-03; P3.5 plan, ruling 8):
- **time:** this run's mean plus 25%, rounded up to three significant figures, on this machine;
- **allocations:** the guard's ceiling, CI's figure plus 10%;
- **file size:** this run's size plus 10%, rounded up to three significant figures.

| Scenario | Time | Allocated | Size |
| --- | --- | --- | --- |
| Invoice | 1.12 ms | 1,339,035 B | 20,900 B |
| Report | 168 ms | 155,738,933 B | 355,000 B |
| Table | 461 ms | 349,650,779 B | 271,000 B |
| Catalogue | 1,620 ms | 679,632,360 B | 26,600,000 B |

MigraDoc's figures are context, not targets. The maintainer approves the targets, or changes them, in the gate's pull request, and the design document's Performance section records them.

## Where the scenarios differ

As in the baseline: MigraDoc has no tally, so its report's footer has the page fields only, and it sets the report on 95 pages and the table on 97. It reads the catalogue's images from files written once per process, a time that isn't measured.

## Notes

- **BenchmarkDotNet's warnings:** it found multimodal distributions and removed outliers in some runs of both libraries, from garbage collections in some iterations and not others, as in the baseline.
- **Comparing:** compare a later run only with a run on this machine, with nothing else running.
