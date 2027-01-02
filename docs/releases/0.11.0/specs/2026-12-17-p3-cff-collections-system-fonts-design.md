# P3 CFF fonts, collections and system fonts: design

**Status:** approved, 2026-12-17, in [#196](https://github.com/Maviray/pdf/pull/196); CF-03 and the constraint on the same bytes amended 2026-12-18, in [#205](https://github.com/Maviray/pdf/pull/205); NA-01, FC-02 and SF-03 amended 2026-12-19, in [#207](https://github.com/Maviray/pdf/pull/207); NA-01, SF-03 and SF-04 amended 2026-12-20, in [#209](https://github.com/Maviray/pdf/pull/209). Release 0.11.0. The fifth and last spec for phase P3 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.18. It builds on:
- the [P1 fonts spec](../../0.1.0/specs/2026-11-20-p1-fonts-design.md), for what a font must be, how it is read, and how it is subset and written (F-02 to F-13);
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for the font registry, the default fonts package and the public API listing (L-09, L-15, L-16);
- the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md), for the fuzzing of the parsers and the damage tests (IM-09);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md), for font fallback and the approved renders (TX-04, VR-01 to VR-05);
- the [P3 kerning, ligatures and benchmarks spec](../../0.7.0/specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md), for the layout tables, and P3's benchmarks and targets (OT-01, OT-02, BM-01 to BM-04);
- the [P3 transformations and layouts spec](../../0.10.0/specs/2026-12-14-p3-transformations-layouts-design.md), for the gate files' hashes (RG-01).

## Intent

This spec completes the fonts of P3, FR-20 and FR-33, and checks P3's gate:
- **CFF fonts:** OpenType fonts with CFF outlines (`.otf`), name-keyed or CID-keyed, register and draw as TrueType fonts do, and are embedded as subsets of the glyphs a document uses;
- **collections:** a face of a TrueType or OpenType collection (`.ttc`, `.otc`) registers by its index, and a file's faces can be listed;
- **the system fonts package:** `Maviray.Pdf.Fonts.System` finds the fonts installed on Windows, macOS and Linux, and registers a family by its name;
- **P3's gate:** the four benchmark scenarios meet their targets.

**Who it serves:**
- a company whose house fonts are `.otf` files, as many commercial fonts are;
- documents in Chinese, Japanese or Korean, whose open fonts, such as Noto Sans CJK, ship as CID-keyed CFF fonts and as collections;
- desktop and server applications that set a document in a font the machine has, such as Calibri on Windows, by its name, without shipping font files.

The invoice, the library's driving document, uses none of it, and doesn't change.

**The maintainer's calls, 2026-12-17:**
- **The system fonts package** is for applications on desktops and servers that want a document in an installed family, named as the system names it. The author's account of who calls it and for which fonts was approved ("yes that makes sense lets go with this"). Windows ships some families only in collections, Cambria among them, so collections join this release.
- **CFF glyphs** are embedded as a full subset, approach C below. It was the author's recommendation, and the maintainer chose it ("lets go with your recommendation").
- **The design below** was played back to the maintainer before it was written, and approved ("looks good. proceed"): how CFF fonts are read and embedded; collections and the face index; the listing of a file's faces; the package's folders and calls; the gates; and the order of the work items. What was settled after that is marked as the author's call.

**The gates:** 0.11.0's is RG-02, a font sampler in PDF/A-2b, checked from the file, with its renders approved. P3's is RG-03, a benchmark run that meets every target.

## Goals, non-goals, anti-goals

**Goals**

1. An OpenType font with CFF outlines registers and draws as a TrueType font does: the same matching, fallback, kerning and ligatures, from the same tables.
2. A CFF font is embedded as a subset that holds only the glyphs the document uses, each glyph's program with the subroutines it calls written into it, so a document in a CJK font carries its glyphs, not the font.
3. A face of a `.ttc` or `.otc` collection registers by its index, and `FontRegistry.ReadFaces` lists a file's faces: their family, weight and style, and whether the library can use them.
4. `Maviray.Pdf.Fonts.System` lists the families installed on Windows, macOS and Linux, and registers a family's faces with one call, in managed code only.
5. A document that uses none of this is written as in 0.10.0, byte for byte, with the same passes.
6. A PDF/A-2b or PDF/A-3b document set in CFF fonts passes veraPDF, and is written with the same bytes on every platform.
7. Every benchmark scenario meets P3's targets.

**Non-goals for this spec**

- **CFF2 outlines and variable fonts,** of either outline kind. They are refused, as variable fonts are today.
- **Colour fonts, web fonts (WOFF and WOFF2), Type 1 fonts (`.pfb`), and Mac resource-fork fonts (`.dfont`).** Colour fonts follow in P5 (FR-36); the others stay refused, or aren't looked for.
- **CFF fonts with Type 1 glyph programs (`CharstringType` 1), or a `SyntheticBase`.** OpenType doesn't allow them; they are refused.
- **Subroutines in the subset.** Putting common pieces of the subset's glyphs back into subroutines would make it smaller still; it stays a later option.
- **The width of a face (`usWidthClass`)** in matching. The registry matches by family, weight and style, as today. The package prefers a face of normal width where a family has several of one weight and style (SF-03).
- **fontconfig's configuration** (its extra folders, aliases, substitutions and rejections), the Windows registry's font list, and fonts that applications keep in folders of their own.
- **Generic families,** such as `sans-serif` or `serif`, and finding a font by the characters it covers.
- **Fonts installed while the process runs.** `FontCatalog.Installed` is read once; `FontCatalog.Scan` sees them.

