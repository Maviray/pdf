# #131 PNG row memory: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the PNG reader refuses rows that its image data can't hold before it allocates them. A 99-byte file can then no longer make the call allocate 268 MB, or throw `OutOfMemoryException` under a heap limit.

**Architecture:** `PngRows.Read` already adds up every row's bytes before it inflates, and both the call's check and the decoder read through it. Deflate inflates at most 1,032 bytes from each byte, so rows that need more than 1,032 times the image data are damage. They are refused there, after the zlib header's check and before any stream or buffer.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform.

**Spec:** [P2 Images](../../0.4.0/specs/2026-12-03-p2-images-design.md):
- IM-02, the call's check;
- IM-09, the parsers' contract: a file is accepted, or refused with `InvalidDataException` or `NotSupportedException`.

Work item [#131](https://github.com/Maviray/pdf/issues/131), found by the png job of Fuzz [run 47729742289](https://github.com/Maviray/pdf/actions/runs/47729742289) on #130's last commit. The reader has had it since #84, and v0.6.0 ships it. Branch `feature/131-png-row-memory`, cut from `develop` at `1b70970`. The maintainer approved the fix on 2026-12-07 ("approved this fix before the 0.7.0").

## Global Constraints

- **Nothing that reads today is refused.** Every PNG the call accepts today still reads, with the same bytes, so the gate files keep their hashes.
- **The messages stay.** A zlib header PNG doesn't allow is still "isn't zlib data", and the decoded limit's `NotSupportedException` still comes first.
- **The process rules hold:** tests first, one type per file, `TreatWarningsAsErrors`. Each task ends with one commit, `#131 <summary>`.

## Rulings made while planning

1. **The bound is 1,032 to 1,** deflate's most. A length code and a distance code of a bit each give 258 bytes, and a literal costs at least a bit for one byte. The zlib wrapper's 6 bytes only loosen it.
   - **Measured** with .NET's zlib on zeros: `SmallestSize` reaches 1,026 to 1 on 4 MB and 1,028 to 1 on 16 MB. `Fastest` reaches 103.5 to 1.
2. **The check sits in `PngRows.Read`,** after `CheckZlibHeader`, so its message holds, and before the streams and buffers. `Finish` checks the decoded limit before it calls `Read`.
3. **The message is the existing "its image data ends before its last row",** since the data can't reach it.
4. **The finding isn't minimised,** a departure from IM-09's "every finding, minimised" and step 3 of the fuzzing guide. libFuzzer minimises a crash only while it reproduces, and this one doesn't in a single run: one read under the 2 GiB heap limit allocates 268 MB and refuses the file. The fuzzer's heap had grown for 11 minutes first. The file is 99 bytes, and it goes into the corpus as the fuzzer gave it, before the harness puts its CRCs right. (Corrected after the review: the plan first said the driver runs on Linux only, but Docker runs it on the maintainer's machine.)
5. **The replay isn't the red test.** Without a heap limit, the finding is refused today as damaged, after 268 MB. The red test is an allocation test: refusing it allocates under 1 MiB.

## Review Focus

1. **A PNG compressed almost as far as deflate can go** still reads. Task 1's second test is 1,028 to 1, so a bound of 1,024 would fail it.
2. **Interlaced images:** the passes' rows add up before the check, and the first test covers both.
3. **Image data split across `IDAT` chunks:** the bound counts the joined data.
4. **A zlib header that PNG doesn't allow** is still "isn't zlib data". `AZlibHeaderPngDoesntAllowIsDamaged` holds it for small images only, so the review left a large image's case as a deferred minor.
5. **The decoded limit** still throws `NotSupportedException` first (`TheLimitCountsRowsAndTheMask`).

---

### Task 1: Refuse rows the data can't hold

**Files:**
- Modify: `src/Maviray.Pdf/Imaging/PngRows.cs`
- Test: `tests/Maviray.Pdf.Tests/Imaging/PngImageTests.cs`
- Create: `tests/Maviray.Pdf.Tests/Fuzz/Corpus/png/finding-png-huge-row-little-data`, the finding's 99 bytes

- [ ] **Step 1: Write the failing tests** in `PngImageTests`, with a helper `Zlib(byte[] raw, CompressionLevel level)`:

  ```csharp
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void RowsTheDataCantHoldAreRefusedBeforeTheyAreAllocated(bool interlaced)
  {
      // The finding's shape: one row of 268,435,458 pixels at 4 bits, 134 MB, from 100 zeros of zlib data.
      var file = new TestPngBuilder(268_435_458, 1, 3, 4, interlaced).Palette((0, 0, 0))
          .ImageData(Zlib(new byte[100], CompressionLevel.SmallestSize)).Build();
      var before = GC.GetAllocatedBytesForCurrentThread();
      var error = Assert.Throws<InvalidDataException>(() => PngImage.Read(file));
      var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

      Assert.Equal(Damaged + "its image data ends before its last row.", error.Message);
      Assert.True(allocated < 1 << 20, $"Refusing it allocated {allocated:N0} bytes.");
  }

  [Fact]
  public void APngAsCompressedAsZlibGoesStillReads()
  {
      var zlib = Zlib(new byte[16_000_001], CompressionLevel.SmallestSize);
      Assert.True(16_000_001 > 1_024L * zlib.Length, $"The data is only {16_000_001.0 / zlib.Length:F1} to 1.");

      Assert.Equal(16_000_000, PngImage.Read(new TestPngBuilder(16_000_000, 1, 0, 8).ImageData(zlib).Build()).PixelWidth);
  }
  ```

- [ ] **Step 2: Run them.** Expected: the first fails on its allocation, 268 MB unlaced; the second passes.
- [ ] **Step 3: Add the finding to the corpus.** Expected: `EveryFileKeepsTheContract` passes on it, slowly (ruling 5).
- [ ] **Step 4: Implement** in `PngRows.Read`: `private const long MostInflatedPerByte = 1_032;` and, after the rows are added up, `if (rows > MostInflatedPerByte * zlib.Length) throw Damaged("its image data ends before its last row");`. Move the streams after it.
- [ ] **Step 5: Run the PNG and fuzz corpus tests.** Expected: all pass.
- [ ] **Step 6: Mutant.** With the bound at 1,024, `APngAsCompressedAsZlibGoesStillReads` fails. Restore it, and touch the file.
- [ ] **Step 7: Run the whole suite.** Expected: all pass, with the gate hashes unchanged.
- [ ] **Step 8: Commit** `#131 refuse PNG rows the image data can't hold before allocating them`.

### Task 2: The guide and the records

**Files:**
- Modify: `docs/qa/guides/fuzzing.md`, step 4 of "Fixing a finding": the replay has no heap limit, so a memory finding needs an allocation test of its own, as a timeout finding needs a timing test.
- Create: `docs/releases/0.7.0/execution-logs/2026-12-07-issue-131-png-row-memory.md`
- Modify: `docs/releases/0.7.0/README.md`: #125 merged in #130, and a row for #131.

- [ ] **Step 1: Write the guide's note, the log and the index.**
- [ ] **Step 2: Commit** `#131 record the PNG row fix`.
