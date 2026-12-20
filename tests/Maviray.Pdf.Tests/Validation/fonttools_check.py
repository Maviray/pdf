"""Independent checks of fonts with fontTools, for the Maviray.Pdf tests (spec F-13).

Usage:
    fonttools_check.py dump <font>
    fonttools_check.py subset <original font> <subset> <glyph ids file>
    fonttools_check.py layout <font>
    fonttools_check.py programs <font> <programs file>
    fonttools_check.py cid <source font> <program> <glyph ids file>
    fonttools_check.py encoding
    fonttools_check.py glyphs <font> <texts file>
    fonttools_check.py components <original font> <subset> <glyph ids file>

dump prints, as JSON, the font's unitsPerEm, numGlyphs, hhea ascender and descender, OS/2 fsType, yStrikeoutSize,
yStrikeoutPosition and USE_TYPO_METRICS (fsSelection bit 7), and the glyph ID
and advance width of every code point in its best cmap, leaving out code points mapped to glyph 0.

subset loads the subset with checksum errors raised and decompiles every table. The ids file holds, space-separated,
the original glyph ID of each subset glyph. Every subset glyph is compared with its original: the contour count, the
outline with components resolved, the components and their transforms, the instructions and the hmtx entry. maxp
numGlyphs and hhea numberOfHMetrics must equal the number of IDs. It prints {"glyphs": n}.

layout prints, as JSON, the font's layout tables as the P3.2 plan reads them (P3 kerning, ligatures and benchmarks
spec, OT-02): the selected kern and liga lookups; every non-zero pair of the kern lookups, the first subtable that
applies deciding in each and the lookups adding up; the legacy kern table's pairs, used or not; the result of the
ligature rule on each listed ligature's glyphs; and GDEF's glyph classes, attachment classes and mark sets.

programs checks our Type 2 programs against a CFF font (P3.24 plan, ruling 18). The file holds one line per glyph, in
glyph order: our program in lower-case hex. For a glyph that isn't accented (seac), our tokens with the width taken off
must equal the source's with its subroutines written in, return, dotsection and everything after endchar dropped, and
the width taken off. For every glyph, our program's outline must equal the source's with seac's components placed as
fontTools places them, and T2WidthExtractor's width of our program must equal the hmtx advance. It prints
{"glyphs": n, "seac": s}.

cid checks a CID-keyed CFF program we embed against the CFF font it was built from (P3.25 plan, ruling 14). The ids
file holds, space-separated, the source glyph of each program glyph. The program must hold one font with ROS
Adobe-Identity-0, CIDCount and a program for each id, the charset .notdef then cid00001 on, no global subroutines and
no Private DICT with Subrs. Its FontBBox must be the source's. Its Top DICT's FontMatrix must be the source's as
written. Without one, it must be [1/u 0 0 1/u 0 0], to ten digits, for the source's unitsPerEm u: for a name-keyed
source, and for a CID-keyed source of u other than 1,000 whose Font DICTs have none either. Each Font DICT's must be
its source Font DICT's as written, or the identity for a name-keyed source; no Font DICT may have a FontName. The
glyphs of one source Font DICT must share one program Font DICT, the program's Font DICTs must come in the order of
their first glyph, and each must hold its source Font DICT's Private entries without Subrs. Each glyph's outline must
equal its source glyph's, with seac's components placed as fontTools places them, and T2WidthExtractor's width must
equal the source's hmtx advance.
It prints {"glyphs": n, "fontDicts": k}.

encoding prints, as JSON, the SID of each of the 256 codes of the standard encoding, through the CFF standard strings,
and 0 for .notdef.

glyphs prints, as JSON, the source glyph of each text in the texts file (P3.28 plan, ruling 3). The file holds one text
to a line, in UTF-8, each ending in a line feed. A text of one code point is its glyph in the best cmap. A longer text
is the glyph of the ligature rule, in a liga lookup's subtables of type 4, behind an extension or not, that joins its
code points' cmap glyphs. A text with neither fails.

components extends the list of a TrueType subset's source glyphs (P3.28 plan, ruling 3). The ids file holds,
space-separated, the source glyph of each of the subset's first glyphs. Each glyph past them must be a component that a
composite earlier in the subset names, and its source glyph is the matching component's in the composite's source
glyph. A glyph that is neither, a composite whose components don't match its source glyph's, or two composites that
disagree about a glyph fails. It prints the extended list as JSON.

In subset, cid, glyphs and components, the original or source font may be given as <path>#<n>, face n of a collection,
counted from 0. Any other font argument is the file itself.

Any failure is printed to stderr, and the script exits with 1.
"""

