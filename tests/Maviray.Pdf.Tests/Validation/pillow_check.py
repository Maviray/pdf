"""Independent reading of images with Pillow, for the Maviray.Pdf tests (P2.11 plan, Task 5).

Usage:
    pillow_check.py ppm <image> <out.ppm> [--inverted]
    pillow_check.py png <image> <out.png>
    pillow_check.py srgb <image> <out.ppm>
    pillow_check.py raw <jpeg> <out>
    pillow_check.py rgba <image> <out>
    pillow_check.py page <tiff> <number> <out>
    pillow_check.py jpeg <raw> <out.jpg> <quality> <subsampling>
    pillow_check.py tiff <raw> <out.tif> <compression> <options> <rows>
    pillow_check.py area <image> <page> <width> <height> <out>
    pillow_check.py reduce <image> <across> <down> <out>
    pillow_check.py samples <image> <page> <out>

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

rgba writes an image's first frame as raw writes a JPEG, in the mode RGBA: neither turned nor converted by its profile, a
palette as its colours, and an alpha of 255 where the image has none (P4.10 plan, Task 2).

page writes a page of a TIFF, counted from 1, as raw writes a JPEG: neither turned nor converted by its profile, a palette as
its colours, 1-bit grey as L, and a grey of 16 bits as L;16, with its samples' high bytes first (P4.13 plan, Task 4).

jpeg encodes a file as raw writes it, with Huffman tables made for the image, at a quality from 1 to 100 and a subsampling
of 4:4:4, 4:2:2 or 4:2:0: Pillow's own encoder, to compare the library's with (P4.7 plan, Task 4).

tiff writes a file as raw writes a grey one, 0 for black and 255 for white, as a TIFF of 1 bit in fax compression 2, 3 or 4,
with its T4Options and the rows of a strip: libtiff's own encoder, to compare the library's with (P4.14 plan, Task 1).

area writes a page of the image, counted from 1, scaled down to the width and height given by an exact area average, the
reference for the library's own (P4 image downsampling spec, RG-02): each new sample is the average of the stored ones its
pixel covers, each weighted by the part covered, and a colour also by its alpha, save where the new alpha is 0. The sums
are whole numbers, and each sample is rounded once, at the end, to the nearest, a half up. It is written as raw writes a
JPEG: the mode, L, LA, RGB, RGBA, CMYK or, for a 16-bit grey with its samples' high bytes first, L;16; the size; and the
samples as stored, a palette as its colours and tRNS as an alpha. The image isn't turned, and its profile isn't used. Of
PNGs at 16 bits only a grey without tRNS is read: Pillow reads those with more channels at 8 bits, and a grey with tRNS
needs an alpha, which none of these modes has at 16.

reduce writes the same for an image without transparency, scaled by whole factors by Pillow's own Image.reduce, to check
area with.

samples writes what the PDF must hold of an image that is stored without loss, by the P4 image formats spec, in area's
modes (RG-02). Pillow's reading is that, but for three kinds, which the script works out from the file: the colours of a BMP
of 16 bits, each rounded to the nearest (BP-01), and those of an uncompressed TIFF that are multiplied by their alpha,
divided and rounded alike (TF-03), where Pillow cuts off; and the alpha around a GIF's first frame, which is 0.

Any failure is printed to stderr, and the script exits with 1.
"""

import sys

import io
import struct
from array import array
from itertools import accumulate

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


def rgba(path, out):
    image = Image.open(path).convert('RGBA')
    with open(out, 'wb') as file:
        file.write(f'{image.mode} {image.width} {image.height}\n'.encode('ascii'))
        file.write(image.tobytes())


def page(path, number, out):
    image = Image.open(path)
    if image.format != 'TIFF':
        raise ValueError(f'page reads TIFFs, and {path} is {image.format}')
    image.seek(int(number) - 1)
    if image.mode in SIXTEEN_BIT_GREYS:
        write(out, 'L;16', image.size, [array('i', image.convert('I').tobytes())])
        return
    image = image.convert({'1': 'L', 'P': 'RGB'}.get(image.mode, image.mode))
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