**Anti-goals.** This work fails, even if every test passes, if:

- a document set in TrueType fonts differs from 0.10.0's by a byte, or runs a pass it didn't run before;
- a glyph in an embedded CFF program draws anything but its source glyph's outline, or has another width;
- a PDF/A file set in a CFF font fails veraPDF, or its text copies out differently from the same text in a TrueType font;
- a damaged or hostile font crashes, hangs or takes unbounded memory, where it should throw `InvalidDataException` or `NotSupportedException` (F-02, IM-09);
- the core reads a folder, or a file the caller didn't name: the core never scans;
- the package calls native code, starts a process or reads the registry, or behaves differently when trimmed or compiled ahead of time;
- the package registers a face the caller didn't ask for, or a face that can't load leaves a family half-registered (SF-04);
- a document set in an installed font differs by a byte from the same document with the font registered from its path;
- a public name copies one that is distinctive to another library, such as `FontManager`, `RegisterFontWithCustomName`, `UseEnvironmentFonts` or `FontDiscoveryPaths`.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code (NFR-01);
  - trimming- and AOT-safe (NFR-02), which `IsAotCompatible` checks for every package;
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API and the registries public, with XML docs on every public member;
  - clean-room.
- **The parsers' contract** (F-02, IM-09): a font is loaded, or refused with `InvalidDataException` or `NotSupportedException`. No other exception escapes, and every message names the font by its PostScript name once the `name` table is read. The CFF reader is a parser, so it is fuzzed, and its reads are bounded as OT-02 bounds the layout tables'.
- **PDF/A:**
  - a glyph's width in the embedded program agrees with `/W`, which veraPDF checks (ISO 19005-2, 6.2.11.5);
  - every glyph a document draws is in the program, and no `.notdef` is drawn, which the library already checks for each font (F-09);
  - with `Identity-H`, a CIDFont may have any `/CIDSystemInfo`, so `Adobe-Identity-0` serves both outline kinds.
- **The same bytes on every platform:** an embedded program follows from the font and the document's CIDs alone. Every number it writes is an integer, or a real copied from the source font's bytes, so no number is formatted on one platform and parsed on another.

  *Amended on 2026-12-18, after P3.25's review, by the maintainer's decision: a real may also be written from integers, digit by digit, as CF-03's scale for a font's em is. No floating-point number is formatted, so the reason holds.*
- **Test fonts** are kept in the repository under their licences, with the licence files beside them (F-12). A font the repository changes, such as a CJK font cut down to a few hundred glyphs, is one whose licence declares no Reserved Font Name.
- **The element protocol,** the layout and the benchmarks don't change. The benchmarks use no CFF font, so the allocation guard's ceilings stay.

## Approaches considered

**How CFF glyphs are embedded.** The maintainer chose C, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. The whole CFF table | The least work, and what the design document allowed for a first version. But a CJK font puts megabytes into every document, and P1's rule that every font is embedded as a subset breaks | Rejected |
| B. The used glyphs, with all the font's subroutines | Small for a Latin font, but a CJK font's subroutines alone run to megabytes, which every document would carry | Rejected |
| **C. The used glyphs, each with the subroutines it calls written into it** | The smallest file, at the cost of the largest piece of work: an interpreter for Type 2 glyph programs, which has to be fuzzed | **Chosen** |

**How the program is written into the PDF.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. A bare CFF program, CID-keyed, in `FontFile3` with `/Subtype /CIDFontType0C`** | The form PDF readers have handled longest for CID fonts with CFF outlines. It holds only what the PDF uses, and one form serves name-keyed and CID-keyed fonts | **Chosen** |
| B. The OpenType file, in `FontFile3` with `/Subtype /OpenType` | Allowed since PDF 1.6, but it carries tables the PDF doesn't use, and older readers handle it less well | Rejected |
| C. A name-keyed program in a simple `Type1C` font | Simple fonts hold at most 256 glyphs, and lose `Identity-H`, which every other font uses | Rejected |

**How installed fonts are found.** Played back to the maintainer, and approved.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Read the standard font folders, and each file's `name` and `OS/2` tables** | Managed, the same code on every platform, trimming- and AOT-safe. It misses folders that only fontconfig's configuration adds | **Chosen** |
| B. Ask the system: DirectWrite, Core Text or fontconfig | What desktop applications do, but native calls on three platforms, against NFR-01 | Rejected |
| C. Run `fc-list` | Linux only, and it starts a process | Rejected |

**How a collection's face is chosen.** Played back to the maintainer, and approved.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. By its index in the file, from 0** | One number, which can't be ambiguous, counted as FreeType and SkiaSharp count | **Chosen** |
| B. By its name | Faces of one collection can share a family, and their names come in several languages | Rejected. `ReadFaces` gives each face's names, to choose an index by |