import io
import json
import math
import sys

from fontTools.cffLib import CFFFontSet, cffStandardStrings
from fontTools.encodings.StandardEncoding import StandardEncoding
from fontTools.misc.psCharStrings import T2CharString, T2WidthExtractor, calcSubrBias
from fontTools.pens.recordingPen import DecomposingRecordingPen, RecordingPen
from fontTools.ttLib import TTFont


def dump(path):
    font = TTFont(path)
    hmtx = font["hmtx"]
    cmap = {}
    for code_point, glyph_name in sorted((font.getBestCmap() or {}).items()):
        glyph_id = font.getGlyphID(glyph_name)
        if glyph_id != 0:
            cmap[str(code_point)] = [glyph_id, hmtx[glyph_name][0]]

    result = {
        "unitsPerEm": font["head"].unitsPerEm,
        "numGlyphs": font["maxp"].numGlyphs,
        "ascender": font["hhea"].ascent,
        "descender": font["hhea"].descent,
        "fsType": font["OS/2"].fsType if "OS/2" in font else 0,
        "strikeoutSize": font["OS/2"].yStrikeoutSize if "OS/2" in font else 0,
        "strikeoutPosition": font["OS/2"].yStrikeoutPosition if "OS/2" in font else 0,
        "useTypoMetrics": bool(font["OS/2"].fsSelection & 0x80) if "OS/2" in font else False,
        "cmap": cmap,
    }
    json.dump(result, sys.stdout, ensure_ascii=True)


def outline(glyph, glyf):
    coordinates, end_points, flags = glyph.getCoordinates(glyf)
    return list(coordinates), list(end_points), list(flags)


def instructions(glyph):
    program = getattr(glyph, "program", None)
    return program.getBytecode() if program is not None else b""


def attributes(component):
    return {key: value for key, value in vars(component).items() if key != "glyphName"}


def open_font(spec):
    path, _, face = spec.rpartition("#")
    if path and face.isdigit():
        return TTFont(path, fontNumber=int(face))
    return TTFont(spec)


def source_glyphs(font_spec, texts_path):
    font = open_font(font_spec)
    cmap = font.getBestCmap() or {}
    ligatures = {}
    if "GSUB" in font:
        table = font["GSUB"].table
        for record in table.FeatureList.FeatureRecord:
            if record.FeatureTag != "liga":
                continue
            for index in record.Feature.LookupListIndex:
                lookup = table.LookupList.Lookup[index]
                for subtable in lookup.SubTable:
                    kind = lookup.LookupType
                    if kind == 7:
                        kind, subtable = subtable.ExtensionLookupType, subtable.ExtSubTable
                    if kind != 4:
                        continue
                    for first, rules in subtable.ligatures.items():
                        for rule in rules:
                            ligatures.setdefault((first, *rule.Component), rule.LigGlyph)

    with open(texts_path, "rb") as texts_file:
        texts = texts_file.read().decode("utf-8").split("\n")
    if texts[-1] != "":
        raise ValueError("the texts file doesn't end in a line feed")
    result = []
    for text in texts[:-1]:
        names = tuple(cmap.get(ord(character)) for character in text)
        if len(names) == 1 and names[0] is not None:
            name = names[0]
        elif len(names) > 1 and names in ligatures:
            name = ligatures[names]
        else:
            raise ValueError(f"{text!r} has neither a cmap glyph nor a liga rule")
        result.append(font.getGlyphID(name))
    json.dump(result, sys.stdout)


