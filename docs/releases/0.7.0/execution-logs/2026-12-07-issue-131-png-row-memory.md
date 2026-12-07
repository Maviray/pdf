# #131 PNG row memory: execution log

Issue [#131](https://github.com/Maviray/pdf/issues/131). Plan: [2026-12-07-issue-131-png-row-memory.md](../plans/2026-12-07-issue-131-png-row-memory.md).

- **Approval:** the maintainer approved the fix on 2026-12-07 ("approved this fix before the 0.7.0").
- **The branch:** `feature/131-png-row-memory`, cut from `develop` at `1b70970`.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-07

- **The finding:** the png job of Fuzz [run 47729742289](https://github.com/Maviray/pdf/actions/runs/47729742289), on #130's last commit `2cfae20`, failed after 11 minutes with `OutOfMemoryException` in `PngRows.Read`. #130 was merged before anyone saw it.
  - **The file:** 99 bytes, a palette PNG with one row 268,435,458 pixels wide at 4 bits, 134 MB, and 18 bytes of zlib data.
  - **Reproduced** on `develop` at `1b70970` with a script: the call allocated 268,526,440 bytes, then refused the file as damaged. Under a 256 MiB heap limit, it threw `OutOfMemoryException`.
  - **Its age:** the reader has had it since #84, and v0.6.0 ships it. #130 changed no image code.
- **Task 1, refuse rows the data can't hold** (`05f5bcc`):
  - **Red:** `RowsTheDataCantHoldAreRefusedBeforeTheyAreAllocated` allocated 268,504,240 bytes, and 33,621,928 interlaced. `APngAsCompressedAsZlibGoesStillReads` passed, as planned.
  - **The corpus:** `finding-png-huge-row-little-data` replays and passes before the fix, as ruling 5 expected.
  - **Green:** the image and fuzz tests pass 241 of 243. The 2 skips are the timing tests, which run only optimized; in Release, they pass.
  - **Mutant:** with the bound at 1,024, `APngAsCompressedAsZlibGoesStillReads` fails with "ends before its last row". The file was restored and touched.
  - **The suite:** 2,793 of 2,801 in Debug. The 8 skips are the allocation and timing tests that run only optimized.
- **The review,** by one fresh reviewer, of the whole branch: no critical or important finding.
  - **What it verified:**
    - 1,032 to 1 is deflate's true maximum, since its shortest code is a bit. A PNG that reads inflates exactly its rows from at most its zlib data less 2 bytes, so none that reads today is refused.
    - Both cases of the new test fail without the fix, with the bytes above. The suite passes 2,801 of 2,801 in Release.
    - zlib's `SmallestSize` ratios are the same on Windows and on Linux, in a container: 1,026.17 to 1 at 4 MB, 1,028.01 at 16 MB and 1,028.53 at 64 MB.
    - The corpus file is the fuzz artifact, byte for byte.
    - The JPEG and EXIF readers allocate nothing from sizes their headers declare.
  - **Ruling: ruling 4's reason is corrected in the plan.** The driver runs in Docker on the maintainer's machine. The reason that holds is that the crash doesn't reproduce in one run, so libFuzzer can't minimise it. The reviewer's 30 runs under the 2 GiB limit, on Windows and on Linux, threw no `OutOfMemoryException`. No cost.
  - **Ruling: a refusal can still allocate before it inflates when the data's length could hold the rows.**
    - One row of 256 MiB behind 260,170 bytes of junk allocates 537,459,384 bytes before "isn't zlib data". A valid image at the decoded limit costs as much, so the limit (IM-02) bounds it, not this fix.
    - The reviewer's 30 runs under the 2 GiB limit threw nothing. The fuzzer's inputs, at most 4,096 bytes, now reach rows of 4.2 MB at most.
    - The cost: a host with under about 600 MB of heap can be run out of memory by a file of 260 KB or more, as it can by a valid image at the limit.
  - **Deferred minor: Review Focus 4 has no test that fires.**
    - `AZlibHeaderPngDoesntAllowIsDamaged`'s images have 15 bytes of rows. So with the bound moved above the zlib header's check, every image test still passes.
    - A large image with a bad header would then say "ends before its last row", where it says "isn't zlib data" now.
- **Task 2, the guide and the records:** the fuzzing guide's note on memory findings, this log, the plan, the release index, and two rows in P3.5's CI table for `2cfae20`'s runs, the failed fuzz run among them.
- **CI** on pull request [#132](https://github.com/Maviray/pdf/pull/132), on the records' commit:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47793897411](https://github.com/Maviray/pdf/actions/runs/47793897411) | `da63119` | Build passed: 2,827 of 2,827, the 4 new cases among them, 385 of 385 without ICU, and the allocation guard within its ceilings |
  | [47793897465](https://github.com/Maviray/pdf/actions/runs/47793897465) | `da63119` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 09:49 to 10:50 UTC, with no finding. `png` ran 130,738,003 inputs, from the corpus with the finding in it |