## Design

The decisions have ids, so plans and tests can refer to them. NA is the public names, CF CFF fonts, FC font collections and files' faces, SF the system fonts package, and RG the release's gates.

### NA-01 Public names

| Concept | Name |
| --- | --- |
| A face of a collection | `FontRegistry Register(string family, string path, int faceIndex, FontWeight? weight = null, bool? italic = null)`, and the same with `byte[] data` and `Stream data` in place of `path` |
| A file's faces | `static IReadOnlyList<FontFaceInfo> FontRegistry.ReadFaces(string path)`, `ReadFaces(byte[] data)` and `ReadFaces(Stream data)` |
| What a face is | `sealed class FontFaceInfo`, with `int Index`, `string? Family`, `FontWeight Weight`, `bool Italic`, `int WidthClass`, `string? PostScriptName` and `string? NotSupportedReason` |
| The installed fonts | `sealed class FontCatalog`, with `static FontCatalog Installed { get; }` and `static FontCatalog Scan(IEnumerable<string> folders)` |
| What a catalog holds | `IReadOnlyList<string> Families`, `IReadOnlyList<FontCatalogFace> Faces`, `IReadOnlyList<SkippedFontFile> Skipped` and `IReadOnlyList<string> Folders` |
| A face in a catalog | `sealed class FontCatalogFace`, with `string Path`, `int Index`, `string Family`, `FontWeight Weight` and `bool Italic` |
| What a catalog left out | `sealed class SkippedFontFile`, with `string Path`, `int? Index` and `string Reason` |
| Registering an installed family | `static FontRegistry RegisterSystemFamily(this FontRegistry registry, string family)`, and the same with a `FontCatalog catalog` last, in `static class SystemFontRegistration` |
| Trying to | `static bool TryRegisterSystemFamily(this FontRegistry registry, string family)`, and the same with a `FontCatalog catalog` last |

`FontRegistry`'s three `Register` methods stay as they are, and register face 0. The three new ones take the face's index third, so `Register("Noto Sans CJK JP", path, faceIndex: 2)` reads as the playback had it. *The author's call, after the playback, which added `faceIndex` as a last optional parameter: that would have changed the three methods' signatures, and every 0.x release has the `AssemblyVersion` 0.0.0.0, so a library compiled against 0.10.0 would have loaded 0.11.0 and failed with `MissingMethodException`. New overloads change nothing that exists.*

*Amended on 2026-12-19, after P3.26's review, by the maintainer's decision: `FontFaceInfo` also has `string? DamageReason` (FC-02).*

The package's types are in the `Maviray.Pdf` namespace, as `DefaultFonts` is. No type is called `SystemFonts`, the name of a type in `System.Drawing` that Windows Forms code imports: a program that uses both would no longer compile. *The author's call, after the playback, which named the catalog `SystemFonts.Installed`.*

```csharp
// .otf files register as .ttf files do.
FontRegistry.Default.Register("Brand Serif", "fonts/BrandSerif-Regular.otf");
FontRegistry.Default.Register("Brand Serif", "fonts/BrandSerif-Bold.otf");

// A face of a collection, by its index; ReadFaces tells which index is which.
foreach (var face in FontRegistry.ReadFaces("fonts/NotoSansCJK-Regular.ttc"))
{
    Console.WriteLine($"{face.Index}: {face.Family} {face.Weight}{(face.Italic ? " italic" : "")} {face.NotSupportedReason}");
}
FontRegistry.Default.Register("Noto Sans CJK JP", "fonts/NotoSansCJK-Regular.ttc", faceIndex: 0);

// Installed fonts, with Maviray.Pdf.Fonts.System.
FontRegistry.Default.RegisterSystemFamily("Calibri");
if (!FontRegistry.Default.TryRegisterSystemFamily("Segoe UI"))
{
    FontRegistry.Default.RegisterNotoSans();
}
var families = FontCatalog.Installed.Families;
```

**Arguments** are checked at the call:
- `faceIndex` must be from 0 to the file's face count less 1, and only 0 for a file that is one font. Another throws `ArgumentOutOfRangeException`, with the face count in its message.

  *Amended on 2026-12-19, after P3.26's review, fixing its minor 4: a negative `faceIndex`, which no file has, throws before the file is read, so its message says that faces are counted from 0, without the count.*
- `ReadFaces` throws `ArgumentNullException` for a null path, data or stream, `ArgumentException` for an empty path, and, for a path, what `File` throws for a file it can't read.
- `Scan` throws `ArgumentNullException` for null folders or a null folder, and `ArgumentException` for an empty one.

  *Amended on 2026-12-20, after P3.27's review, fixing its minor 5: `Scan` also throws `ArgumentException` for a folder that isn't a valid path, such as one with a NUL character, for the parameter `folders`, before any folder is read.*
- `RegisterSystemFamily` and `TryRegisterSystemFamily` throw `ArgumentNullException` for a null registry or catalog, and `ArgumentException` for a null or blank family, as `Register` does.