def components(original_spec, subset_path, ids_path):
    with open(ids_path, encoding="ascii") as ids_file:
        ids = [int(token) for token in ids_file.read().split()]

    original = open_font(original_spec)
    subset = TTFont(subset_path)
    order = subset.getGlyphOrder()
    if len(ids) > len(order):
        raise ValueError(f"{len(ids)} ids for a subset of {len(order)} glyphs")
    positions = {name: index for index, name in enumerate(order)}
    original_glyf, subset_glyf = original["glyf"], subset["glyf"]
    full = ids + [None] * (len(order) - len(ids))
    for index, name in enumerate(order):
        if full[index] is None:
            raise ValueError(f"subset glyph {index} is neither in the list nor a component of an earlier glyph")
        ours = subset_glyf[name]
        if not ours.isComposite():
            continue
        theirs = original_glyf[original.getGlyphName(full[index])]
        if not theirs.isComposite() or len(ours.components) != len(theirs.components):
            raise ValueError(f"subset glyph {index}'s components aren't those of its source glyph {full[index]}")
        for mine, source in zip(ours.components, theirs.components):
            at = positions[mine.glyphName]
            expected = original.getGlyphID(source.glyphName)
            if full[at] is None:
                full[at] = expected
            elif full[at] != expected:
                raise ValueError(f"subset glyph {at} is {full[at]}, and a component of subset glyph {index} makes it {expected}")
    json.dump(full, sys.stdout)


def check_subset(original_path, subset_path, ids_path):
    with open(ids_path, encoding="ascii") as ids_file:
        ids = [int(token) for token in ids_file.read().split()]

    original = open_font(original_path)
    subset = TTFont(subset_path, checkChecksums=2)
    for tag in subset.keys():
        subset[tag]  # decompiles the table; a wrong checksum raises here

    problems = []
    if subset["maxp"].numGlyphs != len(ids):
        problems.append(f"maxp.numGlyphs is {subset['maxp'].numGlyphs}, expected {len(ids)}")
    if subset["hhea"].numberOfHMetrics != len(ids):
        problems.append(f"hhea.numberOfHMetrics is {subset['hhea'].numberOfHMetrics}, expected {len(ids)}")

    original_order = original.getGlyphOrder()
    subset_order = subset.getGlyphOrder()
    subset_index = {name: index for index, name in enumerate(subset_order)}
    original_glyf, subset_glyf = original["glyf"], subset["glyf"]
    original_hmtx, subset_hmtx = original["hmtx"], subset["hmtx"]
    for index, original_id in enumerate(ids[: len(subset_order)]):
        theirs_name, ours_name = original_order[original_id], subset_order[index]
        theirs, ours = original_glyf[theirs_name], subset_glyf[ours_name]
        where = f"subset glyph {index} (original {original_id})"
        if theirs.numberOfContours != ours.numberOfContours:
            problems.append(f"{where}: {ours.numberOfContours} contours, expected {theirs.numberOfContours}")
            continue
        if theirs.isComposite():
            expected = [(c.glyphName, attributes(c)) for c in theirs.components]
            actual = [(original_order[ids[subset_index[c.glyphName]]], attributes(c)) for c in ours.components]
            if actual != expected:
                problems.append(f"{where}: components {actual}, expected {expected}")
        if outline(ours, subset_glyf) != outline(theirs, original_glyf):
            problems.append(f"{where}: the outline differs")
        if instructions(ours) != instructions(theirs):
            problems.append(f"{where}: the instructions differ")
        if subset_hmtx[ours_name] != original_hmtx[theirs_name]:
            problems.append(f"{where}: hmtx {subset_hmtx[ours_name]}, expected {original_hmtx[theirs_name]}")

    if problems:
        raise ValueError(f"{len(problems)} differences:\n" + "\n".join(problems[:20]))

    json.dump({"glyphs": len(ids)}, sys.stdout)


WIDTH_STEMS = ("hstem", "hstemhm", "vstem", "vstemhm", "hintmask", "cntrmask")


def has_width(operator, count):
    """Whether a program's first operator, given count operands, carries the width (P3.24 plan, ruling 13)."""
    if operator in WIDTH_STEMS:
        return count % 2 == 1
    if operator == "rmoveto":
        return count == 3
    if operator in ("hmoveto", "vmoveto"):
        return count == 2
    if operator == "endchar":
        return count in (1, 5)
    return False


def without_width(tokens):
    """The tokens with the width taken off: the first operand, when the first operator has one more than its form."""
    for index, token in enumerate(tokens):
        if isinstance(token, str):
            return tokens[1:] if has_width(token, index) else tokens
    return tokens


