# P3.25 Embedding CFF fonts: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** an OpenType font with CFF outlines registers and draws as a TrueType font does, and is embedded as a CID-keyed CFF program of the glyphs a document uses, with no subroutines, in `FontFile3` (NA-01's CFF fonts, CF-03, CF-04).

**Architecture:**
- **`CffFontProgram`,** new in `src/Maviray.Pdf/Fonts/Cff/`, writes CF-03's program from a loaded font and the original glyph of each CID. Its glyphs' programs come from P3.24's `TrueTypeFont.GetCffPrograms`. Its parts are written by `CffIndexWriter` and `CffDictWriter`, and read back in the tests by P3.24's `CffTable`.
- **`EmbeddedFont`** writes a CFF font's objects as CF-04 has them: `FontFile3` holding the program, `/CIDFontType0`, no `/CIDToGIDMap`. `FontDescriptor`, `ConformingFont` and the registry learn the outline kind. A TrueType font's path doesn't change.
- **The tests:**
  - read the program back with our reader, and check it against the source with fontTools;
  - check the PDF with qpdf, pdffonts, pdftotext, PDFium, veraPDF and renders;
  - pin a document's bytes for Windows and Linux.

  The fuzz target `font` builds and reads back the program of every CFF font it loads.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; fontTools, 4.68.0 locally and Ubuntu's `python3-fonttools` 4.61.1 in CI; qpdf, poppler, pypdfium2 and veraPDF, as the suite already runs them; SharpFuzz and libFuzzer, through the existing harness.

**Spec:** [P3 CFF fonts, collections and system fonts](../specs/2026-12-17-p3-cff-collections-system-fonts-design.md):
- NA-01's CFF fonts, CF-03 and CF-04;
- the constraints on PDF/A and the same bytes on every platform;
- RG-01;
- the work item's row, and the risks of readers and CID-keyed CFF, and of veraPDF's width check.

