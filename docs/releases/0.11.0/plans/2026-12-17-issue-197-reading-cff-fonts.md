# P3.24 Reading CFF fonts: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** an OpenType font with CFF outlines, name-keyed or CID-keyed, loads, and the program of any of its glyphs can be built, with its subroutines written in and its width taken from `hmtx`, so P3.25 can embed it (CF-01, CF-02). Registering one still throws until P3.25.

**Architecture:**
- **A new folder, `src/Maviray.Pdf/Fonts/Cff/`,** namespace `Maviray.Pdf.Fonts.Cff`, all internal. It holds:
  - the parts of the `CFF ` table, each read and checked on load: INDEX, DICT, the Font DICTs with their Private DICTs and local Subrs, the charset and the FDSelect, and `CffTable`, which holds them;
  - `CharStringFlattener`, which builds a glyph's program: subroutines written in, the width replaced, seac flattened. It works with `Type2Number`, `Type2PathTracker` and `StandardEncoding`.
- **`TrueTypeFont` keeps its name** and reads both outline kinds. `Outlines` says which kind a font has, `Cff` holds its table, and `GetCffPrograms` builds programs. Layout, metrics and `cmap` are read as before.
- **The tests:**
  - build CFF tables with a test builder;
  - check two Noto Serif faces and a cut-down Noto Sans CJK font against fontTools;
  - sweep damaged copies.

  The fuzz target `font` builds the programs of every CFF seed.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; fontTools, 4.68.0 locally and Ubuntu's `python3-fonttools` 4.61.1 in CI; SharpFuzz and libFuzzer, through the existing harness.

**Spec:** [P3 CFF fonts, collections and system fonts](../specs/2026-12-17-p3-cff-collections-system-fonts-design.md):
- CF-01 and CF-02;
- the parsers' contract and the test fonts' rule (Constraints);
- RG-01;
- the work item's row, and the risks of the Type 2 interpreter and of fonts that compute.

