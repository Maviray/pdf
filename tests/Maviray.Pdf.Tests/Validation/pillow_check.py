"""Independent reading of images with Pillow, for the Maviray.Pdf tests (P2.11 plan, Task 5).

Usage:
    pillow_check.py ppm <image> <out.ppm> [--inverted]

ppm reads the image, turns it by its Exif orientation (ImageOps.exif_transpose), and writes it as RGB to a binary PPM.
With --inverted, a CMYK image's values are inverted first: what a reader that takes CMYK JPEGs as stored would show.

Any failure is printed to stderr, and the script exits with 1.
"""

import sys

from PIL import Image, ImageChops, ImageOps


def ppm(path, out, inverted):
    image = ImageOps.exif_transpose(Image.open(path))
    if inverted:
        if image.mode != 'CMYK':
            raise ValueError(f'--inverted is for CMYK images, and {path} is {image.mode}')
        image = ImageChops.invert(image)
    image.convert('RGB').save(out, 'PPM')


def main(arguments):
    if len(arguments) in (3, 4) and arguments[0] == 'ppm' and arguments[3:] in ([], ['--inverted']):
        ppm(arguments[1], arguments[2], arguments[3:] == ['--inverted'])
        return 0
    print(__doc__, file=sys.stderr)
    return 1


if __name__ == '__main__':
    try:
        sys.exit(main(sys.argv[1:]))
    except Exception as error:  # every failure is the check's finding
        print(f'{type(error).__name__}: {error}', file=sys.stderr)
        sys.exit(1)
