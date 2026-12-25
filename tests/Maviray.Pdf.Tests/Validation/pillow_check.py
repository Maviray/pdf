"""Independent reading of images with Pillow, for the Maviray.Pdf tests (P2.11 plan, Task 5).

Usage:
    pillow_check.py ppm <image> <out.ppm> [--inverted]
    pillow_check.py png <image> <out.png>
    pillow_check.py srgb <image> <out.ppm>
    pillow_check.py raw <jpeg> <out>
    pillow_check.py jpeg <raw> <out.jpg> <quality> <subsampling>

ppm reads the image, turns it by its Exif orientation (ImageOps.exif_transpose), and writes it as RGB to a binary PPM.
With --inverted, a CMYK image's values are inverted first: what a reader that takes CMYK JPEGs as stored would show.
An image with transparency, an alpha channel or tRNS, is composited on white, as a page shows it. A 16-bit grey image is
read as its high byte, because Pillow's convert clips it (P2.12 plan, Task 4).

png writes the image as an RGB PNG, as the approved renders are kept (P2.22 plan, ruling 4).

srgb reads the image through the ICC profile its file carries, into sRGB, and writes it to a binary PPM (P4.4 plan,
ruling 5). The image is turned by its Exif orientation. A palette image is taken as RGB, a 1-bit grey as an 8-bit one,
and a 16-bit grey as its high byte, as ppm takes it; so grey, RGB and CMYK images are read, and a 16-bit grey with tRNS
is refused. The conversion is LittleCMS's, through ImageCms.profileToProfile, at relative colorimetric: the intent a PDF
without /Intent implies. Transparency, an alpha channel or tRNS, is then composited on white, as a page shows it. An
image without a profile is read as ppm reads it. Only srgb imports ImageCms, so ppm and png need no LittleCMS.

raw writes a JPEG's samples as the file stores them, neither turned nor converted, save that a three-component JPEG's
are RGB: a line with Pillow's mode, the width and the height, then the samples. Pillow inverts every CMYK JPEG as it reads
it, and raw inverts it back (P4.6 plan, Task 1).

jpeg encodes a file as raw writes it, with Huffman tables made for the image, at a quality from 1 to 100 and a subsampling
of 4:4:4, 4:2:2 or 4:2:0: Pillow's own encoder, to compare the library's with (P4.7 plan, Task 4).

Any failure is printed to stderr, and the script exits with 1.
"""

import sys

import io

from PIL import Image, ImageChops, ImageOps

SIXTEEN_BIT_GREYS = ('I', 'I;16', 'I;16B', 'I;16L')


def ppm(path, out, inverted):
    image = ImageOps.exif_transpose(Image.open(path))
    if inverted:
        if image.mode != 'CMYK':
            raise ValueError(f'--inverted is for CMYK images, and {path} is {image.mode}')
        image = ImageChops.invert(image)
    if image.mode in SIXTEEN_BIT_GREYS:
        image = image.convert('I').point(lambda value: value / 256).convert('L')
    if image.mode in ('RGBA', 'LA', 'PA', 'La', 'RGBa') or 'transparency' in image.info:
        rgba = image.convert('RGBA')
        image = Image.alpha_composite(Image.new('RGBA', rgba.size, (255, 255, 255, 255)), rgba)
    image.convert('RGB').save(out, 'PPM')


def srgb(path, out):
    image = Image.open(path)
    profile = image.info.get('icc_profile')
    if not profile:
        ppm(path, out, False)
        return
    from PIL import ImageCms

    image = ImageOps.exif_transpose(image)
    transparent = image.mode in ('RGBA', 'LA', 'PA') or 'transparency' in image.info
    alpha = None
    if image.mode in SIXTEEN_BIT_GREYS:
        if transparent:
            raise ValueError(f'srgb reads no 16-bit grey with tRNS, and {path} is one')
        image = image.convert('I').point(lambda value: value / 256).convert('L')
    elif transparent:
        alpha = image.convert('RGBA').getchannel('A')
    if image.mode in ('1', 'LA'):
        image = image.convert('L')
    elif image.mode in ('P', 'PA', 'RGBA'):
        image = image.convert('RGB')
    if image.mode not in ('L', 'RGB', 'CMYK'):
        raise ValueError(f'srgb reads grey, RGB and CMYK images, and {path} is {image.mode}')
    converted = ImageCms.profileToProfile(
        image,
        ImageCms.ImageCmsProfile(io.BytesIO(profile)),
        ImageCms.createProfile('sRGB'),
        renderingIntent=ImageCms.Intent.RELATIVE_COLORIMETRIC,
        outputMode='RGB')
    if alpha is not None:
        converted = Image.composite(converted, Image.new('RGB', converted.size, (255, 255, 255)), alpha)
    converted.save(out, 'PPM')


def png(path, out):
    Image.open(path).convert('RGB').save(out, 'PNG', optimize=True)


def raw(path, out):
    image = Image.open(path)
    if image.format != 'JPEG' or image.mode not in ('L', 'RGB', 'CMYK'):
        raise ValueError(f'raw reads grey, RGB and CMYK JPEGs, and {path} is {image.format} {image.mode}')
    if image.mode == 'CMYK':
        image = ImageChops.invert(image)
    with open(out, 'wb') as file:
        file.write(f'{image.mode} {image.width} {image.height}\n'.encode('ascii'))
        file.write(image.tobytes())


def jpeg(path, out, quality, subsampling):
    with open(path, 'rb') as file:
        mode, width, height = file.readline().decode('ascii').split()
        image = Image.frombytes(mode, (int(width), int(height)), file.read())
    if mode == 'CMYK':  # Pillow inverts it as it writes it, too
        image = ImageChops.invert(image)
    image.save(out, 'JPEG', quality=int(quality), subsampling=subsampling, optimize=True)


def main(arguments):
    if len(arguments) == 3 and arguments[0] == 'png':
        png(arguments[1], arguments[2])
        return 0
    if len(arguments) == 3 and arguments[0] == 'raw':
        raw(arguments[1], arguments[2])
        return 0
    if len(arguments) == 5 and arguments[0] == 'jpeg':
        jpeg(*arguments[1:])
        return 0
    if len(arguments) == 3 and arguments[0] == 'srgb':
        srgb(arguments[1], arguments[2])
        return 0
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