def written_in(program, local_subrs, global_subrs, out):
    """Appends the tokens of a decompiled program to out, with its subroutines written in and return and dotsection
    dropped. Returns True at endchar, which ends the glyph."""
    for token in program:
        if isinstance(token, str) and token in ("callsubr", "callgsubr"):
            subrs = local_subrs if token == "callsubr" else global_subrs
            index = out.pop() + calcSubrBias(subrs)
            if written_in(subrs[index].program, local_subrs, global_subrs, out):
                return True
        elif isinstance(token, str) and token == "return":
            return False
        elif isinstance(token, str) and token == "dotsection":
            continue
        else:
            out.append(token)
            if isinstance(token, str) and token == "endchar":
                return True
    return False


def endchar_operands(tokens):
    """How many operands the last endchar is given: four for an accented glyph (seac)."""
    count = 0
    for token in reversed(tokens[:-1]):
        if isinstance(token, (str, bytes)):
            break
        count += 1
    return count


def check_programs(font_path, programs_path):
    with open(programs_path, encoding="ascii") as programs_file:
        ours_hex = programs_file.read().split()

    font = TTFont(font_path)
    cff = font["CFF "].cff
    char_strings = cff[cff.fontNames[0]].CharStrings
    order = font.getGlyphOrder()
    glyph_set = font.getGlyphSet()
    hmtx = font["hmtx"]
    if len(ours_hex) != len(order):
        raise ValueError(f"{len(ours_hex)} programs for {len(order)} glyphs")

    problems = []
    seac = 0
    for glyph_id, name in enumerate(order):
        where = f"glyph {glyph_id} ({name})"
        source = char_strings[name]
        source.decompile()
        private = source.private
        local_subrs = getattr(private, "Subrs", None) or []
        expanded = []
        written_in(source.program, local_subrs, source.globalSubrs, expanded)
        expected = without_width(expanded)

        ours = T2CharString(bytecode=bytes.fromhex(ours_hex[glyph_id]), private=private, globalSubrs=source.globalSubrs)
        ours.decompile()
        actual = without_width(list(ours.program))
        if expected and expected[-1] == "endchar" and endchar_operands(expected) == 4:
            seac += 1
        elif actual != expected:
            problems.append(f"{where}: tokens {actual[:16]}, expected {expected[:16]}")

        ours_pen = RecordingPen()
        ours.draw(ours_pen)
        source_pen = DecomposingRecordingPen(glyph_set)
        glyph_set[name].draw(source_pen)
        if ours_pen.value != source_pen.value:
            problems.append(f"{where}: outline {ours_pen.value[:6]}, expected {source_pen.value[:6]}")

        extractor = T2WidthExtractor(local_subrs, source.globalSubrs, private.nominalWidthX, private.defaultWidthX)
        extractor.execute(T2CharString(bytecode=bytes.fromhex(ours_hex[glyph_id]), private=private))
        if extractor.width != hmtx[name][0]:
            problems.append(f"{where}: width {extractor.width}, expected {hmtx[name][0]}")

    if problems:
        raise ValueError(f"{len(problems)} differences:\n" + "\n".join(problems[:20]))

    json.dump({"glyphs": len(order), "seac": seac}, sys.stdout)


def same_matrix(ours, expected):
    """Whether two FontMatrix values, or two left out, agree: a computed 1/unitsPerEm to ten digits."""
    if ours is None or expected is None:
        return ours is expected
    return len(ours) == len(expected) and all(math.isclose(a, b, rel_tol=1e-9) for a, b in zip(ours, expected))


