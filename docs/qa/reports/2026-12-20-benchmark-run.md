# Benchmark run for P3's gate, 2026-12-20

Guide: [benchmarks.md](../guides/benchmarks.md). This is P3's gate, RG-03 of the [P3 CFF fonts, collections and system fonts spec](../../releases/0.11.0/specs/2026-12-17-p3-cff-collections-system-fonts-design.md): the four scenarios against P3's targets, which the [run after shaping](2026-12-06-benchmark-run-after-shaping.md), P3.5's, proposed and the [design document](../../design/Maviray.Pdf-Design-Document.md) records.
- **The source:** commit `0999b22` of `develop`, the merge of [#209](https://github.com/Maviray/pdf/pull/209), in a detached worktree.
- **Made on:** the maintainer's development machine, as P3.5's runs were, from 16:16 to 16:25 UTC, with no build, test or other heavy program running.

## Setup

| | |
| --- | --- |
| Machine | 12th Gen Intel Core i9-12900K, 3.20 GHz, 16 cores and 24 threads |
| OS | Windows 11 Pro, 10.0.26300.10251, with the power plan *High performance* during the run, as BenchmarkDotNet sets it |
| .NET | SDK 10.0.405, runtime 10.0.16, RyuJIT x86-64-v3 |
| BenchmarkDotNet | 0.15.8, the default job, in-process (`InProcessEmitToolchain`) |
| References | Maviray.Pdf as built from the source; PDFsharp-MigraDoc 6.2.4 |

## Results

Each time is the mean, with its standard deviation. Allocated is what one run allocates, in BenchmarkDotNet's MB of 1,048,576 bytes, and size is the file's. The last column is BenchmarkDotNet's ratio.

| Scenario | Maviray.Pdf: time | allocated | size | MigraDoc: time | allocated | size | Time, MigraDoc ÷ Maviray.Pdf |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Invoice | 0.984 ms ± 0.035 | 1.16 MB | 18,928 B | 2.640 ms ± 0.143 | 2.31 MB | 51,583 B | 2.69 |
| Report | 141.5 ms ± 2.8 | 135.25 MB | 322,041 B | 131.6 ms ± 4.3 | 253.17 MB | 373,973 B | 0.93 |
| Table | 419.0 ms ± 17.6 | 307.31 MB | 245,686 B | 700.3 ms ± 66.5 | 331.59 MB | 205,754 B | 1.67 |
| Catalogue | 1,290.6 ms ± 7.7 | 589.21 MB | 24,123,807 B | 6,066.9 ms ± 119.8 | 4,394.52 MB | 24,138,402 B | 4.70 |

- **Against MigraDoc:** the library is faster in the invoice, the table and the catalogue. In the report MigraDoc is 7% faster: the library kerns and ligates every line and tallies its words, and MigraDoc does neither. The two were level in P3.5's run, which did the same work; the library's report is slower since, as the comparison below shows. The library allocates less in each scenario.
- **The guard in CI** measured the library's allocations on Linux, on the same code, in run [50633363352](https://github.com/Maviray/pdf/actions/runs/50633363352), on #209's head, `1754da0`, whose tree is `0999b22`'s: invoice 1,226,184, report 141,812,272, table 322,505,712 and catalogue 617,832,136 bytes.

## P3's gate

Each scenario's time and size come from this run, and its allocations from CI's guard.

| Scenario | Time: target, run | Allocated: target, CI | Size: target, run | Verdict |
| --- | --- | --- | --- | --- |
| Invoice | 1.12 ms, 0.984 ms | 1,339,035 B, 1,226,184 B | 20,900 B, 18,928 B | pass |
| Report | 168 ms, 141.5 ms | 155,738,933 B, 141,812,272 B | 355,000 B, 322,041 B | pass |
| Table | 461 ms, 419.0 ms | 349,650,779 B, 322,505,712 B | 271,000 B, 245,686 B | pass |
| Catalogue | 1,620 ms, 1,290.6 ms | 679,632,360 B, 617,832,136 B | 26,600,000 B, 24,123,807 B | pass |

**P3 meets its targets.** The times are under their targets by 12% for the invoice, 16% for the report, 9% for the table and 20% for the catalogue. The table's margin is the narrowest, as the spec's risk expected.

## Against P3.5's run

| Scenario | Time | Allocated | Size |
| --- | --- | --- | --- |
| Invoice | 0.891 → 0.984 ms, +10% | 1.15 → 1.16 MB | the same |
| Report | 133.8 → 141.5 ms, +6% | 135.09 → 135.25 MB | the same |
| Table | 368.0 → 419.0 ms, +14% | 302.81 → 307.31 MB, +1.5% | the same |
| Catalogue | 1,293.5 → 1,290.6 ms | 589.24 → 589.21 MB | the same |

- **MigraDoc's times in the two runs:** the invoice from 2.467 to 2.640 ms, +7%; the report from 131.4 to 131.6 ms; the table from 689.6 to 700.3 ms, +2%; and the catalogue from 6,103.8 to 6,066.9 ms, -1%. So the machine ran as it did then, but for the invoice, where both libraries are slower.
- **The library's table and report are slower,** where MigraDoc's barely moved:
  - **the table,** from 368.0 to 419.0 ms, +14%, where MigraDoc's rose 2%. The 51 ms are more than the run's standard deviation, 17.6 ms. Its allocations rose 1.5%, and CI's guard figure from 317,509,816 bytes in P3.5's run to 322,505,712. Its margin to the target fell from 20% to 9%. The spec's risk measured it on 2026-12-17, on `748f9b2`, before 0.11.0's work: 431.5 ms, with an error of 20.3 ms. So the table was near this run's time before 0.11.0's work, and the two sessions' means differ by 12.5 ms, within that error. The gate is on the mean: the slowest of this run's 54 table iterations took 452.0 ms, 2% under the target;
  - **the report,** from 133.8 to 141.5 ms, +6%, where MigraDoc's held, at 131.4 and 131.6 ms. The 7.7 ms are more than the run's standard deviation, 2.8 ms. Its margin to the target fell from 20% to 16%.
- **What slowed them isn't measured.** It isn't the machine's load, since MigraDoc's times held. Between the two runs, the library changed from 0.7.0's engine to 0.11.0's, and the .NET runtime from 10.0.15 to 10.0.16, the SDK from 10.0.404 to 10.0.405, and Windows from build 9974 to 10251. A runtime's update can change the two libraries' times differently, so this run can't tell the library's changes from the updates.
- **The sizes are the same,** for both libraries, in all four scenarios.

## Where the scenarios differ

As in P3.5's runs: MigraDoc has no tally, so its report's footer has the page fields only, and it sets the report on 95 pages and the table on 97. It reads the catalogue's images from files written once per process, a time that isn't measured.

## Notes

- **BenchmarkDotNet's warnings:** it found a multimodal distribution in MigraDoc's table, and removed outliers in the library's invoice and in MigraDoc's invoice, table and catalogue, as in P3.5's runs.
- **The run** took 8 minutes and 32 seconds, then the sizes.
- **Comparing:** compare a later run only with a full run on this machine, with nothing else running.
