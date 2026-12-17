"""Makes the cut CJK test font from Noto Sans CJK SC Regular (P3.24 plan, rulings 1 and 17).

Usage:
    python -I make_test_fonts.py <NotoSansCJKsc-Regular.otf> <output folder>

The source is Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf at tag Sans2.004 (commit
523d033d6cb47f4a80c58a35753646f5c3608a78) of notofonts/noto-cjk. The script checks that fontTools is 4.68.0 and that
the source is that file. It keeps ASCII, CJK symbols and punctuation, the first 256 unified ideographs and the
full-width forms, with every name record and the outline of .notdef, and writes NotoSansCJKsc-Regular-cut.otf to the
output folder. It prints the cut's SHA-256, which must be the one TestFontsTests pins; when it isn't, the script exits
with 1.
"""

import hashlib
import os
import sys

import fontTools
from fontTools import subset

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


def sha256(path):
    with open(path, "rb") as file:
        return hashlib.sha256(file.read()).hexdigest()


def main(arguments):
    if len(arguments) != 2:
        print(__doc__, file=sys.stderr)
        return 1

    source, folder = arguments
    if fontTools.version != FONTTOOLS_VERSION:
        print(f"fontTools is {fontTools.version}; the cut is made with {FONTTOOLS_VERSION}.", file=sys.stderr)
        return 1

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
