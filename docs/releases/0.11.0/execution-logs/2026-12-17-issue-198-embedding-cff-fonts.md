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
