"""Draws the two checkmarks of the mod into Client/Assets. Needs Pillow: pip install pillow

mark-solid.png is a filled disc with the tick cut out, mark-outline.png is a ring with a tick. Both are
white, because the mod colours them in the game. They are drawn large and scaled down for smooth edges.
"""
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

SIZE = 64
SCALE = 8
CENTER = (30, 35)
RADIUS = 26
TICK = ((17, 31), (28, 43), (55, 11))  # its long end sticks out of the disc


def shape(draw_on):
    image = Image.new("L", (SIZE * SCALE, SIZE * SCALE), 0)
    draw_on(ImageDraw.Draw(image))
    return image


def disc(radius, center=CENTER):
    x, y = center
    box = [(x - radius) * SCALE, (y - radius) * SCALE, (x + radius) * SCALE, (y + radius) * SCALE]
    return shape(lambda draw: draw.ellipse(box, fill=255))


def tick(width):
    line = shape(lambda draw: draw.line([(x * SCALE, y * SCALE) for x, y in TICK], fill=255, width=width * SCALE))
    for point in TICK:  # round ends and a round corner
        line = ImageChops.lighter(line, disc(width / 2, point))
    return line


def without(image, hole):
    return ImageChops.subtract(image, hole)


def save(name, mask):
    image = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
    image.putalpha(mask.resize((SIZE, SIZE), Image.LANCZOS))
    path = Path(__file__).resolve().parent.parent / "Client" / "Assets" / name
    image.save(path)
    print(path)


# The tick is a gap inside the disc and solid where it leaves it.
save("mark-solid.png", ImageChops.lighter(without(disc(RADIUS), tick(8)), without(tick(8), disc(RADIUS))))

# The gap around the tick keeps it apart from the ring at the size of the game, 13 pixels.
ring = without(disc(RADIUS), disc(RADIUS - 4))
save("mark-outline.png", ImageChops.lighter(without(ring, tick(12)), tick(5)))