### CF-01 What a CFF font must have

F-02's table gains these rows, and its `OTTO` row, which refused every CFF font, goes:

| Input | Result |
| --- | --- |
| sfnt version `OTTO`, with `head`, `hhea`, `maxp` (version 0.5 or 1.0), `hmtx`, `cmap` and `CFF ` | Loaded |
| `OTTO` with `CFF2` and no `CFF ` | `NotSupportedException`: CFF2 outlines aren't supported; use a version of the font with CFF or TrueType outlines |
| A `CFF ` table whose `CharstringType` isn't 2, or which has a `SyntheticBase` | `NotSupportedException` |
| `ttcf`: a collection | A face, by its index (FC-01) |

`loca` and `glyf` aren't needed in a CFF font, and aren't read there. The other rules of F-02 hold for both outline kinds: variable and colour fonts, web fonts, a font with no Unicode `cmap`, and embedding that `OS/2.fsType` forbids, are refused as before.

**What is read of `CFF `, on loading,** with every offset and length checked against the table, and every count spent from a read budget as OT-02 has it:
- the header, at major version 1;
- the Name INDEX, which must hold one name, and the Top DICT INDEX, which must hold one DICT;
- the String INDEX and the Global Subr INDEX;
- the CharStrings INDEX, whose count must be `maxp.numGlyphs`;
- a name-keyed font's Private DICT and its local Subrs, and its charset, which seac needs (CF-02);
- a CID-keyed font's (one with an `ROS`): its FDArray, of 1 to 256 Font DICTs, each with its Private DICT and local Subrs, and its FDSelect, in format 0 or 3, which must give every glyph a Font DICT in the FDArray.

An INDEX's offset size is 1 to 4, its offsets start at 1 and never decrease, and they stay inside the table. A DICT's operands and operators follow the CFF specification, and a value outside its range, such as a negative offset, is damage. A damaged structure throws `InvalidDataException` naming the part and the problem.

**What layout reads doesn't change:** `cmap`, `hmtx`, `OS/2`, `hhea`, `post`, `name`, GDEF, GSUB and GPOS, as for a TrueType font. So kerning, ligatures, fallback, hyphenation and line breaking work in CFF fonts with no change to the text engine. The font's bounding box comes from `head`, as for a TrueType font.

**A glyph's program is read when the glyph is embedded** (CF-02), as a TrueType glyph's components are (F-05). A damaged one throws `InvalidDataException`, naming the font and the glyph, when the document is written.

### CF-02 Glyph programs

A glyph's program is a Type 2 charstring, which the library interprets far enough to copy it without its subroutine calls.

- **Subroutines are written in.** Each `callsubr` and `callgsubr` is replaced by the subroutine's body, without its `return`, at every depth, with the biases of the CFF specification (107, 1,131 or 32,768, from the INDEX's count). An `endchar` inside a subroutine ends the glyph.
- **Hints stay.** `hstem`, `vstem`, their `hm` forms, `hintmask` and `cntrmask` are copied as given. The interpreter counts the stems, including the `vstem` a `hintmask` implies when operands precede it, so it knows each mask's length.
- **The width is the font's advance.** The width a program gives, if any, is dropped, and the glyph's `hmtx` advance is written in its place, as the Private DICT's `defaultWidthX` and `nominalWidthX` require. So the program's width and `/W` always agree. *The author's call: the widths the source's programs give usually equal `hmtx`, but a font where they don't would fail veraPDF.*
- **Accented glyphs (seac) are flattened.** In a name-keyed font, an `endchar` with four operands (`adx ady bchar achar`) draws two glyphs of the standard encoding, found by name through the charset. The subset's glyph holds both outlines, the accent's moved by `adx` and `ady` as the Type 2 specification places it, so it needs no other glyph. In a CID-keyed font, such an `endchar` is damage.
- **Operators that compute are refused.** The escape operators from `and` (12 3) to `roll` (12 30), arithmetic, storage, `ifelse` and `random` among them, make a glyph's program depend on values the interpreter would have to compute. A glyph that uses one throws `NotSupportedException`, naming the operator. `dotsection`, which the specification deprecates, is dropped.
- **Limits:**
  - the argument stack holds at most 48 operands, and subroutines nest at most 10 deep, as the Type 2 specification sets;
  - at most 96 stems;
  - a glyph's program, with its subroutines written in, is at most 65,535 bytes. Real glyphs are a few hundred bytes; the limit keeps a program whose subroutines call each other many times from growing past any memory. *The author's call.*

  A program that passes a limit, ends without `endchar`, calls a subroutine that doesn't exist, or runs past its end, is damaged.

### CF-03 The embedded program