def tiff(path, out, compression, options, rows):
    with open(path, 'rb') as file:
        mode, width, height = file.readline().decode('ascii').split()
        image = Image.frombytes(mode, (int(width), int(height)), file.read()).convert('1', dither=Image.Dither.NONE)
    names = {'2': 'tiff_ccitt', '3': 'group3', '4': 'group4'}
    fields = {292: int(options)} if compression == '3' else {}
    image.save(out, 'TIFF', compression=names[compression], tiffinfo=fields, strip_size=(int(width) + 7) // 8 * int(rows))


def masked_bmp(data):
    """A BMP of 16 bits with masks after its 40 bytes of header: its mode, size, colours' planes and no alphas."""
    start, header, width, height = struct.unpack('<IIii', data[10:26])
    if header != 40 or struct.unpack('<I', data[30:34])[0] != 3 or height < 0:
        raise ValueError('of BMPs of 16 bits only one with a header of 40 bytes, masks, and rows from the bottom is read')
    stride = (2 * width + 3) // 4 * 4
    values = [value for row in range(height - 1, -1, -1)
              for value in struct.unpack_from(f'<{width}H', data, start + row * stride)]
    planes = []
    for mask in struct.unpack('<3I', data[54:66]):
        shift, largest = (mask & -mask).bit_length() - 1, mask // (mask & -mask)
        planes.append(bytes(nearest(((value & mask) >> shift) * 255, largest) for value in values))
    return 'RGB', (width, height), planes, None


def divided_tiff(image, path):
    """An uncompressed RGB TIFF in one strip whose colours are multiplied by their alpha, with them divided out."""
    tags = image.tag_v2
    if tags[259] != 1 or len(tags[273]) != 1 or image.mode != 'RGBA':
        raise ValueError(f'of TIFFs with a multiplied alpha only uncompressed RGB in one strip is read, and {path} is another')
    with open(path, 'rb') as file:
        file.seek(tags[273][0])
        data = file.read(4 * image.width * image.height)
    alphas = data[3::4]
    planes = [bytes(min(nearest(255 * colour, alpha), 255) if alpha else 0 for colour, alpha in zip(data[i::4], alphas))
              for i in range(3)]
    return 'RGBA', image.size, planes, alphas


def stored(path, number=1):
    """The image's mode as area writes it, its size, its colours' planes, and its alphas or None."""
    image = Image.open(path)
    if number > 1:
        image.seek(number - 1)
    if image.format == 'BMP':
        with open(path, 'rb') as file:
            data = file.read()
        if data[28] == 16:
            return masked_bmp(data)
    if image.format == 'TIFF' and image.tag_v2.get(338) == (1,):
        return divided_tiff(image, path)
    if image.format == 'GIF':
        frame = image.tile[0][1]
        image = image.convert('RGBA')
        cover = Image.new('L', image.size)
        cover.paste(255, frame)
        image.putalpha(ImageChops.darker(image.getchannel('A'), cover))
    deep = image.mode in SIXTEEN_BIT_GREYS
    if image.format == 'PNG':
        with open(path, 'rb') as file:
            if file.read(25)[24] == 16 and (not deep or 'transparency' in image.info):
                raise ValueError(f'of 16-bit PNGs only a grey without tRNS is read, and {path} is another')
    if deep:
        return 'L;16', image.size, [array('i', image.convert('I').tobytes())], None
    transparent = 'transparency' in image.info
    if image.mode == '1':
        image = image.convert('LA' if transparent else 'L')
    elif image.mode == 'P':
        image = image.convert('RGBA' if transparent else 'RGB')
    elif transparent:
        image = image.convert(f'{image.mode}A')
    if image.mode == 'CMYK' and image.format == 'JPEG':
        image = ImageChops.invert(image)
    planes = [band.tobytes() for band in image.split()]
    alphas = planes.pop() if image.mode in ('LA', 'RGBA') else None
    return image.mode, image.size, planes, alphas


def averaged(values, size, new):
    """The averages of one plane, row by row, as numerators over the image's number of pixels."""
    def along(line, old, count):
        # Along an axis a stored sample is `count` units long and a new one `old`, so every part is a whole number.
        sums = [0, *accumulate(line)]

        def upto(units):
            whole, part = divmod(units, count)
            return sums[whole] * count + (line[whole] * part if part else 0)
        ends = [upto(i * old) for i in range(count + 1)]
        return [end - start for start, end in zip(ends, ends[1:])]
    rows = [along(values[start:start + size[0]], size[0], new[0]) for start in range(0, len(values), size[0])]
    columns = [along(column, size[1], new[1]) for column in zip(*rows)]
    return [column[row] for row in range(new[1]) for column in columns]


def nearest(numerator, denominator):
    return (2 * numerator + denominator) // (2 * denominator)


def area(path, number, width, height, out):
    mode, size, planes, alphas = stored(path, int(number))
    new, pixels = (int(width), int(height)), size[0] * size[1]
    if not (1 <= new[0] <= size[0] and 1 <= new[1] <= size[1]):
        raise ValueError(f'{path} of {size} isn\'t scaled down to {new}')
    scaled = [[nearest(total, pixels) for total in averaged(plane, size, new)] for plane in planes]
    if alphas is not None:
        weights = averaged(alphas, size, new)
        mask = [nearest(total, pixels) for total in weights]
        for i, plane in enumerate(planes):
            weighted = averaged([colour * alpha for colour, alpha in zip(plane, alphas)], size, new)
            scaled[i] = [nearest(total, weight) if alpha else plain
                         for total, weight, alpha, plain in zip(weighted, weights, mask, scaled[i])]
        scaled.append(mask)
    write(out, mode, new, scaled)


def samples(path, number, out):
    mode, size, planes, alphas = stored(path, int(number))
    write(out, mode, size, planes if alphas is None else [*planes, alphas])


def reduce(path, across, down, out):
    mode, size, planes, alphas = stored(path)
    factors = (int(across), int(down))
    if alphas is not None or size[0] % factors[0] or size[1] % factors[1]:
        raise ValueError(f'reduce takes no transparency, and whole factors of the size, and {path} is {mode} {size}')
    new = (size[0] // factors[0], size[1] // factors[1])
    scaled = []
    for plane in planes:
        deep = mode == 'L;16'
        data = Image.frombytes('I' if deep else 'L', size, plane.tobytes() if deep else plane).reduce(factors).tobytes()
        scaled.append(array('i', data) if deep else data)
    write(out, mode, new, scaled)


def write(out, mode, size, planes):
    with open(out, 'wb') as file:
        file.write(f'{mode} {size[0]} {size[1]}\n'.encode('ascii'))
        samples = (sample for pixel in zip(*planes) for sample in pixel)
        file.write(b''.join(sample.to_bytes(2, 'big') for sample in samples) if mode == 'L;16' else bytes(samples))


def main(arguments):
    if len(arguments) == 3 and arguments[0] == 'png':
        png(arguments[1], arguments[2])
        return 0
    if len(arguments) == 3 and arguments[0] == 'raw':
        raw(arguments[1], arguments[2])
        return 0
    if len(arguments) == 3 and arguments[0] == 'rgba':
        rgba(arguments[1], arguments[2])
        return 0
    if len(arguments) == 4 and arguments[0] == 'page':
        page(*arguments[1:])
        return 0
    if len(arguments) == 4 and arguments[0] == 'samples':
        samples(*arguments[1:])
        return 0
    if len(arguments) == 5 and arguments[0] == 'jpeg':
        jpeg(*arguments[1:])
        return 0
    if len(arguments) == 6 and arguments[0] == 'tiff':
        tiff(*arguments[1:])
        return 0
    if len(arguments) == 6 and arguments[0] == 'area':
        area(*arguments[1:])
        return 0
    if len(arguments) == 5 and arguments[0] == 'reduce':
        reduce(*arguments[1:])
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