Work item [#197](https://github.com/Maviray/pdf/issues/197). Branch `feature/197-reading-cff-fonts`, cut from `develop` at `46b4bef`, the merge of the spec in [#196](https://github.com/Maviray/pdf/pull/196). Worktree `scratchpad/w324`.

## Global Constraints

- **Nothing changes for a TrueType font** (RG-01): its loading, layout, subsetting and every message stay as on `46b4bef`.
  - The thirteen gate files keep the hashes in `scratchpad/p0100/expected.txt`.
  - The allocation guard keeps its ceilings.
  - `PublicApi.txt` doesn't change.
- **The parsers' contract** (F-02, IM-09): a CFF font loads, or throws `InvalidDataException` or `NotSupportedException`. A program is built, or throws one of the two. No other exception escapes. Every message names the font by its PostScript name once the `name` table is read, and a program's message names its glyph too.
- **Every read is bounded:**
  - every offset and length is checked against the `CFF ` table;
  - on load, every count is spent from a `ReadBudget` (OT-02);
  - a program's build is bounded by CF-02's limits and ruling 12's budgets.
- **Registering a CFF font still throws** `NotSupportedException`, with today's message, until P3.25.
- **Test fonts** are kept in the repository with their licences beside them, and their SHA-256 values are pinned in `TestFontsTests`. Each licence file keeps LF through `.gitattributes`.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - clean-room: the CFF specification (Adobe TN 5176), the Type 2 charstring specification (TN 5177) and the OpenType specification. fontTools is used only as an outside check, run as a program, and no other parser's source is read;
  - a test's source stays ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`.

  Each task ends with one commit, `#197 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w324` and `LOGDIR` to `scratchpad/p197`. A class is picked with `--filter-class <full name>`. `scratchpad/p197/gate13.sh`, made from `p324/gate12.sh` with the worktree `w324`, the list `p0100/expected.txt` and the count 13, compares the gate files.
- **The baseline** on `46b4bef`, in Release, is expected to pass every test, near the 3,792 of #193's last local run, with all thirteen gate files matching. Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

The facts below were measured with fontTools 4.68.0, through throwaway scripts in `scratchpad/p11s`.

1. **The test fonts** (the spec's list; F-12):

   | File | Source | Bytes | SHA-256 |
   | --- | --- | --- | --- |
   | `NotoSerif/NotoSerif-Regular.otf` | Release `NotoSerif-v2.015` of notofonts/latin-greek-cyrillic, asset `NotoSerif-v2.015.zip` (70,637,713 bytes, SHA-256 `0e9a43c8a4b94ac76f55069ed1d7385bbcaf6b99527a94deb5619e032b7e76c1`), folder `NotoSerif/unhinted/otf/` | 343,916 | `effc8af8f0abbcca580d7f018f854ca6373dd981d807c0ea66e67439b12b981c` |
   | `NotoSerif/NotoSerif-Bold.otf` | The same | 358,636 | `c855efec2da8ce202be462f089e6ee2446305d17503a29ddc5ca4847a294dca2` |
   | `NotoSerif/OFL.txt` | The same zip; the same file as Noto Sans's | | `cee9892f9f0cc8fe882c9e9537ee6a89621d86ee7ceaf70b02e2b2b1c25c061a` |
   | `NotoSansCJK/NotoSansCJKsc-Regular-cut.otf` | `make_test_fonts.py` (ruling 17), from `Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf` at tag `Sans2.004` (commit `523d033d6cb47f4a80c58a35753646f5c3608a78`) of notofonts/noto-cjk: 16,437,364 bytes, SHA-256 `2c76254f6fc379fddfce0a7e84fb5385bb135d3e399294f6eeb6680d0365b74b` | 97,016 | `b051a361515b621ed3254206e8ef71495641585edadea4c37e3ce706580f06d4` |
   | `NotoSansCJK/LICENSE` | The repository's root, at the same tag | | `6a73f9541c2de74158c0e7cf6b0a58ef774f5a780bf191f2d7ec9cc53efe2bf2` |

   The folders are under `tests/Maviray.Pdf.Tests/Fonts/`. Neither licence declares a Reserved Font Name.
   - **Noto Serif Regular:**
     - 3,830 glyphs, `maxp` 0.5, fsType 0, weight 400;
     - PostScript name `NotoSerif-Regular`, family "Noto Serif";
     - a name-keyed `CFF ` table of 217,922 bytes, with no FontMatrix in its Top DICT;
     - 953 global and 793 local subroutines, nested at most 7 deep;
     - nominalWidthX 598, and no defaultWidthX, so it is 0.
   - **Noto Serif Bold:** the same but for weight 700, `NotoSerif-Bold`, a table of 234,638 bytes, 1,002 and 817 subroutines, and nominalWidthX 630.
   - **The cut CJK font:**
     - 708 glyphs, `maxp` 0.5, fsType 0, weight 400;
     - PostScript name `NotoSansCJKsc-Regular`, family "Noto Sans CJK SC", from name ID 1, since it has no ID 16;
     - a CID-keyed `CFF ` table of 79,520 bytes: ROS Adobe-Identity-0, FDSelect in format 3, and 8 Font DICTs, all used, none with a FontMatrix;
     - 132 global subroutines, and local ones per Font DICT 3, 0, 56, 0, 137, 100, 13 and 0;
     - (defaultWidthX, nominalWidthX) per Font DICT (1000, 0), (1000, 0), (1000, 107), (1000, 107), (1000, 0), (742, 617), (279, 386) and (555, 0);
     - 882 hintmasks and 99 operands in 16.16 form; subroutines nested at most 6 deep; the largest program, written in, is 472 bytes.
   - **What none of the three has:** seac, an operator that computes, or `dotsection`. Every program's width equals `hmtx`'s advance, and Noto Serif has no hintmask. The full CJK font has none of the computing operators either, so the spec's risk of fonts that compute isn't met by any test font.
2. **What flattening reads.** A glyph's reads are its own program's length plus each subroutine body's length, each time the body is called:

   | Font | All glyphs read | Most for one glyph | Most written |
   | --- | --- | --- | --- |
   | Noto Serif Regular | 426,090 bytes, 1.96 times its table | 567 | 537 |
   | Noto Serif Bold | 422,278, 1.80 times | | |
   | The cut CJK font | 79,752, 1.00 times | 480 | 472 |
   | The full CJK font | 18,702,011, 1.21 times | 2,017 | 1,983 |
3. **Where it lives:**
   - the code in `src/Maviray.Pdf/Fonts/Cff/`, namespace `Maviray.Pdf.Fonts.Cff`, except `FontOutlines` (ruling 9);
   - the tests in `tests/Maviray.Pdf.Tests/Fonts/Cff/`, namespace `Maviray.Pdf.Tests.Fonts.Cff`.

   Every reader goes through the existing `FontTableReader` with the tag `CFF `, so every message reads "The 'CFF ' table ... ." as other tables' do. Numbers in messages are formatted with the invariant culture.
4. **An INDEX** (`CffIndex`):
   - **What it holds:** a count (Card16); for a count of 0, nothing more, so it is 2 bytes. Otherwise an offset size from 1 to 4, then count + 1 offsets.
   - **The offsets:** the first must be 1, none may be less than the one before, and the data they bound must end inside the table.
   - **The budget:** count + 1 is spent before the offsets are read.
   - **The problems,** each after "has a {part} INDEX whose":
     - "offset size is 5, not 1 to 4";
     - "first offset is 2, not 1";
     - "offset 2 (2) is less than the one before (3)";
     - "data runs past the table's end".

     Reading past the table's end otherwise gives the reader's own "is too short" message.
5. **A DICT** (`CffDict`, of `CffDictEntry` records):
   - **The operands:**
     - integers in the forms 28 (Int16), 29 (Int32) and 32 to 254;
     - reals in form 30, whose nibbles are read into text and parsed with the invariant culture.
   - **Each entry** keeps its operator, its operands' bytes as written, and their values.
     - An escaped operator is `0x0C00 | b1`.
     - A repeated operator is kept twice, and the last one counts, as fontTools reads it.
   - **The problems,** each naming the DICT as "its Top DICT", "its Private DICT", "its Font DICT 1" or "its Font DICT 1's Private DICT":
     - "has the reserved byte 255 in its Top DICT": bytes 22 to 27, 31 and 255;
     - "has a real number that doesn't end in its Top DICT";
     - "has a real number that isn't one in its Top DICT", for nibble 0xD, text that doesn't parse, or a value that isn't finite;
     - "has more than 48 operands before an operator in its Top DICT";
     - "has operands without an operator at the end of its Top DICT";
     - "has a number that runs past the end of its Top DICT".
   - **The budget:** a DICT spends its length.
   - **An offset or a size** an entry gives must be a whole number, and the part it points to must lie inside the table: "gives the CharStrings offset 10.5 in its Top DICT, which isn't an offset in the table", and "gives the Private DICT 40 bytes at 900 in its Top DICT, which run past the table's end".
6. **The table** (`CffTable.Read`):
   - **The header:** major version 1, and a header size of 4 or more: "has major version 2, not 1" and "has a header size of 3, less than 4". The minor version and the offset size the header gives aren't checked, since nothing reads them.
   - **The INDEXes after it,** in order:
     - the Name INDEX, which holds 1 name, whose bytes aren't read: "has 2 names in its Name INDEX, not 1";
     - the Top DICT INDEX, which holds 1 DICT: "has 0 DICTs in its Top DICT INDEX, not 1";
     - the String INDEX;
     - the Global Subr INDEX.
   - **The Top DICT:**
     - CharstringType (12 6) other than 2 throws `NotSupportedException`: "has CharstringType 1; only Type 2 programs are supported".
     - A SyntheticBase (12 20) throws `NotSupportedException`: "has a SyntheticBase, which isn't supported".
     - CharStrings (17) is needed: "has no CharStrings in its Top DICT". Its count must equal `maxp`'s: "has 3 programs in its CharStrings INDEX, and 'maxp' gives 4 glyphs".
   - **A name-keyed font** (no ROS, 12 30):
     - The Top DICT's Private (18) is needed: "has no Private DICT in its Top DICT".
     - The Private DICT's Subrs (19) counts from the Private DICT's start, and defaultWidthX (20) and nominalWidthX (21) are 0 when absent.
     - Its charset (15, default 0) is read (ruling 7).
   - **A CID-keyed font** (with ROS):
     - FDArray (12 36) and FDSelect (12 37) are needed: "has no FDArray in its Top DICT" and "has no FDSelect in its Top DICT".
     - The FDArray holds 1 to 256 Font DICTs: "has 0 Font DICTs in its FDArray, not 1 to 256". Each Font DICT needs a Private DICT: "has no Private DICT in its Font DICT 1".
     - Its charset isn't read; P3.25 writes its own.
   - **What is kept:** `CffFontDict` holds a Font DICT (null for a name-keyed font's), its Private DICT, its local Subrs (null when absent), `DefaultWidth` and `NominalWidth`. A name-keyed font has one, from its Top DICT.
   - **The budget:** `ReadBudget.For(table.Length)`, shared by every part, so parts that overlap run it out with the reader's message: "reads more than N entries from its M bytes, so its parts must overlap or repeat".
7. **The charset** (`CffCharset`, name-keyed fonts only) gives glyph `g` its SID:
   - **Format 0:** one SID per glyph after glyph 0.
   - **Formats 1 and 2:** ranges with an `nLeft` of Card8 and Card16, read until every glyph has a SID. A range that runs past the last glyph is cut there.
   - **Other formats:** "has a charset in format 3, not 0 to 2".
   - **Glyph 0** is SID 0.
   - **Offset 0,** the predefined ISOAdobe charset, is the identity: "has the predefined ISOAdobe charset and 230 glyphs, more than its 229".
   - **Offsets 1 and 2,** Expert and ExpertSubset, aren't read: such a charset finds no glyph, so a seac in its font is damage (ruling 15).
   - **SIDs aren't checked** against the String INDEX, since only their values are compared.
   - **The budget:** the glyph count is spent.
8. **The FDSelect** (`CffFdSelect`) gives each glyph its Font DICT:
   - **Format 0:** one byte per glyph.
   - **Format 3:**
     - "has an FDSelect with no ranges";
     - the first range must start at glyph 0: "has an FDSelect whose first range starts at glyph 1, not 0";
     - each later range must start after the one before: "has an FDSelect whose range 2 starts at glyph 1, not after the one before";
     - the sentinel must be the glyph count: "has an FDSelect whose sentinel is 5, not the glyph count 4".
   - **Other formats:** "has an FDSelect in format 2, not 0 or 3".
   - **In either format,** every Font DICT it gives must be in the FDArray: "has an FDSelect that gives glyph 2 Font DICT 3, and the FDArray has 3".
   - **The budget:** the number of ranges, or of glyphs in format 0, is spent.
9. **Loading** (`TrueTypeFont`):
   - **The outline kind** follows the sfnt version, as the OpenType specification has it. `OTTO` gives `FontOutlines.Cff`, read from `CFF `; any other version gives `FontOutlines.TrueType`, read from `glyf` as before, even beside a `CFF ` table. `internal enum FontOutlines { TrueType, Cff }` is in `src/Maviray.Pdf/Fonts/FontOutlines.cs`.
   - **In a CFF font, the refusals come first,** in this order:
     - `CFF2` without `CFF `: `NotSupportedException`, "The font has CFF2 outlines, which aren't supported. Use a version of the font with CFF or TrueType outlines.";
     - `fvar` and the colour tables, as before;
     - each of `head`, `hhea`, `maxp`, `hmtx`, `cmap` and `CFF ` missing: `InvalidDataException`, "The font has no 'hmtx' table, which every CFF font needs.".

     `loca` and `glyf` aren't read.
   - **The other tables** are parsed as before, with `head`'s `indexToLocFormat` check. `maxp`'s version isn't checked, for either kind, since only `numGlyphs` is read, at an offset both versions have. Then `CffTable.Read` gets `TableDirectory.GetTableMemory(_file, "CFF ")`, a new method beside `GetTable`. It is named so because a `byte[]` converts to both a span and a memory, and an overload would make every existing call ambiguous.
   - **`Load`'s existing wrapping** puts "{PostScriptName}: " before every message.
   - **On a CFF font, `GetGlyphData` and `GetGlyphHeader` throw** `InvalidOperationException`: "The font has CFF outlines, so it has no 'glyf' table.".
10. **Programs on the font:** `IReadOnlyList<byte[]> GetCffPrograms(IReadOnlyList<ushort> glyphs)`.
    - **Arguments:** `ArgumentNullException` for null, and `ArgumentOutOfRangeException` ("glyphs") for a glyph past the font, before anything is built. On a TrueType font, `InvalidOperationException`: "The font has TrueType outlines, so it has no CFF programs.".
    - **One program per entry,** in order. An entry that repeats gets its own array.
    - **The budget:** one per call, from ruling 12.
    - **Errors** are wrapped with "{PostScriptName}: ", as `Load` wraps them.
    - **Threads:** `CffTable` doesn't change after loading, and the flattener's state lives in the call, so calls may run on many threads at once.
11. **The flattener** (`CharStringFlattener.Flatten(CffTable cff, ushort glyph, int advance, ReadBudget budget)`) walks the program's bytes once.
    - **Operands** go on a stack of at most 48. Each keeps the place of its bytes in the table and its value, in 1/65536 units: Type 2's integer forms, and 255 for 16.16.
    - **Nothing is written before an operator runs.** A path or hint operator writes its operands' bytes as the source has them, then itself.
    - **`callsubr` and `callgsubr`:**
      - The index is the top operand. It must be in an integer form: "calls a subroutine with no index", and "calls a subroutine with an index that isn't a whole number".
      - The bias follows the INDEX's count: 107 below 1,240, 1,131 below 33,900, and 32,768 from there.
      - The rest of the stack stays, and carries into the subroutine and back out of it.
      - A local call uses the glyph's Font DICT's Subrs.
    - **`return`** ends a subroutine. So does the end of its bytes, as fontTools and CFF2 have it. In the glyph's own program, `return` is damage: "returns outside a subroutine".
    - **`endchar`** ends the glyph, at any depth. A glyph's own program that ends without one is damage: "ends without endchar".
    - **Nesting:** the glyph's program is depth 0, and depth 11 is damage: "nests subroutines 11 deep, more than 10".
    - **Bytes cut short:** an operand or a mask that runs past its program's end is damage: "runs past its end".
    - **Calls that miss:**
      - "calls local subroutine -108, which the bias of 107 makes -1, outside 0 to 1238", and the same for global;
      - "calls a local subroutine, and its Font DICT has none";
      - "calls a global subroutine, and the font has none".

    Every problem reads "The 'CFF ' table has glyph 12, whose program {problem}.".
12. **Limits and budgets** (CF-02):
    - 48 operands: "has more than 48 operands";
    - 96 stems: "declares 97 stems, more than 96";
    - 65,535 bytes written: "is more than 65,535 bytes with its subroutines written in";
    - 262,144 bytes read, counted as in ruling 2: "reads more than 262,144 bytes with its subroutines".

    A call's `ReadBudget` is `16 * table length + 1,024 * glyphs in the call + 262,144`, made by `CharStringFlattener.BudgetFor(CffTable cff, int glyphs)`. Each glyph's reads are spent from it through a `FontTableReader` over the table, so running it out gives the reader's message. All glyphs of Noto Serif read under 2 times the table, and the most one glyph of the full CJK font reads is 2,017, so each limit is far above real fonts.
13. **The width** (CF-02):
    - **Where the source gives it:** at the first operator of all, if that operator is one of `hstem`, `hstemhm`, `vstem`, `vstemhm`, `hintmask`, `cntrmask`, `rmoveto`, `hmoveto`, `vmoveto` or `endchar`. The source has a width when that operator's operands number one more than its form: odd for the stems and the masks, 3 for `rmoveto`, 2 for `hmoveto` and `vmoveto`, and 1 or 5 for `endchar`. That operand is dropped.
    - **What is written:** the glyph's `hmtx` advance, first, as `advance - nominalWidthX`, unless the advance equals defaultWidthX, when nothing is written.
    - **How it is written:** as an integer when it is whole; otherwise as 16.16, rounded to the nearest 1/65536, away from zero at the midpoint. Outside -32,768 to 32,767.99998 it is damage: "has a width, 600 less nominalWidthX -40000, outside a Type 2 operand's range".
    - **The same bytes on every platform** (the spec's constraint): a 16.16 width is binary, not a formatted real, and comes from one subtraction and one multiplication of doubles, which IEEE 754 gives the same everywhere. seac's moves (ruling 15) are sums of whole 1/65536 units.
    - **`Type2Number.Write(IBufferWriter<byte> output, long units)`,** in 1/65536 units, writes the shortest integer form for a whole number in Int16's range, and 255 otherwise.
14. **Hints:**
    - **Counting stems:** `hstem`, `vstem`, `hstemhm` and `vstemhm` each add half their operands. An odd count after the width is damage: "gives vstem 3 operands, not pairs".
    - **The first `hintmask` or `cntrmask`:** operands before it are `vstem`s. It sets the mask length, `(stems + 7) / 8`, and the mask's bytes follow it in the same program.
    - **After the first mask:**
      - a stem operator is damage: "declares stems after its first hintmask or cntrmask";
      - operands before another mask are damage: "gives operands to a hintmask after the first".
    - **The copy:** hints are copied as given, with their masks.
15. **seac** (CF-02; the spec leaves which hints it keeps to the builder):
    - **Where it applies:** an `endchar` with four operands after the width, `adx ady bchar achar`, in a name-keyed font.
      - In a CID-keyed font it is damage: "builds an accented glyph, which a CID-keyed font can't have".
      - Two or three operands are damage: "gives endchar 2 operands, not 0 or 4".
    - **Finding the components:** each code's SID comes from `StandardEncoding.Sid(int code)`, the table in CFF Appendix B, and the first glyph with that SID in the charset is the component. The problems:
      - a code that isn't a whole number: "builds an accented glyph from a code that isn't a whole number";
      - a code past 255, or one the encoding leaves as `.notdef`: "builds an accented glyph from code 300, which the standard encoding doesn't map";
      - a code whose glyph isn't in the charset: "builds an accented glyph from code 66, whose glyph isn't in the font";
      - a component that is itself accented: "builds an accented glyph from glyph 5, which is accented itself".
    - **What is written,** in order:
      - the seac glyph's width, from `hmtx`;
      - the seac glyph's own path before its `endchar`, if any;
      - the base's path, then the accent's, each flattened as in ruling 11 in its own count of stems;
      - one `endchar`.

      **The hints go:** neither the seac glyph's nor its components' hints and masks are written. *Why:* the accent's stems would need moving, and its masks renumbering among the base's, for a glyph kind fonts rarely have. The outline is whole without them.
    - **Placing each component:** its first moveto is rewritten as an `rmoveto` from the current point to its own first point. The base is placed at (0, 0) and the accent at (adx, ady), as fontTools places them.
      - **The current point:** `Type2PathTracker` follows every path operator in 1/65536 units: the line forms, the curve forms with their alternations and optional operands, and `flex`, `hflex`, `hflex1` and `flex1`, whose last point ruling 16's check pins.
      - **What is damage:** a path operator before a component's first moveto, "builds an accented glyph from glyph 1, which draws before its first moveto"; and a count that fits no form of its operator, "builds an accented glyph from glyph 1, whose rlineto has 3 operands, which isn't its form".
    - **The reads and the limits** count over the whole glyph, its components included.
16. **Other operators:**
    - **Computing ones:** the twenty escape operators `and` (12 3), `or` (4), `not` (5), `abs` (9), `add` (10), `sub` (11), `div` (12), `neg` (14), `eq` (15), `drop` (18), `put` (20), `get` (21), `ifelse` (22), `random` (23), `mul` (24), `sqrt` (26), `dup` (27), `exch` (28), `index` (29) and `roll` (30) throw `NotSupportedException`: "The 'CFF ' table has glyph 12, whose program uses 'add' (12 10), an operator that computes values, which isn't supported.".
    - **Reserved ones** are damage: "uses the reserved operator 12 6" or "uses the reserved operator 15". The reserved escape codes are the others from 1 to 33 and those from 38; the reserved one-byte operators are 0, 2, 9, 13, 15, 16 and 17.
    - **`dotsection`** (12 0) is dropped. Operands before it are damage: "gives dotsection operands".
    - **Path operators,** `flex` among them, are copied with their operands. Their counts aren't checked outside seac, so a program is copied as the source has it.
17. **The script** `tests/Maviray.Pdf.Tests/Fonts/make_test_fonts.py`, run as `python -I make_test_fonts.py <NotoSansCJKsc-Regular.otf> <output folder>`:
    - checks that fontTools is 4.68.0 and that the source has ruling 1's SHA-256;
    - runs `fontTools.subset` with `--unicodes=U+0020-007E,U+3000-303F,U+4E00-4EFF,U+FF01-FF5E --name-IDs=* --name-languages=* --name-legacy --notdef-outline`;
    - checks that the result has ruling 1's SHA-256, printing it and exiting with 1 when it doesn't.

    Two runs gave the same bytes. P3.26 adds the collections to it.
18. **Agreement with fontTools.** `fonttools_check.py` gains two commands:
    - **`programs <font> <programs file>`.** The file holds one line per glyph, our program in lower-case hex, for every glyph in glyph order. For each glyph, the source's `CharStrings` entry is decompiled.
      - **Tokens:** for a glyph that isn't seac, our tokens with the width taken off must equal the source's with its subroutines written in, `return` dropped, everything after `endchar` dropped, `dotsection` dropped and the width taken off.
        - The script writes the subroutines in from the decompiled programs fontTools keeps.
        - It takes the width off by ruling 13's rule, written again in Python.
      - **Outlines:** for every glyph, our program drawn into a `RecordingPen` must equal the source drawn into a `DecomposingRecordingPen` over the font's glyph set, which places seac components as fontTools does.
      - **Width:** `T2WidthExtractor`'s width of our program equals the `hmtx` advance.
      - **Output:** it prints `{"glyphs": n, "seac": s}`, where `s` counts the seac glyphs.
    - **`encoding`** prints the SID of each of the 256 codes of fontTools' `StandardEncoding`, by `cffStandardStrings`, 0 for `.notdef`.

    `FontTools.CheckPrograms(string fontPath, IReadOnlyList<byte[]> programs)` writes the file to a temporary folder and returns the two counts. `FontTools.StandardEncodingSids()` returns the 256 SIDs. Both work with fontTools 4.61.1, CI's, which has every class used.
19. **The fuzz target** (IM-09; the work item's row):
    - **`ExerciseFont` on a CFF font,** for each glyph:
      - reads its advance;
      - builds its program alone, catching `InvalidDataException` and `NotSupportedException`;
      - checks that a program that builds is at most 65,535 bytes, ends with `endchar`, and holds no `callsubr`, `callgsubr` or `return`, read token by token, with each mask's length from ruling 14. A break is a finding, `InvalidOperationException`.
    - **What it returns:** whether the programs of all glyphs build in one call, in place of the TrueType subset. A damaged glyph, or one that computes, may refuse.
    - **The seeds:**
      - the damage tests' two CFF fonts, as `seed-cff-name-keyed` and `seed-cff-cid-keyed`;
      - `seed-noto-serif-regular.otf`, 343,916 bytes;
      - `seed-noto-sans-cjk-sc-cut.otf`, 97,016 bytes.

      Each is under the driver's 1 MiB.

## Review Focus

1. **A hintmask inside a subroutine,** and masks whose length comes from `vstem`s that operands imply, flatten as fontTools reads them (Task 3: `AMaskInASubroutineReadsItsBytesThere`, and the CJK agreement).
2. **Programs built on many threads at once,** as documents written in parallel share a registered font, give the same bytes as one thread (Task 3: `ProgramsBuildOnManyThreadsAtOnce`).
3. **The same glyph asked for twice in a call,** as a space and a no-break space share one, and a call with no glyphs (Task 3: `ProgramsAreBuiltForEachGlyphAsked`).
4. **Widths at their edges:**
   - a real nominalWidthX;
   - an advance equal to defaultWidthX;
   - a space, which is only its width and `endchar`;
   - a width outside an operand's range

   (Task 3).
5. **CFF fonts with the plainest tables:** `maxp` 0.5, no `OS/2`, and an fsType that forbids subsetting load, and keep the embedding rules (Task 2: `LoadsWithMaxpHalfAndNoOs2` and `TheEmbeddingRulesHoldForCffFonts`).

---

### Task 1: The CFF table

**Files:**
- Create:
  - in `src/Maviray.Pdf/Fonts/Cff/`: `CffIndex.cs`, `CffDict.cs`, `CffDictEntry.cs`, `CffFontDict.cs`, `CffCharset.cs`, `CffFdSelect.cs` and `CffTable.cs`;
  - in `tests/Maviray.Pdf.Tests/Fonts/Cff/`:
    - `TestCharString.cs`, `TestCffBuilder.cs` and `TestCffFile.cs`, the test-side helpers;
    - `CffIndexTests.cs`, `CffDictTests.cs` and `CffTableTests.cs`, the tests.

**Interfaces:**
- Produces:
  - **`CffIndex`:** `static CffIndex Read(ReadOnlySpan<byte> table, int offset, string part, ReadBudget budget)`, with `int Count`, `int End` and `(int Start, int Length) RangeOf(int index)`, whose positions are in the table (ruling 4).
  - **`CffDict`:** `static CffDict Read(ReadOnlySpan<byte> table, int offset, int length, string name, ReadBudget budget)`, with `IReadOnlyList<CffDictEntry> Entries` and `bool TryGet(int op, out CffDictEntry entry)`, which gives the last such entry. `sealed record CffDictEntry(int Operator, byte[] Operands, double[] Values)` (ruling 5).
  - **`CffFontDict`:** `CffDict? Dict`, `CffDict Private`, `CffIndex? LocalSubrs`, `double DefaultWidth` and `double NominalWidth`.
  - **`CffCharset`:** `ushort SidOf(ushort glyph)` and `bool TryGetGlyph(ushort sid, out ushort glyph)`, which gives the first such glyph (ruling 7).
  - **`CffFdSelect`:** `int FontDictOf(ushort glyph)` (ruling 8).
  - **`CffTable`:** `static CffTable Read(ReadOnlyMemory<byte> table, int glyphCount)`, with `ReadOnlyMemory<byte> Data`, `bool IsCidKeyed`, `CffDict TopDict`, `CffIndex CharStrings`, `CffIndex GlobalSubrs`, `IReadOnlyList<CffFontDict> FontDicts`, `CffFontDict FontDictOf(ushort glyph)` and `CffCharset? Charset`, null in a CID-keyed font (ruling 6).
  - **The test-side helpers:**
    - `TestCharString.Of(string program)` encodes space-separated tokens:
      - an integer, in the shortest integer form;
      - a decimal, in 16.16;
      - an operator by its Type 2 name, such as `rmoveto`, `callsubr`, `hintmask`, `flex` or `add`;
      - `op15` or `esc6` for a reserved operator;
      - `0xC0` for a raw byte, such as a mask.
    - `TestCffBuilder`:
      - **The default:** a name-keyed table of the four glyphs of `TestFontBuilder`'s default font. `.notdef` is `0 0 rmoveto 500 0 rlineto 0 700 rlineto -500 0 rlineto endchar`, the space `endchar`, and A and B are triangles. The charset is SIDs 0, 1, 34 and 35, there are no subroutines, and the widths are 0 and 0.
      - **Its methods:** `CidKeyed(int fontDicts)`, `ClearGlyphs()`, `Glyph(byte[] program, ushort sid = 0, int fontDict = 0)`, `GlobalSubrs(params byte[][] subrs)`, `LocalSubrs(int fontDict, params byte[][] subrs)`, `Widths(int fontDict, double defaultWidth, double nominalWidth)`, `CharsetFormat(int format)`, `PredefinedCharset(int offset)`, `FdSelectFormat(int format)`, `TopDict(int op, byte[] operands)` and `Header(byte major, byte size)`.
      - **`Build()`** returns `TestCffFile(byte[] Data, IReadOnlyDictionary<string, int> Offsets)`, with the offset of each part by the names ruling 4 and 5 give it. Offsets are written in the smallest size that holds them.

- [ ] **Step 0: the baseline.** Make `p197/gate13.sh`, then `t35.sh base -c Release` and `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match. The count is ledgered, and later tasks compare with it.

- [ ] **Step 1: the failing tests.** A message given without its start begins "The 'CFF ' table " and ends with ".".
  - **`CffIndexTests`:**

    | Test | It checks |
    | --- | --- |
    | `ReadsEachItem` | Three bytes, then an INDEX of "a", "bc" and "" with offset size 1, at 3: `Count` 3, ranges (10, 1), (11, 2) and (13, 0), `End` 13 |
    | `AnEmptyIndexIsTwoBytes` | A count of 0 at 5: `Count` 0, `End` 7 |
    | `EachOffsetSizeIsRead` | Theory over 1 to 4: the same ranges, shifted by the offsets' size |
    | `AnOffsetSizeOutsideOneToFourIsDamage` | Theory over 0 and 5: "has a Name INDEX whose offset size is 5, not 1 to 4" |
    | `AFirstOffsetOtherThanOneIsDamage` | "has a Name INDEX whose first offset is 2, not 1" |
    | `FallingOffsetsAreDamage` | Offsets 1, 3, 2: "has a Name INDEX whose offset 2 (2) is less than the one before (3)" |
    | `DataPastTheTableIsDamage` | A last offset one past the table: "has a Name INDEX whose data runs past the table's end" |
    | `TheCountIsSpent` | An INDEX of 10 items reads with an allowance of 11, and with 10 throws "reads more than 10 entries from its N bytes, so its parts must overlap or repeat" |
  - **`CffDictTests`:**

    | Test | It checks |
    | --- | --- |
    | `ReadsEachIntegerForm` | 0, 107, -107, 108, 1131, -108, -1131, 32767, -32768 and 100000, each before operator 17: their values, and the bytes as written |
    | `ReadsARealNumber` | Theory: nibbles `e2 a2 5f` give -2.25, `1a 5c 3f` give 0.0015, and `2b 2f` give 200 |
    | `ReadsAnEscapedOperator` | `12 6` gives `Operator` 0x0C06 |
    | `TheLastOfARepeatedOperatorCounts` | 1 17 then 2 17: two entries, and `TryGet(17)` gives 2 |
    | `AReservedByteIsDamage` | Theory over 22 to 27, 31 and 255: "has the reserved byte 255 in its Top DICT" |
    | `ARealThatDoesntEndIsDamage` | "has a real number that doesn't end in its Top DICT" |
    | `ARealThatIsntANumberIsDamage` | Theory: nibbles for "1..2", one with 0xD, and "1E999": "has a real number that isn't one in its Top DICT" |
    | `FortyEightOperandsAreRead` | 48 operands before an operator read; 49 throw "has more than 48 operands before an operator in its Top DICT" |
    | `OperandsWithoutAnOperatorAreDamage` | "has operands without an operator at the end of its Top DICT" |
    | `ANumberCutShortIsDamage` | `28 01` at the DICT's end: "has a number that runs past the end of its Top DICT" |
  - **`CffTableTests`,** through `TestCffBuilder` and `CffTable.Read(file.Data, glyphCount)`:

    | Test | It checks |
    | --- | --- |
    | `ReadsANameKeyedFont` | The default: not CID-keyed; 4 programs; one Font DICT with no `Dict`, widths 0 and 0, and no local Subrs; SIDs 0, 1, 34 and 35; `TryGetGlyph(34)` gives 2 |
    | `ReadsSubroutinesAndWidths` | 2 global and 3 local subroutines, and widths 500 and 400.5: the counts, `DefaultWidth` 500 and `NominalWidth` 400.5 |
    | `ReadsACidKeyedFont` | `CidKeyed(3)`, glyphs 1 to 3 in Font DICTs 2, 1 and 2, with 1, 0 and 2 local subroutines and widths (500, 0), (1000, 0) and (300, 50): `FontDictOf` gives 0, 2, 1 and 2, each with its subroutines and widths; `Charset` null |
    | `ReadsFdSelectFormatZero` | The same table, with FDSelect in format 0 |
    | `ReadsEachCharsetFormat` | Theory over 0, 1 and 2: SIDs 0, 1, 34 and 35 |
    | `ACharsetRangePastTheGlyphsIsCut` | A format 1 range of 10 from SID 1 for 4 glyphs: SIDs 0, 1, 2 and 3 |
    | `ThePredefinedIsoAdobeCharsetIsTheIdentity` | Offset 0 with 229 glyphs: `SidOf(g)` is `g`. With 230: "has the predefined ISOAdobe charset and 230 glyphs, more than its 229" |
    | `TheExpertCharsetsFindNoGlyph` | Offsets 1 and 2: the table reads, and `TryGetGlyph(34)` is false |
    | `ACharstringTypeOtherThanTwoIsRefused` | CharstringType 1: `NotSupportedException`, "has CharstringType 1; only Type 2 programs are supported" |
    | `ASyntheticBaseIsRefused` | `NotSupportedException`, "has a SyntheticBase, which isn't supported" |
    | `EachDamagedPartThrowsNamingIt` | Theory, one row for each problem of rulings 5 to 8 that isn't an INDEX's or a DICT's own, with its message as the rulings give it: the header's two; the Name and Top DICT counts; CharStrings missing, at 10.5, and of 3 programs; a Private DICT missing, and of 40 bytes at 900; a Subrs offset outside the table; charset format 3; FDArray and FDSelect missing; 0 and 257 Font DICTs; a Font DICT with no Private DICT; FDSelect format 2, no ranges, a first range at 1, a range that doesn't rise, a sentinel of 5, and a Font DICT past the FDArray, in format 3 and in format 0 |
    | `OverlappingPartsRunOutTheBudget` | 256 Font DICTs that all point to one Private DICT of 4,000 bytes: "reads more than A entries from its N bytes, so its parts must overlap or repeat", with A = 4N + 4,096 |

- [ ] **Step 2: run** the three classes. Expected: the build fails, because there is no `CffTable`.

- [ ] **Step 3: build** rulings 3 to 8.

- [ ] **Step 4: run** the three classes. Expected: all pass.

- [ ] **Step 5: show the tests catch faults.** Each mutant is restored by a reverse edit, and its file touched, before the next:
  - An INDEX doesn't check falling offsets. Expected: `FallingOffsetsAreDamage` fails.
  - Form 29 is read as an Int16. Expected: `ReadsEachIntegerForm` fails.
  - A real's `E-` nibble is read as `E`. Expected: `ReadsARealNumber` fails.
  - Subrs count from the table's start. Expected: `ReadsSubroutinesAndWidths` fails.
  - Format 2's `nLeft` is a Card8. Expected: `ReadsEachCharsetFormat`'s format 2 case fails.
  - The FDSelect's sentinel isn't checked. Expected: its row of `EachDamagedPartThrowsNamingIt` fails.
  - A DICT spends nothing. Expected: `OverlappingPartsRunOutTheBudget` fails.

- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, then `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#197 read the CFF table`.

### Task 2: Loading CFF fonts, and the test fonts

**Files:**
- Create:
  - `src/Maviray.Pdf/Fonts/FontOutlines.cs`;
  - the five files of ruling 1, in `tests/Maviray.Pdf.Tests/Fonts/NotoSerif/` and `tests/Maviray.Pdf.Tests/Fonts/NotoSansCJK/`, copied from `scratchpad/dl-serif/NotoSerif/unhinted/otf/`, `scratchpad/dl-serif/OFL.txt`, `scratchpad/p11s/cut/` and `scratchpad/dl-cjk/LICENSE`, each checked against its SHA-256 after the copy;
  - `tests/Maviray.Pdf.Tests/Fonts/make_test_fonts.py` (ruling 17);
  - `tests/Maviray.Pdf.Tests/Fonts/Cff/CffFontTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fonts/TrueTypeFont.cs` and `src/Maviray.Pdf/Fonts/TableDirectory.cs` (ruling 9);
  - `src/Maviray.Pdf/Fluent/FontRegistry.cs`: `Add` refuses a CFF font with `NotSupportedException`, "{PostScriptName}: The font has CFF outlines (an OpenType .otf font), which aren't supported. Use a TrueType (.ttf) version of the font.", without the prefix when the font has no PostScript name;
  - `.gitattributes`: `tests/Maviray.Pdf.Tests/Fonts/NotoSerif/OFL.txt text eol=lf` and `tests/Maviray.Pdf.Tests/Fonts/NotoSansCJK/LICENSE text eol=lf`, each with a comment as the DejaVu licence's has;
  - in `tests/Maviray.Pdf.Tests/Fonts/`:
    - `TestFontBuilder.cs` gains `CffOutlines(byte[] cff)`: version `OTTO`, without `glyf` and `loca`, with `CFF `;
    - `TestFonts.cs` gains `NotoSerif(string style)`, `NotoSerifPath(string style)`, `NotoSansCjkCut()` and `NotoSansCjkCutPath()`;
    - `TestFontsTests.cs` gains `NotoSerifFilesAreTheRecordedRelease` and `NotoSansCjkFilesAreTheRecordedCut`, with ruling 1's values;
    - `TrueTypeFontTests.cs`: `RefusesCff` goes, since `CffFontTests` covers what replaces it;
    - `FontToolsAgreementTests.cs` gains `OurParserAgreesWithFontToolsOnCffFonts`, a theory over the three fonts, compared as `OurParserAgreesWithFontTools` compares;
  - `tests/Maviray.Pdf.Tests/Fluent/FontRegistryTests.cs`.

**Interfaces:**
- Consumes: Task 1's `CffTable`.
- Produces:
  - `TrueTypeFont.Outlines` (`FontOutlines`) and `TrueTypeFont.Cff` (`CffTable?`);
  - `TableDirectory.GetTableMemory(ReadOnlyMemory<byte> file, string tag)`;
  - `CffOutlines` and the `TestFonts` members above.

- [ ] **Step 1: the failing tests.** `Cff-Test` is the PostScript name `Names("Cff-Test", "Cff Test", "Regular")` gives.
  - **`CffFontTests`:**

    | Test | It checks |
    | --- | --- |
    | `LoadsANameKeyedCffFont` | `CffOutlines` of the default builder: `Outlines` is `Cff`, `Cff` isn't CID-keyed, 4 glyphs, advances 500, 250, 600 and 650, and `GetGlyphId('A')` is 2 |
    | `LoadsACidKeyedCffFont` | `CidKeyed(2)`: `Cff.IsCidKeyed` |
    | `LoadsWithMaxpHalfAndNoOs2` | `maxp` as 0.5 (`00 00 50 00 00 04`) and no `OS/2`: 4 glyphs, weight 400, `Embedding` `Subset` |
    | `NotoSerifLoads` | Theory over Regular and Bold: `Cff`, not CID-keyed, 3,830 glyphs, PostScript names `NotoSerif-Regular` and `NotoSerif-Bold`, family "Noto Serif", weights 400 and 700, `Subset` |
    | `TheCutCjkFontLoads` | CID-keyed, 708 glyphs, 8 Font DICTs, `NotoSansCJKsc-Regular`, "Noto Sans CJK SC", weight 400 |
    | `ACffFontLaysOutAsATrueTypeFontDoes` | Noto Serif Regular: `Layout.IgnoredTables` is empty, and `FuzzTargets.ExerciseLayout` forms ligatures and kerns pairs, both counts above 0 |
    | `AGlyfMemberThrowsOnACffFont` | `GetGlyphData(1)` and `GetGlyphHeader(1)`: `InvalidOperationException`, "The font has CFF outlines, so it has no 'glyf' table." |
    | `TheEmbeddingRulesHoldForCffFonts` | fsType 0x0200 is refused with today's bitmap message, and 0x0100 gives `Whole` |
    | `EachRefusalNamesTheFont` | Theory, each with "Cff-Test: " first: CFF2 with no `CFF ` (`NotSupportedException`); `OTTO` with neither (`InvalidDataException`, "The font has no 'CFF ' table, which every CFF font needs."); no `hmtx` (the same, with 'hmtx'); `fvar` (today's variable-font message); CharstringType 1; a SyntheticBase; major version 2 |
    | `ATrueTypeFontWithACffTableReadsItsGlyf` | Version 0x00010000 with glyphs and a `CFF ` table: `Outlines` is `TrueType`, `Cff` is null, and glyph 2's header reads |
  - **`FontRegistryTests.RegisteringACffFontStillThrows`:** a theory over bytes, a stream and a path, with Noto Serif Regular. Each throws `NotSupportedException`, "NotoSerif-Regular: The font has CFF outlines (an OpenType .otf font), which aren't supported. Use a TrueType (.ttf) version of the font.", and the registry has no family afterwards.
  - **`TestFontsTests` and `FontToolsAgreementTests`,** as listed above.

- [ ] **Step 2: run** `CffFontTests`, `TrueTypeFontTests`, `FontRegistryTests`, `TestFontsTests` and `FontToolsAgreementTests`. Expected: the build fails, because there is no `FontOutlines`.

- [ ] **Step 3: build** ruling 9 and the registry's refusal, copy the fonts, and write the script. Check the script by running it on `scratchpad/dl-cjk/NotoSansCJKsc-Regular.otf` into an empty folder. Expected: it prints `b051a361...` and exits 0.

- [ ] **Step 4: run** the five classes. Expected: all pass.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - A CFF font needs `loca` and `glyf` too. Expected: `LoadsANameKeyedCffFont` fails.
  - The CFF2 refusal goes. Expected: its row of `EachRefusalNamesTheFont` fails.
  - The registry's refusal goes. Expected: `RegisteringACffFontStillThrows` fails.
  - `CffTable.Read` is given `numGlyphs - 1`. Expected: `NotoSerifLoads` fails.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#197 load CFF fonts`.

### Task 3: Glyph programs

**Files:**
- Create:
  - in `src/Maviray.Pdf/Fonts/Cff/`: `CharStringFlattener.cs`, `Type2Number.cs`, `Type2PathTracker.cs` (a stub until Task 4) and `CharStringOperand.cs`, the stack's entry;
  - in `tests/Maviray.Pdf.Tests/Fonts/Cff/`: `CharStringFlattenerTests.cs`, `CffProgramTests.cs` and `CffFontToolsAgreementTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fonts/TrueTypeFont.cs`: `GetCffPrograms` (ruling 10);
  - `tests/Maviray.Pdf.Tests/Validation/fonttools_check.py` and `FontTools.cs`: `programs` and `CheckPrograms` (ruling 18), and the docstring's usage.

**Interfaces:**
- Consumes: Task 1's `CffTable` and helpers; Task 2's fonts.
- Produces:
  - `CharStringFlattener.Flatten(CffTable cff, ushort glyph, int advance, ReadBudget budget)`, which returns `byte[]`, and `CharStringFlattener.BudgetFor(CffTable cff, int glyphs)`;
  - `Type2Number.Write(IBufferWriter<byte> output, long units)`;
  - `TrueTypeFont.GetCffPrograms(IReadOnlyList<ushort> glyphs)`;
  - `FontTools.CheckPrograms(string fontPath, IReadOnlyList<byte[]> programs)`, which returns `(int Glyphs, int Seac)`.

- [ ] **Step 1: the failing tests.** Programs are written as `TestCharString.Of`'s tokens, and an output is compared byte for byte with the tokens given.
  - **`CharStringFlattenerTests`:** unless a test says otherwise, the font is the default builder's with the program under test as glyph 1. The widths are 0 and 0, glyph 1's advance is 0, and the budget is `BudgetFor(cff, 1)`. A problem's message is "The 'CFF ' table has glyph 1, whose program {problem}.".

    | Test | It checks |
    | --- | --- |
    | `SubroutinesAreWrittenIn` | Local `30 40 rlineto return`, global `50 60 rlineto return`; `10 20 rmoveto -107 callsubr -107 callgsubr endchar` gives `10 20 rmoveto 30 40 rlineto 50 60 rlineto endchar` |
    | `OperandsAreCopiedAsWritten` | `0x1C 0x00 0x0A 20 rmoveto endchar`, 10 in Int16 form: the same bytes |
    | `OperandsCarryIntoAndOutOfASubroutine` | Local `rmoveto 5 return`; `10 20 -107 callsubr 6 rlineto endchar` gives `10 20 rmoveto 5 6 rlineto endchar` |
    | `EndcharInASubroutineEndsTheGlyph` | Local `30 40 rlineto endchar`; `10 20 rmoveto -107 callsubr` gives `10 20 rmoveto 30 40 rlineto endchar` |
    | `ASubroutineThatEndsWithoutReturnReturns` | Local `30 40 rlineto`: as with `return` |
    | `TheBiasFollowsTheCount` | Theory over local and global, with that many subroutines of `return`. 1,239: -107 and 1131 read, -108 and 1132 throw. 1,240: -1131 and 108 read, -1132 and 109 throw. 33,899: -1131 and 32767 read, -1132 throws. 33,900: -32768 and 1131 read, 1132 throws. The first throw reads "calls local subroutine -108, which the bias of 107 makes -1, outside 0 to 1238" |
    | `CallsWithoutSubroutinesAreDamage` | "calls a local subroutine, and its Font DICT has none"; "calls a global subroutine, and the font has none" |
    | `ASubroutineIndexMustBeAWholeNumber` | `0.5 callsubr`: "calls a subroutine with an index that isn't a whole number"; `callsubr` first: "calls a subroutine with no index" |
    | `NestingTenDeepIsRead` | Subroutines 0 to 9 each calling the next: reads. Eleven: "nests subroutines 11 deep, more than 10" |
    | `AReturnOutsideASubroutineIsDamage` | "returns outside a subroutine" |
    | `AProgramWithoutEndcharIsDamage` | `10 20 rmoveto`: "ends without endchar" |
    | `AnOperandPastTheEndIsDamage` | A program that ends with `0x1C 0x00`: "runs past its end" |
    | `EachGlyphUsesItsFontDictsSubroutinesAndWidths` | `CidKeyed(2)`: Font DICT 0 has local `1 1 rlineto return` and widths (500, 0), and Font DICT 1 has `2 2 rlineto return` and (400, 100). Glyphs 1 (Font DICT 0) and 2 (Font DICT 1), each `0 0 rmoveto -107 callsubr endchar` with advance 600, give `600 0 0 rmoveto 1 1 rlineto endchar` and `500 0 0 rmoveto 2 2 rlineto endchar` |
    | `TheWidthIsTheAdvance` | Widths 500 and 400. `250 10 20 rmoveto endchar` gives `200 10 20 rmoveto endchar` at 600, and `10 20 rmoveto endchar` at 500. `10 20 rmoveto endchar` gives `200 10 20 rmoveto endchar` at 600 |
    | `EachFirstOperatorCarriesTheWidth` | Theory over `50 0 10 hstem`, `50 0 10 hstemhm`, `50 0 10 vstem`, `50 0 10 vstemhm`, `50 0 10 hintmask 0x80`, `50 0 10 cntrmask 0x80`, `50 10 20 rmoveto`, `50 10 hmoveto`, `50 10 vmoveto` and `50 endchar`, each ended by `endchar` when it isn't one. Widths 0 and -50, advance 0: the same program without `50` |
    | `ARealNominalWidthWritesAFixedWidth` | Widths 0 and 400.5, advance 600: the width is `0xFF 0x00 0xC7 0x80 0x00` |
    | `ASpaceIsItsWidthAndEndchar` | `endchar`, advance 250: `250 endchar` |
    | `AWidthOutsideAnOperandsRangeIsDamage` | Widths 0 and -40000, advance 600: "has a width, 600 less nominalWidthX -40000, outside a Type 2 operand's range" |
    | `AnOddStemCountAfterTheWidthIsDamage` | `0 10 20 hstem 1 2 3 vstem`: "gives vstem 3 operands, not pairs" |
    | `TheMaskLengthFollowsTheStems` | Theory over 5, 8, 9 and 96 stems from `hstem` and `vstem`, in operators of at most 48 operands, then `hintmask` with 1, 1, 2 and 12 bytes, then `10 20 rmoveto endchar`: copied whole |
    | `OperandsBeforeTheFirstMaskAreItsVstems` | `0 10 hstem 0 10 20 10 hintmask 0xE0 10 20 rmoveto endchar`: three stems, one byte, copied whole |
    | `AMaskInASubroutineReadsItsBytesThere` | Local `hintmask 0xC0 10 20 rmoveto return`; `0 10 20 10 hstem -107 callsubr endchar` gives `0 10 20 10 hstem hintmask 0xC0 10 20 rmoveto endchar` |
    | `CntrmaskSetsTheLengthToo` | `0 10 20 10 hstem cntrmask 0xC0 hintmask 0x80 10 20 rmoveto endchar`: copied whole |
    | `StemsAfterTheFirstMaskAreDamage` | `0 10 hstem hintmask 0x80 0 10 vstem`: "declares stems after its first hintmask or cntrmask" |
    | `OperandsBeforeALaterMaskAreDamage` | `0 10 hstem hintmask 0x80 10 20 hintmask 0x80`: "gives operands to a hintmask after the first" |
    | `AMaskPastTheEndIsDamage` | Nine stems, then `hintmask 0xFF` at the end: "runs past its end" |
    | `NinetySixStemsAreRead` | 96, in operators of at most 48 operands, read; 97: "declares 97 stems, more than 96" |
    | `FortyEightOperandsAreRead` | 48 operands before `rlineto` read; 49: "has more than 48 operands" |
    | `AProgramOfTheLargestLengthIsRead` | Subroutines that write a program of exactly 65,535 bytes: it reads. One more byte: "is more than 65,535 bytes with its subroutines written in" |
    | `AGlyphThatReadsTheMostIsRead` | Subroutines of `dotsection`s, which write nothing, called until the glyph reads exactly 262,144 bytes: it reads. One more byte: "reads more than 262,144 bytes with its subroutines" |
    | `EachComputingOperatorIsRefused` | Theory over the twenty of ruling 16, each as `10 20 rmoveto 1 2 <op> endchar`: `NotSupportedException`, "uses 'add' (12 10), an operator that computes values, which isn't supported" for `add` |
    | `EachReservedOperatorIsDamage` | Theory over `op0`, `op2`, `op9`, `op13`, `op15`, `op16`, `op17`, `esc1`, `esc2`, `esc6`, `esc7`, `esc8`, `esc13`, `esc16`, `esc17`, `esc19`, `esc25`, `esc31`, `esc32`, `esc33`, `esc38` and `esc255`: "uses the reserved operator 15", or "12 6" |
    | `DotsectionIsDropped` | `10 20 rmoveto dotsection 5 5 rlineto endchar` gives it without `dotsection`; `5 dotsection` throws "gives dotsection operands" |
    | `FlexOperatorsAreCopied` | `flex`, `hflex`, `hflex1` and `flex1`, each after `0 0 rmoveto`: copied whole |
    | `EndcharWithTwoOperandsIsDamage` | `1 2 endchar`: "gives endchar 2 operands, not 0 or 4" |
  - **`CffProgramTests`,** through the font, named `Cff-Test` as in Task 2:

    | Test | It checks |
    | --- | --- |
    | `ProgramsAreBuiltForEachGlyphAsked` | `GetCffPrograms([2, 0, 2])` gives three programs: the first and the last are equal, and aren't the same array. `[]` gives none |
    | `AGlyphPastTheFontThrows` | `[4]`: `ArgumentOutOfRangeException`, `ParamName` "glyphs" |
    | `ATrueTypeFontHasNoCffPrograms` | Noto Sans Regular: `InvalidOperationException`, "The font has TrueType outlines, so it has no CFF programs." |
    | `AProgramsErrorNamesTheFontAndTheGlyph` | `Cff-Test` with glyph 2 `10 20 rmoveto`: "Cff-Test: The 'CFF ' table has glyph 2, whose program ends without endchar." |
    | `ACallsGlyphsShareABudget` | A glyph that reads 200,000 bytes: `[g]` builds, and `[g, g]` throws "Cff-Test: The 'CFF ' table reads more than A entries from its N bytes, so its parts must overlap or repeat.", with A = 16N + 2,048 + 262,144 |
    | `ProgramsBuildOnManyThreadsAtOnce` | Noto Serif Regular: every glyph's program, built one call per glyph on eight threads at once, equals the same built in one call on one thread |
    | `EveryTestFontsGlyphBuilds` | Theory over the three fonts: the programs of all glyphs build in one call, so no test font computes |
  - **`CffFontToolsAgreementTests.ProgramsAgreeWithFontTools`:** a theory over the three fonts. `CheckPrograms` on every glyph's program gives (glyph count, 0).

- [ ] **Step 2: run** the three classes. Expected: the build fails, because there is no `CharStringFlattener`.

- [ ] **Step 3: build** rulings 10 to 14 and 16, and the script's `programs` command, without seac, which Task 4 adds. No test of this task gives `endchar` four operands.

- [ ] **Step 4: run** the three classes. Expected: all pass.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - The 1,131 bias starts at 1,239. Expected: `TheBiasFollowsTheCount` fails.
  - The subroutine's index operand is written out. Expected: `SubroutinesAreWrittenIn` fails.
  - `endchar` in a subroutine returns. Expected: `EndcharInASubroutineEndsTheGlyph` fails.
  - Operands before a mask aren't counted as stems. Expected: `OperandsBeforeTheFirstMaskAreItsVstems` fails, and so does the CJK font's agreement.
  - The source's width is kept. Expected: `TheWidthIsTheAdvance` fails.
  - A width is written when the advance equals defaultWidthX. Expected: `TheWidthIsTheAdvance` fails.
  - Every integer is written in Int16 form. Expected: `OperandsAreCopiedAsWritten` fails, and the agreement doesn't, since it compares values.
  - Nesting stops at 11. Expected: `NestingTenDeepIsRead` fails.
  - The length limit is `>=`. Expected: `AProgramOfTheLargestLengthIsRead` fails.
  - Each glyph gets a budget of its own. Expected: `ACallsGlyphsShareABudget` fails.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#197 build glyph programs`.

### Task 4: Accented glyphs

**Files:**
- Create:
  - `src/Maviray.Pdf/Fonts/Cff/StandardEncoding.cs`;
  - `tests/Maviray.Pdf.Tests/Fonts/Cff/SeacTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fonts/Cff/CharStringFlattener.cs` and `Type2PathTracker.cs` (ruling 15);
  - `fonttools_check.py` and `FontTools.cs`: seac in `programs`, and the `encoding` command with `StandardEncodingSids` (ruling 18);
  - `CffFontToolsAgreementTests.cs`.

**Interfaces:**
- Consumes: Task 3's flattener and `CheckPrograms`.
- Produces: `StandardEncoding.Sid(int code)`, which returns `ushort` and gives 0 for a code past 255.

- [ ] **Step 1: the failing tests.**
  - **`SeacTests`:** a name-keyed font of five glyphs:
    - .notdef;
    - A (SID 34): `0 0 rmoveto 100 0 rlineto 0 100 rlineto endchar`;
    - acute (SID 125): `50 200 rmoveto 10 0 rlineto endchar`;
    - Aacute (SID 300): `20 30 65 194 endchar`;
    - B (SID 35).

    Widths are 0 and 0, and advances 0.

    | Test | It checks |
    | --- | --- |
    | `AnAccentedGlyphHoldsBothOutlines` | Glyph 3: `0 0 rmoveto 100 0 rlineto 0 100 rlineto -30 130 rmoveto 10 0 rlineto endchar` |
    | `TheAccentsFirstMoveBecomesAnRmoveto` | Theory: the accent as `200 hmoveto 10 0 rlineto endchar` gives `... 120 -70 rmoveto ...`, and as `200 vmoveto ...` gives `... -80 130 rmoveto ...` |
    | `TheComponentsHintsAndWidthsGo` | A as `40 0 10 hstem hintmask 0x80 0 0 rmoveto 100 0 rlineto 0 100 rlineto endchar`, the acute as `0 5 vstem 50 200 rmoveto 10 0 rlineto endchar`, and Aacute's advance 700: `700` and then `AnAccentedGlyphHoldsBothOutlines`' program |
    | `AComponentsSubroutinesAreWrittenIn` | A as `0 0 rmoveto -107 callsubr endchar`, with local `100 0 rlineto 0 100 rlineto return`: as `AnAccentedGlyphHoldsBothOutlines` |
    | `TheSeacGlyphsOwnPathComesFirst` | Aacute as `0 0 rmoveto 5 0 rlineto 20 30 65 194 endchar`: `0 0 rmoveto 5 0 rlineto -5 0 rmoveto 100 0 rlineto 0 100 rlineto -30 130 rmoveto 10 0 rlineto endchar` |
    | `FixedOperandsKeepTheirPlace` | A as `0 0 rmoveto 10.5 -3.25 rlineto endchar`, the acute as `0 0 rmoveto 1 1 rlineto endchar`, and Aacute as `0 0 65 194 endchar`: the accent's move is `-10.5 3.25 rmoveto`, as `0xFF 0xFF 0xF5 0x80 0x00 0xFF 0x00 0x03 0x40 0x00` |
    | `AnIsoAdobeCharsetFindsTheComponents` | The predefined charset, 229 glyphs, A at 34, the acute at 125, and the seac at 200: as `AnAccentedGlyphHoldsBothOutlines` |
    | `EachBrokenAccentThrows` | Theory, each message after "has glyph 3, whose program ": a CID-keyed font; code 300; code 0; code 66, which is B, with B left out of the charset; code 65.5; A itself accented (from glyph 1); A as `10 10 rlineto endchar` (draws before its first moveto); A as `0 0 rmoveto 1 2 3 rlineto endchar` (whose rlineto has 3 operands); the Expert charset (whose glyph isn't in the font) |
  - **`CffFontToolsAgreementTests`:**
    - **`TheStandardEncodingAgreesWithFontTools`:** for each of the 256 codes, `StandardEncoding.Sid` equals `StandardEncodingSids()`.
    - **`AccentedGlyphsAgreeWithFontTools`:** a name-keyed font made with `CffOutlines`, of 53 glyphs:
      - .notdef;
      - 25 bases, codes 65 to 89, each a moveto and one path operator in one of its forms: `rlineto`; `hlineto` and `vlineto` with odd and even counts; `rrcurveto`; `hhcurveto` and `vvcurveto` with and without their first operand; `hvcurveto` and `vhcurveto` with 4, 5, 8 and 9 operands; `rcurveline`; `rlinecurve`; `flex`; `hflex`; `hflex1`; `flex1` ending level and ending plumb. Three of them use 16.16 operands;
      - the acute (194) and the grave (193);
      - 25 seac glyphs, SIDs 300 to 324, each a base with an accent at its own `adx` and `ady`.

      `CheckPrograms` gives (53, 25).

- [ ] **Step 2: run** `SeacTests` and `CffFontToolsAgreementTests`. Expected: the build fails, because there is no `StandardEncoding`.

- [ ] **Step 3: build** ruling 15, the `encoding` command, and seac in `programs`.

- [ ] **Step 4: run** the two classes and `CharStringFlattenerTests`. Expected: all pass.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - The accent's move is rebased from (0, 0). Expected: `AnAccentedGlyphHoldsBothOutlines` fails.
  - `hvcurveto` doesn't alternate. Expected: `AccentedGlyphsAgreeWithFontTools` fails.
  - `flex1` takes the other direction. Expected: `AccentedGlyphsAgreeWithFontTools` fails.
  - The base's hints are kept. Expected: `TheComponentsHintsAndWidthsGo` fails.
  - Code 194 gives SID 124. Expected: `TheStandardEncodingAgreesWithFontTools` and `AnAccentedGlyphHoldsBothOutlines` fail.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#197 flatten accented glyphs`.

### Task 5: Damage and fuzzing

**Files:**
- Create: four files in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/font/`, `seed-cff-name-keyed`, `seed-cff-cid-keyed`, `seed-noto-serif-regular.otf` and `seed-noto-sans-cjk-sc-cut.otf`, written by the seed writer.
- Modify:
  - `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`: `ExerciseFont` (ruling 19), and its XML doc;
  - `tests/Maviray.Pdf.Tests/Fonts/DamagedFontTests.cs`: `Fonts` and `FontOf` gain "cff name-keyed" and "cff cid-keyed";
  - `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs` and `FuzzCorpusTests.cs`;
  - `docs/qa/guides/fuzzing.md`: the opening's "TrueType fonts" becomes "TrueType and CFF fonts", the font contract gains ruling 19, the seeds list gains its four, and the status is the day of the work.

**Interfaces:**
- Consumes: `GetCffPrograms` (Tasks 3 and 4) and the test fonts (Task 2).

- [ ] **Step 1: the failing tests.**
  - **`DamagedFontTests`' new fonts,** each made with `CffOutlines` and every glyph's advance in `hmtx`:
    - "cff name-keyed": two global and two local subroutines, a glyph with a hintmask after an implied `vstem`, a glyph with a width, and A, acute and Aacute as in `SeacTests`;
    - "cff cid-keyed": two Font DICTs, FDSelect in format 3, a local subroutine in each, and a hintmask in a subroutine.

    `EveryTruncationThrowsInvalidData` and `EveryByteChangeLoadsOrThrowsTheDocumentedExceptions` run over them unchanged.
  - **`FuzzTargetsTests`:**
    - `TheFontTargetBuildsEveryCffProgram`: `Run("font", ...)` is true for Noto Serif Regular and the cut CJK font;
    - `ACffFontWithADamagedProgramIsRefusedAtItsPrograms`: a font whose glyph 2 ends without `endchar` gives `ExerciseFont` false;
    - `ACffFontWithAComputingGlyphIsRefusedAtItsPrograms`: one whose glyph 2 uses `add` gives false.
  - **`FuzzCorpusTests.Seeds()`** gains the four seeds of ruling 19.

- [ ] **Step 2: run** `DamagedFontTests`, `FuzzTargetsTests` and `FuzzCorpusTests`. Expected:
  - the three `FuzzTargetsTests` and both damage tests' CFF cases fail, because `ExerciseFont` asks a CFF font for its `glyf`, which throws `InvalidOperationException`;
  - `TheSeedsAreTheBuildersFiles` fails, because the seeds aren't written.

- [ ] **Step 3: build** ruling 19. Write the seeds with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`, as the guide says, and update the guide.

- [ ] **Step 4: run** the three classes. Expected: all pass, and `EveryFileFitsTheDriver` passes with the new seeds.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - `ExerciseFont` builds no CFF program. Expected: `ACffFontWithADamagedProgramIsRefusedAtItsPrograms` fails.
  - The flattener writes `callsubr` after a subroutine's body. Expected: `EveryFileKeepsTheContract` fails on the CFF seeds with the target's finding.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#197 fuzz CFF fonts`.

### Task 6: The records

**Files:**
- Create: `docs/releases/0.11.0/execution-logs/<date>-issue-197-reading-cff-fonts.md`, dated the day the work is done.
- Modify: `docs/releases/0.11.0/README.md`.

- [ ] **Step 1: the log,** in the P3.22 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - the suite's count, and the gate comparison.

  It also records, for the spec's risk:
  - that no test font uses an operator that computes, from `EveryTestFontsGlyphBuilds`, and that the full CJK font doesn't either, from ruling 1;
  - that the maintainer has named no other `.otf` file.
- [ ] **Step 2: carry #196's records into the index.**
  - The spec's row becomes: "Approved, 2026-12-17, in [#196](https://github.com/Maviray/pdf/pull/196), merged as `46b4bef`. Its CI run [49944012451](https://github.com/Maviray/pdf/actions/runs/49944012451) passed, and the run on its CI record, [49944967280](https://github.com/Maviray/pdf/actions/runs/49944967280), on `1766882`, passed too. Design: [P3 CFF fonts, collections and system fonts](specs/2026-12-17-p3-cff-collections-system-fonts-design.md)".
  - A row for [#197](https://github.com/Maviray/pdf/issues/197), "P3.24 Reading CFF fonts", says "In review", with links to this plan and its log.
  - The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#197 record reading CFF fonts`, with this plan.
- [ ] **Step 4: the fuzz run.** The pull request changes `src/Maviray.Pdf/Fonts/**`, so the fuzz workflow runs each target for an hour. Expected: the `font` target passes with the new seeds, which the work item's "done when" asks for. Its run goes in the CI record with the build's.
