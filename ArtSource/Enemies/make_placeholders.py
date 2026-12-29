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
DOWN_ONLY = "--down-only" in sys.argv
HURT_ONLY = "--hurt-only" in sys.argv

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

    for i, frame in enumerate(spearman_hurt_frames(), 1):
        save(frame, ENEMIES, f"SPR_Spearman_Hurt_{i:02d}")

    for i, frame in enumerate(spearman_down_frames(), 1):
        save(frame, ENEMIES, f"SPR_Spearman_Down_{i:02d}")

    mark = Image.new("RGBA", (12, 22), CLEAR)
    draw = ImageDraw.Draw(mark)
    draw.rectangle((2, 0, 9, 14), INK)
    draw.rectangle((2, 15, 9, 21), INK)
    draw.rectangle((4, 2, 7, 12), c("ffd84d"))
    draw.rectangle((4, 17, 7, 19), c("ffd84d"))
    save(mark, ENEMIES, "SPR_Enemy_NoticeMark_01")


def _spearman_painter():
    """Shared articulated pixel-art painter matching SPR_Spearman_Idle_01 proportions and palette."""
    blue, blue_hi, blue_dk = c("2e3f86"), c("3e5568"), c("1f2a3a")
    ink, ink_warm = c("262029"), c("33203a")
    white, cream, ash, ash_dk = c("e6e0d0"), c("d8c49c"), c("9a8580"), c("6c5b5c")
    skin_hi, skin_mid, skin_dk = c("d0683a"), c("8c5a3c"), c("5e2a3c")
    wood_mid, wood_hi = c("86715d"), c("b09a7a")
    red, red_dk = c("d91e2a"), c("8a1f1f")
    floor_y = H - 1

    def blit(dst, layer):
        lp, dp = layer.load(), dst.load()
        for y in range(H):
            for x in range(STAND_W):
                if lp[x, y][3] > 0:
                    dp[x, y] = lp[x, y]

    def capsule(layer, p0, p1, r0, r1, hi, mid, dk):
        x0, y0 = p0
        x1, y1 = p1
        dx, dy = x1 - x0, y1 - y0
        seg_sq = dx * dx + dy * dy
        lx, ly = 0.35, -0.94
        pad = int(math.ceil(max(r0, r1))) + 1
        px = layer.load()
        for y in range(max(0, int(math.floor(min(y0, y1))) - pad), min(H - 1, int(math.ceil(max(y0, y1))) + pad) + 1):
            for x in range(max(0, int(math.floor(min(x0, x1))) - pad), min(STAND_W - 1, int(math.ceil(max(x0, x1))) + pad) + 1):
                t = 0.0 if seg_sq < 1e-6 else max(0.0, min(1.0, ((x - x0) * dx + (y - y0) * dy) / seg_sq))
                cx, cy = x0 + t * dx, y0 + t * dy
                r = r0 + (r1 - r0) * t
                vx, vy = x - cx, y - cy
                if math.hypot(vx, vy) <= r:
                    dot = (vx * lx + vy * ly) / (r + 1e-6)
                    px[x, y] = hi if dot > 0.30 else (dk if dot < -0.25 else mid)

    def basis_shape(layer, origin, u_vec, f_vec, u_min, u_max, f_min, f_max, paint_fn):
        ox, oy = origin
        ux, uy = u_vec
        fx, fy = f_vec
        corners = [(ox + u * ux + f * fx, oy + u * uy + f * fy) for u in (u_min, u_max) for f in (f_min, f_max)]
        px = layer.load()
        for y in range(max(0, int(math.floor(min(p[1] for p in corners))) - 1), min(H - 1, int(math.ceil(max(p[1] for p in corners))) + 1) + 1):
            for x in range(max(0, int(math.floor(min(p[0] for p in corners))) - 1), min(STAND_W - 1, int(math.ceil(max(p[0] for p in corners))) + 1) + 1):
                rx, ry = x - ox, y - oy
                u = rx * ux + ry * uy
                f = rx * fx + ry * fy
                if u_min <= u <= u_max and f_min <= f <= f_max:
                    col = paint_fn(u, f)
                    if col is not None:
                        px[x, y] = col

    def angle_basis(tilt_back_deg):
        rad = math.radians(tilt_back_deg)
        return (-math.sin(rad), -math.cos(rad)), (math.cos(rad), -math.sin(rad))

    def draw_leg(dst, hip, knee, ankle, toe, is_back=False):
        layer = Image.new("RGBA", (STAND_W, H), CLEAR)
        s_hi, s_mid = (skin_mid, skin_dk) if is_back else (skin_hi, skin_mid)
        t_hi, t_mid = (blue, blue_dk) if is_back else (blue_hi, blue)
        cuff_mid = blue_dk if is_back else blue_hi
        capsule(layer, knee, ankle, 2.1, 1.7, s_hi, s_mid, skin_dk)
        capsule(layer, ankle, toe, 1.65, 1.35, s_hi, s_mid, skin_dk)
        capsule(layer, hip, knee, 3.4, 2.6, t_hi, t_mid, blue_dk)
        dx, dy = knee[0] - hip[0], knee[1] - hip[1]
        length = math.hypot(dx, dy) or 1.0
        c0 = (knee[0] - dx / length * 2.2, knee[1] - dy / length * 2.2)
        c1 = (knee[0] + dx / length * 0.5, knee[1] + dy / length * 0.5)
        capsule(layer, c0, c1, 2.55, 2.4, blue_hi, cuff_mid, blue_dk)
        blit(dst, layer)

    def draw_arm(dst, shoulder, elbow, hand, is_back=False):
        layer = Image.new("RGBA", (STAND_W, H), CLEAR)
        sl_hi, sl_mid = (blue, blue_dk) if is_back else (blue_hi, blue)
        sk_hi, sk_mid = (skin_mid, skin_dk) if is_back else (skin_hi, skin_mid)
        capsule(layer, elbow, hand, 1.7, 1.45, sk_hi, sk_mid, skin_dk)
        capsule(layer, hand, hand, 1.8, 1.8, sk_hi, sk_mid, skin_dk)
        capsule(layer, shoulder, elbow, 2.45, 2.05, sl_hi, sl_mid, blue_dk)
        dx, dy = elbow[0] - shoulder[0], elbow[1] - shoulder[1]
        length = math.hypot(dx, dy) or 1.0
        c0 = (elbow[0] - dx / length * 1.4, elbow[1] - dy / length * 1.4)
        capsule(layer, c0, elbow, 2.05, 1.95, blue_hi if not is_back else blue_dk, blue_dk, blue_dk)
        blit(dst, layer)

    def draw_torso(dst, hip, shoulder):
        layer = Image.new("RGBA", (STAND_W, H), CLEAR)
        dx, dy = shoulder[0] - hip[0], shoulder[1] - hip[1]
        length = math.hypot(dx, dy) or 1.0
        u_vec = (dx / length, dy / length)
        f_vec = (-u_vec[1], u_vec[0])

        def paint_tunic(u, f):
            t = u / length
            if t < -0.20 or t > 1.15:
                return None
            f_front = 5.5 + 0.9 * math.sin(max(0.0, min(1.0, t)) * math.pi)
            f_back = -5.1 - 0.6 * math.sin(max(0.0, min(1.0, t)) * math.pi)
            if t > 0.86:
                s = (t - 0.86) / 0.29
                f_front -= 2.3 * s * s
                f_back += 2.0 * s * s
            if t < 0.04:
                s = (0.04 - t) / 0.24
                f_front -= 1.8 * s * s
                f_back += 1.5 * s * s
            if f > f_front or f < f_back:
                return None
            if f < f_back + 1.25:
                return blue_dk
            if -0.15 <= t <= 0.26:
                if abs(f - 0.9) <= 2.4:
                    if f > 1.6:
                        return white if t < 0.08 else cream
                    return (cream if t < 0.14 else ash) if f > -0.2 else ash_dk
                if 0.11 <= t <= 0.26:
                    return cream if f > 0.5 else (ash if f > -2.2 else ash_dk)
            if 0.26 < t < 0.85 and 0.8 <= f <= 2.5:
                if f > 1.7:
                    return ash if int(round(u)) % 2 == 0 else blue_hi
                return ash_dk if int(round(u)) % 3 == 0 else blue_dk
            if 0.84 <= t <= 0.96 and f > -1.8:
                return ash if f > 0.8 else blue_hi
            if f > f_front - 1.4:
                return blue_hi if t > 0.35 else blue
            if (int(round(u * 0.8 + f * 0.8)) % 5 == 0) and f < 1.5:
                return blue_dk
            return blue

        basis_shape(layer, hip, u_vec, f_vec, -4.0, length + 3.0, -7.0, 7.5, paint_tunic)
        blit(dst, layer)

    def draw_head(dst, neck, tilt_back_deg, helmet_extra_tilt=0.0, helmet_shift=(0.0, 0.0)):
        u_vec, f_vec = angle_basis(tilt_back_deg)
        ux, uy = u_vec
        fx, fy = f_vec

        def pt(up, fwd):
            return (neck[0] + up * ux + fwd * fx, neck[1] + up * uy + fwd * fy)

        head_layer = Image.new("RGBA", (STAND_W, H), CLEAR)
        capsule(head_layer, pt(-1.5, -0.2), pt(1.5, 0.2), 2.3, 2.0, skin_mid, skin_dk, blue_dk)

        def paint_head(u, f):
            if (u / 3.7) ** 2 + (f / 3.6) ** 2 > 1.0:
                return None
            if f < -0.9:
                return blue_dk
            if u > 1.6:
                return ink_warm
            if 0.3 <= u <= 1.5 and f > 0.7:
                return skin_dk
            if -2.8 <= u <= 1.2 and abs(f + 0.4) <= 0.7:
                return ash
            if f > 1.3 and u < 0.9:
                return skin_hi
            return skin_dk if (u < -2.0 or f < 0.0) else skin_mid

        basis_shape(head_layer, pt(3.2, 0.5), u_vec, f_vec, -4.0, 4.0, -4.0, 4.0, paint_head)
        blit(dst, head_layer)

        hu_vec, hf_vec = angle_basis(tilt_back_deg + helmet_extra_tilt)
        helm_base = (neck[0] + 5.5 * ux - 0.3 * fx + helmet_shift[0], neck[1] + 5.5 * uy - 0.3 * fy + helmet_shift[1])
        helm_layer = Image.new("RGBA", (STAND_W, H), CLEAR)

        def paint_helmet(u, f):
            if -4.2 <= u < -0.5 and -4.8 <= f <= -1.4:
                return blue if f > -3.6 else blue_dk
            if -1.0 <= u <= 1.0 and -7.4 <= f <= 7.6:
                if u < -0.2:
                    return ink
                if abs(f) > 5.8:
                    return blue_dk
                return blue_hi if f > -2.0 else blue_dk
            if 1.0 < u <= 6.4:
                t = (u - 1.0) / 5.4
                half_w = 5.4 * (1.0 - 0.72 * (t ** 1.15))
                if abs(f) <= half_w:
                    if u <= 2.1:
                        return cream if f > 0.0 else ash
                    if f > half_w - 1.5:
                        return blue_hi
                    return blue_dk if f < -half_w + 1.6 else blue
            if 6.4 < u <= 8.2 and abs(f) <= 0.75:
                return ash if u < 7.5 else cream
            return None

        basis_shape(helm_layer, helm_base, hu_vec, hf_vec, -4.5, 9.0, -8.5, 8.5, paint_helmet)
        blit(dst, helm_layer)

    def draw_shield(dst, center, angle_deg, half_len=10.2, half_thick=3.3):
        layer = Image.new("RGBA", (STAND_W, H), CLEAR)
        rad = math.radians(angle_deg)
        u_vec = (math.cos(rad), math.sin(rad))
        f_vec = (-math.sin(rad), math.cos(rad))

        def paint_shield(u, f):
            if abs(u) > half_len - 1.0 and abs(f) > half_thick - 0.8:
                return None
            if abs(f) > half_thick - 0.85 or abs(u) > half_len - 0.85:
                return WOOD_DARK if f > 0 else wood_mid
            if f < -half_thick + 1.6:
                return wood_mid if abs(u) < half_len - 1.5 else wood_hi
            if abs(u) < 1.1:
                return wood_mid
            return WOOD if f < 0.6 else WOOD_DARK

        basis_shape(layer, center, u_vec, f_vec, -half_len, half_len, -half_thick, half_thick, paint_shield)
        blit(dst, layer)

    def draw_spear_pose(dst, butt, tip):
        bx, by = butt
        tx, ty = tip
        dx, dy = tx - bx, ty - by
        length = math.hypot(dx, dy)
        if length < 2:
            return
        ux, uy = dx / length, dy / length
        px, py = -uy, ux
        if py > 0:
            px, py = -px, -py
        steps = int(math.ceil(length * 1.5))
        for i in range(steps + 1):
            d = length * (i / steps)
            from_tip = length - d
            x, y = bx + ux * d, by + uy * d
            if from_tip < 9.5:
                t = from_tip / 9.5
                ih = int(round(min(t * 3.8, (1.0 - t) * 4.2 + 0.4, 1.5)))
                for o in range(-ih, ih + 1):
                    put(dst, round(x + px * o), round(y + py * o), white if o < 0 else (cream if o == 0 else ash))
            elif from_tip < 12.2:
                put(dst, round(x), round(y), red)
                put(dst, round(x - px), round(y - py), red_dk)
            else:
                put(dst, round(x), round(y), WOOD)
                put(dst, round(x - px), round(y - py), WOOD_DARK)

    def anchor_ground(img):
        px = img.load()
        shade = {
            blue: blue_dk, blue_hi: blue_dk, skin_hi: skin_dk, skin_mid: skin_dk,
            WOOD: WOOD_DARK, wood_hi: WOOD_DARK, wood_mid: WOOD_DARK,
            cream: ash_dk, white: ash, ash: ash_dk,
        }
        for x in range(STAND_W):
            col = px[x, floor_y]
            if col[3] == 255 and col in shade:
                px[x, floor_y] = shade[col]

    return draw_leg, draw_arm, draw_torso, draw_head, draw_shield, draw_spear_pose, anchor_ground, wood_hi, wood_mid