def check_cid(font_path, program_path, ids_path):
    with open(ids_path, encoding="ascii") as ids_file:
        ids = [int(token) for token in ids_file.read().split()]
    with open(program_path, "rb") as program_file:
        data = program_file.read()

    program = CFFFontSet()
    program.decompile(io.BytesIO(data), TTFont())
    if len(program.fontNames) != 1:
        raise ValueError(f"{len(program.fontNames)} fonts in the program, expected 1")
    top = program[program.fontNames[0]]
    raw = top.rawDict

    source = open_font(font_path)
    source_cff = source["CFF "].cff
    source_top = source_cff[source_cff.fontNames[0]]
    source_raw = source_top.rawDict
    source_cid = "ROS" in source_raw
    order = source.getGlyphOrder()
    glyph_set = source.getGlyphSet()
    hmtx = source["hmtx"]

    problems = []
    if tuple(getattr(top, "ROS", ())) != ("Adobe", "Identity", 0):
        problems.append(f"ROS {getattr(top, 'ROS', None)}, expected Adobe-Identity-0")
    if raw.get("CIDCount") != len(ids):
        problems.append(f"CIDCount {raw.get('CIDCount')}, expected {len(ids)}")
    expected_charset = [".notdef"] + [f"cid{cid:05d}" for cid in range(1, len(ids))]
    if list(top.charset) != expected_charset:
        problems.append(f"charset {list(top.charset)[:6]}, expected {expected_charset[:6]}")
    if len(top.CharStrings) != len(ids):
        problems.append(f"{len(top.CharStrings)} programs, expected {len(ids)}")
    if len(program.GlobalSubrs) != 0:
        problems.append(f"{len(program.GlobalSubrs)} global subroutines")
    if raw.get("FontBBox") != source_raw.get("FontBBox"):
        problems.append(f"FontBBox {raw.get('FontBBox')}, expected {source_raw.get('FontBBox')}")
    units = source["head"].unitsPerEm
    if "FontMatrix" in source_raw:
        expected_matrix = source_raw["FontMatrix"]
    elif not source_cid or (units != 1000 and not any("FontMatrix" in fd.rawDict for fd in source_top.FDArray)):
        expected_matrix = [1 / units, 0, 0, 1 / units, 0, 0]
    else:
        expected_matrix = None
    if not same_matrix(raw.get("FontMatrix"), expected_matrix):
        problems.append(f"Top DICT FontMatrix {raw.get('FontMatrix')}, expected {expected_matrix}")

    font_dicts = top.FDArray
    for index, font_dict in enumerate(font_dicts):
        if "FontName" in font_dict.rawDict:
            problems.append(f"Font DICT {index} has a FontName")
        if "Subrs" in font_dict.Private.rawDict:
            problems.append(f"Font DICT {index}'s Private DICT has Subrs")

    # Each source Font DICT goes to one program Font DICT, numbered in the order of its first glyph.
    mapping = {}
    for cid, glyph_id in enumerate(ids):
        theirs = source_top.FDSelect[glyph_id] if source_cid else 0
        ours = top.FDSelect[cid]
        if theirs not in mapping:
            if ours != len(mapping):
                problems.append(f"CID {cid} (glyph {glyph_id}): Font DICT {ours}, expected {len(mapping)}, the next new one")
            mapping[theirs] = ours
        elif mapping[theirs] != ours:
            problems.append(f"CID {cid} (glyph {glyph_id}): Font DICT {ours}, expected {mapping[theirs]}")
    if len(font_dicts) != len(mapping):
        problems.append(f"{len(font_dicts)} Font DICTs, and the glyphs use {len(mapping)}")
    for theirs, ours in mapping.items():
        if ours >= len(font_dicts):
            continue
        source_dict = source_top.FDArray[theirs] if source_cid else None
        source_private = source_dict.Private if source_cid else source_top.Private
        expected = {key: value for key, value in source_private.rawDict.items() if key != "Subrs"}
        if font_dicts[ours].Private.rawDict != expected:
            problems.append(f"Font DICT {ours}'s Private DICT {font_dicts[ours].Private.rawDict}, expected {expected}")
        matrix = source_dict.rawDict.get("FontMatrix") if source_cid else [1, 0, 0, 1, 0, 0]
        if font_dicts[ours].rawDict.get("FontMatrix") != matrix:
            problems.append(f"Font DICT {ours}'s FontMatrix {font_dicts[ours].rawDict.get('FontMatrix')}, expected {matrix}")

    for cid, glyph_id in enumerate(ids):
        name = order[glyph_id]
        where = f"CID {cid} (glyph {glyph_id}, {name})"
        ours = top.CharStrings[expected_charset[cid]]
        bytecode, private = ours.bytecode, ours.private

        ours_pen = RecordingPen()
        ours.draw(ours_pen)
        source_pen = DecomposingRecordingPen(glyph_set)
        glyph_set[name].draw(source_pen)
        if ours_pen.value != source_pen.value:
            problems.append(f"{where}: outline {ours_pen.value[:6]}, expected {source_pen.value[:6]}")

        extractor = T2WidthExtractor([], [], private.nominalWidthX, private.defaultWidthX)
        extractor.execute(T2CharString(bytecode=bytecode, private=private))
        if extractor.width != hmtx[name][0]:
            problems.append(f"{where}: width {extractor.width}, expected {hmtx[name][0]}")

    if problems:
        raise ValueError(f"{len(problems)} differences:\n" + "\n".join(problems[:20]))

    json.dump({"glyphs": len(ids), "fontDicts": len(font_dicts)}, sys.stdout)


