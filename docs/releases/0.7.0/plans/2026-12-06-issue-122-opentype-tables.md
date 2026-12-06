# P3.2 OpenType layout tables: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** read a font's GDEF, its GSUB `liga` ligatures, its GPOS `kern` pair adjustments and its legacy `kern` table, on first use and safely, in agreement with fontTools, so P3.3 and P3.4 can shape with them. Nothing draws differently yet.

**Architecture:**
- **A new folder, `src/Maviray.Pdf/Fonts/Layout/`,** namespace `Maviray.Pdf.Fonts.Layout`, all internal. It holds:
  - OpenType's common formats: coverage, class definitions, and the script, feature and lookup lists with their extensions;
  - a reader per table: `GlyphDefinitionTable`, `GlyphSubstitutionTable`, `GlyphPositioningTable` and `LegacyKerningTable`;
  - the lookups P3.3 and P3.4 apply, `PairAdjustmentLookup` and `LigatureLookup`, each with its `LookupFilter`;
  - `FontLayout`, which reads them all and ignores a damaged table, and which `TrueTypeFont.Layout` builds on first use.
- **The tests** build each table with small builders, sweep damaged copies, and check six real fonts against fontTools.
- **The font fuzz target** reads the layout, and applies each lookup to a fixed text.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; fontTools 4.68.0 locally, and Ubuntu's `python3-fonttools` in CI; SharpFuzz and libFuzzer, through the existing harness.