The library writes a CID-keyed CFF program, whatever the source's kind. It holds:
- **the header,** version 1.0;
- **the Name INDEX,** with the font's name as `/BaseFont` gives it: tagged for a subset (F-09), the PostScript name for a whole font;
- **the Top DICT,** with `ROS` Adobe, Identity, 0; `CIDCount`, the number of glyphs; the source's `FontBBox` and `FontMatrix`, copied as they are written in the source; and the offsets of the parts below;
- **the glyphs in CID order:** glyph `n` is CID `n`, from CID 0, which is `.notdef`, to the last CID the document assigned (F-07). A source glyph that two CIDs share, such as a space and a no-break space, is in the program once for each, as F-08 has it for TrueType;
- **the charset,** in format 2, one range that maps each glyph to its CID;
- **the FDArray:**
  - from a CID-keyed source, the Font DICTs the program's glyphs use, in the order their first glyph comes, each with its `FontMatrix` copied;
  - from a name-keyed source, one Font DICT, with the identity `FontMatrix` [1 0 0 1 0 0], so the Top DICT's matrix is the source's scale;

  each with its Private DICT: the source's entries, copied, without `Subrs`;
- **the FDSelect,** in format 3;
- **an empty Global Subr INDEX,** and no local Subrs: each glyph's program is CF-02's, with its subroutines written in.

*Amended on 2026-12-18, after P3.25's review, by the maintainer's decision: a source without a `FontMatrix` in its Top DICT gets [1/u 0 0 1/u 0 0] there, for an em of u units, when it is name-keyed, or when it is CID-keyed with an em other than 1,000 and no matrix in its Font DICTs. A reader takes a matrix left out as the default, 0.001, which draws a font of another em at the wrong size, while `/W` gives its widths at 1,000/u. 1/u is written from integers: exactly where a power of ten up to 10^14 is a multiple of u, as for 1,000, which gives the default's bytes, and for 2,048; otherwise to ten digits.*

The same font and CIDs give the same bytes, on every platform and in every run.

**A font that may not be subset** (F-06, F-11) is written the same way with all its glyphs: CIDs 0 to the last the document assigned, as above, then every glyph of the font the document didn't use, in glyph order. Its name has no tag. *The author's call: one way of writing serves both, and keeps the subroutines out of every program, which a CID-keyed program needs for seac anyway.*

### CF-04 PDF objects

F-09's objects, with these differences for a CFF font:

| Object | For a CFF font |
| --- | --- |
| Type 0 font | Unchanged: `/Encoding /Identity-H`, `/DescendantFonts` and `/ToUnicode` |
| CIDFont | `/Subtype /CIDFontType0`, `/CIDSystemInfo` Adobe, Identity, 0, and `/W` as F-09 computes it from `hmtx`. No `/CIDToGIDMap`, which a CIDFontType0 doesn't have: the program's charset maps CIDs to glyphs |
| FontDescriptor | As F-09, with `/FontFile3` in place of `/FontFile2` |
| `FontFile3` stream | `/Subtype /CIDFontType0C`, Flate-compressed, holding CF-03's program. No `/Length1` |

The subset tag is F-09's, from the PostScript name and the list of CIDs. pdffonts reports each CFF font as `CID Type 0C`, with `emb`, `sub` and `uni` yes, and `sub` no for a whole font.

### FC-01 Collections

- **What is accepted:** a `ttcf` header, version 1.0 or 2.0, with 1 or more faces, whose offsets lie in the file. Each face's table directory is checked as a single font's (F-02, CF-01), and its tables' offsets count from the start of the file, as the format has them.
- **A face is chosen** by `faceIndex`, counted from 0. A file that is one font has one face, 0.
- **A face loads as a font of its own:** its tables are copied out of the collection into a font file of their own, which the loaded face keeps. So a face from a collection is matched, laid out and embedded as that file would be, and keeps only its own tables in memory. A whole face's `FontFile2` (F-11) is that file.
- **The same document:** a document drawing a face from a collection is, byte for byte, the document drawing the face's own file, when the face is embedded as a subset.
- **Web fonts** stay refused, collections among them.

### FC-02 A file's faces

`FontRegistry.ReadFaces` lists every face of a file, in index order, without registering any:
- **`Index`:** the face's index, from 0.
- **`Family`:** the family as the font names it, from `name` ID 16, else ID 1, as the parser reads it (F-03), or null when the font names none.
- **`Weight` and `Italic`:** as `Register` reads them when it isn't given them: `usWeightClass` when it is from 1 to 1,000, else 400, or without `OS/2` 700 or 400 from `head.macStyle`; italic from `fsSelection` or `macStyle`.
- **`WidthClass`:** `OS/2.usWidthClass`, from 1 to 9, or 5, normal, when the font has no `OS/2` or another value. *The author's call, after the builder check: the package needs it to prefer the normal width (SF-03), and it uses the core's public API only.*
- **`PostScriptName`:** from `name` ID 6, or null.
- **`NotSupportedReason`:** null when the face can be registered, and otherwise the message of the `NotSupportedException` that registering it throws: a variable or colour font, CFF2 outlines, no Unicode `cmap`, or embedding that `fsType` forbids.

It reads the file's header, each face's directory, and the tables it needs for these, `name`, `OS/2`, `head`, `cmap`'s list of subtables, and whether `fvar`, `CFF2` or a colour table is there. From a path it reads only those parts of the file, not all of it, so listing a large collection is quick. It doesn't look for damage elsewhere, so a face it lists as usable can still be refused by `Register` with `InvalidDataException`.

