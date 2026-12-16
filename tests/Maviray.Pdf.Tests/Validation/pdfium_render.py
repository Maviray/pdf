"""Renders PDF pages with PDFium, through pypdfium2, for the Maviray.Pdf tests (P2.22 plan, Task 1).

Usage:
    pdfium_render.py version
    pdfium_render.py render <pdf> <page> <dpi> <out.ppm>
    pdfium_render.py text <pdf> <page>
    pdfium_render.py labels <pdf>
    pdfium_render.py objects <pdf> <page>

version prints pypdfium2's version and PDFium's, as they report them, on two lines.

render draws the page, counted from 1, at the resolution given, so 72 dpi draws one point as one pixel, with pypdfium2's
default flags, and writes it as RGB to a binary PPM.

text prints the page's text as PDFium reads it, with the spaces it generates where it sees a gap, in UTF-8. It is what
Chrome's viewer copies (P2.23 plan, Task 6).

labels prints each page's label as PDFium reads it from the file's page labels, one per line, in UTF-8: what Chrome's
viewer shows in its page box (P3.9 plan, ruling 9). A page without a label prints an empty line.

objects prints each image, path and text object of the page, counted from 1, in content order, those inside a form
XObject too, one to a line: image, path or text, then its left, bottom, right and top in points from the page's bottom
left, as pypdfium2's get_objects() and get_bounds() give them (P3.16 plan, ruling 4). A path's line goes on with its fill
colour, as #RRGGBB, and its alpha, 0 to 255, as FPDFPageObj_GetFillColor gives them (P3.23 plan, ruling 3).

Any failure is printed to stderr, and the script exits with 1.
"""

import ctypes
import sys

import pypdfium2 as pdfium


def version():
    print(f'pypdfium2 {pdfium.PYPDFIUM_INFO}')
    print(f'pdfium {pdfium.PDFIUM_INFO}')


def render(path, page, resolution, out):
    document = pdfium.PdfDocument(path)
    try:
        number = int(page)
        if not 1 <= number <= len(document):
            raise ValueError(f'{path} has {len(document)} pages, so there is no page {number}')
        document[number - 1].render(scale=int(resolution) / 72).to_pil().convert('RGB').save(out, 'PPM')
    finally:
        document.close()


def text(path, page):
    document = pdfium.PdfDocument(path)
    try:
        number = int(page)
        if not 1 <= number <= len(document):
            raise ValueError(f'{path} has {len(document)} pages, so there is no page {number}')
        sys.stdout.buffer.write(document[number - 1].get_textpage().get_text_range().encode('utf-8'))
    finally:
        document.close()


def labels(path):
    document = pdfium.PdfDocument(path)
    try:
        sys.stdout.buffer.write(''.join(document.get_page_label(i) + '\n' for i in range(len(document))).encode('utf-8'))
    finally:
        document.close()


def objects(path, page):
    document = pdfium.PdfDocument(path)
    try:
        number = int(page)
        if not 1 <= number <= len(document):
            raise ValueError(f'{path} has {len(document)} pages, so there is no page {number}')
        kinds = {
            pdfium.raw.FPDF_PAGEOBJ_IMAGE: 'image',
            pdfium.raw.FPDF_PAGEOBJ_PATH: 'path',
            pdfium.raw.FPDF_PAGEOBJ_TEXT: 'text',
        }
        for item in document[number - 1].get_objects():
            if item.type in kinds:
                left, bottom, right, top = item.get_bounds()
                line = f'{kinds[item.type]} {left!r} {bottom!r} {right!r} {top!r}'
                if item.type == pdfium.raw.FPDF_PAGEOBJ_PATH:
                    red, green, blue, alpha = (ctypes.c_uint() for _ in range(4))
                    if not pdfium.raw.FPDFPageObj_GetFillColor(item.raw, red, green, blue, alpha):
                        raise ValueError(f"PDFium couldn't read a path's fill colour on page {number} of {path}")
                    line += f' #{red.value:02X}{green.value:02X}{blue.value:02X} {alpha.value}'
                print(line)
    finally:
        document.close()


def main(arguments):
    if arguments == ['version']:
        version()
        return 0
    if len(arguments) == 5 and arguments[0] == 'render':
        render(arguments[1], arguments[2], arguments[3], arguments[4])
        return 0
    if len(arguments) == 3 and arguments[0] == 'text':
        text(arguments[1], arguments[2])
        return 0
    if len(arguments) == 2 and arguments[0] == 'labels':
        labels(arguments[1])
        return 0
    if len(arguments) == 3 and arguments[0] == 'objects':
        objects(arguments[1], arguments[2])
        return 0
    print(__doc__, file=sys.stderr)
    return 1


if __name__ == '__main__':
    try:
        sys.exit(main(sys.argv[1:]))
    except Exception as error:  # every failure is the check's finding
        print(f'{type(error).__name__}: {error}', file=sys.stderr)
        sys.exit(1)