**Spec:** [P3 Kerning, ligatures and benchmarks](../specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md), decisions OT-01 and OT-02, and the reading half of KL-03. Work item [#122](https://github.com/Maviray/pdf/issues/122). Branch `feature/122-opentype-tables`, cut from `develop` at `ba64109`.

## Global Constraints

- **The tables are untrusted input** (NFR-10, OT-02):
  - every offset, count and range that a reader follows is checked against its table;
  - a reader throws nothing but `InvalidDataException`, and never reads outside the font;
  - no reader allocates more than a small multiple of its table's bytes.
- **Nothing draws differently.** No caller uses the layout before P3.3 and P3.4. The nine gate files keep the SHA-256 values that P3.1's log lists, and `PublicApi.txt` doesn't change.
- **Loading costs no more than in 0.6.0** (OT-01): `TrueTypeFont.Load` reads no layout table.
- **The process rules hold:** one type per file, tests first, `TreatWarningsAsErrors`, and clean-room: the OpenType specification only, and no shaper's source. Each task ends with one commit, with the subject `#122 <summary>`. The records are the last commit.

## Rulings made while planning

The facts below were measured with fontTools 4.68.0, through throwaway scripts, on the fonts at `ba64109`.

1. **Where it lives:**
   - the code in `src/Maviray.Pdf/Fonts/Layout/`;
   - the tests in `tests/Maviray.Pdf.Tests/Fonts/Layout/`, namespace `Maviray.Pdf.Tests.Fonts.Layout`.

   Every reader takes the existing `FontTableReader`, so its errors read "The '<tag>' table … ." like every other font table's.
2. **The test fonts' tables:**

   | Font | GSUB `liga` lookups | GPOS `kern` lookups | GDEF | Legacy `kern` |
   | --- | --- | --- | --- | --- |
   | Noto Sans Regular, Bold | 41, flag 0x0008. Its set for `f`, in order: `f_f_l`, `f_f_i`, `fi`, `fl`, `f_f` | 0, 2 and 3. The feature lists them as 0, 3, 2. 0 is type 8, so it is skipped. 2 and 3 are type 2, flag 0x0008, formats 1 and 2, value formats 4 and 0 | 1.2: glyph classes, and 6 mark glyph sets | None |
   | Noto Sans Italic, BoldItalic | 39, flag 0 | The same | The same | None |
   | DejaVu Sans | 18, flag 0, in `latn` only. `arab`'s 17 and 19 aren't read | DFLT's 15 and `latn`'s 14 and 15, so 14 and 15. Type 2, format 2 | 1.0: glyph classes and mark attachment classes | Version 0: one horizontal format-0 subtable of 2,727 pairs, sorted. It isn't used, because GPOS has `kern` |
   | DejaVu Sans Bold | 17, flag 0. Its 19 ligatures include none of `f` | 13 and 14 | 1.0 | 1,538 pairs |

   - **Non-zero pairs under KL-02's rule:** Noto Sans Regular 64,659, Bold 64,753, Italic 67,077 and BoldItalic 67,139; DejaVu Sans 2,727, and Bold 1,538.
   - **The second glyph:** no pair gives it an advance.
   - **DejaVu's `DFLT` default language system** has a required feature, which isn't `liga`.
   - **Speed:** fontTools takes about 3 seconds per Noto face.
3. **Which lookups** (OT-01):
   - **What is read:** the default language systems of `DFLT`, `latn`, `cyrl` and `grek`, with their features and their required feature, and the features with the tag.
   - **The lookups:** without duplicates, in ascending order, which is the lookup list's order. Noto's `kern` therefore applies 2 then 3.
   - **What isn't read:** language systems and other scripts.
   - **A table has a `kern` feature** when one of these systems names one, whatever its lookups' types. The legacy table is used only when GPOS has no `kern` feature, has no GPOS, or has one ignored as damaged.
4. **Strict reading,** as `cmap`'s is:
   - the glyphs and ranges in coverage tables, class definitions, pair sets and the legacy pairs must rise strictly;
   - a format-2 coverage's `startCoverageIndex` must equal the number of glyphs before its range;
   - `pairSetCount` and `ligatureSetCount` must equal their coverage's count;
   - a class from ClassDef1 must be below `class1Count`, and one from ClassDef2 below `class2Count`.

   Any break is damage. The cost if wrong: a font that breaks these rules isn't kerned or ligated, and KL-03's diagnostic says so.
5. **Glyph ids:** an input glyph past the font's glyph count is allowed, and never matches a text's glyph. A ligature glyph past it is damage.
6. **Extensions:**
   - An extension (GSUB 7, GPOS 9) is format 1, with an Offset32 from its own start, which must lie in the table.
   - Its type is its lookup's type. A lookup whose extensions disagree, or point to another extension, is damage.
   - A lookup whose type, past any extension, isn't 4 in GSUB or 2 in GPOS is skipped.
7. **Value records:**
   - Only XAdvance is used, from value format bit 0x0004.
   - A record's size is two bytes for each set bit among the low eight. Bits 0xFF00 are reserved, and ignored, as fontTools ignores them.
   - Device offsets aren't followed.
8. **Within a pair lookup, the first subtable that applies decides** (KL-02):
   - format 1 applies when its pair set lists the second glyph;
   - format 2 applies when its coverage holds the first glyph.

   `TryGetAdjustment` says whether one applied, and gives both glyphs' advances.
9. **Ligatures:**
   - The lookup's first subtable with a matching ligature decides. Within its set, the first ligature in the font's order wins. Noto lists the longest first.
   - A ligature matches consecutive glyphs only, and only glyphs its lookup's filter doesn't ignore. Ligatures skip nothing (KL-02), so `f`, a mark and `i` stay three glyphs.
   - A ligature of more than 16 components is skipped (OT-02's bound). One of 0 components is damage.
10. **The lookup flags** (OT-01): `LookupFilter.Ignores(glyph)`, with GDEF's glyph classes.
    - Flag 0x0002 ignores a base (class 1), 0x0004 a ligature (2), and 0x0008 a mark (3).
    - Under 0x0010, a mark not in the lookup's mark filtering set is ignored. This wins over the attachment type.
    - Under a non-zero 0xFF00, a mark of another attachment class is ignored.
    - RightToLeft (0x0001) has no effect, and classes 0 and 4 are never ignored.
    - Without GDEF, nothing is ignored. A mark filtering set that GDEF doesn't have holds no glyph.
11. **GDEF:**
    - Major version 1 is read; any other is damage. A minor version of 2 or more has mark glyph sets.
    - What isn't read, and so isn't checked: the attachment list, the caret list, and version 1.3's item variation store.
12. **The legacy `kern` table:**
    - **Versions:** version 0 (a uint16) is read. Apple's version 1, whose first uint16 is 1, isn't read, and isn't damage. Any other version is damage.
    - **Subtables read:** version 0, horizontal (bit 0), not minimum (bit 1), not cross-stream (bit 2), format 0. Others are skipped by their length.
    - **A format-0 subtable's extent** comes from `nPairs`, not from its length field, which overflows past 10,922 pairs.
    - **Values:** those of the subtables read add up, in order. One with the override bit (bit 3) replaces the sum so far.
    - **When it is read:** only when it is used (ruling 3), so an unused damaged table raises nothing.
13. **`FontLayout`** (KL-03's reading half):
    - **The order:** it reads GDEF, then GSUB and GPOS with it, then `kern` if ruling 3 calls for it.
    - **A table that throws `InvalidDataException`** is ignored as a whole, and its tag goes to `IgnoredTables`, in the order GDEF, GSUB, GPOS, `kern`. Without GDEF, the filters ignore nothing.
    - **Any other exception escapes.** It is a bug.
    - **First use:** `TrueTypeFont.Layout` is a `Lazy<FontLayout>` with `ExecutionAndPublication`, so it is read once, on first use, by one thread, and shared.
    - **The diagnostic** itself is P3.3's.
14. **Agreement with fontTools** (OT-02): `fonttools_check.py layout <font>` prints JSON:
    - `kernLookups` and `ligaLookups`: the lookups ruling 3 selects, of the types ruling 6 reads;
    - `pairs`: every non-zero pair, summed over the `kern` lookups under rulings 7 and 8, as `[first, second, firstAdvance, secondAdvance]`;
    - `legacy`: the `kern` table's pairs, if it has one, used or not, as `[left, right, value]`;
    - `ligatures`: for each lookup, and each ligature its sets list, ruling 9's result on exactly that ligature's glyphs, as `[lookup, [glyphs], ligature, length]`;
    - `gdef`: the glyph classes, the attachment classes and the mark sets.

    The test compares every pair of glyphs, in parallel, every listed sequence, and every glyph's GDEF values. It covers Noto Sans in its four faces, and DejaVu Sans in its two.
15. **The fuzz target** (OT-02) applies each lookup to a fixed text, `AVATAR Toffee Waffle office affluent fjord Ту ТА Τά`, and to glyphs 0 to 63, as P3.3's and P3.4's shaping will:
    - the ligatures at each position;
    - the kerning over each pair its filter doesn't skip;
    - the legacy table over each pair;
    - GDEF's classes for each glyph.

    It checks that each ligature lies below the glyph count, and takes 1 to 16 glyphs, no more than remain. P3.3 and P3.4 switch it to their shaping.
16. **The seeds:**
    - **`seed-layout` and `seed-legacy-kern`:** the damage tests' two new fonts, from their builders;
    - **`seed-dejavu-sans.ttf`:** DejaVu Sans, 757,076 bytes, under the driver's 1 MiB, for its legacy table.

## Review Focus

1. **Memory.** A pair adjustment of 65,535 by 65,535 classes with value formats 0, or a coverage range from 0 to 65,535, holds no values. Reading either allocates less than 1 MB (Tasks 1 and 4).
2. **Two threads** reading a font's layout for the first time get one `FontLayout`, and no exception (Task 7).
3. **A lookup naming a mark filtering set that GDEF doesn't have:** its marks are ignored, and nothing throws (Task 2).
4. **A legacy subtable of 11,000 pairs,** whose length field overflowed, is read whole, and so is the subtable after it (Task 6).
5. **Glyph ids past the font's count:** an input one reads, and a ligature glyph is damage (Task 5).

---

### Task 1: Coverage and class definitions

**Files:**
- Create:
  - `src/Maviray.Pdf/Fonts/Layout/CoverageTable.cs` and `ClassDefinitionTable.cs`;
  - in the tests' `Fonts/Layout/`: `CoverageTableTests.cs`, `ClassDefinitionTableTests.cs`, and `TestLayoutBytes.cs`, a static class of big-endian writers that later tasks extend.

**Interfaces:**
- Produces:
  - `CoverageTable.Read(FontTableReader table, int offset)`, `int IndexOf(ushort glyph)`, which gives −1 outside, and `int Count`;
  - `ClassDefinitionTable.Read(FontTableReader table, int offset)`, `ClassDefinitionTable.Empty`, `ushort ClassOf(ushort glyph)` and `ushort HighestClass`;
  - the test helpers `TestLayoutBytes.Coverage(params ushort[] glyphs)`, `CoverageRanges(params (ushort Start, ushort End, ushort StartIndex)[] ranges)`, `ClassDefinition(ushort startGlyph, params ushort[] classes)` and `ClassRanges(params (ushort Start, ushort End, ushort Class)[] ranges)`.

- [ ] **Step 1: the failing tests,** each reading through a `FontTableReader` tagged `GPOS`:
  - **Format 1:** `[3, 7, 9]` gives indices 0, 1 and 2, and −1 for 0, 5, 8, 10 and 65,535. `Count` is 3.
  - **Format 2:** ranges `(10, 12, 0)` and `(20, 20, 3)` give 10 → 0, 12 → 2 and 20 → 3, and −1 for 13, 19 and 21. `Count` is 4.
  - **`AWideRangeIsntExpanded`:** a range from 0 to 65,535 gives 65,535 → 65,535, and reading it allocates less than 1,024 bytes, by `GC.GetAllocatedBytesForCurrentThread`.
  - **Refused, each with `InvalidDataException`:**
    - format 3, with the message `The 'GPOS' table has a coverage of format 3, which isn't 1 or 2.`;
    - format-1 glyphs `[7, 7]` and `[9, 7]`;
    - a range whose start is above its end;
    - overlapping ranges, and ranges out of order;
    - a wrong `startCoverageIndex`;
    - every truncation of a valid coverage.
  - **Class definitions, format 1:** start 5 with classes `[1, 0, 2]` gives 5 → 1, 6 → 0, 7 → 2, and 0 for 4 and 8. `HighestClass` is 2.
  - **Format 2:** ranges `(10, 12, 1)` and `(20, 21, 3)` give 11 → 1, 15 → 0 and 21 → 3. `HighestClass` is 3.
  - **`Empty`:** class 0 for every glyph, and `HighestClass` 0.
  - **Refused:** formats 0 and 3, ranges out of order or overlapping, a start above its end, and every truncation.
  - **Expected:** a build failure on the new types.
- [ ] **Step 2:** implement both readers, storing glyph arrays and ranges, never one entry per glyph of a range.
- [ ] **Step 3: the tests pass:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Fonts.Layout"`.
- [ ] **Step 4:** commit `#122 read OpenType coverage and class definitions`.

### Task 2: GDEF and the lookup filter

**Files:**
- Create: `GlyphDefinitionTable.cs` and `LookupFilter.cs` in `Fonts/Layout/`; `GlyphDefinitionTableTests.cs`, `LookupFilterTests.cs` and `TestGdefBuilder.cs` in the tests.

**Interfaces:**
- Consumes: Task 1's readers.
- Produces:
  - `GlyphDefinitionTable.Read(ReadOnlySpan<byte> gdef)`, `ushort GlyphClass(ushort glyph)`, `ushort MarkAttachmentClass(ushort glyph)` and `bool IsInMarkSet(ushort set, ushort glyph)`;
  - `readonly struct LookupFilter(ushort flags, ushort markFilteringSet, GlyphDefinitionTable? definitions)`, with `ushort Flags` and `bool Ignores(ushort glyph)`;
  - the test helper `TestGdefBuilder`: `GlyphClasses(params (ushort Glyph, ushort Class)[])`, `MarkAttachmentClasses(params (ushort Glyph, ushort Class)[])`, `MarkSet(params ushort[] glyphs)`, which adds one set a call, `Version(ushort major, ushort minor)` and `Build()`.

- [ ] **Step 1: the failing tests:**
  - **Version 1.0:** classes 1 to 4, each read, and 0 for a glyph without one. The attachment classes are read.
  - **Version 1.2, with two mark sets:** each set's members. Set 2, which it doesn't have, holds no glyph.
  - **Version 1.3:** read, with its variation store offset not followed.
  - **A class definition offset of 0:** class 0 for every glyph.
  - **Refused:**
    - version 2.0, with the message `The 'GDEF' table has version 2.0, which isn't 1.x.`;
    - mark glyph sets of format 2;
    - a set's coverage offset outside the table;
    - a truncated header.
  - **`LookupFilter`, as ruling 10 says:**
    - without GDEF, flags 0x001E ignore nothing;
    - 0x0002 ignores class 1 only, 0x0004 class 2 only, and 0x0008 class 3 only;
    - 0x0300 keeps a mark of attachment class 3, ignores a mark of class 2, and keeps a base;
    - 0x0010 with set 0 keeps a mark in the set, and ignores one outside it, even under an attachment type that would keep it;
    - 0x0010 with set 5, which GDEF doesn't have, ignores every mark (Review Focus 3);
    - 0x0001 alone ignores nothing, and 0x000E never ignores classes 0 and 4.
  - **Expected:** a build failure.
- [ ] **Step 2:** implement.
- [ ] **Step 3: the tests pass,** with Task 1's command.
- [ ] **Step 4:** commit `#122 read GDEF and the lookup flags`.

### Task 3: Scripts, features and lookups

**Files:**
- Create: `LayoutCommon.cs`, a static class, and `LayoutLookup.cs` in `Fonts/Layout/`; `LayoutCommonTests.cs` and `TestLayoutTable.cs`, a builder of GSUB and GPOS tables, in the tests.

**Interfaces:**
- Consumes: `FontTableReader`.
- Produces:
  - `int[] LayoutCommon.SelectLookups(FontTableReader table, string featureTag, out bool hasFeature)`: ascending, without duplicates;
  - `LayoutLookup LayoutCommon.ReadLookup(FontTableReader table, int lookupIndex, ushort extensionType)`;
  - `readonly record struct LayoutLookup(int Index, ushort Type, ushort Flags, ushort MarkFilteringSet, int[] SubtableOffsets)`. `Type` is the type behind any extension, and the offsets are from the table's start;
  - the test helper `TestLayoutTable`, with:
    - `Feature(string tag, ushort[] lookups, params string[] scripts)`, in the scripts' default language systems;
    - `LanguageFeature(string script, string language, string tag, ushort[] lookups)`;
    - `RequiredFeature(string script, string tag, ushort[] lookups)`;
    - `Lookup(ushort type, ushort flags, params byte[][] subtables)`, and an overload with a mark filtering set;
    - `Version(ushort minor)` and `Build()`;
    - with `TestLayoutBytes.Extension(ushort type, byte[] subtable)`.

- [ ] **Step 1: the failing tests:**
  - **`TheDefaultSystemsOfTheFourScriptsAreRead`:**
    - `kern` in `DFLT` names `[0]`, in `latn` `[3, 2]`, in `cyrl` `[5]` and in `grek` `[2]`;
    - in `arab` it names `[7]`, and in `latn`'s language `TRK` `[6]`;
    - the selection is `[0, 2, 3, 5]`, with `hasFeature` true.
  - **`ARequiredFeatureCounts`:** `latn`'s required `kern` names `[4]`, and its feature `[1]`, which gives `[1, 4]`. A required feature of another tag doesn't count.
  - **No feature:** a table with only `mark` gives `[]` and false. One with `kern` only under `arab` gives the same.
  - **`AFeatureWithNoLookupsIsStillAFeature`:** `kern` naming `[]` gives `[]` and true.
  - **Versions:** 1.1 is read, with its feature variations ignored. 2.0 is refused.
  - **Indices past their lists, refused:**
    - a feature index past the feature count;
    - a lookup index past the lookup count, with the message `The 'GPOS' table names lookup 9 in its 'kern' feature, past its 4 lookups.`
  - **`ReadLookup`:**
    - its flags, its mark filtering set under 0x0010, and its subtables' offsets from the table's start;
    - a type-9 extension of a type-2 subtable gives type 2, and the inner subtable's offset.
  - **Extensions refused:**
    - an extension that points to another extension;
    - two extension types in one lookup;
    - an extension offset outside the table;
    - extension format 2.
  - **Expected:** a build failure.
- [ ] **Step 2:** implement, as rulings 3 and 6 say.
- [ ] **Step 3: the tests pass.**
- [ ] **Step 4:** commit `#122 read OpenType scripts, features and lookups`.

### Task 4: GPOS pair adjustments

**Files:**
- Create in `Fonts/Layout/`:
  - `GlyphPositioningTable.cs` and `PairAdjustmentLookup.cs`;
  - `IPairAdjustmentSubtable.cs`, with `PairSetSubtable.cs` (format 1) and `ClassPairSubtable.cs` (format 2);
  - `ValueFormat.cs`, which holds a record's size and its XAdvance's place.
- Tests: create `GlyphPositioningTableTests.cs`. Extend `TestLayoutBytes` with helpers for both formats, with any value formats.

**Interfaces:**
- Consumes: Tasks 1 to 3.
- Produces:
  - `GlyphPositioningTable.Read(ReadOnlySpan<byte> gpos, GlyphDefinitionTable? definitions)`, `bool HasKerning` and `IReadOnlyList<PairAdjustmentLookup> KerningLookups`;
  - `PairAdjustmentLookup`: `int Index`, `LookupFilter Filter`, and `bool TryGetAdjustment(ushort first, ushort second, out short firstAdvance, out short secondAdvance)`.

- [ ] **Step 1: the failing tests.** The glyphs are A = 1, V = 2, W = 3, T = 4, o = 5 and X = 6.
  - **Format 1:** pairs (A, V) −80 and (A, W) −60. (A, V) gives −80, 0 and true. (A, X) and (V, A) give false.
  - **Format 1 with value formats 0x00FF:** every field is set. Only each record's XAdvance is taken, for each glyph.
  - **Format 2:**
    - coverage {A, T}; ClassDef1 A → 1, T → 2; ClassDef2 V → 1, o → 2;
    - the values: class 1 with class 1 is −70, class 2 with class 1 is −20, and class 2 with class 2 is −40;
    - (A, V) gives −70, and (T, o) −40;
    - (A, o) gives 0 and true: the subtable applies, because its coverage holds A;
    - (V, A) gives false.
  - **The first subtable decides:** a format-2 subtable that covers A with zero values, then a format-1 subtable with (A, V) −80. (A, V) gives 0 and true. In the other order, it gives −80.
  - **Extensions:** a type-9 extension of each format reads the same.
  - **Skipped types:**
    - `kern` naming lookups 0 (type 8) and 1 (type 2) gives `KerningLookups` `[1]`, and `HasKerning` true;
    - with type 8 alone, it gives `[]`, and `HasKerning` still true.
  - **The filter:** lookup flag 0x0008 with a GDEF makes `Filter.Ignores(mark)` true.
  - **Reserved bits:** a value format with bit 0x0100 set reads its records by the low bits.
  - **Refused:**
    - `pairSetCount` different from the coverage's count;
    - pair records that don't rise;
    - subtable format 3;
    - a class from ClassDef1 at or past `class1Count`, and one from ClassDef2 at or past `class2Count`;
    - records past the table's end;
    - every truncation.
  - **`AHugeClassMatrixWithoutValuesHoldsNothing`** (Review Focus 1): 65,535 by 65,535 classes with value formats 0 read, allocating less than 1 MB. A covered first glyph gives 0, 0 and true.
  - **Expected:** a build failure.
- [ ] **Step 2:** implement, as rulings 6 to 8 say. A value matrix stores only the XAdvances its bytes hold.
- [ ] **Step 3: the tests pass.**
- [ ] **Step 4:** commit `#122 read GPOS pair adjustments`.

### Task 5: GSUB ligatures

**Files:**
- Create: `GlyphSubstitutionTable.cs`, `LigatureLookup.cs` and `LigatureSubtable.cs` in `Fonts/Layout/`; `GlyphSubstitutionTableTests.cs` in the tests.
- Extend `TestLayoutBytes` with `Ligatures(params (ushort[] Components, ushort Ligature)[] ligatures)`. It groups them by first glyph, keeping their order.

**Interfaces:**
- Consumes: Tasks 1 to 3.
- Produces:
  - `GlyphSubstitutionTable.Read(ReadOnlySpan<byte> gsub, GlyphDefinitionTable? definitions, int glyphCount)` and `IReadOnlyList<LigatureLookup> LigatureLookups`;
  - `LigatureLookup`: `int Index`, `LookupFilter Filter`, and `bool TryMatch(ReadOnlySpan<ushort> glyphs, out ushort ligature, out int length)`, which matches at `glyphs[0]`.

- [ ] **Step 1: the failing tests.** The glyphs are f = 1, i = 2, l = 3, a mark = 4, fi = 10, fl = 11, ff = 12, ffi = 13, ffl = 14 and f+mark = 15, of 20.
  - **One ligature:** `[1, 2]` and `[1, 2, 3]` give 10 over 2. `[1]`, `[2, 1]` and `[]` give false.
  - **Order:**
    - the set `ffl, ffi, fi, fl, ff`: `[1, 1, 2]` gives 13 over 3, `[1, 1]` 12 over 2, and `[1, 1, 3]` 14 over 3;
    - the set `ff, ffi`: `[1, 1, 2]` gives 12 over 2, because the first in order wins.
  - **Two subtables:** the first covers f and holds only fl, and the second holds fi. `[1, 2]` gives 10, from the second, and `[1, 3]` gives 11, from the first.
  - **The filter**, with flag 0x0008 and a GDEF that makes 4 a mark:
    - `[1, 4, 2]` gives false;
    - with the ligature f+mark, `[1, 4]` gives false.
    - With flag 0, `[1, 4]` gives 15.
  - **Length:** a ligature of 17 components never matches, while the table's others still do. One of 16 matches.
  - **Glyphs past the count** (Review Focus 5): a component glyph 500 reads.
  - **Extensions and other types:** a type-7 extension reads the same. A `liga` lookup of type 1 is skipped.
  - **Refused:**
    - ligature glyph 20, with the message `The 'GSUB' table makes ligature glyph 20, past the font's 20 glyphs.`;
    - a component count of 0;
    - `ligatureSetCount` different from the coverage's count;
    - a ligature substitution of format 2;
    - every truncation.
  - **Expected:** a build failure.
- [ ] **Step 2:** implement, as rulings 5, 6 and 9 say.
- [ ] **Step 3: the tests pass.**
- [ ] **Step 4:** commit `#122 read GSUB ligatures`.

### Task 6: The legacy `kern` table

**Files:**
- Create: `LegacyKerningTable.cs` in `Fonts/Layout/`; `LegacyKerningTableTests.cs` and `TestKernBuilder.cs` in the tests.

**Interfaces:**
- Produces:
  - `LegacyKerningTable? LegacyKerningTable.Read(ReadOnlySpan<byte> kern)`, null for Apple's version 1, and `short Adjustment(ushort left, ushort right)`;
  - the test helper `TestKernBuilder`, with:
    - `Subtable(ushort coverage, params (ushort Left, ushort Right, short Value)[] pairs)`;
    - `RawSubtable(ushort coverage, byte[] body)`;
    - `Version(uint headerVersion)`, and `Build()`.

    Its length fields are true, modulo 65,536.

- [ ] **Step 1: the failing tests:**
  - **Horizontal format 0:** (A, V) −80 gives −80. (V, A) and unknown pairs give 0.
  - **Skipped:**
    - a vertical subtable (coverage 0x0000);
    - a minimum one (0x0003);
    - a cross-stream one (0x0005);
    - a format-2 one (0x0201) with a body.

    Their pairs give 0, and a format-0 subtable after them is still read.
  - **Values:** two subtables with (A, V) −50 and −30 give −80. A third with the override bit (0x0009) and −10 gives −10.
  - **`AnOverflowedLengthIsntTrusted`** (Review Focus 4): a subtable of 11,000 pairs, with the subtable after it. Each of its pairs, and the next subtable's, is read.
  - **Apple's version 1** (`0x00010000`) gives null.
  - **Refused:**
    - version 2;
    - pairs out of order, and a duplicate pair;
    - `nPairs` past the table's end;
    - every truncation.
  - **Expected:** a build failure.
- [ ] **Step 2:** implement, as ruling 12 says.
- [ ] **Step 3: the tests pass.**
- [ ] **Step 4:** commit `#122 read the legacy kern table`.

### Task 7: The font's layout, on first use

**Files:**
- Create: `FontLayout.cs` in `Fonts/Layout/`; `FontLayoutTests.cs` in the tests.
- Modify: `src/Maviray.Pdf/Fonts/TrueTypeFont.cs`, which gains `Layout`.

**Interfaces:**
- Consumes: Tasks 2 and 4 to 6.
- Produces:
  - `FontLayout.Read(TrueTypeFont font)`;
  - `FontLayout`'s members:
    - `GlyphDefinitionTable? GlyphDefinitions`;
    - `IReadOnlyList<PairAdjustmentLookup> KerningLookups`;
    - `LegacyKerningTable? LegacyKerning`;
    - `IReadOnlyList<LigatureLookup> LigatureLookups`;
    - `IReadOnlyList<string> IgnoredTables`;
  - `TrueTypeFont.Layout`, a `FontLayout`.

- [ ] **Step 1: the failing tests:**
  - **The real fonts**, as ruling 2's table says:
    - **Noto Sans Regular:** `KerningLookups` `[2, 3]`, `LigatureLookups` `[41]`, `GlyphDefinitions` read, `LegacyKerning` null, and nothing ignored. Italic gives `[39]`.
    - **DejaVu Sans:** `[14, 15]` and `[18]`, with `LegacyKerning` null.
    - **DejaVu Sans Bold:** `[13, 14]` and `[17]`.
  - **Built fonts:**
    - with no layout table, everything is empty, and nothing is ignored;
    - `kern` without GPOS: `LegacyKerning` is read;
    - a GPOS whose only feature is `mark`, with a `kern` table: `LegacyKerning` is read;
    - a GPOS whose `kern` names only a type-8 lookup, with a `kern` table: `LegacyKerning` isn't read.
  - **Damaged tables:**
    - a damaged GPOS with a `kern` table: `IgnoredTables` `["GPOS"]`, `LegacyKerning` read, and no `KerningLookups`;
    - a damaged GDEF with valid GSUB and GPOS under flag 0x0008: `["GDEF"]`, both read, and their filters ignore nothing;
    - a damaged GSUB: `["GSUB"]`, and no ligature lookups;
    - all four damaged, with `kern` used: `["GDEF", "GSUB", "GPOS", "kern"]`;
    - a damaged `kern` while GPOS kerns: it isn't read, and nothing is ignored.
  - **Loading:**
    - a font whose GPOS is garbage loads, and its `Layout` names GPOS;
    - `Layout` gives the same instance twice;
    - 16 threads that first read a newly loaded font's `Layout` together all get one instance (Review Focus 2).
  - **Expected:** a build failure.
- [ ] **Step 2:** implement, as rulings 3 and 13 say.
- [ ] **Step 3: the tests pass.** The whole suite passes too, in Release, with the validators required.
- [ ] **Step 4:** commit `#122 read a font's layout tables on first use`.

### Task 8: The fuzz target, the damage sweep and the seeds

**Files:**
- Modify:
  - `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`;
  - in the tests: `Fonts/DamagedFontTests.cs`, `Fuzz/FuzzCorpusTests.cs` and `Fuzz/FuzzTargetsTests.cs`;
  - `docs/qa/guides/fuzzing.md`.
- Create: `seed-layout`, `seed-legacy-kern` and `seed-dejavu-sans.ttf` in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/font/`.

**Interfaces:**
- Consumes: `TrueTypeFont.Layout`, and Task 7's members.
- Produces: `(int Ligatures, int KernedPairs) FuzzTargets.ExerciseLayout(TrueTypeFont font)`, which `ExerciseFont` calls first. It throws `InvalidOperationException` when a result breaks ruling 15's contract.

- [ ] **Step 1: the failing tests:**
  - **`DamagedFontTests`** gains the kinds `layout` and `legacy kern`, so its truncation and byte-change sweeps reach the tables:
    - `layout` has GDEF with a mark set, GSUB with a `liga` lookup of each kind, plain and extended, and GPOS with both formats, one extended;
    - `legacy kern` has a `kern` table of two subtables, and no GPOS.
  - **`TheFontTargetShapesTheFixedText`:** on Noto Sans Regular, `ExerciseLayout` forms at least 4 ligatures, and kerns at least 5 pairs.
  - **The seeds:** `FuzzCorpusTests.Seeds` gains DejaVu Sans. `TheSeedsAreTheBuildersFiles` fails on the three missing seeds.
  - **Expected:** a build failure, then the seed test's failure.
- [ ] **Step 2:** implement `ExerciseLayout`, as ruling 15 says. Write the seeds with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, as the fuzzing guide says. The guide's list of seeds gains the three.
- [ ] **Step 3:** run `dotnet build tests/Maviray.Pdf.Fuzz -c Release`.
  - **Expected:** no warnings.
- [ ] **Step 4: the suite passes,** with the corpus replay and both sweeps.
- [ ] **Step 5:** commit `#122 fuzz the layout tables`.

### Task 9: Agreement with fontTools

**Files:**
- Modify: `tests/Maviray.Pdf.Tests/Validation/fonttools_check.py`, which gains `layout`; `Validation/FontTools.cs`, which gains `LayoutDump Layout(string fontPath)`.
- Create: `Validation/LayoutDump.cs`, and `Fonts/Layout/OpenTypeAgreementTests.cs`.

**Interfaces:**
- Consumes: `TrueTypeFont.Layout`, and `LegacyKerningTable.Read` for the `kern` table, used or not.

- [ ] **Step 1:** write the `layout` command, as ruling 14 says, and `OurLayoutAgreesWithFontTools(string font)`, over the six fonts. Each difference is listed, as `OurParserAgreesWithFontTools` lists them. The pairs are compared with `Parallel.For` over the first glyph.
- [ ] **Step 2: the test passes,** with fontTools required.
  - **Expected:** it passes, since Tasks 4 to 7 exist. Record its time. If it takes more than 15 seconds, rule on it.
- [ ] **Step 3: mutants,** each failing the test:
  - a format-2 subtable that doesn't apply when its classes give 0;
  - a ligature set read in reverse;
  - GDEF's attachment classes read from its glyph classes.
- [ ] **Step 4:** commit `#122 check the layout tables against fontTools`.

### Task 10: Records

**Files:**
- Create: `docs/releases/0.7.0/execution-logs/<date>-issue-122-opentype-tables.md`.
- Modify: `docs/releases/0.7.0/README.md`.

- [ ] **Nothing draws differently:**
  - the nine gate files that the suite writes keep the SHA-256 values P3.1's log lists;
  - `PublicApi.txt` is unchanged.
- [ ] **The index:** #122 in review, with its plan and its log.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the agreement test's time;
  - the CI runs, and the fuzz workflow's hour per target, with no finding;
  - the review.
- [ ] **Commit** `#122 record P3.2`, with this plan. Open the pull request into `develop`, and record its CI runs.