It throws `NotSupportedException` for a web font, as `Register` does, and `InvalidDataException` for a file that isn't a font, or whose header or a directory is damaged.

*Amended on 2026-12-19, after P3.26's review, by the maintainer's decision: a face damaged in a part the listing reads, or missing a table every font needs, no longer makes `ReadFaces` throw. It is listed with **`DamageReason`**, the message of the `InvalidDataException` that registering it throws, and the file's other faces are listed as usual. A face has at most one of `NotSupportedReason` and `DamageReason`: the one `Register` meets first, in its order, which is `name`; the directory's refusals, then its missing tables; `head`; `cmap`; `OS/2`; embedding. A damaged table counts as missing for the face's other fields. `ReadFaces` still throws `InvalidDataException` for a file that isn't a font, or whose header or a directory is damaged.*

### SF-01 The package

- **The project** is `src/Maviray.Pdf.Fonts.System`, with the package ID `Maviray.Pdf.Fonts.System`. It joins the solution, so CI builds, checks, packs and publishes it with the other three. Its package depends on `Maviray.Pdf` of exactly its own version, as L-15 has it.
- **It uses the core's public API only:** `FontRegistry.Register` and `FontRegistry.ReadFaces`.
- **It reads files and folders, and nothing else:** no native calls, no processes, no registry, no environment beyond the variables SF-02 names.
- **It has its own `PublicApi.txt`** and test (L-16), and the XML docs check of the build covers it.
- **The core still never scans.** Only this package reads folders.

### SF-02 Where it looks

`FontCatalog.Installed` searches these folders, in this order, with the user's before the system's:

| Platform | Folders |
| --- | --- |
| Windows | `%LOCALAPPDATA%\Microsoft\Windows\Fonts`, then the Windows fonts folder (`Environment.SpecialFolder.Fonts`) |
| macOS | `~/Library/Fonts`, `/Library/Fonts`, then `/System/Library/Fonts` |
| Linux and FreeBSD | `$XDG_DATA_HOME/fonts` (by default `~/.local/share/fonts`), `~/.fonts`, then `fonts` in each folder of `$XDG_DATA_DIRS` (by default `/usr/local/share` and `/usr/share`) |
| Any other, such as a browser | None: the catalog is empty |

- Every folder is searched with its subfolders, each folder's entries in ordinal order of their names. Links to files are followed; links to folders aren't, so no folder is searched twice by a loop.
- Files with the extensions `.ttf`, `.otf`, `.ttc` and `.otc`, in any case, are read. Others are passed over, unlisted.
- A standard folder that doesn't exist is left out of `Folders`.

`FontCatalog.Scan(folders)` searches the folders it is given, in order, by the same rules, so tests, and applications with fonts of their own, can point it anywhere. A folder it is given that doesn't exist is in `Skipped`, with no index.

### SF-03 The catalog

- **Reading:** each file is read with `FontRegistry.ReadFaces`, so only the parts FC-02 names.
- **What is listed:** each face that `ReadFaces` reports usable, with a family, is in `Faces`, in the order found: by folder, by path, then by index.
- **What is skipped,** in `Skipped`, with the reason:
  - a folder that can't be read, with no index;
  - a file that can't be read, isn't a font, or is a web font, with no index, and the exception's message as the reason;
  - a face with a `NotSupportedReason`, which is the reason;
  - a face whose font names no family;
  - a face whose family, weight and style a listed face has already. Of the two, the one whose `WidthClass` is nearer 5, normal, is listed; between equals, the one found first. The reason names the listed face's path and index. *The author's call: the registry has no width, and a reader asking for "Noto Sans" expects the normal width, not a condensed face that sorts first.*

  *Amended on 2026-12-19, after P3.26's review, by the maintainer's decision: a face with a `DamageReason` (FC-02) is skipped too, with it as the reason, and the file's other faces are read as usual.*

  *Amended on 2026-12-20, after P3.27's review. Fixing its minor 2: a file of length 0, or a link whose last target has length 0, is skipped without being opened, with the reason "The file is empty.", so a named pipe, whose opening waits for a writer, can't hold up the search. By the maintainer's decision, on its minor 1: any failure to read a file but running out of memory skips the file, so one file can't stop the search, nor make `Installed` throw for the rest of the process. The reason is the exception's message, after its type's full name when `ReadFaces` doesn't document the exception.*
- **`Families`** are the listed faces' families, each once, as the first face found spells it, sorted by ordinal order ignoring case. Families compare by ordinal, ignoring case, as the registry's do.
- **`Installed`** is searched on its first use, once in the process, and is safe to use from many threads. *The author's call: an application registering fonts for each request shouldn't read hundreds of files each time. `Scan` reads again.*
- **The time:** P3.27's log records how long `Installed` takes on the maintainer's machine, whose Windows fonts folder holds 353 font files.

### SF-04 Registering a family