Work item [#198](https://github.com/Maviray/pdf/issues/198). Branch `feature/198-embedding-cff-fonts`, cut from `develop` at `45e0b1d`, the merge of [#203](https://github.com/Maviray/pdf/pull/203). Worktree `scratchpad/w325`.

## Global Constraints

- **Nothing changes for a TrueType font** (RG-01): its subset, its objects and every message stay as on `45e0b1d`.
  - The thirteen gate files keep the hashes in `scratchpad/p0100/expected.txt`.
  - The allocation guard keeps its ceilings.
  - `PublicApi.txt` doesn't change: no signature changes, only XML docs.
- **The parsers' contract** (F-02, IM-09): writing a document with a CFF font throws only what its programs throw, `InvalidDataException` or `NotSupportedException` with `GetCffPrograms`' message, or `InvalidOperationException` for a program past 65,535 glyphs, as F-07 has it for TrueType.
- **The same bytes on every platform:** every number the program writes is an integer, a copy of the source's operand bytes, or the fixed bytes of ruling 6's default matrix.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - clean-room: the CFF specification (Adobe TN 5176), the Type 2 charstring specification (TN 5177), ISO 32000-2 (9.7.4 and 9.9) and ISO 19005-2. fontTools, qpdf, poppler, PDFium and veraPDF are run only as outside checks, and no other library's source is read;
  - a test's source stays ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`. Accented and CJK text is written as `\u` escapes by a script, because the editor turns typed escapes into the characters.

  Each task ends with one commit, `#198 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w325` and `LOGDIR` to `scratchpad/p198`. A class is picked with `--filter-class <full name>`. `scratchpad/p198/gate13.sh`, made from `p197m/gate13.sh` with the worktree `w325`, compares the gate files.
- **The baseline** on `45e0b1d`, in Release, is expected to pass every test, near the 4,079 of #203's last local run, with all thirteen gate files matching. Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

The facts below were measured with fontTools 4.68.0, poppler 26.09.0, pypdfium2 and veraPDF 1.28.2, through throwaway scripts in `scratchpad/p198/s`.

1. **The font matrix, tried before planning.** A PDF/A-2b page in Noto Sans, written by the library, had its font replaced by a CID-keyed program made from Noto Serif Regular, the source of ruling 6's layout, with four layouts of the matrices:

   | Top DICT's `FontMatrix` | Font DICT's | poppler | PDFium | veraPDF's font rules |
   | --- | --- | --- | --- | --- |
   | **A.** [0.001 0 0 0.001 0 0], written | [1 0 0 1 0 0] | As the TrueType page | As the TrueType page | Pass |
   | **B.** None | [1 0 0 1 0 0] | Draws nothing | Draws nothing | 6.2.11.5 fails: "Glyph width 471000 in the embedded font program is not consistent with the Widths entry of the font dictionary (value 471)" |
   | **C.** [1 0 0 1 0 0] | [0.001 0 0 0.001 0 0] | As the TrueType page, warning "Bogus memory allocation size" | As the TrueType page | Pass |
   | **D.** None | None | As the TrueType page | As the TrueType page | Pass |

   Each file also failed 6.1.7.1, because qpdf's rewrite spaced its `stream` keywords; the unchanged page, rewritten the same way, failed it too. fontTools read layout A's program: ROS Adobe-Identity-0, glyph names `cid00001` on, the Font DICT's identity matrix, the Private DICT without `Subrs`, and the width 793 of "H", `hmtx`'s.

   **So:** CF-03's layout, a Font DICT with the identity matrix and the scale in the Top DICT, works only when the Top DICT writes its matrix. Noto Serif's Top DICT has none, so the default would be left implied, which is B. Ruling 6 writes it.
2. **The test fonts' dictionaries** (P3.24 plan, ruling 1, has the rest):
   - **Noto Serif Regular and Bold:**
     - the Top DICT has `FontBBox` [-693 -389 2797 1048] (Bold: [-724 -389 2797 1060]), and no `FontMatrix`;
     - its other entries are `version`, `Notice`, `Copyright`, `FullName`, `FamilyName`, `Encoding`, `charset`, `CharStrings` and `Private`;
     - the Private DICT has `BlueValues`, `OtherBlues`, `BlueScale`, `BlueFuzz`, `StdHW`, `StdVW`, `StemSnapH`, `StemSnapV`, `Subrs` and `nominalWidthX`;
     - `OS/2` version 4, `sCapHeight` 714. "H" is glyph `H`, bounds (38, 0, 755, 714), advance 793.
   - **The cut CJK font:**
     - the Top DICT has `ROS`, `CIDCount`, `CIDFontVersion`, `FontBBox` [-1002 -1048 2928 1808], `FullName`, `FamilyName`, `Weight`, `Notice` and `UnderlinePosition`, and no `FontMatrix`;
     - each of its 8 Font DICTs has `FontName` and `Private`, and none has a `FontMatrix`. Three Private DICTs have `LanguageGroup`;
     - `OS/2` version 3, `sCapHeight` 733;
     - glyph 0 is in Font DICT 3, the Latin letters in 5, the ideographs of ruling 16's line in 4, and its full stop, U+3002, in 2. U+4E2D is glyph 223, bounds (96, -79, 902, 840), advance 1000.
3. **Where it lives:**
   - `CffFontProgram`, `CffIndexWriter` and `CffDictWriter` in `src/Maviray.Pdf/Fonts/Cff/`, namespace `Maviray.Pdf.Fonts.Cff`;
   - their tests in `tests/Maviray.Pdf.Tests/Fonts/Cff/`. `CffProgramTests` is P3.24's, of `GetCffPrograms`, so the new class is `CffFontProgramTests`;
   - the objects' tests in `tests/Maviray.Pdf.Tests/Writer/`, and the documents' in `tests/Maviray.Pdf.Tests/Fluent/`.
4. **An INDEX** (`CffIndexWriter.Write(IReadOnlyList<byte[]> items)`, which returns `byte[]`): the count as Card16; for no items, `00 00` and nothing more; otherwise the offset size, the smallest of 1 to 4 that holds the last offset, then count + 1 offsets from 1, then the items.
5. **A DICT** (`CffDictWriter`, a builder whose calls return it):
   - `Integer(int value)` writes the shortest form: 32 to 246 for -107 to 107; 247 to 250 for 108 to 1,131; 251 to 254 for -1,131 to -108; 28 for the rest of Int16's range; 29 otherwise;
   - `Offset(int value)` always writes form 29, five bytes, so a DICT's length is known before the offsets it holds;
   - `Operands(ReadOnlySpan<byte> bytes)` copies operand bytes as they are;
   - `Operator(int op)` writes `12` and the low byte for an escaped operator (from `0x0C00`), and the byte otherwise;
   - `ToArray()` and `Length`.
6. **The program** (CF-03), in this order:
   - **the header** `01 00 04 04`;
   - **the Name INDEX,** of the name it is given;
   - **the Top DICT INDEX,** of one DICT, whose entries are, in order:
     - `ROS` (12 30): `391 392 0`, so its first bytes are `f8 1b f8 1c 8b 0c 1e`. The CFF specification puts `ROS` first in a CID-keyed font's Top DICT;
     - `CIDCount` (12 34): the number of glyphs;
     - `FontBBox` (5): the source Top DICT's operand bytes, when it has one;
     - `FontMatrix` (12 7): the source Top DICT's operand bytes, when it has one. A name-keyed source without one gets the default's, `1e 1c 3f 8b 8b 1e 1c 3f 8b 8b`, as ruling 1 found it needs. A CID-keyed source without one gets none, so a reader takes the same default for the program as for the source;
     - `charset` (15), `FDSelect` (12 37), `CharStrings` (17) and `FDArray` (12 36), each an offset;
   - **the String INDEX,** of "Adobe" and "Identity", SIDs 391 and 392;
   - **the Global Subr INDEX,** `00 00`;
   - **the charset,** in format 2: `02`, then for two glyphs or more one range, first SID 1 with `nLeft` the glyph count less 2. For `.notdef` alone, `02` and nothing more;
   - **the FDSelect,** in format 3: `03`, the number of ranges, one range (first glyph, Font DICT) for each run of glyphs in one Font DICT, and the glyph count as the sentinel;
   - **the CharStrings INDEX,** CID `n`'s program as item `n`;
   - **the FDArray INDEX,** one DICT for each Font DICT the glyphs use, in the order their first glyph comes:
     - a CID-keyed source's Font DICT gives its `FontMatrix` operand bytes, when it has one. A name-keyed source's one Font DICT has the identity, `8c 8b 8b 8c 8b 8b`;
     - then `Private` (18): its size, as an integer, and its offset;
   - **the Private DICTs,** in the FDArray's order: each of the source's entries, in its order, with its operand bytes, except `Subrs` (19).

   Every offset is counted from the program's start. Two Font DICTs of the source that share one Private DICT get a copy each.
7. **What isn't copied:**
   - the source Top DICT's other entries: names and notices, `UniqueID`, `XUID`, `CIDFontVersion`, `Encoding` and the like. Their SIDs point into the source's String INDEX, and the PDF names the font itself;
   - a Font DICT's `FontName`, for the same reason;
   - local and global subroutines, which CF-02 wrote into each program.
8. **Building** (`CffFontProgram.Build(TrueTypeFont font, IReadOnlyList<ushort> glyphs, string name)`, which returns `byte[]`):
   - **`glyphs`** holds the original glyph of each of the program's glyphs, and its glyph 0 must be the font's: `ArgumentException`, "The program's glyph 0 must be .notdef, the font's glyph 0.", for an empty list or another first glyph.
   - **Other arguments:** `ArgumentNullException` for a null font, list or name, and `ArgumentException` for an empty name.
   - **More than 65,535 glyphs** throws `InvalidOperationException`: "The font's program would hold more than 65,535 glyphs, the most a CFF font can have.".
   - **A TrueType font** throws `GetCffPrograms`' `InvalidOperationException`: "The font has TrueType outlines, so it has no CFF programs.".
   - **The programs** come from one call of `font.GetCffPrograms(glyphs)`, so they share its budget, and their errors arrive with the PostScript name in front.
   - **A program too large for one array,** summed as a long, throws `InvalidOperationException`: "The font's program would be N bytes, too large for one file: at most M bytes fit.", as `FontSubsetter` does. Like `FontSubsetter`'s, no test reaches it.
   - **The Font DICT of a glyph** comes from `CffTable.FontDictIndexOf(ushort glyph)`, new: 0 in a name-keyed font, else the FDSelect's.
   - **Threads:** `Build` keeps its state in the call, so documents written at once may share a font.
9. **A font that may not be subset** (F-06, F-11, CF-03): `CffFontProgram.WholeFontGlyphs(TrueTypeFont font, IReadOnlyList<ushort> glyphs)` returns the list, then every glyph of the font not in it, in glyph order. Its program is built from that list, under the untagged name.
   - A whole font holding more than 65,535 glyphs, the document's CIDs and the glyphs it didn't use together, throws ruling 8's `InvalidOperationException`.
   - Every glyph is built, so a glyph that is damaged, or that computes, throws even when the document doesn't draw it. *Why:* CF-03 writes the whole font the same way as a subset, and a program can't be copied without being built. Cost if wrong: a font that may not be subset, with such a glyph, can't be used; both are rare, and the message names the glyph.
10. **The PDF objects** (CF-04), in `EmbeddedFont.Write`, for a CFF font:
    - the program is `CffFontProgram.Build`, of the CIDs' glyphs for a subset and of `WholeFontGlyphs` for a whole font, under the name `/BaseFont` has. It is built before the first object is written;
    - the `FontFile3` stream's dictionary is `/Subtype /CIDFontType0C`, with no `/Length1`;
    - the CIDFont is `/Subtype /CIDFontType0`, with its other entries as for TrueType, and no `/CIDToGIDMap`, for a subset and a whole font alike;
    - so a CFF font writes five objects in each case: `FontFile3`, the descriptor, the CIDFont, ToUnicode and the Type 0 font.

    `PdfName` gains `CIDFontType0`, `CIDFontType0C` and `FontFile3`.
11. **The font descriptor** (`FontDescriptor.Create`): `/FontFile3` for a CFF font, `/FontFile2` for TrueType. A CFF font without `sCapHeight` takes the ascent for `/CapHeight`, not the top of its "H". *Why:* a CFF glyph has no header with its bounds, and a viewer reads `/CapHeight` only to substitute a font that isn't embedded. Cost if wrong: an old CFF font without `OS/2` version 2 gets a taller `/CapHeight` than its letters.
12. **PDF/A** (`ConformingFont.Check`): a CFF font passes at once. Building its program checks every glyph the program holds, in every document, and the tables a whole TrueType font carries, `post` and `cmap`, aren't in a CFF program. So a damaged CFF glyph throws `GetCffPrograms`' message, without "PDF/A needs an undamaged font.", with PDF/A or without.
13. **Registering, and the docs:**
    - `FontRegistry.Add`'s refusal of CFF fonts goes, with its message (RG-01).
    - The three `Register` summaries say "a TrueType or OpenType font (.ttf or .otf)" where they say "a TrueType font".
    - `Document`'s three `NotSupportedException` lines add "or a CFF font has a glyph that computes values".
    - `EmbeddedFont`'s summary names both outline kinds and `FontFile3`.
14. **fontTools' check of a program** (F-13): `fonttools_check.py cid <source font> <program> <glyph ids file>`. The ids file holds the original glyph of each program glyph, space-separated. The program is read with `CFFFontSet().decompile(io.BytesIO(data), TTFont())`. It checks:
    - one font; `ROS` ("Adobe", "Identity", 0); `CIDCount` the number of ids; the charset `.notdef`, then `cid00001` on; no global subroutines; no Private DICT with `Subrs`;
    - `FontBBox` the source's; the Top DICT's `FontMatrix` and each Font DICT's as ruling 6 has them, from `rawDict`, so a matrix left out is told from the default;
    - each program glyph's Font DICT holds the source glyph's Font DICT's Private entries, without `Subrs`. One source Font DICT goes to one program Font DICT, and the program's Font DICTs come in the order of their first glyph;
    - each glyph's outline, through a `RecordingPen`, equals the source glyph's, through a `DecomposingRecordingPen`, so seac glyphs compare by their components;
    - `T2WidthExtractor`'s width, with the program Font DICT's widths, equals the source's `hmtx` advance.

    It prints `{"glyphs": n, "fontDicts": k}`. `FontTools.CheckCidProgram(string fontPath, byte[] program, IReadOnlyList<ushort> glyphs)` writes the two files to a temporary folder and returns `(int Glyphs, int FontDicts)`. Every call it makes was in fontTools 4.61.1, CI's.
15. **A font program out of a PDF:** `Qpdf.FontFiles(string path)` returns each font descriptor's `/FontName`, its key (`FontFile2` or `FontFile3`), the stream's `/Subtype` or null, and its data decoded, from `qpdf --json=2 --json-key=qpdf --json-stream-data=inline --decode-level=generalized`. It fails the test unless qpdf finds no errors and no warnings.
16. **The test documents' text,** written as escapes by a script:
    - in Noto Serif: "Gr\u00FC\u00DFe aus K\u00F6ln: \u00C4pfel, \u00D6l und \u00DCberma\u00DF", the line `EmbeddedFontValidationTests` sets in Noto Sans;
    - in the cut CJK font: "\u4ED6\u4EEC\u4EE5\u4E3A\u4E2D\u4EAC\u4EBA\u4E5F\u4E0D\u4E89\u3002 Noto 2026". Every character is in the font, and its glyphs come from Font DICTs 3, 4, 2 and 5, in that order of first use (ruling 2).
17. **The fuzz target** (IM-09): on a CFF font, `ExerciseFont` keeps `ExerciseEachProgram` and, in place of P3.24's call for every glyph's program, builds `CffFontProgram.Build(font, every glyph in glyph order, "Fuzz")`.
    - `InvalidDataException` and `NotSupportedException` there return false, as before.
    - A program that builds goes to `internal static void CheckEmbeddedProgram(byte[] program, int glyphCount, int sourceFontDicts)`. It reads the program back with `CffTable.Read(program, glyphCount)`, and needs it CID-keyed, with no global subroutines, no local subroutines, and 1 to `sourceFontDicts` Font DICTs. A read that throws, or a part that breaks one of these, is a finding: `InvalidOperationException`, "the embedded program {problem}".

## Review Focus

1. **A glyph that two CIDs share,** as a space and a no-break space may, is written once for each, and both are the source's glyph (Task 1: `AGlyphForTwoCidsIsWrittenForEach`).
2. **Documents written on many threads at once** from one registered CFF font give the same bytes as one written alone (Task 3: `DocumentsWrittenInParallelAreTheSame`).
3. **A whole font from a CID-keyed source,** whose glyphs the document didn't use bring Font DICTs it didn't use, keeps every Font DICT, in the order of its first glyph (Task 1: `AWholeFontKeepsEveryFontDict`).
4. **Sources with matrices of their own,** a name-keyed font whose Top DICT has one and a CID-keyed font whose Font DICT has one, keep them byte for byte, as fontTools reads them (Task 1: `ProgramsWithMatricesOfTheirOwnAgreeWithFontTools`).
5. **A glyph that is damaged, or computes,** found only when the document is written, fails `ToBytes` with the font and the glyph named, with PDF/A and without (Task 3: `AGlyphThatCannotBeBuiltFailsTheDocument`).

---

### Task 1: The program

**Files:**
- Create:
  - in `src/Maviray.Pdf/Fonts/Cff/`: `CffIndexWriter.cs`, `CffDictWriter.cs` and `CffFontProgram.cs`;
  - in `tests/Maviray.Pdf.Tests/Fonts/Cff/`: `CffIndexWriterTests.cs`, `CffDictWriterTests.cs` and `CffFontProgramTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fonts/Cff/CffTable.cs`: `FontDictIndexOf` (ruling 8);
  - `tests/Maviray.Pdf.Tests/Fonts/Cff/TestCffBuilder.cs`: `FontDictEntry(int fontDict, int op, byte[] operands)`, an entry in that Font DICT before its `Private`;
  - `tests/Maviray.Pdf.Tests/Validation/fonttools_check.py` and `FontTools.cs`: `cid` and `CheckCidProgram` (ruling 14), and the docstring's usage;
  - `tests/Maviray.Pdf.Tests/Fonts/Cff/CffFontToolsAgreementTests.cs`.

**Interfaces:**
- Consumes: P3.24's `CffTable`, `CffDict`, `CffFontDict`, `TrueTypeFont.GetCffPrograms`, and the test fonts and builders.
- Produces:
  - `CffIndexWriter.Write(IReadOnlyList<byte[]> items)` (ruling 4);
  - `CffDictWriter` with `Integer`, `Offset`, `Operands`, `Operator`, `ToArray` and `Length` (ruling 5);
  - `CffFontProgram.Build(TrueTypeFont font, IReadOnlyList<ushort> glyphs, string name)` and `CffFontProgram.WholeFontGlyphs(TrueTypeFont font, IReadOnlyList<ushort> glyphs)`, which returns `ushort[]` (rulings 6 to 9);
  - `CffTable.FontDictIndexOf(ushort glyph)`;
  - `FontTools.CheckCidProgram(string fontPath, byte[] program, IReadOnlyList<ushort> glyphs)`.

- [ ] **Step 0: the baseline.** Make `p198/gate13.sh`, then `t35.sh base -c Release` and `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match. The count is ledgered, and later tasks compare with it.

- [ ] **Step 1: the failing tests.**
  - **`CffIndexWriterTests`:**

    | Test | It checks |
    | --- | --- |
    | `AnEmptyIndexIsTwoBytes` | `Write([])` is `00 00` |
    | `WritesEachItemAfterItsOffsets` | "a", "bc" and "": `00 03 01 01 02 04 04 61 62 63` |
    | `TheOffsetSizeIsTheSmallestThatHolds` | Theory: one item whose last offset is 255, 256, 65,535, 65,536, 16,777,215 or 16,777,216 gets the offset size 1, 2, 2, 3, 3 or 4, and `CffIndex.Read` gives its range |
  - **`CffDictWriterTests`:**

    | Test | It checks |
    | --- | --- |
    | `WritesEachIntegerInItsShortestForm` | Theory: 0 `8b`; 107 `f6`; -107 `20`; 108 `f7 00`; 1131 `fa ff`; -108 `fb 00`; -1131 `fe ff`; 1132 `1c 04 6c`; -1132 `1c fb 94`; 32767 `1c 7f ff`; -32768 `1c 80 00`; 32768 `1d 00 00 80 00`; -32769 `1d ff ff 7f ff` |
    | `AnOffsetIsAlwaysFiveBytes` | 0 `1d 00 00 00 00`; 300 `1d 00 00 01 2c` |
    | `OperatorsAreOneOrTwoBytes` | 17 `11`; `0x0C1E` `0c 1e` |
    | `CopiedOperandsKeepTheirBytes` | `Operands(1e 1c 3f)`, then `Operator(0x0C07)`: `1e 1c 3f 0c 07`, which `CffDict.Read` reads as 0.001 |
  - **`CffFontProgramTests`:** unless a test says otherwise, the font is `TestFontBuilder` with `Names("Cff-Test", "Cff Test", "Regular")` and `CffOutlines` of the default `TestCffBuilder`: four glyphs, advances 500, 250, 600 and 650. The glyphs are `[0, 2, 3, 1]`, the name `ABCDEF+Cff-Test`, and the program is read back with `CffTable.Read(program, count)`.

    | Test | It checks |
    | --- | --- |
    | `WritesEachPartInOrder` | It starts `01 00 04 04`; then the Name INDEX of the name, the Top DICT INDEX, the String INDEX of "Adobe" and "Identity", and `00 00`. The Top DICT's entries: `ROS` with `f8 1b f8 1c 8b`, `CIDCount` 4, `FontMatrix` with `1e 1c 3f 8b 8b 1e 1c 3f 8b 8b`, then `charset`, `FDSelect`, `CharStrings` and `FDArray`, each a five-byte offset. The parts follow in that order, each at its offset, then the Private DICT, which ends the program |
    | `ItReadsBackAsACidKeyedFont` | CID-keyed; four programs; no global subroutines; one Font DICT, with no local subroutines, for each glyph |
    | `EachCidHoldsItsGlyphsProgram` | Item `n` of the CharStrings INDEX equals `GetCffPrograms([0, 2, 3, 1])[n]` |
    | `TheCharsetIsOneRangeInFormatTwo` | `02 00 01 00 02`; for `[0]`, `02` |
    | `TheFdSelectIsInFormatThree` | `03 00 01 00 00 00 00 04` |
    | `ANameKeyedSourceHasOneFontDictWithTheIdentityMatrix` | The FDArray's DICT: `8c 8b 8b 8c 8b 8b 0c 07`, then the Private DICT's size, its five-byte offset and `12` |
    | `ANameKeyedSourcesOwnMatrixIsCopied` | `TopDict(0x0C07, ...)` with 0.0005, 0, 0, 0.0005, 0 and 0, the reals in `TestCffBuilder.Real`'s bytes: the Top DICT's `FontMatrix` has those bytes |
    | `TheFontBBoxIsCopiedAsWritten` | `TopDict(5, Operands(-10, -20.5, 1000, 900))`: those bytes, then `05`. Without one, the Top DICT has no `FontBBox` |
    | `ThePrivateDictIsCopiedWithoutSubrs` | `Widths(0, 500, 400.5)`, `PrivateEntry(0, 6, Operands(-15, 15, 500, 15))` and a local subroutine: the Private DICT's entries are 20, 21 and 6, with the source's bytes, and no 19. Read back, widths 500 and 400.5, and no local subroutines |
    | `UsedFontDictsKeepTheOrderOfTheirFirstGlyph` | `CidKeyed(3)`, glyphs 1 to 3 in Font DICTs 2, 1 and 2, with widths (500, 0), (1000, 0) and (300, 50). `[0, 3, 2, 1]` gives Font DICTs with widths (500, 0), (300, 50) and (1000, 0), and the FDSelect `03 00 04 00 00 00 00 01 01 00 02 02 00 03 01 00 04`. `[0, 3]` gives two Font DICTs, and `[0]` one |
    | `AFontDictsMatrixIsCopiedAndItsNameDropped` | `CidKeyed(2)`, glyph 1 in Font DICT 1, `FontDictEntry(1, 0x0C07, ...)` with 0.0005, 0, 0, 0.0005, 0 and 0, and `FontDictEntry(i, 0x0C26, Operands(393))` in both: `[0, 1]` gives Font DICT 1's matrix bytes in the second Font DICT, none in the first, no `FontName` in either, and no `FontMatrix` in the Top DICT |
    | `ACidKeyedSourcesTopMatrixIsCopied` | `CidKeyed(1)` with `TopDict(0x0C07, ...)`: the Top DICT's `FontMatrix` has those bytes |
    | `AGlyphForTwoCidsIsWrittenForEach` | `[0, 2, 2]`: items 1 and 2 are equal, and the charset is `02 00 01 00 01` |
    | `AProgramOfOnlyNotdefIsWhole` | `[0]`: it reads back with one glyph, the charset `02`, and the FDSelect `03 00 01 00 00 00 00 01` |
    | `TheSameGlyphsGiveTheSameBytes` | Two builds are equal |
    | `WholeFontGlyphsFollowTheCids` | `WholeFontGlyphs(font, [0, 3, 3, 1])` is `[0, 3, 3, 1, 2]`, and of `[0]`, `[0, 1, 2, 3]` |
    | `AWholeFontKeepsEveryFontDict` | `CidKeyed(3)` as above: `Build(font, WholeFontGlyphs(font, [0, 2]), ...)` holds glyphs 0, 2, 1 and 3, with Font DICTs whose widths are (500, 0), (1000, 0) and (300, 50) |
    | `TheArgumentsAreChecked` | Null font, glyphs or name: `ArgumentNullException`. `[]` and `[2, 0]`: `ArgumentException`, ruling 8's message. An empty name: `ArgumentException`. 65,536 glyphs: `InvalidOperationException`, ruling 8's message. Noto Sans Regular: `InvalidOperationException`, "The font has TrueType outlines, so it has no CFF programs." |
    | `AProgramsErrorNamesTheFontAndTheGlyph` | Glyph 2 as `10 20 rmoveto`: `InvalidDataException`, "Cff-Test: The 'CFF ' table has glyph 2, whose program ends without endchar.". Glyph 2 with `add`: `NotSupportedException`, with "uses 'add' (12 10)" |
  - **`CffFontToolsAgreementTests`:**

    | Test | It checks |
    | --- | --- |
    | `EmbeddedProgramsAgreeWithFontTools` | Theory over Noto Serif Regular and Bold and the cut CJK font, each with every glyph in glyph order, and with `.notdef` then every other glyph from the last to the first: `CheckCidProgram` gives (3,830, 1) for each Noto Serif and (708, 8) for the CJK font |
    | `AnAccentedFontsProgramAgreesWithFontTools` | The 53 glyphs of `AccentedGlyphsAgreeWithFontTools`' font, in glyph order: (53, 1) |
    | `ProgramsWithMatricesOfTheirOwnAgreeWithFontTools` | The default font with its Top DICT's matrix as in `ANameKeyedSourcesOwnMatrixIsCopied`: (4, 1). `CidKeyed(2)` with Font DICT 1's matrix as in `AFontDictsMatrixIsCopiedAndItsNameDropped`, and glyphs 2 and 3 in Font DICT 1: (4, 2) |

- [ ] **Step 2: run** the four classes. Expected: the build fails, because there is no `CffFontProgram`.

- [ ] **Step 3: build** rulings 3 to 9, `FontDictEntry` and the script's `cid` command.

- [ ] **Step 4: run** the four classes. Expected: all pass.

- [ ] **Step 5: show the tests catch faults.** Each mutant is restored by a reverse edit, and its file touched, before the next:
  - The Font DICTs keep the source's order. Expected: `UsedFontDictsKeepTheOrderOfTheirFirstGlyph` fails.
  - `Subrs` is copied. Expected: `ThePrivateDictIsCopiedWithoutSubrs` fails, and so does the agreement.
  - The default `FontMatrix` isn't written. Expected: `WritesEachPartInOrder` fails, and so does the agreement for Noto Serif.
  - The charset's `nLeft` is the glyph count less 1. Expected: `TheCharsetIsOneRangeInFormatTwo` fails.
  - The offset size grows at 256 rather than past it. Expected: `TheOffsetSizeIsTheSmallestThatHolds` fails.
  - Form 247 starts at 107. Expected: `WritesEachIntegerInItsShortestForm` fails.

- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, then `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#198 write the CFF program`.

### Task 2: Embedding and registering CFF fonts

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Writer/EmbeddedCffFontObjectsTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Writer/EmbeddedFont.cs`, `FontDescriptor.cs` and `PdfName.cs` (rulings 10 and 11);
  - `src/Maviray.Pdf/Fonts/ConformingFont.cs` (ruling 12);
  - `src/Maviray.Pdf/Fluent/FontRegistry.cs` and `Document.cs` (ruling 13);
  - in `tests/Maviray.Pdf.Tests/`: `Writer/FontDescriptorTests.cs`, `Fonts/ConformingFontTests.cs` and `Fluent/FontRegistryTests.cs`.

**Interfaces:**
- Consumes: Task 1's `CffFontProgram`.
- Produces: `PdfName.CIDFontType0`, `PdfName.CIDFontType0C` and `PdfName.FontFile3`.

- [ ] **Step 1: the failing tests.**
  - **`EmbeddedCffFontObjectsTests`,** with a `WriteFont` helper as `EmbeddedFontObjectsTests` has, uncompressed. The font is `CffOutlines` of the default `TestCffBuilder`, `TestFont-Regular`, and the pairs are A, B and the space, so the glyphs are `[0, 2, 3, 1]` and the name is `EmbeddedFontName.Tagged(font, [0, 2, 3, 1])`:

    | Test | It checks |
    | --- | --- |
    | `WritesTheFiveObjects` | Six offsets. Object 1 is the Type 0 font, as for TrueType. Object 4 is `<</Type /Font /Subtype /CIDFontType0 /BaseFont /{name} /CIDSystemInfo <</Registry (Adobe) /Ordering (Identity) /Supplement 0>> /FontDescriptor 3 0 R /W [0 [500 600 650 250]]>>`. Object 3 ends with `/FontFile3 2 0 R>>`. Object 5 is ToUnicode's CMap |
    | `FontFile3HoldsTheProgram` | Object 2's dictionary has `/Subtype /CIDFontType0C` and no `/Length1`, and its data is `CffFontProgram.Build(font, [0, 2, 3, 1], name)` |
    | `AWholeCffFontHasAllItsGlyphsAndNoTag` | `FsType(0x0100)`, pairs A and B: six offsets; `/BaseFont /TestFont-Regular`; data `Build(font, [0, 2, 3, 1], "TestFont-Regular")`; the CIDFont with `/W [0 [500 600 650]]` and no `/CIDToGIDMap` |
    | `ADamagedGlyphFailsTheWrite` | Glyph 2 as `10 20 rmoveto`: `WriteAll` throws `InvalidDataException`, "TestFont-Regular: The 'CFF ' table has glyph 2, whose program ends without endchar.", and so it does with `Conformance` set to `PdfA2b` |
    | `APdfAFileWritesACffFontAsAnyOther` | With `Conformance` `PdfA2b`, `WritesTheFiveObjects`' objects |
  - **`FontDescriptorTests`:**
    - `ACffFontsDescriptorNamesFontFile3`: the default CFF font gives `/FontFile3 5 0 R`, for the reference 5, and no `/FontFile2`;
    - `ACffFontWithoutACapHeightTakesTheAscent`: the same font `Without("OS/2")` gives a `/CapHeight` equal to its `/Ascent`.
  - **`ConformingFontTests.ACffFontPassesAtOnce`:** `Check` on the default CFF font with glyphs `[0, 2]` returns, where reading its `glyf` would throw.
  - **`FontRegistryTests`:** `RegisteringACffFontStillThrows` becomes `ACffFontRegistersAsATrueTypeFontDoes`, a theory over bytes, a stream and a path. Noto Serif Regular registers as "Noto Serif", and `Match("Noto Serif", 400, false)` finds it without substitution. Noto Serif Bold, registered without a weight, is the face of weight 700.

- [ ] **Step 2: run** the four classes. Expected: the build fails, because there is no `PdfName.FontFile3`.

- [ ] **Step 3: build** rulings 10 to 13.

- [ ] **Step 4: run** the four classes, and `EmbeddedFontObjectsTests`. Expected: all pass, so the TrueType objects don't change.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - A CFF font still writes `/CIDToGIDMap /Identity`. Expected: `WritesTheFiveObjects` fails.
  - `/Length1` is written. Expected: `FontFile3HoldsTheProgram` fails.
  - A whole CFF font is tagged. Expected: `AWholeCffFontHasAllItsGlyphsAndNoTag` fails.
  - `ConformingFont` checks a CFF font's `glyf`. Expected: `ACffFontPassesAtOnce` and `APdfAFileWritesACffFontAsAnyOther` fail.
  - The registry's refusal comes back. Expected: `ACffFontRegistersAsATrueTypeFontDoes` fails.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#198 embed CFF fonts`.

### Task 3: Checks by tools we didn't write

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Writer/EmbeddedCffFontValidationTests.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/CffFontDocumentTests.cs`.
- Modify: `tests/Maviray.Pdf.Tests/Validation/Qpdf.cs`: `FontFiles` (ruling 15).

**Interfaces:**
- Consumes: Tasks 1 and 2; `EmbeddedText.Encode`; `Poppler`, `Pdfium`, `VeraPdf`, `Qpdf`, `FontTools` and `DevelopmentBuild`.

- [ ] **Step 1: the failing tests.**
  - **`EmbeddedCffFontValidationTests`,** each a one-line page through `PdfDocumentWriter`, as `EmbeddedFontValidationTests.OneLine` makes it, with ruling 16's lines:

    | Test | It checks |
    | --- | --- |
    | `ALineOfNotoSerifPassesQpdfPdffontsAndPdftotext` | qpdf passes it. pdffonts lists one font, `CID Type 0C`, embedded, subset and Unicode-mapped, named `^[A-Z]{6}\+NotoSerif-Regular$`. pdftotext and PDFium give the line |
    | `ALineOfTheCjkFontPassesThem` | The same for the CJK line, named `NotoSansCJKsc-Regular` |
    | `EachProgramAgreesWithFontTools` | Theory over both lines: the one `FontFile3` of `Qpdf.FontFiles`, whose `/Subtype` is `CIDFontType0C`, passes `CheckCidProgram` with `[0]` and the glyphs of the line's characters, each once, in order of first use. Noto Serif's gives one Font DICT, and the CJK line's four |
    | `AWholeCffFontIsEmbeddedButNotSubset` | The default CFF font with `FsType(0x0100)` and "AB A": pdffonts names `TestFont-Regular`, embedded, not subset, Unicode-mapped, and pdftotext gives "AB A" |
  - **`CffFontDocumentTests`,** through `Document`, with one `FontRegistry` of "Noto Serif" Regular and Bold and "Noto Sans CJK SC", the cut font, each from its path, and `Deterministic()`:

    | Test | It checks |
    | --- | --- |
    | `APdfADocumentInCffFontsPassesVeraPdf` | A PDF/A-2b A4 page with the Noto Serif line, the same line in bold, and the CJK line: veraPDF passes it as 2b, and pdffonts lists three `CID Type 0C` fonts, each embedded, subset and Unicode-mapped |
    | `TheTextCopiesOut` | The same page: pdftotext's and PDFium's text holds each of the three lines |
    | `TheGlyphsDrawAtTheirSize` | Page 1 draws "H" at 100 points in Noto Serif, and page 2 U+4E2D at 100 points in the CJK font. Rendered at 72 dpi by poppler, which reports nothing, and by PDFium, page 1's ink is 71.4 pixels high and page 2's 91.9, each within 1.5 (ruling 2's bounds) |
    | `TheBytesArePinned` | The first test's document, written twice, gives the same bytes; with `DevelopmentBuild.SkipUnless()`, their SHA-256 equals the value taken from the first run on Windows, which CI's Linux run must give too |
    | `DocumentsWrittenInParallelAreTheSame` | Eight threads write the first test's document at once from the one registry, and each equals the document written alone |
    | `AGlyphThatCannotBeBuiltFailsTheDocument` | A registry of the default CFF font whose glyph for "A" is `10 20 rmoveto`, drawing "A": `ToBytes` throws `InvalidDataException`, "TestFont-Regular: The 'CFF ' table has glyph 2, whose program ends without endchar.", with PDF/A-2b and without. With "A" using `add`: `NotSupportedException`, with "uses 'add' (12 10)" |

- [ ] **Step 2: run** the two classes. Expected: the build fails, because there is no `Qpdf.FontFiles`.

- [ ] **Step 3: build** `FontFiles`, and pin `TheBytesArePinned`'s hash from its first run. *Why the other tests need no product code:* they are the outside checks of what Tasks 1 and 2 built, so they pass once they compile. Step 5's mutants show that each can fail.

- [ ] **Step 4: run** the two classes. Expected: all pass.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - Ruling 1's layout B: the default Top DICT matrix isn't written. Expected: veraPDF fails `APdfADocumentInCffFontsPassesVeraPdf` on 6.2.11.5, `TheGlyphsDrawAtTheirSize` finds no ink, and `EachProgramAgreesWithFontTools` fails on the matrix.
  - The name-keyed Font DICT has no matrix, so its default 0.001 and the Top DICT's multiply. Expected: `TheGlyphsDrawAtTheirSize` and veraPDF fail.
  - The FDSelect gives every glyph Font DICT 0. Expected: `EachProgramAgreesWithFontTools` fails for the CJK line.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#198 check embedded CFF fonts with outside tools`.

### Task 4: Fuzzing

**Files:**
- Modify:
  - `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`: `ExerciseFont` and `CheckEmbeddedProgram` (ruling 17), and their XML docs;
  - `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`;
  - `docs/qa/guides/fuzzing.md`: the font target's contract gains ruling 17, and the status is the day of the work.

**Interfaces:**
- Consumes: Task 1's `CffFontProgram` and `CffTable.Read`.

- [ ] **Step 1: the failing tests,** in `FuzzTargetsTests`:
  - `AnEmbeddedProgramThatReadsBackPasses`: `CheckEmbeddedProgram` of Noto Serif Regular's program of every glyph, with 3,830 glyphs and 1 Font DICT, returns;
  - `AnEmbeddedProgramThatDoesntReadBackIsAFinding`: the same program without its last byte throws `InvalidOperationException`, starting "the embedded program";
  - `AnEmbeddedProgramWithMoreFontDictsIsAFinding`: the cut CJK font's program, checked against 7 Font DICTs, throws it too;
  - `TheFontTargetBuildsEveryCffProgram`, which exists, still passes.

- [ ] **Step 2: run** `FuzzTargetsTests`. Expected: the build fails, because there is no `CheckEmbeddedProgram`.

- [ ] **Step 3: build** ruling 17, and update the guide.

- [ ] **Step 4: run** `FuzzTargetsTests`, `FuzzCorpusTests` and `DamagedFontTests`. Expected: all pass, the CFF seeds and damage fonts among them.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - `CheckEmbeddedProgram` reads nothing back. Expected: `AnEmbeddedProgramThatDoesntReadBackIsAFinding` fails.
  - The program's FDSelect sentinel is the glyph count less 1. Expected: `EveryFileKeepsTheContract` fails on the CFF seeds with the target's finding.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#198 fuzz the embedded CFF program`.

### Task 5: The records

**Files:**
- Create: `docs/releases/0.11.0/execution-logs/<date>-issue-198-embedding-cff-fonts.md`, dated the day the work is done.
- Modify:
  - `docs/releases/0.11.0/README.md`;
  - `docs/releases/0.11.0/execution-logs/2026-12-17-issue-197-reading-cff-fonts.md`.

- [ ] **Step 1: the log,** in the P3.24 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - the program sizes of Task 3's three lines, for P3.28's bound on the CJK program;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: carry #203's records.**
  - The #197 log's table for #203 gains the two rows of `scratchpad/p203-ci-record.md`, Build [50023852851](https://github.com/Maviray/pdf/actions/runs/50023852851) and Fuzz [50023852804](https://github.com/Maviray/pdf/actions/runs/50023852804), on `d67911c`.
  - The index's #197 row says "The review's minors merged, 2026-12-17, in [#203](https://github.com/Maviray/pdf/pull/203) as `45e0b1d`." where it says they are in review.
  - A row for [#198](https://github.com/Maviray/pdf/issues/198), "P3.25 Embedding CFF fonts", says "In review", with links to this plan and its log.
  - The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#198 record embedding CFF fonts`, with this plan.
- [ ] **Step 4: the fuzz run.** The pull request changes `src/Maviray.Pdf/Fonts/**` and the fuzz harness, so the fuzz workflow runs each target for an hour. Expected: the `font` target passes, which the work item's "done when" asks for. Its run goes in the CI record with the build's.
