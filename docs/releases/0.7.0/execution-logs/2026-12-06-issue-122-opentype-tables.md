# P3.2 OpenType layout tables: execution log

Issue [#122](https://github.com/Maviray/pdf/issues/122). Plan: [2026-12-06-issue-122-opentype-tables.md](../plans/2026-12-06-issue-122-opentype-tables.md).

The maintainer approved the plan on 2026-12-06. The branch `feature/122-opentype-tables` is cut from `develop` at `ba64109`. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-06

- **Task 1, coverage and class definitions** (`2a5303b`):
  - **Red:** a build failure on the new types.
  - **Green:** 24 of 24, a range from 0 to 65,535 allocating under 1 KB.
- **Task 2, GDEF and the lookup filter** (`c5657aa`):
  - **Red:** a build failure.
  - **Green:** 46 of 46.
- **Task 3, scripts, features and lookups** (`4e32445`):
  - **Red:** a build failure.
  - **Green:** 62 of 62.
  - **Ruling: features are read once each, however often the language systems name them.** Otherwise 32,000 repeats of a feature of 32,000 lookups take a billion steps, against OT-02's bounded work. `AFeatureNamedOverAndOverIsReadOnce` pins it: with the dedupe removed it failed, at 4,225 ms. No cost.
  - **Ruling: the test builder's `Version` takes the major version too,** since refusing version 2.0 needs it. No cost.
- **Task 4, GPOS pair adjustments** (`edb6e7c`):
  - **Red:** a build failure.
  - **Green:** 82 of 82.
  - **Ruling: each layout table has a read budget.** Offsets that repeat or overlap could make a small table read gigabytes, against OT-02 and the plan's constraint on allocations.
    - `ReadBudget` allows four entries for each of the table's bytes, and 4,096 more.
    - Every reader spends its counts first, through `FontTableReader.Spend`.
    - The six test fonts' GPOS tables spend 0.07 to 0.21 entries per byte.
    - The cost: a font whose parts repeat about 20 times more than these loses that table, with KL-03's diagnostic.
  - **Ruling: a pair set that several glyphs share at one offset is read once.** fontTools' compiler shares identical pair sets, and charging each glyph would spend a legitimate font's budget. No cost.
  - **Ruling: a format-2 subtable's records follow its header,** as OpenType places them. The plan's helper note put them last. No cost.
  - **Ruling: `GlyphPositioningTable.ReadPairSubtable` is internal and static,** so the truncation sweep can read one subtable. No cost.
- **Task 5, GSUB ligatures** (`50722db`):
  - **Red:** a build failure.
  - **Green:** 95 of 95.
  - **Ruling:** `ReadLigatureSubtable` is the same kind of entry point, and a ligature set shared at one offset is read once. No cost.
- **Task 6, the legacy `kern` table** (`06867ac`):
  - **Red:** a build failure.
  - **Green:** 105 of 105.
  - **Mutant:** stepping over format-0 subtables by their length field failed only `AnOverflowedLengthIsntTrusted`.
  - **Ruling: a pair's summed value is clamped to 16 bits,** since `Adjustment` returns a `short`, as the plan's interface says. No cost in a real font.
- **Task 7, the font's layout, on first use** (`5f3fea7`):
  - **Red:** a build failure.
  - **Green:** 124 of 124, and the six real fonts read the lookups ruling 2 measured.
  - **The suite** passed 2,684 of 2,684 in Release, with every validator required.
- **Task 8, the fuzz target, the damage sweep and the seeds** (`a10e642`):
  - **Red:** a build failure, then `TheSeedsAreTheBuildersFiles` on the missing seeds.
  - **Green:**
    - the seeds `seed-layout`, `seed-legacy-kern` and `seed-dejavu-sans.ttf` are written;
    - on Noto Sans Regular, the target forms at least 4 ligatures and kerns at least 5 pairs of the fixed text;
    - the harness builds with no warnings;
    - the suite passed 2,693 of 2,693. The new sweeps add about 25 s.
- **Task 9, agreement with fontTools** (`9d6dece`):
  - **The result:** the six fonts agree with fontTools, in 11.5 s, fontTools included.
  - **The mutants:** two of the plan's failed all six fonts: a ligature set read in reverse, and GDEF's attachment classes read from its glyph classes.
  - **Ruling: the plan's third mutant is equivalent for these fonts,** so it passes the agreement test. It is "a format-2 subtable doesn't apply when its classes give 0", and each of these fonts' format-2 subtables is the last in its lookup.
    - It fails three unit tests, `TheFirstSubtableThatAppliesDecides` among them.
    - In its place, "XAdvance's place counted with its own bit" failed all six fonts.
    - No cost.
  - **Ruling: the script's kerning visits only the second glyphs of classes with a value,** keeping the first subtable's precedence. That takes a Noto face from 7.3 s to 1.8 s, and its pair counts stay the probe's. No cost.
- **Nothing draws differently:**
  - the nine gate files keep P3.1's SHA-256 values: `78781de5…`, `90b7fac5…`, `58c1f7f4…`, `25c3d2ce…`, `930f0d7e…`, `a9d5ee43…`, `061ee31c…`, `a3cc5705…` and `f272e754…`;
  - `PublicApi.txt` is unchanged.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with one critical finding, one important and five minor.
  - **It confirmed:**
    - the five Review Focus items, each one holding;
    - the readers match OpenType at the byte level, and the agreement test checks what it claims;
    - its 1.5 million random mutations of the real fonts' tables raised nothing but `InvalidDataException`.
- **Fixed** (`2bfdf55`), each test first:
  - **C1, repeated structures re-parsed.** A lookup whose 30,000 subtable offsets point to one subtable parsed it 30,000 times. A 60 KB GPOS kept 75 MB, 1,245 times its size, and a pair query walked 240,000 subtables, about 4 ms.
    - **The fix:**
      - a lookup keeps each subtable offset once;
      - a table read keeps the subtables it parsed by offset, and GDEF its mark sets' coverages;
      - every structure pays `ReadBudget.Structure`, 16 entries, beyond its count.
    - **Red, then green:** `ASubtableRepeatedInALookupIsReadOnce` for GPOS and GSUB, `ASubtableSharedByLookupsIsReadOnce`, `MarkSetsSharingOneCoverageReadItOnce`, `EachCoveragePaysAFixedCost` and `EachClassDefinitionPaysAFixedCost`.
    - **The reviewer's probe, rerun on the fix:**
      - about 1 KB kept, and 7 µs a pair;
      - its case of 30,000 lookups refused by the budget;
      - GDEF at 2 times its size;
      - 853,893 more mutations, with no finding.
  - **I1, repeated script records walked again.** 10,000 `latn` records pointing to one language system took 4.7 s from 191 KB.
    - **The fix:** each language system is read once, and its features are spent.
    - **Red, then green:** `RepeatedScriptRecordsAreReadOnce`, which took 1,052 ms before. The probe's case now takes 0 ms.
  - **The suite** passed 2,706 of 2,706. The six fonts spend at most 0.209 entries per byte, against 4 allowed.
  - **Ruling: `RepeatedPartsSpendTheReadBudget` became `PartsThatSubtablesShareSpendTheReadBudget`:** 2,000 distinct subtables share one coverage of 10,000 glyphs. Repeats are now read once, so the budget's test needs distinct structures. No cost.
  - **Ruling: a structure costs 16 entries beyond its count,** the reviewer's own figure. The worst case the probe found allocates about 22 times the table while reading it. The cost: a font of tens of thousands of tiny lookups or subtables loses that table, with KL-03's diagnostic.
- **Rulings on what the reviewer set aside:**
  - **OpenType's rule that a non-zero valueFormat2 consumes the second glyph** is set aside. KL-02 says each adjacent pair, no test font gives a second glyph an advance, and P3.3 owns the walk. The cost: a font with second-glyph values would also kern the pair after, which P3.3 can revisit.
  - **The union of the four scripts' lookups** is OT-01's decision. No cost here.
  - **The strict refusals** stand, as the plan's ruling 4 set them.
  - **Matching linear in the run times the lookups** is P3.3's and P3.4's. The walk for a pair is now bounded by its lookup's distinct subtables.
  - **Tests first** shows in the red runs above, one for each task, since each task is one commit.
  - **The DejaVu seed of 757 KB** stands. The corpus is files, and the driver takes up to 1 MiB.
- **Deferred minors:**
  - **Mutable lists:** `FontLayout` exposes `List<T>` as `IReadOnlyList`, so a caller could cast one back and change a shared layout. Arrays would close that.
  - **Kept exceptions:** `TrueTypeFont.Layout`'s `Lazy` keeps an exception it throws, so one out-of-memory error or bug breaks `Layout` for that font until the process ends.
  - **The legacy table's extent:** every format-0 subtable is stepped over by `nPairs`. fontTools trusts the length field unless the table has one subtable, so a padded subtable followed by another is refused here and read there.
  - **A long line:** the edited doc comment in `FuzzTargets.cs` runs to about 150 characters.
  - **Missing summaries:** `FontLayout.Read`, `GlyphDefinitionTable.Read`, `PairAdjustmentLookup.Filter` and `LigatureLookup.Filter` have none, unlike their neighbours.
- **The records** (`5837e25`): this log, the plan and the release index.
- **CI,** recorded in P3.3's branch, since #127 merged before its record, on pull request [#127](https://github.com/Maviray/pdf/pull/127), merged as `becbff1`, its tree that of `5837e25`:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47663415654](https://github.com/Maviray/pdf/actions/runs/47663415654) | `5837e25` | Build passed: 2,732 of 2,732, 331 of 331 without ICU, and the allocation guard within its ceilings, with figures unchanged |
  | [47663415732](https://github.com/Maviray/pdf/actions/runs/47663415732) | `5837e25` | Fuzz passed, finishing after the merge: `font`, `jpeg` and `png` each an hour, from 14:52 to 15:52 UTC, with no finding |
