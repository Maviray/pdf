"""Makes the test JPEGs of the image sampler (P2.11 plan, Task 5) with Pillow. Run it by hand from this folder, with
`python -I make_images.py`, and commit what it writes: TestImagesTests pins each file's SHA-256, because another Pillow
or libjpeg may encode the same pixels to other bytes.

The canonical image is 48 x 32 pixels: red, green, blue and yellow quadrants, from the top left in reading order. Every
file is saved at quality 95 without chroma subsampling, so its flat quadrants decode close to their colours.

The textures, for the decoder (P4.6 plan, Task 1), are 61 x 47 pixels, not a whole number of blocks: sines with noise, and
a flat rectangle with sharp edges.

The landscape, for the downsampling sampler (P4.9 plan, ruling 1), is one drawn picture of 480 x 360 pixels in seven kinds
of file, each saved at quality 88."""
import math
import random

from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageOps

WIDTH, HEIGHT = 48, 32
QUALITY = dict(quality=95, subsampling=0)


def quadrants(mode, colours):
    image = Image.new(mode, (WIDTH, HEIGHT))
    half_w, half_h = WIDTH // 2, HEIGHT // 2
    for index, colour in enumerate(colours):
        x, y = (index % 2) * half_w, (index // 2) * half_h
        image.paste(colour, (x, y, x + half_w, y + half_h))
    return image


def strip(path, markers):
    """Removes every segment with one of `markers` before the first scan."""
    data = open(path, 'rb').read()
    out = bytearray(data[:2])
    position = 2
    while True:
        assert data[position] == 0xFF, position
        marker = data[position + 1]
        length = int.from_bytes(data[position + 2:position + 4], 'big')
        if marker == 0xDA:
            out += data[position:]
            break
        if marker not in markers:
            out += data[position:position + 2 + length]
        position += 2 + length
    open(path, 'wb').write(bytes(out))


def exif(**tags):
    result = Image.Exif()
    for tag, value in tags.items():
        result[int(tag[1:], 16)] = value
    return result


canonical = quadrants('RGB', [(255, 0, 0), (0, 255, 0), (0, 0, 255), (255, 255, 0)])

# Stored so that the orientation turns it back: Pillow's exif_transpose applies each orientation's transpose, whose
# inverse is itself but for 6 and 8, which are each other's.
stored = {
    1: canonical,
    2: canonical.transpose(Image.Transpose.FLIP_LEFT_RIGHT),
    3: canonical.transpose(Image.Transpose.ROTATE_180),
    4: canonical.transpose(Image.Transpose.FLIP_TOP_BOTTOM),
    5: canonical.transpose(Image.Transpose.TRANSPOSE),
    6: canonical.transpose(Image.Transpose.ROTATE_90),
    7: canonical.transpose(Image.Transpose.TRANSVERSE),
    8: canonical.transpose(Image.Transpose.ROTATE_270),
}
for orientation, image in stored.items():
    image.save(f'orientation-{orientation}.jpg', 'JPEG', dpi=(72, 72), exif=exif(x0112=orientation), **QUALITY)
    check = ImageOps.exif_transpose(Image.open(f'orientation-{orientation}.jpg'))
    assert check.size == (WIDTH, HEIGHT), (orientation, check.size)

canonical.convert('L').save('grey.jpg', 'JPEG', dpi=(72, 72), **QUALITY)
canonical.save('rgb.jpg', 'JPEG', dpi=(72, 72), **QUALITY)

# An extended (SOF1) frame: rgb.jpg with its frame marker changed. At 8 bits, with Huffman tables 0 and 1, it decodes as
# the baseline frame does.
baseline = open('rgb.jpg', 'rb').read()
frame = baseline.index(bytes([0xFF, 0xC0]))
open('extended.jpg', 'wb').write(baseline[:frame + 1] + bytes([0xC1]) + baseline[frame + 2:])
assert Image.open('extended.jpg').tobytes() == Image.open('rgb.jpg').tobytes()

canonical.save('progressive.jpg', 'JPEG', dpi=(72, 72), progressive=True, **QUALITY)
canonical.save('rgb-144dpi.jpg', 'JPEG', dpi=(144, 144), **QUALITY)

# RGB held as such, with component ids R, G and B, and neither JFIF nor Adobe marker: so 96 dpi, and ColorTransform 0.
canonical.save('rgb-ids.jpg', 'JPEG', keep_rgb=True, **QUALITY)
strip('rgb-ids.jpg', {0xE0, 0xEE})

# Cyan, magenta, yellow and black. Pillow writes CMYK inverted, with an Adobe marker; the plain one loses its marker.
cmyk = quadrants('CMYK', [(255, 0, 0, 0), (0, 255, 0, 0), (0, 0, 255, 0), (0, 0, 0, 255)])
cmyk.save('cmyk-adobe.jpg', 'JPEG', dpi=(72, 72), **QUALITY)
cmyk.save('cmyk-plain.jpg', 'JPEG', dpi=(72, 72), **QUALITY)
strip('cmyk-plain.jpg', {0xEE})

# A camera's metadata, a GPS position and a comment, none of which may reach the PDF.
metadata = exif(x0112=1, x010F='Maker', x0110='Model')
metadata[0x8825] = {1: 'N', 2: (52.0, 31.0, 12.0), 3: 'E', 4: (13.0, 24.0, 36.0)}
canonical.save('metadata.jpg', 'JPEG', dpi=(72, 72), exif=metadata, comment=b'secret-comment', **QUALITY)

# Mid tones for the colour sampler (P4.4 plan, ruling 1). Display P3 and sRGB both hold them, so a conversion from one
# to the other doesn't clip, where the canonical image's pure colours would.
tones = quadrants('RGB', [(200, 80, 60), (80, 160, 90), (70, 100, 180), (210, 190, 80)])
tones.save('tones.jpg', 'JPEG', dpi=(72, 72), **QUALITY)


def texture(mode, channels):
    noise = random.Random(232)
    image = Image.new(mode, (61, 47))
    for y in range(47):
        for x in range(61):
            if 20 < x < 40 and 10 < y < 25:
                pixel = [(40 + 90 * channel) % 256 for channel in range(channels)]
            else:
                pixel = [
                    min(max(int(127 + 110 * math.sin((x * (channel + 1) + y * (3 - channel)) / (9 + 4 * channel))
                                + 30 * noise.random() - 15), 0), 255)
                    for channel in range(channels)]
            image.putpixel((x, y), tuple(pixel))
    return image


rgb = texture('RGB', 3)
rgb.save('texture-420.jpg', 'JPEG', quality=85, subsampling=2)
rgb.save('texture-422-restarts.jpg', 'JPEG', quality=85, subsampling=1, restart_marker_blocks=3)
rgb.save('texture-444.jpg', 'JPEG', quality=100, subsampling=0)
rgb.save('texture-progressive.jpg', 'JPEG', quality=85, subsampling=2, progressive=True)
texture('CMYK', 4).save('texture-cmyk-progressive.jpg', 'JPEG', quality=85, progressive=True)


def landscape():
    """Hills with grain under a smooth sky, balloons with sharp stripes, a house and a fence of thin lines, 480 x 360."""
    width, height, scale = 480, 360, 3
    wide, high = width * scale, height * scale
    image, land = Image.new('RGB', (wide, high)), Image.new('L', (wide, high))
    draw, grained = ImageDraw.Draw(image), ImageDraw.Draw(land)
    for y in range(high):
        t = y / high
        draw.line((0, y, wide, y), fill=(int(70 + 150 * t), int(130 + 90 * t), int(215 - 20 * t)))
    draw.ellipse((1080, 90, 1230, 240), fill=(255, 244, 200))
    hills = [(610, 70, (96, 120, 150)), (700, 55, (70, 110, 90)), (800, 40, (92, 140, 62))]
    for i, (base, rise, colour) in enumerate(hills):
        ridge = [
            (x, base + rise * math.sin(x / (190 - 40 * i) + i * 2) + rise / 2 * math.sin(x / (83 - 20 * i) + i))
            for x in range(0, wide + 1, 6)]
        for hill, fill in ((draw, colour), (grained, 255)):
            hill.polygon(ridge + [(wide, high), (0, high)], fill=fill)

    for x, y, r, dark, light in [
            (330, 300, 135, (215, 30, 40), (250, 240, 235)), (720, 215, 90, (20, 60, 170), (250, 200, 20)),
            (960, 410, 60, (200, 20, 140), (30, 160, 90))]:
        for i in range(8):
            draw.pieslice((x - r, y - r, x + r, y + r), 45 * i, 45 * i + 45, fill=dark if i % 2 else light)
        for side in (-1, 1):
            draw.line((x + side * r * .6, y + r * .8, x + side * 12, y + r * 1.5), fill=(60, 40, 30), width=4)
        draw.rectangle((x - 15, y + r * 1.5, x + 15, y + r * 1.5 + 24), fill=(120, 70, 30))

    draw.rectangle((1050, 720, 1290, 900), fill=(235, 225, 205))
    draw.polygon([(1030, 720), (1170, 610), (1310, 720)], fill=(165, 50, 35))
    for x in (1080, 1200):
        draw.rectangle((x, 770, x + 50, 820), fill=(40, 60, 90))
    for x in range(30, 1000, 18):
        draw.rectangle((x, 890, x + 7, 1010), fill=(245, 240, 230))
    for y in (915, 970):
        draw.rectangle((30, y, 1000, y + 8), fill=(245, 240, 230))

    image, land = (layer.resize((width, height), Image.LANCZOS) for layer in (image, land))
    noise = random.Random(235)
    for y in range(height):
        for x in range(width):
            grain = noise.randint(-7, 7) if land.getpixel((x, y)) > 127 else noise.randint(-1, 1)
            image.putpixel((x, y), tuple(min(max(value + grain, 0), 255) for value in image.getpixel((x, y))))
    return image


picture = landscape()
picture.save('landscape-420.jpg', 'JPEG', quality=88, subsampling=2)
picture.save('landscape-444.jpg', 'JPEG', quality=88, subsampling=0)
picture.save('landscape-progressive.jpg', 'JPEG', quality=88, subsampling=2, progressive=True)
picture.save('landscape-restarts.jpg', 'JPEG', quality=88, subsampling=1, restart_marker_blocks=5)
picture.convert('L').save('landscape-grey.jpg', 'JPEG', quality=88)
picture.transpose(Image.Transpose.ROTATE_90).save(
    'landscape-orientation-6.jpg', 'JPEG', quality=88, subsampling=2, exif=exif(x0112=6))

# Its CMYK is plain: black is what cyan, magenta and yellow share, and they lose it.
inks = [ImageChops.invert(channel) for channel in picture.split()]
black = ImageChops.darker(ImageChops.darker(inks[0], inks[1]), inks[2])
plates = [ImageChops.subtract(ink, black) for ink in inks] + [black]
Image.merge('CMYK', plates).save('landscape-cmyk.jpg', 'JPEG', quality=88)

# The texture as GIF and BMP files, whose encoders are Pillow's own (P4.10 plan, Task 1): the transparent GIF loses the
# colour of its rectangle, and Pillow writes RGBA as 32 bits without an alpha mask, so that BMP is opaque.
palette = rgb.quantize(64)
palette.save('texture.gif', 'GIF')
palette.save('texture-transparent.gif', 'GIF', transparency=palette.getpixel((30, 15)))
palette.save('texture-frames.gif', 'GIF', save_all=True, append_images=[palette.rotate(180)], duration=500, loop=0)
rgb.convert('1').save('texture-1-bit.bmp', 'BMP')
rgb.convert('L').save('texture-grey.bmp', 'BMP')
palette.save('texture-palette.bmp', 'BMP')
rgb.save('texture-rgb.bmp', 'BMP', dpi=(144, 144))
rgba = rgb.convert('RGBA')
rgba.putalpha(128)
rgba.save('texture-32-bit.bmp', 'BMP')

# The texture as lossless WebP files, by libwebp (P4.11 plan, Task 3): in true colour; with an alpha that grows from the
# left; in 4 colours, which libwebp packs four to a byte; and as an animation of two frames.
rgb.save('texture-lossless.webp', 'WEBP', lossless=True, quality=100, method=6)
clear = rgb.convert('RGBA')
clear.putalpha(Image.linear_gradient('L').rotate(90).resize(rgb.size))
clear.save('texture-lossless-alpha.webp', 'WEBP', lossless=True, quality=100, method=6, exact=True)
rgb.quantize(4).convert('RGB').save('texture-lossless-palette.webp', 'WEBP', lossless=True, quality=100, method=6)
clear.save('texture-lossless-frames.webp', 'WEBP', lossless=True, quality=100, method=6, save_all=True,
           append_images=[clear.rotate(180)], duration=500, loop=0)
# The texture and the landscape as lossy WebP files, by libwebp (P4.12 plan, Task 4): the texture also with the alpha that
# grows from the left, which libwebp compresses without loss.
rgb.save('texture-lossy.webp', 'WEBP', quality=80, method=6)
clear.save('texture-lossy-alpha.webp', 'WEBP', quality=80, method=6)
landscape().save('landscape-lossy.webp', 'WEBP', quality=80, method=6)

# The texture as TIFF files (P4.13 plan, Task 4), by libtiff but for the last: in strips of 11 rows with the predictor; as
# grey at 16 bits, whose high bytes are the green and whose low ones the red; in 64 colours; as inks; and three pages, grey,
# RGB, and black and white.
rgb.save('texture-lzw.tif', 'TIFF', compression='tiff_lzw', tiffinfo={317: 2}, strip_size=2048, dpi=(144, 144))
deep = b''.join(bytes(pair) for pair in zip(rgb.getchannel('R').tobytes(), rgb.getchannel('G').tobytes()))
Image.frombytes('I;16', rgb.size, deep).save('texture-deflate-16.tif', 'TIFF', compression='tiff_adobe_deflate', tiffinfo={317: 2})
palette.save('texture-packbits.tif', 'TIFF', compression='packbits')
texture('CMYK', 4).save('texture-cmyk.tif', 'TIFF', compression='tiff_lzw')
rgb.convert('L').save('texture-pages.tif', 'TIFF', save_all=True, append_images=[rgb, rgb.convert('1')])

# The texture as fax pages (P4.14 plan, Task 2), by libtiff: in Group 4, in one strip; and in Group 3 with two dimensions,
# its line ends filled up to a byte, in strips of 11 rows.
rgb.convert('1').save('texture-group4.tif', 'TIFF', compression='group4', strip_size=8 * 47, dpi=(204, 98))
rgb.convert('1').save('texture-group3.tif', 'TIFF', compression='group3', tiffinfo={292: 5}, strip_size=8 * 11)

# The texture as JPEG pages (P4.14 plan, Task 3), by libtiff, each with its tables in JPEGTables: as luma and chroma, in
# strips of 16 rows; and as inks, in one strip.
rgb.convert('YCbCr').save('texture-jpeg.tif', 'TIFF', compression='jpeg', quality=90, strip_size=3 * 61 * 16)
texture('CMYK', 4).save('texture-jpeg-cmyk.tif', 'TIFF', compression='jpeg', quality=90)

# The image formats sampler's files (P4.15 plan, ruling 2): the landscape at 320 x 240 as WebP files, by libwebp, a GIF, by
# Pillow, and TIFFs with JPEG data, by libtiff; and a scan of three pages in fax compression, by libtiff. The sampler's other
# files are made in memory from the lossless WebP, which keeps the colours under its transparent pixels.
small = picture.resize((320, 240), Image.LANCZOS)
ring = Image.new('L', small.size)
drawn = ImageDraw.Draw(ring)
drawn.ellipse((4, 3, 315, 236), fill=160)
drawn.ellipse((16, 12, 303, 227), fill=255)
clear = small.convert('RGBA')
clear.putalpha(ring)
small.save('sampler-lossy.webp', 'WEBP', quality=80, method=6)
clear.save('sampler-lossy-alpha.webp', 'WEBP', quality=80, method=6)
with open('../Profiles/DisplayP3-v4.icc', 'rb') as file:
    small.transpose(Image.Transpose.ROTATE_90).save(
        'sampler-lossy-turned.webp', 'WEBP', quality=80, method=6, exif=exif(x0112=6), icc_profile=file.read())
clear.save('sampler-lossless-alpha.webp', 'WEBP', lossless=True, quality=100, method=6, exact=True)

# The animation's first frame is a part of its canvas, as libwebp cuts off what is transparent around it.
frame = Image.new('RGBA', small.size)
frame.paste(small.quantize(64).convert('RGB').crop((40, 30, 280, 210)), (40, 30))
frame.save('sampler-frames.webp', 'WEBP', lossless=True, quality=100, method=6, save_all=True,
           append_images=[frame.rotate(180)], duration=500, loop=0)

indices = small.quantize(255)
indices.paste(255, (0, 0), ring.point(lambda alpha: 0 if alpha == 255 else 255))
indices.save('sampler-interlaced.gif', 'GIF', transparency=255, interlace=1, optimize=False)

small.convert('YCbCr').save('sampler-jpeg.tif', 'TIFF', compression='jpeg', quality=85, strip_size=3 * 320 * 240)
small.convert('YCbCr').save('sampler-jpeg-strips.tif', 'TIFF', compression='jpeg', quality=85, strip_size=3 * 320 * 48)


def letter(number):
    """A page of a letter as a scanner sees it, A4 at 150 pixels an inch: text, a ruled table, and a signature."""
    page = Image.new('L', (1240, 1754), 255)
    draw = ImageDraw.Draw(page)
    fonts = '../../../../src/Maviray.Pdf.Fonts.Default/Fonts/NotoSans-'
    bold, plain = ImageFont.truetype(fonts + 'Bold.ttf', 52), ImageFont.truetype(fonts + 'Regular.ttf', 26)
    draw.text((130, 130), f'Scanned page {number}', font=bold, fill=0)
    words = 'The quick brown fox jumps over the lazy dog while seven wizards pack my box with five dozen jugs'.split()
    order = random.Random(255 + number)
    for line in range(28 if number < 3 else 14):
        text = ''
        while plain.getlength(text) < 900:
            text += order.choice(words) + ' '
        draw.text((130, 250 + 40 * line), text.strip(), font=plain, fill=0)
    if number < 3:
        for row in range(4):
            draw.rectangle((130, 1430 + 45 * row, 1110, 1475 + 45 * row), outline=0, width=2)
        draw.line((620, 1430, 620, 1610), fill=0, width=2)
    else:
        draw.line([(700 + 3 * i, 1100 + int(50 * math.sin(i / 7) * math.cos(i / 19))) for i in range(130)], fill=0, width=5)
        draw.line((680, 1170, 1110, 1170), fill=0, width=2)
    return page.rotate(0.4 * (-1) ** number, Image.BICUBIC, fillcolor=255).convert('1', dither=Image.Dither.NONE)


scans = [letter(number) for number in (1, 2, 3)]
for number, (page, how) in enumerate(zip(scans, [
        dict(compression='group4', strip_size=155 * 1754),
        dict(compression='group4', strip_size=155 * 200),
        dict(compression='group3', strip_size=155 * 1754)]), 1):
    page.encoderinfo = dict(how, dpi=(150, 150))
scans[0].save('sampler-scan.tif', 'TIFF', save_all=True, append_images=scans[1:], dpi=(150, 150),
              compression='group4', strip_size=155 * 1754)
print('ok')