def spearman_hurt_frames():
    """Renders two expressive human recoil/stumble frames (96x64, facing right, hit from right)."""
    draw_leg, draw_arm, draw_torso, draw_head, draw_shield, draw_spear_pose, _, _, _ = _spearman_painter()

    # Hurt 1: sharp pain recoil — snapped back off front foot, shield knocked wide, spear jerked high
    h1 = Image.new("RGBA", (STAND_W, H), CLEAR)
    draw_spear_pose(h1, (12, 57), (78, 6))
    draw_leg(h1, (40, 44), (34, 53), (32, 62), (36, 62), is_back=True)
    draw_arm(h1, (33, 31), (27, 37), (25, 44), is_back=True)
    draw_torso(h1, (42, 44), (35, 29))
    draw_head(h1, (34, 27), 28, helmet_extra_tilt=7)
    draw_leg(h1, (44, 44), (51, 51), (53, 59), (57, 61), is_back=False)
    draw_shield(h1, (58, 39), 66, 10.2, 3.3)
    draw_arm(h1, (39, 30), (46, 35), (53, 39), is_back=False)

    # Hurt 2: catching balance — crouched low in wide stumble stance, hunched grimacing, pulling shield back
    h2 = Image.new("RGBA", (STAND_W, H), CLEAR)
    draw_spear_pose(h2, (10, 55), (83, 19))
    draw_leg(h2, (38, 47), (33, 55), (31, 62), (36, 62), is_back=True)
    draw_arm(h2, (36, 35), (32, 42), (36, 46), is_back=True)
    draw_torso(h2, (40, 47), (39, 32))
    draw_head(h2, (40, 30), -6, helmet_extra_tilt=-4)
    draw_leg(h2, (43, 47), (51, 54), (53, 62), (58, 62), is_back=False)
    draw_shield(h2, (54, 42), 86, 10.2, 3.3)
    draw_arm(h2, (42, 35), (46, 41), (51, 42), is_back=False)

    return [h1, h2]


