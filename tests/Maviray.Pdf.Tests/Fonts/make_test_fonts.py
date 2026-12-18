"""Makes the cut CJK test font from Noto Sans CJK SC Regular (P3.24 plan, rulings 1 and 17), and the two test
collections (P3.26 plan, rulings 1 and 10).

Usage:
    python -I make_test_fonts.py <NotoSansCJKsc-Regular.otf> <output folder>
    python -I make_test_fonts.py --collections <output folder>

The source is Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf at tag Sans2.004 (commit
523d033d6cb47f4a80c58a35753646f5c3608a78) of notofonts/noto-cjk. The script checks that fontTools is 4.68.0 and that
the source is that file. It keeps ASCII, CJK symbols and punctuation, the first 256 unified ideographs and the
full-width forms, with every name record and the outline of .notdef, and writes NotoSansCJKsc-Regular-cut.otf to the
output folder. It prints the cut's SHA-256, which must be the one TestFontsTests pins; when it isn't, the script exits
with 1.

With --collections, it writes DejaVuSans.ttc, of DejaVu/DejaVuSans.ttf and DejaVu/DejaVuSans-Bold.ttf, and
NotoSerif.otc, of NotoSerif/NotoSerif-Regular.otf and NotoSerif/NotoSerif-Bold.otf, from the folders beside the script,
to the output folder. Each source's tables are copied, not rebuilt, and the faces share the tables they have alike. It
checks that fontTools is 4.68.0 and each source's SHA-256, which TestFontsTests pins, and prints each collection's
SHA-256, which must be the one TestFontsTests pins; when one isn't, the script exits with 1.
"""

import hashlib
import os
import sys

import fontTools
from fontTools import subset
from fontTools.ttLib import TTCollection, TTFont

FONTTOOLS_VERSION = "4.68.0"
SOURCE_SHA256 = "2c76254f6fc379fddfce0a7e84fb5385bb135d3e399294f6eeb6680d0365b74b"
CUT_NAME = "NotoSansCJKsc-Regular-cut.otf"
CUT_SHA256 = "b051a361515b621ed3254206e8ef71495641585edadea4c37e3ce706580f06d4"
OPTIONS = [
    "--unicodes=U+0020-007E,U+3000-303F,U+4E00-4EFF,U+FF01-FF5E",
    "--name-IDs=*",
    "--name-languages=*",
    "--name-legacy",
    "--notdef-outline",
]
COLLECTIONS = {
    "DejaVuSans.ttc": (
        "d8b79cba1fb6b372730291147d8425307e5ad7bc2a3de193778c15fef6b4f828",
        [
            ("DejaVu/DejaVuSans.ttf", "7da195a74c55bef988d0d48f9508bd5d849425c1770dba5d7bfc6ce9ed848954"),
            ("DejaVu/DejaVuSans-Bold.ttf", "e6476c1b80502924294eed40894c5b18e06c181444ca953e5334262df9c27724"),
        ],
    ),
    "NotoSerif.otc": (
        "d3fc97fa002fcb44e35aa830680240a77e61f149709f39cb63566c4214229595",
        [
            ("NotoSerif/NotoSerif-Regular.otf", "effc8af8f0abbcca580d7f018f854ca6373dd981d807c0ea66e67439b12b981c"),
            ("NotoSerif/NotoSerif-Bold.otf", "c855efec2da8ce202be462f089e6ee2446305d17503a29ddc5ca4847a294dca2"),
        ],
    ),
}


def sha256(path):
    with open(path, "rb") as file:
        return hashlib.sha256(file.read()).hexdigest()


def make_collections(folder):
    here = os.path.dirname(os.path.abspath(__file__))
    result = 0
    for name, (expected, sources) in COLLECTIONS.items():
        fonts = []
        for relative, source_sha256 in sources:
            path = os.path.join(here, relative)
            if sha256(path) != source_sha256:
                print(f"{path} isn't the recorded file.", file=sys.stderr)
                return 1

            # Lazy, and without recalculation, so each table is copied as it is, not rebuilt.
            fonts.append(TTFont(path, lazy=True, recalcTimestamp=False, recalcBBoxes=False))

        collection = TTCollection()
        collection.fonts = fonts
        output = os.path.join(folder, name)
        collection.save(output, shareTables=True)
        digest = sha256(output)
        print(name, digest)
        if digest != expected:
            print(f"{name}'s SHA-256 is {digest}, not {expected}.", file=sys.stderr)
            result = 1

    return result


def main(arguments):
    if len(arguments) != 2:
        print(__doc__, file=sys.stderr)
        return 1

    if fontTools.version != FONTTOOLS_VERSION:
        print(f"fontTools is {fontTools.version}; the fonts are made with {FONTTOOLS_VERSION}.", file=sys.stderr)
        return 1

    if arguments[0] == "--collections":
        return make_collections(arguments[1])

    source, folder = arguments
    if sha256(source) != SOURCE_SHA256:
        print(f"{source} isn't NotoSansCJKsc-Regular.otf at tag Sans2.004.", file=sys.stderr)
        return 1

    output = os.path.join(folder, CUT_NAME)
    subset.main([source, f"--output-file={output}", *OPTIONS])
    digest = sha256(output)
    print(digest)
    if digest != CUT_SHA256:
        print(f"The cut's SHA-256 is {digest}, not {CUT_SHA256}.", file=sys.stderr)
        return 1

    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
