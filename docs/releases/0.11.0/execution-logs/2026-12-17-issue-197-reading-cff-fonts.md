# #197 P3.24 Reading CFF fonts: execution log

Issue [#197](https://github.com/Maviray/pdf/issues/197). Plan: [2026-12-17-issue-197-reading-cff-fonts.md](../plans/2026-12-17-issue-197-reading-cff-fonts.md).

- **Approval:** the maintainer approved the plan on 2026-12-17 ("yes. proceed").
- **The branch:** `feature/197-reading-cff-fonts`, cut from `develop` at `46b4bef`, the merge of [#196](https://github.com/Maviray/pdf/pull/196).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `46b4bef`, in Release: 3,792 of 3,792, none skipped. The thirteen gate files match 0.10.0's hashes.

## 2026-12-17

- **Task 1, the CFF table** (`5e39dd3`):
  - **Red:** the three test classes failed to build, because there is no `Maviray.Pdf.Fonts.Cff` namespace. The product code had been written before this run; it was moved aside for the run and put back unchanged.
  - **What was built,** in `src/Maviray.Pdf/Fonts/Cff/`: `CffIndex`, `CffDict` and `CffDictEntry`, `CffCharset`, `CffFdSelect`, `CffFontDict` and `CffTable`. `CffTable.Read` reads the header; the Name, Top DICT, String, Global Subr and CharStrings INDEXes; the charset or the FDSelect; and each Font DICT with its Private DICT, its widths and its local subroutines. Every read spends the font's budget through a `FontTableReader`, and a damaged part throws `InvalidDataException` naming the part. The tests build their tables with `TestCffBuilder` and their programs with `TestCharString`.
  - **Green:** `CffIndexTests`, `CffDictTests` and `CffTableTests`, 72 of 72.
  - **Rulings:**
    - **The readers take a `FontTableReader`,** which carries the budget, not a span and a `ReadBudget` as the Interfaces block said. That follows the layout tables' readers, and keeps one path that spends.
    - **Six damage messages the plan didn't list:** a charset range past SID 65,535; an FDSelect range that starts past the last glyph; a DICT operator that runs past the DICT's end; Private DICT values that aren't a whole size and offset; a width entry of more than one value; and a `CharstringType` without a single value. Each is a damaged input that would otherwise be read out of range, or guessed.
    - **`TestCffBuilder` gained** `Names`, `Without`, `WithoutPrivate`, `PrivateEntry`, `SharePrivate`, and raw `Charset` and `FdSelect` bytes, which the damage rows need. `TheCountIsSpent` uses the Name INDEX, the part the plan left open.
  - **The mutants,** each restored by a reverse edit and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | An INDEX's falling offsets are accepted | `FallingOffsetsAreDamage` |
    | DICT form 29 is read as an Int16 | `ReadsEachIntegerForm`, and 30 others |
    | A real's `E-` is read as `E` | `ReadsARealNumber` |
    | `Subrs` counts from the table's start, not the Private DICT's | `ReadsSubroutinesAndWidths` and `ReadsACidKeyedFont` |
    | A format 2 charset range's `nLeft` is read as one byte | `ReadsEachCharsetFormat` |
    | The FDSelect's sentinel isn't checked | `EachDamagedPartThrowsNamingIt` |
    | A DICT spends none of the budget | `OverlappingPartsRunOutTheBudget` and `TheBytesAreSpent` |
  - **The suite:** 3,864 of 3,864 in Release. The thirteen gate files keep their hashes.
- **Task 2, loading CFF fonts** (`4480193`):
  - **Red:** the build failed, because there is no `FontOutlines`, and `TrueTypeFont` has no `Outlines` or `Cff`.
  - **What was built:**
    - `FontOutlines`, `TrueType` or `Cff`, and `TrueTypeFont.Outlines` and `Cff`. A font with a `CFF ` table needs `head`, `hhea`, `maxp`, `hmtx`, `cmap` and `CFF `, and neither `loca` nor `glyf`. Its `CFF ` table is read after `post`. A `CFF2` font without `CFF ` throws `NotSupportedException`, and `GetGlyphData` on a CFF font throws `InvalidOperationException`;
    - `FontRegistry.Add` still refuses a CFF font, naming it: "The font has CFF outlines (an OpenType .otf font), which aren't supported. Use a TrueType (.ttf) version of the font.";
    - the test fonts: Noto Serif Regular and Bold, and the cut Noto Sans CJK SC, with their licences. Each file's SHA-256 matched ruling 1's, on disk and as the staged blob. `make_test_fonts.py`, run on the full CJK font into an empty folder, printed `b051a361...` and exited 0. `.gitattributes` keeps the two licences' line endings.
  - **Green:** `CffFontTests`, `TrueTypeFontTests`, `FontRegistryTests`, `TestFontsTests` and `FontToolsAgreementTests`, 104 of 104. fontTools agrees with the parser on the three CFF fonts.
  - **Rulings:**
    - **`TestFonts` also gained `NotoSerifFilePath` and `NotoSansCjkFilePath`,** as it has `DejaVuFilePath`, so the checksum tests find the licences.
    - **The `CFF ` table is read after `cmap`, `OS/2` and `post`,** as ruling 9's "then" has it, so a font damaged in both reports the other table first.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | A CFF font needs `loca` and `glyf` | `LoadsANameKeyedCffFont`, and 14 others |
    | The `CFF2` refusal is gone | `EachRefusalNamesTheFont` |
    | The registry's refusal is gone | `RegisteringACffFontStillThrows` |
    | The `CFF ` table is read for one glyph fewer than `maxp` gives | `NotoSerifLoads`, and 11 others |
  - **The suite:** 3,891 of 3,891 in Release. The thirteen gate files keep their hashes.
- **Task 3, glyph programs** (`bace90f`):
  - **Red:** the build failed, because there is no `CharStringFlattener`, `GetCffPrograms` or `FontTools.CheckPrograms`.
  - **What was built:**
    - `CharStringFlattener`, which writes a glyph's Type 2 program flat: its width from `hmtx`, then its operators with every subroutine call written in, its hints and masks as given, and one `endchar`. Operands are copied as written, a 16.16 one included. The limits are 48 operands, 96 stems, calls 10 deep, 65,535 bytes a program and 262,144 bytes read a glyph. A call's budget is 16 bytes a byte of the table, 1,024 a glyph, and 262,144 more. Damage throws `InvalidDataException`, and an operator that computes `NotSupportedException`, each naming the glyph;
    - `CharStringOperand`, and `Type2Number`, which writes a value in its shortest form;
    - `TrueTypeFont.GetCffPrograms(glyphs)`, with one budget a call and its errors prefixed with the font's PostScript name;
    - `fonttools_check.py programs`, which compares each program with fontTools' own reading of the glyph, drawn through its pens, and `FontTools.CheckPrograms`.
  - **Green:** `CharStringFlattenerTests`, `CffProgramTests` and `CffFontToolsAgreementTests`, 129 of 129, then 130 with the row below. fontTools agrees on every glyph of the three test fonts.
  - **Rulings:**
    - **`OperandsBeforeTheFirstMaskAreItsVstems` gained a row:** seven stems and two implied `vstem`s, with the mask `0xFF 0x00`. The plan's row alone can't catch its mutant, since one stem and three both take one mask byte.
    - **`Type2PathTracker` is made in Task 4,** with its behaviour and its tests, not as an empty stub here.
    - **The width is settled at the first operator other than `callsubr`, `callgsubr`, `return` and `dotsection`,** so a width before a call carries into the subroutine's first operator, as fontTools' `T2WidthExtractor` reads it.
    - **The width is written at the program's start,** before the walk, not at the first operator. It comes first either way.
    - **A second mask's operands name its own operator:** "gives operands to a cntrmask after the first" for `cntrmask`, where the plan's message names `hintmask` only.
    - **Messages format numbers with the invariant culture,** through `FormattableString.Invariant`, since subroutine indexes can be negative.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | The bias changes at 1,239 subroutines, not 1,240 | `TheBiasFollowsTheCount` |
    | A call's index is written out | `SubroutinesAreWrittenIn`, and 29 others |
    | `endchar` in a subroutine returns from it | `EndcharInASubroutineEndsTheGlyph`, and the agreement |
    | The operands before the first mask aren't counted as stems | `OperandsBeforeTheFirstMaskAreItsVstems`'s new row, and the agreement |
    | The source's width is kept | `TheWidthIsTheAdvance` |
    | The width is written at `defaultWidthX` | `TheWidthIsTheAdvance` |
    | Every operand is written as an Int16 | `OperandsAreCopiedAsWritten`; the agreement passes, as the plan expected |
    | Calls are counted one deeper | `NestingTenDeepIsRead` |
    | A program of 65,535 bytes is refused | `AProgramOfTheLargestLengthIsRead` |
    | Each glyph has a budget of its own | `ACallsGlyphsShareABudget` |
  - **The suite:** 4,021 of 4,021 in Release. The thirteen gate files keep their hashes.
- **Task 4, accented glyphs** (`b2c5516`):
  - **Red:** the build failed, because there is no `StandardEncoding`.
  - **What was built:**
    - `StandardEncoding.Sid(code)`, the table of the CFF specification's Appendix B;
    - `Type2PathTracker`, which follows the current point through every path operator in 1/65,536 units: the line forms, the curve forms with their alternations and optional last operands, and `flex`, `hflex`, `hflex1` and `flex1`;
    - seac in the flattener. An `endchar` with four operands writes the glyph's own path, then the base at (0, 0) and the accent at (adx, ady), and one `endchar`. Each component's first move is rewritten as an `rmoveto` from the current point. No hints are written for an accented glyph. The components are found through the standard encoding and the charset, and each problem of ruling 15 throws its message;
    - `fonttools_check.py encoding`, and `FontTools.StandardEncodingSids`.
  - **Green:** `SeacTests`, `CffFontToolsAgreementTests` and `CharStringFlattenerTests`, 140 of 140. fontTools agrees on the standard encoding, and on a font of 25 accented glyphs over 25 bases, which between them use every path form.
  - **Rulings:**
    - **The accented glyph's own hints are removed after they are written,** by the ranges recorded as they were met, since a program isn't known to be accented until its `endchar`. Ruling 15 says only that they go.
    - **A count in the accented glyph's own path that fits no form is damage:** "builds an accented glyph, and its own rlineto has 3 operands, which isn't its form". Its last point places the base, and ruling 15 names the message only for a component.
    - **A component's first move whose `rmoveto` falls outside a Type 2 operand's range is damage:** "whose first move is outside a Type 2 operand's range". Ruling 15 doesn't name it, and no operand can write it.
    - **A code is a whole number by its value, not its form,** so a 16.16 operand of 65.0 is code 65, as fontTools reads it.
    - **`FontTools.StandardEncodingSids` came with the tests,** through `fonttools_check.py`'s new `encoding` command, since `TheStandardEncodingAgreesWithFontTools` needs it.
    - **A component's messages name the accented glyph's number first,** "glyph 3, whose program builds an accented glyph from glyph 1, ...", as ruling 15's examples do.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | The accent's move is rebased from (0, 0) | `AnAccentedGlyphHoldsBothOutlines`, and 8 others |
    | `hvcurveto` doesn't alternate | `AccentedGlyphsAgreeWithFontTools` |
    | `flex1` ends in the other direction | `AccentedGlyphsAgreeWithFontTools` |
    | The base's hints are kept | `TheComponentsHintsAndWidthsGo` |
    | Code 194 gives SID 124 | `TheStandardEncodingAgreesWithFontTools` and `AnAccentedGlyphHoldsBothOutlines`, and 11 others |
  - **The suite:** 4,040 of 4,040 in Release. The thirteen gate files keep their hashes.
- **Task 5, damage and fuzzing** (`a818a6b`):
  - **Red:** nine failed. The four new cases of `FuzzTargetsTests` and the four CFF cases of the damage tests threw "The font has CFF outlines, so it has no 'glyf' table.", since `ExerciseFont` asked a CFF font for its `glyf`; and `TheSeedsAreTheBuildersFiles` found the seeds missing.
  - **What was built:**
    - `ExerciseFont` on a CFF font (ruling 19). Each glyph's program is built alone, and a damaged glyph, or one that computes, refuses only itself. A program that builds is read token by token: at most 65,535 bytes, no `callsubr`, `callgsubr` or `return`, and one `endchar`, at its end. A break is a finding, `InvalidOperationException`. In place of the subset, the target returns whether all the programs build in one call;
    - two damage fonts. "cff name-keyed" has two global and two local subroutines, the second of each calling on, a hintmask after an implied `vstem`, a width, and A, acute and Aacute. "cff cid-keyed" has two Font DICTs, chosen by an FDSelect in format 3, a local subroutine in each, and a hintmask in a subroutine. Every truncation and every changed byte of both loads or throws a documented exception;
    - four seeds, written with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`: `seed-cff-name-keyed` and `seed-cff-cid-keyed`, 788 bytes each; `seed-noto-serif-regular.otf`, 343,916 bytes; and `seed-noto-sans-cjk-sc-cut.otf`, 97,016 bytes;
    - the fuzzing guide: CFF fonts, ruling 19's contract, and the four seeds.
  - **Green:** `DamagedFontTests`, `FuzzTargetsTests` and `FuzzCorpusTests`, 55 of 55, the replay of the four new seeds among them. A scratch test, deleted after, found that the font target accepts each of the four.
  - **Rulings:**
    - **The two refusal tests first check that glyph 2's program throws,** `InvalidDataException` or `NotSupportedException`, as `AFontWithADamagedGlyphIsExercisedToItsSubset` does, so the `false` they assert comes from the programs.
    - **The guide's list of seeds** names the two CFF damage fonts among the damage tests' files, and Noto Serif with the cut CJK font in one line.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | `ExerciseFont` builds no CFF program | `ACffFontWithADamagedProgramIsRefusedAtItsPrograms` and `ACffFontWithAComputingGlyphIsRefusedAtItsPrograms` |
    | The flattener writes a `callsubr` after each subroutine's body | `EveryFileKeepsTheContract` on the four CFF seeds, each with the target's finding, such as "glyph 1's program holds callsubr at byte 10"; the CFF cases of both damage tests; and `TheFontTargetBuildsEveryCffProgram` |
  - **The suite:** 4,052 of 4,052 in Release. The thirteen gate files keep their hashes.
- **The spec's risk of fonts that compute:** no test font uses an operator that computes. `EveryTestFontsGlyphBuilds` builds the programs of every glyph of the three in one call, and the font target builds them again from the seeds. Ruling 1 found none in the full CJK font either. The maintainer has named no other `.otf` file.
- **Task 6, the records:** this log; the plan; #196's two CI runs, in the 0.11.0 index's spec row; and the index's row for #197.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `46b4bef..b450f90`.
  - **What it verified,** in a worktree of its own:
    - the suite, 4,052 of 4,052 in Release, and the thirteen gate files' hashes;
    - 403,384 random changes, of one to eight bytes inside the `CFF ` table of each of the four CFF seeds, through the font target, for 150 seconds. 37,906 were accepted, the slowest took 56 ms, and nothing escaped the contract;
    - 4,000 fonts of random programs, with calls, masks, accented glyphs, extreme operands and widths. Every program that built passed the target's check, and nothing escaped;
    - 800 random accented glyphs, in four fonts, with paths in every form, 16.16 operands, paths and hints of their own, and widths on five-operand `endchar`s. fontTools 4.68.0 agreed on every one;
    - three mutants, named below, and timing probes.
  - **Critical:** none.
  - **Important:** seven damage paths added while building had no test, though the spec's done-when asks for tests of CF-01's and CF-02's error cases. One of them guards the contract. Without the range check on a component's first move, an accented glyph whose base starts 64,000 units from the glyph's own last point threw `ArgumentOutOfRangeException` from `Type2Number`, and every test still passed.
    - **Fixed** (`1b65a64`) with seven rows:
      - `CffTableTests.EachDamagedPartThrowsNamingIt`: a charset range past SID 65,535; a Private DICT entry of 1.5 and 100; and a `defaultWidthX` of two values;
      - `ACharstringTypeOtherThanTwoIsRefused`, now a theory: a `CharstringType` of two values;
      - `CffDictTests.AnEscapedOperatorCutShortIsDamage`: an escape whose second byte lies past the DICT, in the table;
      - `SeacTests.EachBrokenAccentThrows`: an `rlineto` of three operands in the accented glyph's own path, and a base placed too far.
    - **Red:** the code was right, so each row ran against a mutant that removes its guard, and each failed alone. Three found no exception, two another message, and two another exception: `IndexOutOfRangeException` for the DICT, and `ArgumentOutOfRangeException` for the base placed too far.
    - **Green:** the three classes, 84 of 84, and the suite, 4,059 of 4,059 in Release. The thirteen gate files keep their hashes.
  - **Rulings on what the reviewer set aside:**
    - **Stems declared after the first hintmask are damage,** though fontTools counts them. The Type 2 specification declares every stem before the first mask, so only a malformed program does this, and it is refused as documented.
    - **A hintmask with no stems has no bytes,** and operands before a later mask are damage, where fontTools counts again. Only a malformed program has such a mask.
    - **Operand counts are checked only where the tracker needs them** (ruling 16), so a malformed first operator, such as `x rmoveto`, becomes another valid program. A valid program is copied unchanged, and nothing escapes the contract.
    - **Some written numbers are computed, not copied:** a 16.16 width from a real `nominalWidthX`, and the 16.16 moves that place a component. Ruling 13 keeps CF-01's intent, that nothing is formatted on one platform and read on another.
    - **A `nominalWidthX` that isn't a multiple of 1/65,536** gives a width less than 1/65,536 off `hmtx`'s. No viewer draws the difference, and P3.25's validation owns the width's tolerance.
    - **Until P3.25, registering a damaged or unusual `.otf`** throws the loader's `InvalidDataException` before the registry's refusal. Both are documented, and the state exists only on `develop`.
    - **The call's budget** of 16 bytes a byte of the table, 1,024 a glyph and 262,144 more stands. Ruling 1 measured real fonts at no more than twice their table.
    - **The new test fonts aren't in `THIRD-PARTY-NOTICES.md`,** which lists what the packages ship. The test fonts ship in no package, and carry their licences beside them, as DejaVu Sans does.
    - **About 1.2 MB of fonts and seeds,** two seeds the same files as two test fonts, is ruling 19's choice of real fonts as seeds.
    - **Operands before `dotsection` are damage,** even when one is a width. `dotsection` takes no width, so only a malformed program does this.
    - **The FDSelect's fill and the charset search for each accented glyph** grow with the ranges and the glyphs: 62 ms for 65,535 ranges, and 337 ms for 65,000 accented glyphs in one call, both within the budget.
  - **Minors, for the maintainer:**
    1. **Two shapes of accented glyph have no test,** though both are right: an accented glyph with hints of its own, and a width on a five-operand `endchar`. `DropHints` as a no-op, and an `endchar` that takes a width only with one operand, both survive every test. Both shapes are common in fonts converted from Type 1, and no test font has an accented glyph.
    2. **The font target's pass over the glyphs one by one** gives each glyph a budget of its own. A crafted table of 65,535 glyphs, about 660 KB, could take about 10.5 seconds, over the fuzz workflow's limit of 10, a false hang. The library's call for all glyphs refuses the same font in 14 ms.
    3. **When a call's budget runs out, the message names the font but not the glyph,** against CF-01's "naming the font and the glyph". Ruling 12 chose the reader's message, and `ACallsGlyphsShareABudget` pins it.
    4. **Task 1's code was written before its tests,** and moved aside for the red run, as this log records.
    5. **Nits:** `CffTable.TopDict` and `GlobalSubrs` have no XML summary; the comment on `CffTable.Offset` says "base" for the parameter `origin`; `CffDict.ReadReal` allocates an array of two for each byte; and "has CharstringType with no single value" reads awkwardly.
- **CI** on pull request [#202](https://github.com/Maviray/pdf/pull/202). It changes `src/Maviray.Pdf/Fonts/**`, the fuzz harness and its corpus, so Fuzz runs beside Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49964513222](https://github.com/Maviray/pdf/actions/runs/49964513222) | `a36238d` | Build passed, restoring veraPDF and Mustang from the cache: 4,085 of 4,085, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,818,400, table 322,540,064, catalogue 617,836,128. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |
  | [49964513228](https://github.com/Maviray/pdf/actions/runs/49964513228) | `a36238d` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 03:04 to 04:05 UTC, with no finding. The `font` target started from its thirteen seeds, the four CFF seeds among them, and ran 1,684,176 inputs |
  | [49972933235](https://github.com/Maviray/pdf/actions/runs/49972933235) | `a7060fe` | Build passed, on the CI record: 4,085 of 4,085, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,814,432, table 322,448,392, catalogue 617,827,312 |
  | [49972933497](https://github.com/Maviray/pdf/actions/runs/49972933497) | `a7060fe` | Fuzz passed, on the CI record: `font`, `jpeg` and `png` each an hour, from 04:06 to 05:07 UTC, with no finding. The `font` target ran 1,237,001 inputs from its thirteen seeds |
- **The review's minors, fixed** at the maintainer's request ("merged. fix these five minors in a follow-up pull request"), after #202 merged as `03efb62`, on `feature/197-review-minors`, cut from that merge. The baseline on `03efb62`, in Release: 4,059 of 4,059, and the thirteen gate files keep their hashes.
  - **An accented glyph's own hints and width** (minor 1, `e20908c`). `TheSeacGlyphsOwnHintsGo` gives the accented glyph hints of its own, in each stem form, with a mask before its path and one in the middle of it, and wants them gone. `TheSeacGlyphsOwnWidthGoes` gives a width before the four operands, and wants the advance in its place.
    - **Red:** the code was right, so each ran against a mutant. `DropHints` doing nothing failed the four hint rows. An `endchar` that takes a width only with one operand failed the width test. Removing one span, from the first hint to the last, failed only the row with a mask in the middle of the path.
    - **Green:** `SeacTests`, 24 of 24.
  - **The font target's glyphs share one budget** (minor 2, `e340ab1`). `ExerciseEachProgram` builds each glyph's program alone from one budget, the one a call for all the glyphs has, and says how many built. The fuzzing guide says so.
    - **Red:** `TheFontTargetsGlyphsShareOneBudget` gives two glyphs that each build alone, and together run out the four glyphs' budget. With the pass extracted unchanged, a budget for each glyph, it failed: 4 built, not 3.
    - **Green:** `FuzzTargetsTests`, `FuzzCorpusTests` and `DamagedFontTests`, 56 of 56, and the fuzz project builds.
    - **The timing,** on a font of 65,535 glyphs, each reading about 260,000 bytes through two subroutines, with a table of 657,689 bytes. A scratch probe, deleted after, measured:
      - 12,542 ms for a budget per glyph, all of them building;
      - 258 ms for one budget, 300 of them building;
      - 408 ms for the whole font target, which refuses the font.
    - **Ruling:** the pass builds each glyph through `CharStringFlattener`, not `GetCffPrograms`, since only the flattener takes a budget, and the library's API stays as it is. The call for all the glyphs still goes through `GetCffPrograms`. Cost if wrong: a fault in `GetCffPrograms`' handling of a one-glyph call escapes the target; `CffProgramTests` still covers that call.
  - **Running out a call's budget names the glyph** (minor 3, `d5a437a`), as CF-01 asks. The flattener spends the call's budget itself, beside the glyph's own limit: "has glyph 2, whose program reads past its call's budget of N bytes, which it shares with the call's other glyphs".
    - **Red:** `ACallsGlyphsShareABudget`, wanting that message, failed with the reader's.
    - **Green:** the CFF program, damage and fuzz tests, 211 of 211.
  - **Task 1's tests, each seen failing** (minor 4, `f74bec3`). Task 1's code was written before its tests, so its red run showed only that the tests didn't build. To show what a test-first red run would have, 55 mutants of Task 1's code ran against its three test classes, 77 cases, in a worktree of their own, each restored and touched after:
    - five mutants each turned off every guard of one reader: `CffIndex`, `CffDict`, `CffCharset`, `CffFdSelect` and `CffTable`. The other 50 changed one value or step each;
    - every one of the 77 cases failed against at least one mutant;
    - 13 mutants failed no case, and the INDEX that reads only each offset's low byte was caught only by two tests about something else, whose fonts have large INDEXes.

    Each of those 14 now fails a new test, and only that test:

    | Mutant | Fails |
    | --- | --- |
    | An INDEX offset's low byte only is read | `EachByteOfAnOffsetCounts`, for offset sizes 2, 3 and 4 |
    | Form 29 reads past the DICT unchecked | `ANumberCutShortIsDamage`, now a theory, its form 29 row |
    | Forms 247 to 250 read past the DICT unchecked | its form 247 row |
    | Forms 251 to 254 read past the DICT unchecked | its form 251 row |
    | A format 1 charset range's count is read as two bytes | `AFormat1RangesCountIsOneByte` |
    | The charset spends nothing | `EachPartsCountIsSpent`, its charset row |
    | The expert charsets are the identity | `TheExpertCharsetsFindNoGlyph`, which also wants no glyph by its own number |
    | An expert charset's SIDs are 1 | `TheExpertCharsetsFindNoGlyph`, which also wants a SID of 0 |
    | A format 3 FDSelect range gives only its first glyph | `AnFdSelectRangeCoversItsGlyphs` |
    | The FDSelect in format 0 spends nothing | `EachPartsCountIsSpent`, its format 0 row |
    | The FDSelect in format 3 spends nothing | `EachPartsCountIsSpent`, its format 3 row |
    | A font without a charset entry gets an expert charset | `ACharsetLeftOutIsIsoAdobe` |
    | A width left out of the Private DICT is 1 | `WidthsLeftOutAreZero`, through `TestCffBuilder.WithoutWidths` |
    | The Name INDEX is read at byte 4, whatever the header's size | `ALongerHeaderIsSkipped` |

    - **Green:** the three classes, 91 of 91.
  - **The nits** (minor 5, `51b846b`):
    - a `CharstringType` of other than one value throws `InvalidDataException`, "gives CharstringType 2 values in its Top DICT, not 1", as a `defaultWidthX` of two values does. Its row moved to `EachDamagedPartThrowsNamingIt`, where it failed with the old `NotSupportedException`;
    - `CffTable.TopDict` and `GlobalSubrs` have XML summaries, and the comment on `Offset` names its parameter, `origin`;
    - `CffDict.ReadReal` reads each byte's two nibbles in a loop, with no array for each byte. With the nibbles swapped, `ReadsARealNumber` fails three rows;
    - **Green:** the CFF table, DICT, INDEX, font and agreement tests, 106 of 106.
    - **Ruling:** a `CharstringType` of two values is damage, not unsupported. CF-01's table refuses a `CharstringType` that isn't 2 with `NotSupportedException`, and a single value other than 2 still gets it. Two values break the CFF specification's form for the entry, which CF-01 calls damage, and Task 1's rulings already listed it among the damage messages. Cost if wrong: such a font throws `InvalidDataException` in place of `NotSupportedException`; both are documented, and both refuse it.
  - **The suite:** 4,079 of 4,079 in Release, with no warnings: the baseline's 4,059, and 20 new cases. The thirteen gate files keep their hashes.
- **CI** on pull request [#203](https://github.com/Maviray/pdf/pull/203), for the fixed minors. It changes the fuzz harness, so Fuzz runs beside Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50011785594](https://github.com/Maviray/pdf/actions/runs/50011785594) | `89b355c` | Build passed, restoring veraPDF and Mustang from the cache: 4,105 of 4,105, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,809,736, table 322,451,648, catalogue 617,844,232. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |
  | [50011785685](https://github.com/Maviray/pdf/actions/runs/50011785685) | `89b355c` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 08:36 to 09:37 UTC, with no finding. The `font` target started from its thirteen seeds and ran 2,050,353 inputs |
  | [50023852851](https://github.com/Maviray/pdf/actions/runs/50023852851) | `d67911c` | Build passed, on the CI record: 4,105 of 4,105, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,915,080, table 322,560,336, catalogue 617,831,616 |
  | [50023852804](https://github.com/Maviray/pdf/actions/runs/50023852804) | `d67911c` | Fuzz passed, on the CI record: `font`, `jpeg` and `png` each an hour, from 09:45 to 10:46 UTC, with no finding. The `font` target ran 1,348,514 inputs from its thirteen seeds |