`RegisterSystemFamily(family)` registers every face that `FontCatalog.Installed` lists for the family, and the overload with a catalog, that catalog's:
- **under the family's name as the catalog spells it,** with each face's path, index, weight and style, so the document is what registering each file by its path would give;
- **in the catalog's order of faces;**
- **loading every face before it registers any,** so a face that can't load, such as a damaged one, registers none of the family, and its `InvalidDataException` or `NotSupportedException` escapes naming the file. It reads each file once, and registers its faces in a registry of its own first, which loads them; then it registers them from the same bytes. So the core needs no call that loads a face without registering it, and each face is parsed twice. *The author's call, after the builder check.*
- **through `Register`,** so a face whose weight and style the registry has for the family already throws `ArgumentException`, as `Register` does. The faces registered before it stay registered. *The author's call: the clash is a caller's mistake, such as registering a family twice, and the package can't see the registry's faces without making them public.*

A family the catalog doesn't list throws `ArgumentException`, naming the family and saying it isn't installed. `TryRegisterSystemFamily` returns false for it instead, and true when it registered the family; it throws as `RegisterSystemFamily` does for every other failure.

*Amended on 2026-12-20, after P3.27's review. By the maintainer's decision, on its minor 3: a family the catalog lists no face of, but skipped faces of, such as a variable or colour font, is installed, so the message says "The family '...' is installed, but the catalog skipped each of its faces: FontCatalog.Skipped gives the reasons." `TryRegisterSystemFamily` returns false for it, as before. Fixing its minor 4: a face the catalog lists that its file no longer has, after a change since the search, throws `IOException` naming the face and the file, with `Register`'s `ArgumentOutOfRangeException` inside, and registers none of the family.*

### RG-01 What doesn't change

- **A document that uses no CFF font and no collection** is written as in 0.10.0, byte for byte, and runs the passes it runs in 0.10.0.
- **The gate files:** the thirteen earlier gate files, which are the ten gate files and the navigation, paragraph and layout samplers, use none of it, so they keep the hashes 0.10.0's release recorded, and their approved renders. Each work item's log records the comparison.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.
- **What changes for a caller:** a CFF font and a collection are no longer refused, and their messages go. Every other refusal keeps its message.

### RG-02 The 0.11.0 gate

**A font sampler,** in PDF/A-2b, on A5 pages, covers:
- **Latin text in a name-keyed CFF font,** in two weights, kerned and ligated, and hyphenated in German;
- **Chinese or Japanese text in a CID-keyed CFF font** whose glyphs come from several Font DICTs, with Latin words in it, by fallback (TX-04);
- **faces from collections:** a TrueType face and a CFF face, each other than face 0;
- **the same text in a CFF face and in a TrueType face,** side by side.

It passes when:
- qpdf and veraPDF pass it;
- pdffonts reports each CFF font as `CID Type 0C` and each TrueType font as `CID TrueType`, each embedded, as a subset, with a ToUnicode map;
- read back from the file:
  - each embedded CFF program is CID-keyed, has no subroutines, and holds `.notdef` and the glyphs the sampler draws, and nothing else;
  - every glyph of every embedded program, of both kinds, draws its source glyph's outline, and has its width, as fontTools reads them;
  - each embedded program's size is recorded, and the CJK font's is under the bound the plan sets;
  - its text copies out as the source strings, from pdftotext and PDFium;
- the sampler's SHA-256 is the same on Windows and Linux;
- the only diagnostics are those it sets out to raise;
- its renders match the approved ones.

**Also:**
- every other gate document keeps its hash and renders (RG-01);
- the error cases of NA-01, CF-01, CF-02, FC-01, FC-02 and SF-04 have tests;
- the fuzz target `font` gains CFF fonts and collections, and the fuzz runs of P3.24 to P3.26 pass (IM-09);
- the viewer check gains the font sampler: how Acrobat, Chrome and Firefox show the CFF and CJK text, and what Acrobat copies of it.

### RG-03 P3's gate

- **The run:** the benchmarks of `develop` after P3.27, run on the maintainer's development machine, as the targets require (design document, P3's targets), in full, with BenchmarkDotNet's default settings and the file sizes.
- **It passes** when each of the four scenarios meets its three targets: its mean time and file size from the run, and its allocations from the allocation guard in the CI run of the same commit.
- **The report** goes to `docs/qa/reports/YYYY-MM-DD-benchmark-run.md`, as 0.7.0's did, with the machine, the commit, each scenario's figures against its targets, and PDFsharp/MigraDoc's figures beside them.
- **A miss** holds the release. The maintainer decides between a fix, as a work item of its own, and new targets with a reason.

### RG-04 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.18):
- **Public API design:** a principle for fonts, with NA-01's names.
- **Fonts:** CFF fonts and collections are read, and "Not in v1" keeps variable fonts, CFF2 and colour fonts.
- **Font subsetting and embedding:** the rule for CFF fonts becomes CF-03 and CF-04's full subset, in place of a first version that embeds the whole CFF table, and the table of PDF objects names both kinds.
- **Testing and validation:** the font parser's and subsetter's checks cover CFF fonts and collections.
- **Packaging:** the system fonts package arrives with release 0.11.0, and how it finds fonts.
- **Roadmap:** 0.11.0 carries collections too.

P3.27 adds the package to the living files that name the packages: `docs/versions-and-packages.md`, the build's XML docs check, and the publish workflow's comment.

