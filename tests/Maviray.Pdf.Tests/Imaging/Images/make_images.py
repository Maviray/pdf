"""Makes the test JPEGs of the image sampler (P2.11 plan, Task 5) with Pillow. Run it by hand from this folder, with
`python -I make_images.py`, and commit what it writes: TestImagesTests pins each file's SHA-256, because another Pillow
or libjpeg may encode the same pixels to other bytes.

The canonical image is 48 x 32 pixels: red, green, blue and yellow quadrants, from the top left in reading order. Every
file is saved at quality 95 without chroma subsampling, so its flat quadrants decode close to their colours.

The textures, for the decoder (P4.6 plan, Task 1), are 61 x 47 pixels, not a whole number of blocks: sines with noise, and
a flat rectangle with sharp edges."""
import math
import random

from PIL import Image, ImageOps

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
print('ok')
