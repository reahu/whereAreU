"""Makes the placeholder art for the opening cutscene (Docs/OPENING_CUTSCENE_PLAN.md, section 4).

Characters are edited copies of the finished hero sprites. Run from the project root with the Unity Editor closed:

    python ArtSource/Story/make_placeholders.py [--force]

Existing PNGs are kept unless --force is given, so finished art is never overwritten by accident.
Needs Python 3 and Pillow.
"""
import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw

HERO = Path("Assets/_Project/Art/Sprites/Player")
SPRITES = Path("Assets/_Project/Art/Sprites/Story")
SCREENS = Path("Assets/_Project/Art/Cutscenes/Opening")
FORCE = "--force" in sys.argv

CLEAR = (0, 0, 0, 0)
WAIST = 37          # first row below the hero's belt in every 64 x 64 frame
NECK = 21           # first row below the head
SCREEN_W, SCREEN_H, FLOOR_Y = 1280, 720, 592   # floor line sits 2 units above the bottom of the screen


def c(rrggbb, alpha=255):
    return tuple(int(rrggbb[i:i + 2], 16) for i in (0, 2, 4)) + (alpha,)


def save(image, folder, name):
    path = folder / f"{name}.png"
    if path.exists() and not FORCE:
        return
    folder.mkdir(parents=True, exist_ok=True)
    image.save(path)
    print("wrote", path)


# --------------------------------------------------------------------------------------------- characters

REDS = {c("d91e2a"), c("a81420"), c("8a1f1f"), c("b8321f")}
HAIR = {c("2e2629"), c("17211b"), c("0e0b10"), c("262029"), c("1a1424")}
TUNIC = {c("fff9ec"), c("f2e8d5"), c("e6e0d0"), c("d8c49c"), c("b09a7a"), c("9a8580")}
TROUSERS = {c("1f2a3a"), c("3e5568"), c("44393f"), c("262029"), c("33203a"), c("2e2629"), c("1a1424")}
STEEL = {c("e6e0d0"), c("d8c49c"), c("b09a7a"), c("9a8580"), c("86715d"), c("6c5b5c"), c("f8dc96"), c("eda54f")}


def hero_frame(clip, index):
    return Image.open(HERO / f"SPR_Player_Khmer_{clip}_{index:02d}.png").convert("RGBA")


