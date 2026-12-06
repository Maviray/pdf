"""Makes the benchmark catalogue's ten JPEGs, catalogue-01.jpg to catalogue-10.jpg, in this folder (P3.1 plan, ruling 5).

Each is 1200 x 900 pixels at quality 80: smooth gradients with twelve ellipses over them, all shifted by the image's
number, so the ten differ. Run it with Pillow, once; the JPEGs are committed beside it, so builds don't need Python.

    python make_jpegs.py
"""
import math
import os

from PIL import Image, ImageDraw

WIDTH, HEIGHT = 1200, 900
folder = os.path.dirname(os.path.abspath(__file__))

for n in range(10):
    image = Image.new('RGB', (WIDTH, HEIGHT))
    pixels = image.load()
    for y in range(HEIGHT):
        for x in range(WIDTH):
            pixels[x, y] = (
                int(127 + 127 * math.sin((x + n * 40) / 90)),
                int(127 + 127 * math.cos((y + n * 30) / 70)),
                int(127 + 127 * math.sin((x + y + n * 50) / 130)),
            )
    draw = ImageDraw.Draw(image)
    for k in range(12):
        top = (k * 53 + n * 70) % HEIGHT
        draw.ellipse((k * 90, top, k * 90 + 160, top + 120), fill=((k * 40) % 256, 200 - (k * 15) % 200, (k * 25 + n * 60) % 256))
    image.save(os.path.join(folder, f'catalogue-{n + 1:02}.jpg'), quality=80)