def spearman_down_frames():
    """Renders four realistic collapse-and-lie-flat frames (96x64, facing right, falling left onto y=63)."""
    draw_leg, draw_arm, draw_torso, draw_head, draw_shield, draw_fallen_spear, anchor_ground, wood_hi, wood_mid = _spearman_painter()

    # Frame 1: fatal impact recoil, knees buckling, shield dropping, spear slipping loose
    f1 = Image.new("RGBA", (STAND_W, H), CLEAR)
    draw_fallen_spear(f1, (12, 57), (83, 10))
    draw_leg(f1, (41, 45), (35, 54), (33, 62), (37, 62), is_back=True)
    draw_arm(f1, (35, 32), (29, 38), (26, 44), is_back=True)
    draw_torso(f1, (43, 45), (37, 30))
    draw_head(f1, (36, 28), 22, helmet_extra_tilt=4)
    draw_leg(f1, (45, 45), (51, 54), (53, 62), (57, 62), is_back=False)
    draw_shield(f1, (56, 43), 78, 10.2, 3.3)
    draw_arm(f1, (40, 32), (46, 39), (52, 43), is_back=False)

    # Frame 2: knees give out, rear knee hits floor, torso collapses back, shield strikes ground
    f2 = Image.new("RGBA", (STAND_W, H), CLEAR)
    draw_fallen_spear(f2, (11, 61), (82, 34))
    draw_leg(f2, (40, 52), (43, 61), (50, 62), (54, 62), is_back=True)
    draw_arm(f2, (29, 43), (23, 50), (20, 58), is_back=True)
    draw_torso(f2, (41, 52), (30, 41))
    draw_head(f2, (28, 39), 48, helmet_extra_tilt=8)
    draw_leg(f2, (43, 52), (51, 53), (58, 62), (62, 61), is_back=False)
    draw_shield(f2, (57, 53), 48, 10.2, 3.3)
    draw_arm(f2, (33, 42), (42, 47), (49, 51), is_back=False)

    # Frame 3: crashing backward onto hips/lower back, legs kicking up slightly, dust on impact
    f3 = Image.new("RGBA", (STAND_W, H), CLEAR)
    draw_fallen_spear(f3, (10, 62), (84, 52))
    draw_arm(f3, (26, 54), (20, 59), (15, 62), is_back=True)
    draw_leg(f3, (43, 58), (52, 59), (61, 62), (65, 61), is_back=True)
    draw_torso(f3, (42, 58), (27, 52))
    draw_head(f3, (24, 51), 70, helmet_extra_tilt=12)
    draw_leg(f3, (44, 57), (52, 50), (60, 57), (64, 55), is_back=False)
    draw_arm(f3, (29, 52), (37, 51), (44, 55), is_back=False)
    draw_shield(f3, (56, 59), 18, 9.8, 3.0)
    for x, y, col in ((36, 62, wood_hi), (34, 61, wood_mid), (64, 62, wood_hi), (66, 61, wood_mid)):
        put(f3, x, y, col)
    anchor_ground(f3)

    # Frame 4: lying completely flat and still on the floor, zero floating
    f4 = Image.new("RGBA", (STAND_W, H), CLEAR)
    draw_fallen_spear(f4, (12, 62), (87, 61))
    draw_arm(f4, (27, 60), (22, 62), (18, 62), is_back=True)
    draw_leg(f4, (45, 60), (55, 61), (65, 62), (69, 62), is_back=True)
    draw_torso(f4, (44, 59), (28, 59))
    draw_head(f4, (25, 59), 86, helmet_extra_tilt=12, helmet_shift=(-0.8, 0.7))
    draw_leg(f4, (45, 59), (54, 54), (62, 62), (66, 62), is_back=False)
    draw_arm(f4, (30, 58), (37, 58), (43, 61), is_back=False)
    draw_shield(f4, (54, 60), 4, 9.4, 2.6)
    anchor_ground(f4)

    return [f1, f2, f3, f4]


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
    if DOWN_ONLY:
        for idx, frame in enumerate(spearman_down_frames(), 1):
            save(frame, ENEMIES, f"SPR_Spearman_Down_{idx:02d}")
    elif HURT_ONLY:
        for idx, frame in enumerate(spearman_hurt_frames(), 1):
            save(frame, ENEMIES, f"SPR_Spearman_Hurt_{idx:02d}")
    else:
        spearman()
        hero_hurt()
        stakes()
        lamp(False)
        lamp(True)
        heart(True)
        heart(False)