def drop_specks(image):
    """Removes single pixels left floating beside the body."""
    out = image.copy()
    for y in range(64):
        for x in range(64):
            if image.getpixel((x, y))[3] == 0:
                continue
            around = [(x + dx, y + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if dx or dy]
            solid = sum(1 for p in around if 0 <= p[0] < 64 and 0 <= p[1] < 64 and image.getpixel(p)[3])
            if solid < 2:
                out.putpixel((x, y), CLEAR)
    return out


def without_sword(image):
    """Erases the blade: cloth colour where it crosses the legs, nothing where it sticks out."""
    out = image.copy()
    blade = {(x, y) for y in range(WAIST, 56) for x in range(64) if image.getpixel((x, y)) in STEEL}
    for x, y in blade:
        def is_leg(step):
            return any(
                0 <= x + step * d < 64 and (x + step * d, y) not in blade and image.getpixel((x + step * d, y)) in TROUSERS
                for d in range(1, 9))
        out.putpixel((x, y), c("1f2a3a") if is_leg(-1) and is_leg(1) else CLEAR)
    return drop_specks(drop_specks(out))


def recolour(image, look):
    out = image.copy()
    for y in range(64):
        hair_x = [x for x in range(64) if y < NECK and image.getpixel((x, y)) in HAIR]
        for x in range(64):
            p = image.getpixel((x, y))
            if p[3] == 0:
                continue
            if p in REDS:
                if y < NECK:
                    is_tail = not hair_x or x < min(hair_x) - 1
                    new = CLEAR if is_tail and look["band"] is None else look["band"] or look["hair"] or c("2e2629")
                else:
                    new = shade(look["scarf"], p)
                out.putpixel((x, y), new)
            elif y < NECK and p in HAIR and look["hair"]:
                out.putpixel((x, y), shade(look["hair"], p))
            elif NECK <= y < WAIST and p in TUNIC and look["tunic"]:
                out.putpixel((x, y), shade(look["tunic"], p, bright=1.1))
            elif WAIST <= y < 55 and p in TROUSERS and look["trousers"]:
                out.putpixel((x, y), shade(look["trousers"], p, bright=2.4))
    return drop_specks(out)


def shade(colour, like, bright=1.6):
    """Colour with the light or dark of the pixel it replaces."""
    level = max(like[:3]) / 255
    factor = min(1.15, max(0.45, level * bright))
    return tuple(min(255, int(v * factor)) for v in colour[:3]) + (255,)


def sitting(image, look, breathe):
    """Upper body lowered onto crossed legs."""
    drop = 15
    out = Image.new("RGBA", (64, 64), CLEAR)
    body = without_sword(image).crop((0, 0, 64, 40))
    if look:
        full = Image.new("RGBA", (64, 64), CLEAR)
        full.paste(body, (0, 0))
        body = recolour(full, look).crop((0, 0, 64, 40))
    cloth = look["trousers"] if look and look["trousers"] else c("2b3a4e")
    dark = tuple(int(v * 0.6) for v in cloth[:3]) + (255,)
    skin, skin_dark = c("8c5a3c"), c("6e4228")
    d = ImageDraw.Draw(out)
    d.ellipse((19, 51, 47, 62), fill=dark)
    d.ellipse((20, 50, 45, 60), fill=cloth)
    d.rectangle((23, 60, 32, 62), fill=skin_dark)
    d.rectangle((35, 60, 45, 62), fill=skin)
    out.alpha_composite(body, (0, drop + breathe))
    return out


LOOKS = {
    # band None removes the headband. Other None values keep the hero's colour.
    "Friend": dict(band=None, hair=None, scarf=c("3e6f8e"), tunic=None, trousers=c("6e4a30")),
    "Professor": dict(band=None, hair=c("d8d2c4"), scarf=c("f2e8d5"), tunic=c("e6dcc0"), trousers=c("8a5a2a")),
    "Captain": dict(band=c("ffd84d"), hair=c("c8942e"), scarf=c("c8942e"), tunic=c("8a4a2a"), trousers=c("5e2a3c")),
    "Guard": dict(band=c("9a8580"), hair=c("7a6a5a"), scarf=c("5a4a45"), tunic=c("8a4a2a"), trousers=c("4a3a34")),
    "Messenger": dict(band=c("c8942e"), hair=None, scarf=c("c8942e"), tunic=c("a08a68"), trousers=c("4a4038")),
    "StudentA": dict(band=None, hair=None, scarf=c("4a7a4a"), tunic=None, trousers=c("3a4a3a")),
    "StudentB": dict(band=None, hair=None, scarf=c("8a5a9a"), tunic=c("e0d0a8"), trousers=c("4a3a5a")),
    "StudentC": dict(band=None, hair=None, scarf=c("b0762e"), tunic=c("d8c8b0"), trousers=c("5a4a38")),
}

STAND, WALK, RUN = [1, 3], [2, 3, 3, 5, 6, 6], [1, 2, 3, 4, 5, 6]


def character(name, clips, keeps_sword=False):
    look = LOOKS.get(name)
    for clip in clips:
        if clip in ("Sit", "SitWounded"):
            frames = [sitting(hero_frame("Idle", 1), look, breathe) for breathe in (0, 1)]
        else:
            source, order = {"Idle": ("Idle", STAND), "Talk": ("Idle", STAND), "Walk": ("Run", WALK), "Run": ("Run", RUN)}[clip]
            frames = []
            for index in order:
                frame = hero_frame(source, index)
                frame = drop_specks(frame) if keeps_sword else without_sword(frame)
                frames.append(recolour(frame, look) if look else frame)
        for number, frame in enumerate(frames, start=1):
            save(frame, SPRITES, f"SPR_Story_{name}_{clip}_{number:02d}")


# ------------------------------------------------------------------------------------------------- props

def props():
    desk = Image.new("RGBA", (96, 28), CLEAR)
    d = ImageDraw.Draw(desk)
    d.rectangle((0, 6, 95, 12), fill=c("8c5a3c"))
    d.rectangle((0, 6, 95, 7), fill=c("b57c52"))
    d.rectangle((6, 13, 13, 27), fill=c("6e4228"))
    d.rectangle((82, 13, 89, 27), fill=c("6e4228"))
    d.rectangle((14, 16, 81, 19), fill=c("5e2a3c"))
    d.rectangle((30, 2, 66, 5), fill=c("f8dc96"))
    d.line((30, 4, 66, 4), fill=c("b09a7a"))
    save(desk, SPRITES, "SPR_Story_Desk_01")

    for state in ("Closed", "Open"):
        door = Image.new("RGBA", (128, 224), CLEAR)
        d = ImageDraw.Draw(door)
        d.rectangle((0, 0, 127, 223), fill=c("5e2a3c"))
        d.rectangle((6, 6, 121, 223), fill=c("c8942e"))
        d.rectangle((12, 12, 115, 223), fill=c("f8dc96") if state == "Open" else c("7a3f2d"))
        if state == "Closed":
            d.line((64, 12, 64, 223), fill=c("33203a"), width=3)
            for x in (18, 72):
                for y in (24, 90, 156):
                    d.rectangle((x, y, x + 36, y + 52), outline=c("5e2a3c"), width=3)
                    d.ellipse((x + 10, y + 16, x + 26, y + 36), outline=c("c8942e"), width=2)
        else:
            d.polygon([(12, 12), (30, 26), (30, 223), (12, 223)], fill=c("7a3f2d"))
            d.polygon([(115, 12), (97, 26), (97, 223), (115, 223)], fill=c("7a3f2d"))
        save(door, SPRITES, f"SPR_Story_Door_{state}_01")


# ------------------------------------------------------------------------------------------------ stages

def blocks(d, box, base, line, block_w, block_h):
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=base)
    for row, y in enumerate(range(y0, y1, block_h)):
        d.line((x0, y, x1, y), fill=line, width=2)
        for x in range(x0 + (row % 2) * block_w // 2, x1, block_w):
            d.line((x, y, x, min(y1, y + block_h)), fill=line, width=2)


def library():
    rng = random.Random(1431)
    image = Image.new("RGBA", (SCREEN_W, SCREEN_H), c("6c5b5c"))
    d = ImageDraw.Draw(image)
    blocks(d, (0, 0, SCREEN_W, FLOOR_Y), c("9a8272"), c("86705f"), 128, 56)
    d.rectangle((0, 0, SCREEN_W, 96), fill=c("5e3a2c"))
    d.rectangle((0, 96, SCREEN_W, 106), fill=c("c8942e"))

    for x in (310, 540, 770):                                   # windows with turned wooden bars
        d.rectangle((x - 12, 188, x + 172, 412), fill=c("7a3f2d"))
        d.rectangle((x, 200, x + 160, 400), fill=c("fff4b8"))
        for bar in range(6):
            bx = x + 14 + bar * 26
            d.rectangle((bx, 200, bx + 8, 400), fill=c("8c5a3c"))
            for ring in range(214, 400, 26):
                d.rectangle((bx - 3, ring, bx + 11, ring + 7), fill=c("6e4228"))
        light = Image.new("RGBA", image.size, CLEAR)
        ImageDraw.Draw(light).polygon(
            [(x, 400), (x + 160, 400), (x + 20, SCREEN_H), (x - 200, SCREEN_H)], fill=c("fff4b8", 46))
        image.alpha_composite(light)

    for x in (30, 1000):                                        # shelves of palm-leaf books
        width = 210 if x == 30 else 104
        d.rectangle((x, 230, x + width, FLOOR_Y), fill=c("5e3a2c"))
        for shelf in range(5):
            y = 246 + shelf * 70
            d.rectangle((x + 8, y, x + width - 8, y + 58), fill=c("33203a"))
            bx = x + 14
            while bx < x + width - 50:
                w = rng.choice((34, 42, 50))
                for n in range(rng.choice((2, 3, 3))):
                    top = y + 44 - n * 14
                    d.rectangle((bx, top, bx + w - 6, top + 11), fill=c(rng.choice(("d8c49c", "b09a7a", "c8a868"))))
                    d.rectangle((bx + w // 3, top, bx + w // 3 + 3, top + 11), fill=c("8a1f1f"))
                bx += w

    for x in (252, 948):                                        # pillars
        d.rectangle((x, 100, x + 34, FLOOR_Y), fill=c("8a1f1f"))
        d.rectangle((x + 4, 100, x + 10, FLOOR_Y), fill=c("a8443a"))
        d.rectangle((x - 8, 100, x + 42, 122), fill=c("c8942e"))
        d.rectangle((x - 8, FLOOR_Y - 22, x + 42, FLOOR_Y), fill=c("c8942e"))

    d.rectangle((0, FLOOR_Y, SCREEN_W, SCREEN_H), fill=c("7a4a34"))
    d.rectangle((0, FLOOR_Y, SCREEN_W, FLOOR_Y + 5), fill=c("b57c52"))
    for x in range(-200, SCREEN_W + 200, 90):
        d.line((x + 60, FLOOR_Y + 6, x, SCREEN_H), fill=c("5e3a2c"), width=3)
    save(image, SCREENS, "SPR_Opening_Library")


def tower(d, x, base, width, height, colour):
    """A stepped Khmer temple tower outline."""
    steps = 7
    for step in range(steps):
        t = step / steps
        half = width / 2 * math.cos(t * math.pi / 2 * 0.92)
        top = base - height * (step + 1) / steps
        d.rectangle((x - half, top, x + half, base - height * step / steps), fill=colour)
        d.rectangle((x - half - 5, base - height * step / steps - 7, x + half + 5, base - height * step / steps), fill=colour)
    d.polygon([(x - 7, base - height), (x + 7, base - height), (x, base - height - 26)], fill=colour)


def courtyard():
    width = SCREEN_W * 2
    sky = Image.new("RGBA", (width, SCREEN_H), c("5e2a3c"))
    d = ImageDraw.Draw(sky)
    bands = ["33203a", "4a2338", "5e2a3c", "7c3338", "9c3d36", "b64f38", "d0683a", "e2843f", "eda54f", "f2bd6a"]
    for index, colour in enumerate(bands):
        d.rectangle((0, index * 46, width, SCREEN_H), fill=c(colour))
    for x, w, h in ((420, 90, 250), (560, 120, 340), (700, 90, 250), (1500, 80, 200), (1610, 70, 160), (2350, 90, 230)):
        tower(d, x, 470, w, h, c("4a2338"))
    save(sky, SCREENS, "SPR_Opening_Courtyard_Sky")

    wall = Image.new("RGBA", (width, SCREEN_H), CLEAR)
    d = ImageDraw.Draw(wall)
    blocks(d, (0, 360, width, FLOOR_Y), c("8a5a44"), c("6e4434"), 96, 40)
    for x in range(0, width, 64):
        d.rectangle((x + 8, 330, x + 48, 360), fill=c("7a4a3a"))
        d.polygon([(x + 8, 330), (x + 48, 330), (x + 28, 306)], fill=c("7a4a3a"))
    d.rectangle((0, 356, width, 366), fill=c("a87858"))

    # Library front on the left: steps and a doorway.
    d.rectangle((40, 210, 330, FLOOR_Y), fill=c("9a8272"))
    d.polygon([(10, 210), (360, 210), (185, 120)], fill=c("7a3f2d"))
    d.rectangle((10, 204, 360, 216), fill=c("c8942e"))
    d.rectangle((128, 330, 244, FLOOR_Y), fill=c("c8942e"))
    d.rectangle((138, 342, 234, FLOOR_Y), fill=c("33203a"))
    for step in range(3):
        d.rectangle((100 - step * 16, FLOOR_Y - 24 + step * 8, 272 + step * 16, FLOOR_Y), fill=c("b09a8a" if step % 2 else "9a8272"))

    # Palace gate on the right.
    gate = 2240
    tower(d, gate, 250, 210, 210, c("7a5a4c"))
    d.rectangle((gate - 170, 250, gate + 170, FLOOR_Y), fill=c("8c6a58"))
    blocks(d, (gate - 170, 250, gate + 170, FLOOR_Y), c("8c6a58"), c("705244"), 84, 44)
    d.rectangle((gate - 184, 240, gate + 184, 256), fill=c("b08a70"))
    d.pieslice((gate - 78, 300, gate + 78, 456), 180, 360, fill=c("d0683a"))
    d.rectangle((gate - 78, 378, gate + 78, FLOOR_Y), fill=c("d0683a"))
    d.pieslice((gate - 58, 322, gate + 58, 438), 180, 360, fill=c("f0a04a"))
    d.rectangle((gate - 58, 380, gate + 58, FLOOR_Y), fill=c("f0a04a"))
    for side in (-1, 1):
        d.rectangle((gate + side * 110 - 18, 300, gate + side * 110 + 18, FLOOR_Y), fill=c("a87858"))

    d.rectangle((0, FLOOR_Y, width, SCREEN_H), fill=c("7a5a48"))
    d.rectangle((0, FLOOR_Y, width, FLOOR_Y + 5), fill=c("b08a70"))
    for y, size in ((FLOOR_Y + 6, 120), (FLOOR_Y + 50, 170)):
        for x in range(0, width, size):
            d.line((x, y, x - 20, y + 44), fill=c("5e4438"), width=3)
        d.line((0, y + 44, width, y + 44), fill=c("5e4438"), width=3)
    save(wall, SCREENS, "SPR_Opening_Courtyard_Wall")


# ---------------------------------------------------------------------------------------------- pictures
# Drawn at 320 x 180 and enlarged four times, so they read as chunky pixel art.

def picture(background):
    image = Image.new("RGBA", (320, 180), c(background))
    return image, ImageDraw.Draw(image)


def finish(image, number, name):
    save(image.resize((SCREEN_W, SCREEN_H), Image.NEAREST), SCREENS, f"SPR_Opening_Picture{number}_{name}")


def flower(d, x, y, size, lean, petal, heart):
    for k in range(5):
        a = math.radians(k * 72 + lean)
        r = size * (1.25 if k == 1 else 1.0)                    # one long petal makes it crooked
        px, py = x + math.cos(a) * r, y + math.sin(a) * r
        d.ellipse((px - size * 0.62, py - size * 0.52, px + size * 0.62, py + size * 0.52), fill=petal)
    d.ellipse((x - size * 0.4, y - size * 0.4, x + size * 0.4, y + size * 0.4), fill=heart)


def fingers(d, x, y, count, length, thick, skin, dark, dy=0):
    for k in range(count):
        top = y + k * (thick + 1)
        end = x + length - abs(k - 1) * 5
        d.rounded_rectangle((x, top + dy * k, end, top + thick + dy * k), radius=thick // 2, fill=skin, outline=dark)


def pictures():
    skin, skin_dark, old, old_dark = c("b57c52"), c("6e4228"), c("a87858"), c("6e4a34")

    # 1. The hero's hand holding the end of the krama with a crooked flower.
    image, d = picture("eda54f")
    d.rectangle((0, 110, 320, 180), fill=c("8c5a3c"))
    cloth = Image.new("RGBA", image.size, c("d91e2a"))
    weave = ImageDraw.Draw(cloth)
    for x in range(62, 280, 18):
        weave.line((x, 0, x + 8, 180), fill=c("a81420"), width=3)
    for y in range(16, 180, 18):
        weave.line((60, y, 280, y + 6), fill=c("a81420"), width=3)
    for x in range(60, 280, 7):
        weave.line((x, 172, x, 180), fill=c("f2e8d5"))
    shape = Image.new("L", image.size, 0)
    ImageDraw.Draw(shape).polygon([(70, 20), (270, 34), (258, 180), (96, 180)], fill=255)
    image.paste(cloth, (0, 0), shape)
    flower(d, 172, 104, 19, 20, c("fff9ec"), c("ffd84d"))
    d.line((172, 124, 164, 150), fill=c("4a6540"), width=3)
    d.ellipse((150, 136, 166, 144), fill=c("4a6540"))
    d.polygon([(0, 88), (52, 78), (84, 92), (84, 150), (40, 168), (0, 170)], fill=skin, outline=skin_dark)
    fingers(d, 58, 88, 4, 48, 13, skin, skin_dark)
    finish(image, 1, "Flower")

    # 2. The professor's hand pushing a small bundle under the hero's hand.
    image, d = picture("6e4228")
    for y in range(20, 180, 34):
        d.line((0, y, 320, y - 8), fill=c("5a3422"), width=3)
    d.polygon([(320, 20), (236, 34), (196, 62), (200, 92), (250, 104), (320, 100)], fill=skin, outline=skin_dark)
    fingers(d, 150, 46, 4, 66, 12, skin, skin_dark)
    for n, colour in enumerate(("d8c49c", "f8dc96", "d8c49c", "f8dc96")):
        d.rectangle((108, 92 + n * 8, 226, 99 + n * 8), fill=c(colour), outline=c("86715d"))
    d.rectangle((132, 90, 138, 126), fill=c("8a1f1f"))
    d.rectangle((196, 90, 202, 126), fill=c("8a1f1f"))
    d.polygon([(0, 96), (70, 96), (104, 108), (104, 146), (60, 160), (0, 164)], fill=old, outline=old_dark)
    d.rectangle((0, 90, 34, 170), fill=c("e6dcc0"), outline=c("b09a7a"))
    fingers(d, 78, 100, 4, 52, 11, old, old_dark)
    finish(image, 2, "Bundle")

    # 3 and 5 share the same sword, so the player can recognise it.
    def sword(d, x, y, length):
        d.ellipse((x - 26, y - 13, x, y + 13), fill=c("ffd84d"), outline=c("8c5a3c"))
        d.ellipse((x - 19, y - 6, x - 8, y + 5), fill=c("d91e2a"))
        d.rectangle((x - 2, y - 8, x + 84, y + 8), fill=c("5a3422"), outline=c("2e2629"))
        for k in range(x + 6, x + 82, 10):
            d.line((k, y - 7, k + 5, y + 7), fill=c("c8942e"), width=2)
        d.rectangle((x + 84, y - 20, x + 93, y + 20), fill=c("ffd84d"), outline=c("8c5a3c"))
        if length:
            d.polygon([(x + 93, y - 9), (x + length, y - 7), (x + length + 22, y + 4), (x + 93, y + 9)], fill=c("e6e0d0"), outline=c("6c5b5c"))
            d.line((x + 94, y + 3, x + length, y + 3), fill=c("9a8580"), width=2)

    image, d = picture("33203a")
    d.rectangle((0, 0, 110, 180), fill=c("5e2a3c"))
    d.rectangle((186, 118, 320, 180), fill=c("2e2629"))
    sword(d, 96, 84, 0)
    d.rectangle((189, 74, 320, 96), fill=c("6e4228"), outline=c("2e2629"))
    d.polygon([(130, 180), (112, 120), (118, 78), (168, 72), (182, 96), (196, 180)], fill=skin, outline=skin_dark)
    for k in range(4):
        d.rounded_rectangle((116 + k * 16, 64, 130 + k * 16, 106), radius=6, fill=skin, outline=skin_dark)
    finish(image, 3, "Grip")

    # 4. The hero's eye with the fire in it.
    image, d = picture("a86a44")
    d.rectangle((0, 0, 320, 34), fill=c("2e2629"))
    d.polygon([(30, 62), (150, 34), (292, 58), (290, 46), (150, 20), (26, 50)], fill=c("2e2629"))
    d.ellipse((40, 52, 280, 156), fill=c("6e4228"))
    d.ellipse((48, 58, 272, 150), fill=c("fff4e0"))
    d.ellipse((108, 52, 212, 156), fill=c("4a2a1a"))
    d.ellipse((116, 60, 204, 148), fill=c("1a1424"))
    rng = random.Random(4)
    for x in range(134, 188, 5):
        reach = 34 - abs(x - 160) * 0.55 + rng.randint(-8, 12)
        d.polygon([(x - 6, 138), (x + 6, 138), (x + rng.randint(-3, 3), 138 - reach - 18)], fill=c("f0662a"))
    for x in range(138, 184, 6):
        reach = 20 - abs(x - 160) * 0.35 + rng.randint(-5, 8)
        d.polygon([(x - 4, 140), (x + 4, 140), (x, 140 - reach - 8)], fill=c("ffd84d"))
    d.rectangle((132, 74, 144, 82), fill=c("fff9ec"))
    d.arc((44, 56, 276, 156), 180, 360, fill=c("2e2629"), width=6)
    finish(image, 4, "Eye")

    # 5. The guard turning the sword round and offering the handle.
    image, d = picture("7c3338")
    d.rectangle((0, 0, 320, 60), fill=c("5e2a3c"))
    d.rectangle((0, 140, 320, 180), fill=c("4a2338"))
    sword(d, 54, 92, 214)
    d.polygon([(320, 70), (262, 66), (222, 74), (214, 100), (240, 122), (320, 134)], fill=skin, outline=skin_dark)
    fingers(d, 190, 70, 4, 50, 12, skin, skin_dark)
    d.rectangle((286, 58, 320, 142), fill=c("8a4a2a"), outline=c("5a3422"))
    finish(image, 5, "Sword")


def main():
    character("Hero", ["Idle", "Walk", "Run", "Sit"])
    character("Friend", ["Idle", "Walk", "Run", "Sit"])
    character("Professor", ["Idle", "Walk", "Sit"])
    character("Captain", ["Idle", "Walk"], keeps_sword=True)
    character("Guard", ["Idle", "Walk", "SitWounded"], keeps_sword=True)
    character("Messenger", ["Idle", "Run", "Talk"])
    for student in ("StudentA", "StudentB", "StudentC"):
        character(student, ["Idle", "Run", "Sit"])
    props()
    library()
    courtyard()
    pictures()


if __name__ == "__main__":
    main()