When 0.11.0 is released:
- the README's status names CFF fonts, collections, the system fonts package and P3's gate, and its project table gains the package;
- the design document records P3's gate as met, with the report of RG-03.

## Work items

They run in order, each building on the one before. The renders are approved once, in the gate.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P3.24** Reading CFF fonts | CF-01, CF-02 | Each part of `CFF ` read, name-keyed and CID-keyed; each refusal and each kind of damage; subroutines written in at every depth, at each bias's boundaries; stem counts before masks; widths; seac flattened; each limit; the damage tests and the fuzz target's CFF seeds. Registering a CFF font still throws until P3.25 | The suite passes, the fuzz run passes, and every gate file keeps its hash |
| **P3.25** Embedding CFF fonts | NA-01's CFF fonts; CF-03, CF-04 | The program's parts for both kinds of source; Font DICTs kept and renumbered; the matrices; widths against `/W`; a whole font; the PDF objects; pdffonts; outlines and widths by fontTools; veraPDF; copy-out; the same bytes on both platforms | The suite passes, `.otf` fonts register and draw, the fuzz run passes, and every gate file keeps its hash |
| **P3.26** Collections | NA-01's `faceIndex`, `ReadFaces` and `FontFaceInfo`; FC-01, FC-02 | Each face of a `.ttc` and an `.otc`; index errors; a face's own file; the same document as from the face's file; a whole face; each field and reason of `ReadFaces`, and the parts it reads; damaged headers; the fuzz target's collections | The suite passes, the fuzz run passes, and every gate file keeps its hash |
| **P3.27** The system fonts package | NA-01's catalog and registration; SF-01 to SF-04 | Each platform's folders, from its environment; scans of test folders: order, families, duplicates by width, every kind of skip, links; `Installed` read once; registration, loading first, clashes, `Try`; the real folders, on CI's Linux runner and on the maintainer's Windows machine, whose result the log records | The suite passes, the package builds with no trimming or AOT warnings, packs with its XML docs, and every gate file keeps its hash |
| **P3.28** The gates | RG-01 to RG-03 | The font sampler and its renders; the benchmark report | All of RG-02 passes in CI, and RG-03's report meets every target |

**Test fonts,** chosen by the author within the constraints, with the versions and SHA-256 values in the plans (F-12):
- **a name-keyed CFF font:** Noto Serif, Regular and Bold, the `.otf` files of the Noto project's release;
- **a CID-keyed CFF font:** Noto Sans CJK SC Regular, cut down with fontTools to a few hundred glyphs, keeping its Font DICTs;
- **collections:** a `.ttc` of DejaVu Sans and DejaVu Sans Bold, and an `.otc` of the two Noto Serif faces, made with fontTools;
- **synthetic CFF fonts,** from the test font builder (F-12), for what real fonts don't show: seac, deep subroutines, every limit, and each kind of damage.

A script beside the fonts makes the cut-down font and the collections again from their sources, with the fontTools version it needs.

## Risks

- **The table benchmark's margin.** On 2026-12-17, `develop` at `748f9b2` ran the table scenario in 431.5 ms, with an error of 20.3 ms, against a target of 461 ms: 6% under. It was 368 ms in 0.7.0's run, with the same file. A noisy run could miss. P3.28 runs on a quiet machine, and if it misses, finds out why before anything else is decided.
- **The Type 2 interpreter is the largest new parser,** and reads untrusted programs. CF-02's limits bound its work, damage tests cover each structure, and the fuzz target builds subsets of every CFF seed.
- **A font whose glyphs compute** with the operators CF-02 refuses can be registered, and fails when such a glyph is embedded. Such fonts are rare; P3.24's log records whether any test font, or any `.otf` file the maintainer names, uses them.
- **Readers and CID-keyed CFF.** A reader could handle the Font DICTs' matrices or the charset differently. The approved renders pin poppler's and PDFium's, and the viewer check records the others.
- **veraPDF's width check** reads widths from the program. CF-02 writes `hmtx`'s, which `/W` gives too, and the gate runs veraPDF on both kinds of source.
- **Installed fonts differ from machine to machine.** The package's tests scan folders of their own. The test of the real folders checks only that the machine's folders give a family that registers. It runs where the suite runs: in CI, whose one job runs on Linux, and on the maintainer's Windows machine, as the earlier gates compared Windows with Linux. *The author's call, after the builder check: no Windows job joins CI.*
- **Large collections.** A CJK collection can be tens of megabytes. `ReadFaces` reads only parts of it, and a loaded face keeps only its own tables, but `Register` may read the file whole while it loads one face.

## Left to the builder

- Internal type and member names: how a loaded font holds either outline kind, the CFF reader's and the interpreter's types.
- Which hints a flattened seac glyph keeps, within CF-02: its outline is the base's and the accent's.
- How `Register` reads one face of a large collection: the whole file, or only the face's tables.
- How the folders of SF-02 are found in tests, with each platform's environment given to them.
- The font sampler's content, and the bound on the CJK program's size, within RG-02.
- What the test of the real folders expects on each machine it runs on.
- The exact wording of messages, which plans pin in tests.