def encoding():
    sids = [0 if name == ".notdef" else cffStandardStrings.index(name) for name in StandardEncoding]
    json.dump(sids, sys.stdout)


SCRIPTS = ("DFLT", "latn", "cyrl", "grek")


def layout(path):
    """What fontTools reads of a font's layout tables, with the P3.2 plan's rules applied (rulings 3, 6 to 10, 12, 14)."""
    font = TTFont(path)
    order = font.getGlyphOrder()
    ids = {name: i for i, name in enumerate(order)}

    gdef = font["GDEF"].table if "GDEF" in font else None
    classes = {ids[n]: c for n, c in gdef.GlyphClassDef.classDefs.items()} if gdef is not None and gdef.GlyphClassDef else {}
    attachments = {ids[n]: c for n, c in gdef.MarkAttachClassDef.classDefs.items()} if gdef is not None and gdef.MarkAttachClassDef else {}
    mark_sets = []
    if gdef is not None and getattr(gdef, "MarkGlyphSetsDef", None) is not None:
        mark_sets = [sorted(ids[n] for n in coverage.glyphs) for coverage in gdef.MarkGlyphSetsDef.Coverage]
    set_members = [set(s) for s in mark_sets]

    def ignores(flags, mark_set, glyph):
        if gdef is None:
            return False
        glyph_class = classes.get(glyph, 0)
        if glyph_class == 1:
            return bool(flags & 0x0002)
        if glyph_class == 2:
            return bool(flags & 0x0004)
        if glyph_class == 3:
            if flags & 0x0008:
                return True
            if flags & 0x0010:
                return not (mark_set < len(set_members) and glyph in set_members[mark_set])
            attachment = flags >> 8
            return attachment != 0 and attachments.get(glyph, 0) != attachment
        return False

    def selected(table, feature_tag):
        features = table.FeatureList.FeatureRecord
        lookups = set()
        for record in table.ScriptList.ScriptRecord:
            system = record.Script.DefaultLangSys
            if record.ScriptTag not in SCRIPTS or system is None:
                continue
            indices = list(system.FeatureIndex)
            if system.ReqFeatureIndex != 0xFFFF:
                indices.append(system.ReqFeatureIndex)
            for index in indices:
                if features[index].FeatureTag == feature_tag:
                    lookups.update(features[index].Feature.LookupListIndex)
        return sorted(lookups)

    def behind_extension(lookup, extension):
        if lookup.LookupType != extension:
            return lookup.LookupType, list(lookup.SubTable)
        subtables = [s.ExtSubTable for s in lookup.SubTable]
        return (lookup.SubTable[0].ExtensionLookupType if lookup.SubTable else extension), subtables

    def x_advance(value):
        return (getattr(value, "XAdvance", 0) or 0) if value is not None else 0

    kern_lookups, pairs = [], {}
    if "GPOS" in font:
        gpos = font["GPOS"].table
        for index in selected(gpos, "kern"):
            kind, subtables = behind_extension(gpos.LookupList.Lookup[index], 9)
            if kind != 2:
                continue
            kern_lookups.append(index)
            # A pair is decided by the first subtable that applies: format 1 for the pairs it lists, format 2 for every
            # pair whose first glyph its coverage holds. Only non-zero values are kept, and format 2 visits only the
            # second glyphs of classes with a value.
            listed, covered, values = set(), set(), {}
            for subtable in subtables:
                coverage = [ids[n] for n in subtable.Coverage.glyphs]
                if subtable.Format == 1:
                    for i, first in enumerate(coverage):
                        if first in covered:
                            continue
                        for record in subtable.PairSet[i].PairValueRecord:
                            key = (first, ids[record.SecondGlyph])
                            if key in listed:
                                continue
                            listed.add(key)
                            value = (x_advance(record.Value1), x_advance(record.Value2))
                            if value != (0, 0):
                                values[key] = value
                else:
                    first_classes = subtable.ClassDef1.classDefs
                    second_classes = subtable.ClassDef2.classDefs
                    members = {}
                    for glyph, name in enumerate(order):
                        members.setdefault(second_classes.get(name, 0), []).append(glyph)
                    for first in coverage:
                        if first in covered:
                            continue
                        row = subtable.Class1Record[first_classes.get(order[first], 0)].Class2Record
                        for second_class, record in enumerate(row):
                            value = (x_advance(record.Value1), x_advance(record.Value2))
                            if value == (0, 0):
                                continue
                            for second in members.get(second_class, []):
                                if (first, second) not in listed:
                                    values[(first, second)] = value
                        covered.add(first)
            for key, (a, b) in values.items():
                total = pairs.get(key, (0, 0))
                pairs[key] = (total[0] + a, total[1] + b)

    legacy = None
    if "kern" in font and getattr(font["kern"], "version", None) == 0:
        sums = {}
        for subtable in font["kern"].kernTables:
            coverage = getattr(subtable, "coverage", 0)
            if subtable.format != 0 or getattr(subtable, "version", 0) != 0 or (coverage & 0x07) != 0x01:
                continue
            for (left, right), value in subtable.kernTable.items():
                key = (ids[left], ids[right])
                sums[key] = value if coverage & 0x08 else sums.get(key, 0) + value
        legacy = [[l, r, v] for (l, r), v in sorted(sums.items()) if v]

    liga_lookups, ligatures = [], []
    if "GSUB" in font:
        gsub = font["GSUB"].table
        for index in selected(gsub, "liga"):
            lookup = gsub.LookupList.Lookup[index]
            kind, subtables = behind_extension(lookup, 7)
            if kind != 4:
                continue
            liga_lookups.append(index)
            flags = lookup.LookupFlag
            mark_set = getattr(lookup, "MarkFilteringSet", 0) or 0
            sets = [{ids[first]: [([ids[first]] + [ids[c] for c in l.Component], ids[l.LigGlyph]) for l in ligs]
                     for first, ligs in s.ligatures.items()} for s in subtables]
            for subtable in sets:
                for listed in subtable.values():
                    for components, _ in listed:
                        usable = 0
                        while usable < min(len(components), 16) and not ignores(flags, mark_set, components[usable]):
                            usable += 1
                        glyphs = components[:usable]
                        result = [-1, 0]
                        for candidates in sets:
                            for candidate, made in candidates.get(glyphs[0], []) if glyphs else []:
                                if len(candidate) <= 16 and len(candidate) <= len(glyphs) and glyphs[:len(candidate)] == candidate:
                                    result = [made, len(candidate)]
                                    break
                            if result[0] >= 0:
                                break
                        ligatures.append([index, components, result[0], result[1]])

    result = {
        "kernLookups": kern_lookups,
        "ligaLookups": liga_lookups,
        "pairs": [[f, s, a, b] for (f, s), (a, b) in sorted(pairs.items())],
        "legacy": legacy,
        "ligatures": ligatures,
        "gdef": None if gdef is None else {
            "classes": {str(g): c for g, c in sorted(classes.items()) if c},
            "attachments": {str(g): c for g, c in sorted(attachments.items()) if c},
            "markSets": mark_sets,
        },
    }
    json.dump(result, sys.stdout, ensure_ascii=True)


def main(argv):
    if len(argv) == 3 and argv[1] == "dump":
        command = lambda: dump(argv[2])
    elif len(argv) == 5 and argv[1] == "subset":
        command = lambda: check_subset(argv[2], argv[3], argv[4])
    elif len(argv) == 3 and argv[1] == "layout":
        command = lambda: layout(argv[2])
    elif len(argv) == 4 and argv[1] == "programs":
        command = lambda: check_programs(argv[2], argv[3])
    elif len(argv) == 5 and argv[1] == "cid":
        command = lambda: check_cid(argv[2], argv[3], argv[4])
    elif len(argv) == 2 and argv[1] == "encoding":
        command = encoding
    elif len(argv) == 4 and argv[1] == "glyphs":
        command = lambda: source_glyphs(argv[2], argv[3])
    elif len(argv) == 5 and argv[1] == "components":
        command = lambda: components(argv[2], argv[3], argv[4])
    else:
        print(__doc__, file=sys.stderr)
        return 2

    try:
        command()
    except Exception as error:  # any failure to read or match the font is this check failing
        print(f"{type(error).__name__}: {error}", file=sys.stderr)
        return 1

    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
