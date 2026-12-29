"""Makes the placeholder art for danger and the first enemy (Docs/DANGER_PLAN.md, section 5).

The spearman is built from the finished backdrop soldier. Run from the project root with the Unity Editor closed:

    python ArtSource/Enemies/make_placeholders.py [--force]

Existing PNGs are kept unless --force is given, so finished art is never overwritten by accident.
Needs Python 3 and Pillow.
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

SOLDIER = Path("Assets/_Project/Art/Backgrounds/AngkorWar/Units")
HERO = Path("Assets/_Project/Art/Sprites/Player")
ENEMIES = Path("Assets/_Project/Art/Sprites/Enemies")
PROPS = Path("Assets/_Project/Art/Sprites/Props")
UI = Path("Assets/_Project/Art/UI")
FORCE = "--force" in sys.argv

CLEAR = (0, 0, 0, 0)
SOLDIER_SIZE = 60           # the 48 px backdrop soldier, enlarged to the hero's height
STAND_W, ATTACK_W, H = 96, 256, 64
SPEAR_LENGTH = 96
SPEAR_REACH = 115           # 1.8 units in front of him: the far edge of the hurting area in SpearmanConfig


def c(rrggbb):
    return tuple(int(rrggbb[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


WOOD, WOOD_DARK = c("7a3f2d"), c("5e2a3c")
STEEL, STEEL_MID, STEEL_DARK = c("e6e0d0"), c("d8c49c"), c("9a8580")
SKIN, SKIN_DARK = c("d0683a"), c("8c5a3c")
INK = c("1a1424")


def save(image, folder, name):
    path = folder / f"{name}.png"
    if path.exists() and not FORCE:
        return
    folder.mkdir(parents=True, exist_ok=True)
    image.save(path)
    print("wrote", path)


# ---------------------------------------------------------------------------------------------- spearman

def soldier_frame(clip, index):
    return Image.open(SOLDIER / f"SPR_AngkorWar_SiamSpear_{clip}_{index:02d}.png").convert("RGBA")


def solid(image, x, y):
    return 0 <= x < image.width and 0 <= y < image.height and image.getpixel((x, y))[3] > 0


def without_spear(image):
    """Removes the old spear: deleted outside the body, painted over with nearby cloth on the body."""
    points = [(x, y) for y in range(image.height) for x in range(image.width) if solid(image, x, y)]
    tail = min((p for p in points if p[1] > 22), key=lambda p: (p[0], p[1]))
    tip = max((p for p in points if p[1] < 25), key=lambda p: (p[0], -p[1]))
    slope = (tip[1] - tail[1]) / (tip[0] - tail[0])
    out = image.copy()
    for x in range(tail[0], tip[0] + 1):
        line_y = tail[1] + (x - tail[0]) * slope
        near = [y for y in range(math.floor(line_y) - 1, math.ceil(line_y) + 3) if solid(image, x, y)]
        above, below = math.floor(line_y) - 3, math.ceil(line_y) + 4
        on_body = 17 <= x <= 36 and solid(image, x, above) and solid(image, x, below)
        for y in near:
            out.putpixel((x, y), image.getpixel((x, above if y <= line_y else below)) if on_body else CLEAR)
    for x, y in points:       # leftovers of the tip and tail that the line missed
        if x < 13 and y < 40 or x > 37 and y < 30:
            out.putpixel((x, y), CLEAR)
    return out


def body(clip, index):
    return without_spear(soldier_frame(clip, index)).resize((SOLDIER_SIZE, SOLDIER_SIZE), Image.NEAREST)


def place(sprite, width, lean=0, drop=0):
    """Puts a body in the middle of a wide frame. Lean moves the head, drop lowers everything above the shins."""
    out = Image.new("RGBA", (width, H), CLEAR)
    left, top = (width - sprite.width) // 2, H - sprite.height
    knee = sprite.height - 14
    for y in range(sprite.height):
        shift = round(lean * max(0, knee - y) / knee)
        row = y + (drop if y < knee else 0)
        for x in range(sprite.width):
            pixel = sprite.getpixel((x, y))
            tx, ty = left + x + shift, top + row
            if pixel[3] and 0 <= tx < width and 0 <= ty < H:
                out.putpixel((tx, ty), pixel)
    return out


def spear(image, tip, angle, length=SPEAR_LENGTH):
    """Draws a spear that points right. The tip is given from the middle of the feet; angle is in degrees upwards."""
    cx = image.width // 2
    dx, dy = math.cos(math.radians(angle)), math.sin(math.radians(angle))
    for i in range(length):
        x = round(cx + tip[0] - dx * i)
        y = round(H - 1 - tip[1] + dy * i)
        if i < 11:
            half = min(i // 2, (11 - i) // 2 + 1, 2)
            for o in range(-half, half + 1):
                put(image, x, y + o, STEEL if o < 0 else STEEL_MID if o == 0 else STEEL_DARK)
        elif i < 14:
            put(image, x, y, c("d91e2a"))
            put(image, x, y + 1, c("8a1f1f"))
        else:
            put(image, x, y, WOOD)
            put(image, x, y + 1, WOOD_DARK)


def put(image, x, y, colour):
    if 0 <= x < image.width and 0 <= y < image.height:
        image.putpixel((x, y), colour)


def arm(image, shoulder, hand):
    """A blue sleeve and a bare forearm with a fist, from the middle of the feet."""
    cx = image.width // 2
    steps = max(abs(hand[0] - shoulder[0]), abs(hand[1] - shoulder[1]), 1)
    for i in range(steps + 1):
        t = i / steps
        x = round(cx + shoulder[0] + (hand[0] - shoulder[0]) * t)
        y = round(H - 1 - (shoulder[1] + (hand[1] - shoulder[1]) * t))
        light, dark = (c("2e3f86"), c("1f2a3a")) if t < 0.5 else (SKIN, SKIN_DARK)
        for o in (-2, -1, 0, 1):
            put(image, x, y + o, dark if o == 1 else light)
    x, y = cx + hand[0], H - 1 - hand[1]
    ImageDraw.Draw(image).rectangle((x - 1, y - 2, x + 2, y + 2), SKIN, SKIN_DARK)


def glint(image, tip, size):
    cx, cy = image.width // 2 + tip[0], H - 1 - tip[1]
    for i in range(-size, size + 1):
        put(image, cx + i, cy, c("fff9ec"))
        put(image, cx, cy + i, c("fff9ec"))
    for i in (-1, 1):
        put(image, cx + i, cy + i, c("fff4b8"))
        put(image, cx + i, cy - i, c("fff4b8"))


def spearman():
    def standing(clip, index, bob=0):
        image = place(body(clip, index), STAND_W)
        spear(image, (43, 58 + bob), 32, 92)
        arm(image, (-6, 38), (3, 32 + bob))
        return image

    for i in range(2):
        save(standing("Fight", 1 + i, -i), ENEMIES, f"SPR_Spearman_Idle_{i + 1:02d}")
    for i in range(4):
        save(standing("Walk", 1 + i, -(i % 2)), ENEMIES, f"SPR_Spearman_Walk_{i + 1:02d}")

    # Warning: the spear goes flat and far back, he leans away, and the tip flashes at the end.
    for i, (back, lean, shine) in enumerate([(12, -3, 0), (0, -7, 0), (-6, -9, 4)]):
        image = place(body("Walk", 1), ATTACK_W, lean, drop=1 + (i > 0))
        tip = (44 + back, 32)
        spear(image, tip, 0)
        arm(image, (lean - 2, 38), (tip[0] - 66, 32))
        if shine:
            glint(image, tip, shine)
        save(image, ENEMIES, f"SPR_Spearman_Windup_{i + 1:02d}")

    for i in range(2):
        image = place(body("Walk", 1), ATTACK_W, lean=11, drop=2)
        tip = (SPEAR_REACH, 32)
        if i == 0:
            for y, start in ((27, 60), (37, 48), (41, 66)):
                ImageDraw.Draw(image).line((ATTACK_W // 2 + start, H - 1 - y, ATTACK_W // 2 + 104, H - 1 - y), c("f2e8d5"))
        spear(image, tip, 0)
        arm(image, (8, 37), (tip[0] - 86, 32))
        save(image, ENEMIES, f"SPR_Spearman_Thrust_{i + 1:02d}")

    # Open to attack: the tip sinks to the ground, then he slowly gets the spear back up.
    for i, (tip, angle, lean) in enumerate([((104, 20), -9, 9), ((90, 6), -18, 7), ((80, 8), -14, 4), ((58, 34), 8, 1)]):
        image = place(body("Walk", 1), ATTACK_W, lean, drop=3 - i // 2)
        spear(image, tip, angle)
        hand_x = tip[0] - 72
        arm(image, (lean - 2, 36), (hand_x, round(tip[1] - math.sin(math.radians(angle)) * 72)))
        save(image, ENEMIES, f"SPR_Spearman_Recover_{i + 1:02d}")

    for i, lean in enumerate((-11, -6)):
        image = place(body("Walk", 1), STAND_W, lean, drop=1)
        spear(image, (30, 62), 52, 80)
        arm(image, (lean, 38), (-1, 28))
        save(image, ENEMIES, f"SPR_Spearman_Hurt_{i + 1:02d}")

    for i in range(4):
        fallen = soldier_frame("Die", 1 + i).resize((SOLDIER_SIZE, SOLDIER_SIZE), Image.NEAREST)
        save(place(fallen, STAND_W), ENEMIES, f"SPR_Spearman_Down_{i + 1:02d}")

    mark = Image.new("RGBA", (12, 22), CLEAR)
    draw = ImageDraw.Draw(mark)
    draw.rectangle((2, 0, 9, 14), INK)
    draw.rectangle((2, 15, 9, 21), INK)
    draw.rectangle((4, 2, 7, 12), c("ffd84d"))
    draw.rectangle((4, 17, 7, 19), c("ffd84d"))
    save(mark, ENEMIES, "SPR_Enemy_NoticeMark_01")


# ------------------------------------------------------------------------------------------ hero, props, UI

def tipped(clip, degrees, sink=0):
    """A hero frame tipped backwards and set down on the ground. Sink cuts off loose cloth below the body."""
    source = Image.open(HERO / f"SPR_Player_Khmer_{clip}.png").convert("RGBA")
    turned = source.rotate(degrees, Image.NEAREST, expand=True)
    turned = turned.crop(turned.getbbox())
    out = Image.new("RGBA", (64, 64), CLEAR)
    out.paste(turned, ((64 - turned.width) // 2, 64 - turned.height + sink), turned)
    return out


def hero_hurt():
    for i, degrees in enumerate((34, 20)):
        save(tipped("Fall_02", degrees), HERO, f"SPR_Player_Khmer_Hurt_{i + 1:02d}")
    for i, (degrees, sink) in enumerate(((55, 0), (88, 8))):
        save(tipped("Idle_01", degrees, sink), HERO, f"SPR_Player_Khmer_Down_{i + 1:02d}")


def stakes():
    image = Image.new("RGBA", (64, 28), CLEAR)
    draw = ImageDraw.Draw(image)
    for i, (x, height, lean) in enumerate([(5, 20, -3), (14, 25, 1), (23, 21, 4), (32, 26, -2), (41, 20, 2), (50, 25, -3), (58, 19, 3)]):
        base, top = 27, 27 - height
        light, dark = (c("b09a7a"), c("86715d")) if i % 2 else (c("86715d"), c("5a4a45"))
        for y in range(top, base + 1):
            t = (base - y) / height
            half = 0 if t > 0.88 else 1
            mid = round(x + lean * t)
            draw.line((mid - half - 1, y, mid + half + 1, y), INK)
            draw.line((mid - half, y, mid, y), light)
            if half:
                draw.point((mid + 1, y), dark)
        for y in range(top, top + 6):
            t = (base - y) / height
            draw.point((round(x + lean * t), y), c("f2e8d5"))
        draw.line((x - 1, base - 7, x + 1, base - 7), c("44393f"))
    save(image, PROPS, "SPR_Hazard_Stakes_01")


def lamp(is_lit):
    image = Image.new("RGBA", (32, 64), CLEAR)
    draw = ImageDraw.Draw(image)
    stone, shade, line = c("9a8580"), c("6c5b5c"), c("44393f")
    draw.rectangle((7, 58, 24, 63), shade, line)
    draw.rectangle((10, 54, 21, 58), stone, line)
    draw.rectangle((12, 30, 19, 54), stone, line)
    draw.line((18, 31, 18, 53), shade)
    draw.rectangle((11, 40, 20, 43), shade, line)
    draw.polygon([(5, 23), (26, 23), (21, 30), (10, 30)], stone, line)
    draw.line((7, 24, 24, 24), c("b09a7a"))
    if is_lit:
        draw.polygon([(15, 2), (21, 13), (20, 21), (11, 21), (10, 13)], c("f0662a"))
        draw.polygon([(15, 8), (19, 15), (18, 21), (13, 21), (12, 15)], c("ffb347"))
        draw.polygon([(15, 13), (17, 17), (16, 21), (14, 21), (13, 17)], c("fff4b8"))
    else:
        draw.line((15, 20, 15, 22), line)
    save(image, PROPS, f"SPR_Checkpoint_Lamp_{'Lit' if is_lit else 'Unlit'}_01")


def heart(is_full):
    shape = ["................", "..####....####..", ".######..######.", "################", "################", "################",
             "################", ".##############.", "..############..", "...##########...", "....########....", ".....######.....",
             "......####......", ".......##.......", "................", "................"]
    image = Image.new("RGBA", (16, 16), CLEAR)

    def filled(x, y):
        return 0 <= x < 16 and 0 <= y < 16 and shape[y][x] == "#"

    for y in range(16):
        for x in range(16):
            if not filled(x, y):
                continue
            is_edge = not all(filled(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            colour = INK if is_edge else c("d91e2a") if y < 7 else c("a81420")
            if not is_full and not is_edge:
                colour = c("44393f")
            image.putpixel((x, y), colour)
    if is_full:
        for x, y in ((3, 3), (4, 3), (3, 4)):
            image.putpixel((x, y), c("fff9ec"))
    save(image, UI, f"SPR_UI_Heart_{'Full' if is_full else 'Empty'}")


if __name__ == "__main__":
    if not HERO.is_dir():
        sys.exit("Run this from the project root.")
    spearman()
    hero_hurt()
    stakes()
    lamp(False)
    lamp(True)
    heart(True)
    heart(False)
