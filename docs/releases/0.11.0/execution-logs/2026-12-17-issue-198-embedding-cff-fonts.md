# #198 P3.25 Embedding CFF fonts: execution log

Issue [#198](https://github.com/Maviray/pdf/issues/198). Plan: [2026-12-17-issue-198-embedding-cff-fonts.md](../plans/2026-12-17-issue-198-embedding-cff-fonts.md).

- **Approval:** the maintainer approved the plan on 2026-12-17 ("approved. proceed").
- **The branch:** `feature/198-embedding-cff-fonts`, cut from `develop` at `45e0b1d`, the merge of [#203](https://github.com/Maviray/pdf/pull/203).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `45e0b1d`, in Release: 4,079 of 4,079, none skipped. The thirteen gate files match 0.10.0's hashes.

## 2026-12-17

- **Task 1, the CFF program** (`9de03f8`):
  - **Red:** the build failed, because there is no `CffFontProgram`, `CffIndexWriter` or `CffDictWriter`.
  - **What was built:**
    - `CffIndexWriter`, whose `Write` writes an INDEX with the smallest offset size that holds its last offset, and whose `LengthOf` gives its length first;
    - `CffDictWriter`, which writes each integer in its shortest form, each offset in form 29, operand bytes as they are, and escaped operators;
    - `CffFontProgram.Build`, which writes ruling 6's program: ROS Adobe-Identity-0, the glyphs' programs from one call of `GetCffPrograms`, the Font DICTs the glyphs use in the order of their first glyph, and their Private DICTs without `Subrs`. A name-keyed source without a `FontMatrix` gets the default written out in the Top DICT, and the identity in its Font DICT. `WholeFontGlyphs` gives a whole font's glyphs, the document's first;
    - `CffTable.FontDictIndexOf`, which `FontDictOf` now uses;
    - `fonttools_check.py cid`, ruling 14's check, and `FontTools.CheckCidProgram`.
  - **Green:** `CffIndexWriterTests`, `CffDictWriterTests`, `CffFontProgramTests` and `CffFontToolsAgreementTests`, 56 of 56. fontTools agrees with the programs of every glyph of the three test fonts, in glyph order and reversed; with the accented font's; and with two sources with matrices of their own, one name-keyed and one CID-keyed.
  - **Rulings:**
    - **`TestCffBuilder` gained an opt-in `CidCharset()`,** which writes a CID-keyed table's charset from its glyphs' SIDs. fontTools can't read a CID-keyed table without a charset ("AttributeError: charset"), and the builder wrote none. It is opt-in, so P3.24's tests keep their bytes. It also gained `FontDictEntry`, for a Font DICT's own matrix.
    - **`CffIndexWriter` gained `LengthOf`,** a long, which `Write` shares. Ruling 8 sizes the program before its CharStrings INDEX is written, and one method means the size guard and the writer can't disagree.
  - **The mutants,** each restored by a reverse edit and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | The Font DICTs keep the source's order | `UsedFontDictsKeepTheOrderOfTheirFirstGlyph` |
    | `Subrs` is copied | `ThePrivateDictIsCopiedWithoutSubrs`, and the six cases of `EmbeddedProgramsAgreeWithFontTools` |
    | No default `FontMatrix` in the Top DICT | `WritesEachPartInOrder`, `TheFontBBoxIsCopiedAsWritten`, `AnAccentedFontsProgramAgreesWithFontTools`, and the four Noto Serif agreement cases |
    | The charset's `nLeft` is the glyph count less 1 | `TheCharsetIsOneRangeInFormatTwo` and `AGlyphForTwoCidsIsWrittenForEach` |
    | An INDEX's offset size holds its data's length, not the last offset | `TheOffsetSizeIsTheSmallestThatHolds`, for 256, 65,536 and 16,777,216 |
    | 107 isn't written in one byte | `WritesEachIntegerInItsShortestForm(107)` |
  - **The suite:** 4,130 of 4,130 in Release. The thirteen gate files keep their hashes.
- **Task 2, embedding CFF fonts** (`3a224f6`):
  - **Red:** six of six `EmbeddedCffFontObjectsTests` failed, since a CFF font took the TrueType path: `GetGlyphData` threw, and a whole font wrote seven objects. The six new cases of `FontDescriptorTests`, `ConformingFontTests` and `FontRegistryTests` failed too.
  - **What was built:**
    - `PdfName.CIDFontType0`, `CIDFontType0C` and `FontFile3`;
    - `EmbeddedFont.Write` for a CFF font: the program built first, `FontFile3` of subtype `CIDFontType0C` without `/Length1`, a `CIDFontType0` without `/CIDToGIDMap`, and five objects for a subset and a whole font alike. A TrueType font writes what it did;
    - `FontDescriptor` names `FontFile3`, and takes the ascent for a CFF font without `sCapHeight`;
    - `ConformingFont.Check` passes a CFF font at once;
    - `FontRegistry` registers a CFF font, and the docs of `Register` and `Document` name `.otf` fonts and glyphs that compute.
  - **Green:** `EmbeddedCffFontObjectsTests`, `FontDescriptorTests`, `ConformingFontTests`, `FontRegistryTests` and `EmbeddedFontObjectsTests`, 96 of 96.
  - **Ruling:** the plan expected the build to fail for want of `PdfName.FontFile3`. The tests check the written text and name no `PdfName` member, so they built, and the red was the twelve failures above. It is as strong a red.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | The `/CIDToGIDMap` is kept | `WritesTheFiveObjects`, `AWholeCffFontHasAllItsGlyphsAndNoTag` and `APdfAFileWritesACffFontAsAnyOther` |
    | `/Length1` is written | `FontFile3HoldsTheProgram` |
    | A whole CFF font is tagged | `AWholeCffFontHasAllItsGlyphsAndNoTag` |
    | `ConformingFont` checks a CFF font | `ACffFontPassesAtOnce`, `APdfAFileWritesACffFontAsAnyOther`, and `ADamagedGlyphFailsTheWrite(PdfA2b)` |
    | The registry refuses a CFF font | `ACffFontRegistersAsATrueTypeFontDoes`, for a path, bytes and a stream |
  - **The suite:** 4,139 of 4,139 in Release. The thirteen gate files keep their hashes.
- **Task 3, the outside checks** (`03e8d91`):
  - **Red:** the build failed, because `Qpdf` has no `FontFiles`.
  - **What was built:**
    - `Qpdf.FontFiles`, ruling 15's;
    - `EmbeddedCffFontValidationTests`: a line of Noto Serif and one of the cut CJK font pass qpdf, pdffonts, pdftotext and PDFium; fontTools reads each program out of the PDF and finds it as the source has it, with one Font DICT and four; and a whole font is embedded, untagged;
    - `CffFontDocumentTests`: a PDF/A-2b page in Noto Serif Regular and Bold and the cut CJK font passes veraPDF; its text copies out; poppler and PDFium draw "H" and U+4E2D at their size; its bytes are pinned, and the same on eight threads at once; and a glyph that can't be built fails the document, with PDF/A and without.
  - **Green:** the two classes, 12 of 12. The first run passed 11, `TheBytesArePinned` failing on its placeholder. The hash pinned, `331a1350...`, is the SHA-256 of the same page saved by the veraPDF test, whose prefix the failure showed.
    - **Ink** at 72 dpi: "H" in Noto Serif is 71 pixels high in poppler and 72 in PDFium, for 71.4 expected. U+4E2D is 92 in both, for 91.9.
    - **The programs** on the veraPDF page, for P3.28's bound on the CJK program: NotoSerif-Regular 2,197 bytes, NotoSerif-Bold 2,209, and NotoSansCJKsc-Regular 2,325.
  - **Rulings:**
    - **`EmbeddedFontValidationTests.OneLine` is internal,** so the CFF tests share it, and the two lines are constants of `EmbeddedCffFontValidationTests`, which `CffFontDocumentTests` uses too.
    - **The plan expected mutant 2 to fail `TheGlyphsDrawAtTheirSize` and veraPDF.** Both pass, because poppler, PDFium and veraPDF take a Font DICT without a `FontMatrix` as having none, not as a second default of 0.001. The mutant is still caught by fontTools and the pinned bytes, and the program keeps CF-03's identity matrix, the layout ruling 1 found passing everywhere.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | No default `FontMatrix` in the Top DICT, ruling 1's layout B | `APdfADocumentInCffFontsPassesVeraPdf`, on 6.2.11.5; `TheGlyphsDrawAtTheirSize`, with no ink on the page; `EachProgramAgreesWithFontTools(Noto Serif)`, on a `FontMatrix` of None; and `TheBytesArePinned` |
    | A name-keyed source's Font DICT has no identity matrix | `EachProgramAgreesWithFontTools(Noto Serif)` and `TheBytesArePinned` |
    | Every glyph's FDSelect entry is Font DICT 0 | `EachProgramAgreesWithFontTools(Noto Sans CJK)`, `APdfADocumentInCffFontsPassesVeraPdf`, on 6.2.11.5, and `TheBytesArePinned` |
  - **The suite:** 4,151 of 4,151 in Release. The thirteen gate files keep their hashes.
- **Task 4, fuzzing the embedded program** (`670172d`):
  - **Red:** the build failed, because `FuzzTargets` has no `CheckEmbeddedProgram`.
  - **What was built:**
    - on a CFF font, `ExerciseFont` keeps `ExerciseEachProgram`, and in place of P3.24's call for every glyph's program builds the embedded program of every glyph, under the name "Fuzz". `InvalidDataException` and `NotSupportedException` return false, as before;
    - `CheckEmbeddedProgram` reads a program that builds back with `CffTable.Read`, and needs it CID-keyed, with no global or local subroutines, and no more Font DICTs than its source. A read that throws, or a part that breaks one of these, is a finding: "the embedded program ...";
    - the fuzzing guide's CFF contract says so.
  - **Green:** `FuzzTargetsTests`, `FuzzCorpusTests` and `DamagedFontTests`, 59 of 59, the replay of the thirteen seeds among them.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | `CheckEmbeddedProgram` returns before it reads | `AnEmbeddedProgramThatDoesntReadBackIsAFinding` and `AnEmbeddedProgramWithMoreFontDictsIsAFinding` |
    | The FDSelect's sentinel is the glyph count less 1 | `EveryFileKeepsTheContract` on the four CFF seeds, each with the target's finding, such as "the embedded program doesn't read back: The 'CFF ' table has an FDSelect whose sentinel is 3829, not the glyph count 3830."; `TheFontTargetBuildsEveryCffProgram`, for both fonts; and `AnEmbeddedProgramThatReadsBackPasses` |
  - **The suite:** 4,154 of 4,154 in Release. The thirteen gate files keep their hashes.
- **The spec's risks:**
  - **Readers and CID-keyed CFF:** poppler, PDFium, pdffonts, qpdf and veraPDF read the programs of both kinds of source, and ruling 1 found the one layout of the matrices that all of them draw. The viewer check records the others.
  - **veraPDF's width check:** 6.2.11.5 passes on the PDF/A page in the three fonts, and fails, as it should, with ruling 1's layout B.
- **Task 5, the records:** this log; the plan; #203's two CI runs on its CI record, in the #197 log; and the 0.11.0 index's rows for #197 and #198.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `45e0b1d..9bb3023`.
  - **What it verified,** in a worktree of its own:
    - the suite, 4,154 of 4,154 in Release, and the thirteen gate files' hashes. `PublicApi.txt` is unchanged, and the fuzz project builds without warnings;
    - a mutant that writes the default `FontMatrix` for CID-keyed sources too, which five tests failed;
    - eight probes:
      - an em of 2,048 units without a matrix;
      - copied DICT values that are malformed;
      - a Private DICT that two Font DICTs share, and an empty one;
      - 65,535 glyphs that alternate between two Font DICTs, built in 61 ms and read by fontTools in 1.7 s;
      - the full Noto Sans CJK SC as a whole font: 17.5 MB in 302 ms, with 18 Font DICTs;
      - FreeType on the sources;
      - and a program of `.notdef` alone.
  - **Critical:** none.
  - **Important:**
    1. **A font whose em isn't 1,000 units, without a `FontMatrix`,** was embedded with the default scale of 0.001. But `/W` gives its widths at 1,000/unitsPerEm, and FreeType draws the source at 1/unitsPerEm. At 2,048 units, "A" drew at twice its size, 69 pixels for 34, and the PDF/A page failed veraPDF's 6.2.11.5. Ruling 6 had assumed the default.
       - **Fixed** (`76fad21`): a name-keyed source without a matrix gets [1/u 0 0 1/u 0 0] for an em of u units. So does a CID-keyed source of another em with no matrix in its Top DICT or its Font DICTs.
         - 1/u is written from integers. It is exact where a power of ten up to 10^14 is a multiple of u, which covers every em of twos and fives that `head` allows: 2,048 units give 48828125E-11. Otherwise it has ten digits.
         - For 1,000 units it is the default's bytes, so the test fonts' programs and the pinned bytes don't change.
       - **Tests:**
         - `ANameKeyedSourceWithoutAMatrixIsScaledByItsEm`, at 1,000, 2,048, 400 and 1,200 units;
         - `ACidKeyedSourceWithoutATopMatrixIsScaledByItsEm`;
         - `ProgramsOfAnotherEmAgreeWithFontTools`, whose oracle now expects 1/u;
         - `AFontOfAnotherEmDrawsAtItsSize` and `APdfAPageInAFontOfAnotherEmPassesVeraPdf`, at 2,048 and 1,200 units.
    2. **The values a program copies weren't checked.** A `FontMatrix` of one value or of six zeros, a `FontBBox` of three values, or a Private DICT entry that takes one value but gave none, all loaded. Each wrote a program that poppler couldn't create or veraPDF rejected. CF-01 calls such a DICT damage.
       - **Fixed** (`66f6ded`) in `CffTable.Read`, on loading, as CF-01 has it. A `FontMatrix`, in the Top DICT or a Font DICT, must have six values and a determinant that isn't 0. A `FontBBox` must have four values. Each Private DICT entry that takes one value must have one: `StdHW`, `StdVW`, `BlueScale`, `BlueShift`, `BlueFuzz`, `ForceBold`, `LanguageGroup`, `ExpansionFactor`, `initialRandomSeed` and the two widths. A break throws `InvalidDataException` naming the part. The fuzz target reads the embedded program back through the same reader, so it checks the program by the same rules.
       - **Tests:** six rows of `EachDamagedPartThrowsNamingIt`.
  - **Red:** 17 of 109 cases failed, each as expected:
    - the scale tests got the default's bytes, or no matrix;
    - fontTools found a Top DICT `FontMatrix` of 0.001, or none, where it expected 1/u;
    - poppler drew "A" 69 pixels high, not 34.2 or 58.3;
    - veraPDF failed 6.2.11.5-1;
    - the six damage rows threw nothing.
  - **Green:** the four classes, 109 of 109, and the suite, 4,174 of 4,174 in Release, with no warnings. The thirteen gate files keep their hashes.
  - **Rulings on the fixes:**
    - **The scale is computed, not copied.** The spec's constraint says that every number the program writes is an integer or a real copied from the source, "so no number is formatted on one platform and parsed on another". 1/u is written digit by digit from two integers, with no floating-point formatting, so the constraint's reason holds, but its letter doesn't. Cost if wrong: the spec's line needs amending, which is the maintainer's call.
    - **The checks run on loading, as CF-01 has them,** not when the program is built, as the reviewer proposed. A damaged font is refused when it is registered, and the fuzz target's read-back checks the same rules. Cost if wrong: a font with such a DICT can't be registered at all, though FreeType or poppler refuses it too.
    - **Arrays in the Private DICT, such as `BlueValues`, aren't checked,** since FreeType and poppler clamp them. Cost if wrong: a font with a malformed array writes a program that some reader rejects.
    - **A CID-keyed source of another em with a matrix in a Font DICT, but none in its Top DICT, is copied as it is,** since readers take the Font DICT's matrix as its whole scale. Cost if wrong: such a font draws at its Font DICT's scale, as those readers draw the source.
  - **Rulings on what the reviewer set aside:**
    - **A whole CFF font with a damaged or computing glyph anywhere** fails every document when it is written. Ruling 9 and the spec's risk accept this, and the message names the font and the glyph.
    - **`PaintType` and `StrokeWidth` aren't copied.** OpenType CFF fonts aren't stroked, and CF-03 lists what is copied.
    - **`/CapHeight` comes from the ascent** (ruling 11). Viewers read it only to substitute a font that isn't embedded.
    - **pdf.js, Acrobat and Preview** aren't checked here; the spec gives them to the release's viewer check.
    - **A whole font's program takes about ten times its size in transient memory,** mostly in P3.24's flattener. The memory is bounded, and P3.28's gate measures it.
    - **`Document`'s docs don't name the `InvalidOperationException` for too many CIDs.** TrueType's limit of 65,534 CIDs already throws it, so it isn't new in this item.
    - **fontTools 4.61.1, CI's version,** wasn't run on the `cid` command. The CI run shows whether it works.
  - **Minors, for the maintainer:**
    1. **A whole CFF font of 65,535 glyphs fails as soon as any glyph gets two CIDs,** as a space and a no-break space may. Ruling 8's message doesn't name the font, and `Document`'s docs don't name this cause.
    2. **No test pins ruling 6's copy of a Private DICT that two Font DICTs share.** The reviewer's probe found it right: it reads back, fontTools agrees, and poppler, PDFium and veraPDF pass.
    3. **`EmbeddedCffFontValidationTests.cs` has an unused `using System.Text`.**
    4. **The XML docs of `FontResources` and `PdfFont`,** both internal, still say TrueType only.
    5. **`CffFontProgram` writes the CharStrings INDEX, then copies it** into the program: one extra copy, 17.5 MB for the full CJK font as a whole font.
- **CI** on pull request [#204](https://github.com/Maviray/pdf/pull/204). It changes `src/Maviray.Pdf/Fonts/**` and the fuzz harness, so Fuzz runs beside Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50138900069](https://github.com/Maviray/pdf/actions/runs/50138900069) | `8afde09` | Build passed, restoring veraPDF and Mustang from the cache: 4,200 of 4,200, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,861,064, table 322,564,472, catalogue 617,839,616. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |
  | [50138900143](https://github.com/Maviray/pdf/actions/runs/50138900143) | `8afde09` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 19:31 to 20:31 UTC, with no finding. The `font` target started from its thirteen seeds and ran 861,527 inputs |
  | [50151621857](https://github.com/Maviray/pdf/actions/runs/50151621857) | `0248ae3` | Build passed, on the CI record: 4,200 of 4,200, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,963,016, table 322,563,984, catalogue 617,836,128 |
  | [50151622027](https://github.com/Maviray/pdf/actions/runs/50151622027) | `0248ae3` | Fuzz passed, on the CI record: `font`, `jpeg` and `png` each an hour, from 20:35 to 21:35 UTC, with no finding. The `font` target started from its thirteen seeds and ran 1,297,653 inputs |

## 2026-12-18

- **The review's minors, fixed** at the maintainer's request ("merged. yes fix the minors"), after #204 merged as `821a192`, on `feature/198-review-minors`, cut from that merge. The baseline on `821a192`, in Release: 4,174 of 4,174, and the thirteen gate files keep their hashes.
  - **A whole font of too many glyphs is named** (minor 1, `a08de9c`). The message starts with the font's PostScript name, gives the count, and says why: "TestFont-Regular: The font's program would hold 65,536 glyphs, more than the 65,535 a CFF font can have. A font that may not be subset holds all its glyphs, and a glyph drawn for two texts, such as a space and a no-break space, twice." `Document`'s docs name both limits: 65,534 pairs of glyph and text for any font, and 65,535 glyphs for a CFF font that may not be subset.
    - **Red:** `AWholeCffFontOfTheMostGlyphsFailsNamingItOnceAGlyphHasTwoCids` writes a whole CID-keyed font of 65,535 glyphs with one CID for glyph 1, then fails it with two, a space and a no-break space. It and `TheArgumentsAreChecked` failed with the old message, which gave neither the font nor the count.
    - **Green:** the CFF program and object tests, 33 of 33.
    - **Ruling:** such a font still fails. A CID-keyed program's charset gives each glyph one CID, so CF-03 writes a glyph once for each CID, and only the message and the docs change, as the minor asked. Cost if wrong: a font of 65,535 glyphs that may not be subset can't draw one glyph for two texts; no test font comes near that size.
  - **A Private DICT that Font DICTs share** (minor 2, `5833619`). `FontDictsThatShareAPrivateDictGetACopyEach` gives three Font DICTs one Private DICT, and wants three copies of its bytes, one after another, each at its own offset, each with the shared widths.
    - **Red:** the code was right, so the test ran against two mutants. Every Font DICT pointing at the first copy failed it and two older tests. Font DICTs whose Private DICTs are the same bytes sharing the first copy, the layout ruling 6 set aside, failed it alone.
    - **Green:** `CffFontProgramTests`, 27 of 27.
  - **The CharStrings INDEX is written in place** (minor 5, `edca026`). `CffIndexWriter.Write(items, destination)` writes an INDEX into a span and returns its length, and `Write(items)` allocates the array and calls it. The program writes its CharStrings INDEX that way, between the parts it copies.
    - **Red:** `BuildingCopiesTheGlyphsOnce` builds a program of four glyphs of about 30 KB, and measures what building allocates past the glyphs' programs: 245,344 bytes for a program of 120,177, two copies. `WritesIntoASpanAsIntoAnArray` didn't build.
    - **Green:** 124,896 bytes, the program and 4,719 more. The CFF program, INDEX, object and fontTools tests, 60 of 60.
    - **Ruling:** the test bounds the allocation at five quarters of the program, as nine test classes already measure allocations with `GC.GetAllocatedBytesForCurrentThread`. Cost if wrong: a runtime that counts allocations differently fails the test, not the library.
  - **The nits** (minors 3 and 4, `cb3d35b`): `EmbeddedCffFontValidationTests` drops its unused `using System.Text`, and the docs of `FontResources` and `PdfFont` name CFF outlines beside TrueType.
  - **The spec** (`f7a7521`): the same-bytes constraint allows a real written from integers, and CF-03 gives a source without a `FontMatrix` its em's scale, as `76fad21` writes it. Each is an amendment dated 2026-12-18.
    - **Ruling:** the maintainer's "yes" answered both of #204's questions, the minors and the spec's line, so the spec is amended here, in a commit of its own. Cost if wrong: the commit is dropped, and the spec keeps its letter while the program writes 1/u.
  - **The suite:** 4,178 of 4,178 in Release, with no warnings: the baseline's 4,174, and 4 new cases. The thirteen gate files keep their hashes, and the fuzz project builds without warnings.
- **CI** on pull request [#205](https://github.com/Maviray/pdf/pull/205), for the fixed minors. It changes `src/Maviray.Pdf/Fonts/**`, so Fuzz runs beside Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50253406404](https://github.com/Maviray/pdf/actions/runs/50253406404) | `a9bb787` | Build passed, restoring veraPDF and Mustang from the cache: 4,204 of 4,204, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,859,528, table 322,561,248, catalogue 617,823,344. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |
  | [50253406347](https://github.com/Maviray/pdf/actions/runs/50253406347) | `a9bb787` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 08:04 to 09:05 UTC, with no finding. The `font` target started from its thirteen seeds and ran 1,261,329 inputs |
  | [50262991841](https://github.com/Maviray/pdf/actions/runs/50262991841) | `f6ff935` | Build passed, on the CI record: 4,204 of 4,204, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,815,776, table 322,349,176, catalogue 617,836,128 |
  | [50262991812](https://github.com/Maviray/pdf/actions/runs/50262991812) | `f6ff935` | Fuzz passed, on the CI record: `font`, `jpeg` and `png` each an hour, from 09:07 to 10:08 UTC, with no finding. The `font` target started from its thirteen seeds and ran 1,502,561 inputs |
