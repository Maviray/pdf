"""Renders PDF pages with PDFium, through pypdfium2, for the Maviray.Pdf tests (P2.22 plan, Task 1).

Usage:
    pdfium_render.py version
    pdfium_render.py render <pdf> <page> <dpi> <out.ppm>

version prints pypdfium2's version and PDFium's, as they report them, on two lines.

render draws the page, counted from 1, at the resolution given, so 72 dpi draws one point as one pixel, with pypdfium2's
default flags, and writes it as RGB to a binary PPM.

Any failure is printed to stderr, and the script exits with 1.
"""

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


def main(arguments):
    if arguments == ['version']:
        version()
        return 0
    if len(arguments) == 5 and arguments[0] == 'render':
        render(arguments[1], arguments[2], arguments[3], arguments[4])
        return 0
    print(__doc__, file=sys.stderr)
    return 1


if __name__ == '__main__':
    try:
        sys.exit(main(sys.argv[1:]))
    except Exception as error:  # every failure is the check's finding
        print(f'{type(error).__name__}: {error}', file=sys.stderr)
        sys.exit(1)
