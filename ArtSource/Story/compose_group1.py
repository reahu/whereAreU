"""Composes ArtSource/Story/src_courtyard_sky.png and src_courtyard_wall.png (2560x720)
from the Group 1 raw concept renders, preserving 1:1 unstretched architectural proportions
and aligning exact Level_01 landmarks:
  - Courtyard floor curb:       y = 592 px (world y = 0.00 u)
  - Raised background walkway:  y = 368 px (world y = 3.50 u)
  - Library pavilion doorway:   x = 192 px (world x = -17.0 u)
  - Grand palace gopura gate:   x = 2240 px (world x = +15.0 u)
  - Seamless left/right edges at x = 0 and x = 2559 for Wall_01..05 and Sky_01..05.
"""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent
RAW_SKY_LEFT = ROOT / "raw_courtyard_sky.jpg"
RAW_SKY_RIGHT = ROOT / "raw_courtyard_sky_right.jpg"
RAW_WALL = ROOT / "raw_courtyard_wall.jpg"
OUT_SKY = ROOT / "src_courtyard_sky.png"
OUT_WALL = ROOT / "src_courtyard_wall.png"

TARGET_W, TARGET_H = 2560, 720
FLOOR_Y = 592
WALKWAY_Y = 368
LIBRARY_DOOR_X = 192
GATE_ARCH_X = 2240

UPPER_SKY_RGB = (51, 32, 58)  # #33203a (matches Level01Setup.s_upperSkyColor)
MAGENTA = (255, 0, 255)


def lerp(a, b, t):
    return int(round(a + (b - a) * t))


def lerp_rgb(c0, c1, t):
    return (lerp(c0[0], c1[0], t), lerp(c0[1], c1[1], t), lerp(c0[2], c1[2], t))


def is_magenta(rgb):
    r, g, b = rgb
    return (r > 175 and b > 175 and g < 110) or (min(r, b) - g > 55 and r > 120 and b > 120)


def build_sky():
    import math

    raw_l = Image.open(RAW_SKY_LEFT).convert("RGB")
    raw_r = Image.open(RAW_SKY_RIGHT).convert("RGB")

    # Scale each 1344x756 source slightly wider (1440x810) so we have a generous 160 px overlap
    # at both x = 1280 and x = 0/2559 (1440 + 1440 - 320 = 2560) with a gentle wavy seam curve
    # so clouds NEVER show a vertical seam line.
    rw, rh = 1440, 810
    raw_l = raw_l.resize((rw, rh), Image.Resampling.LANCZOS)
    raw_r = raw_r.resize((rw, rh), Image.Resampling.LANCZOS)

    # Lift the right horizon slightly (+45 px) inside its canvas so its smaller distant prang towers,
    # burning rooftops, sugar palms, and smoke plumes rise visibly above the palace wall merlons too!
    r_lift = 45
    raw_r_shifted = Image.new("RGB", (rw, rh), (38, 32, 41))
    raw_r_shifted.paste(raw_r.crop((0, r_lift, rw, rh)), (0, 0))
    # Fill top r_lift rows smoothly with the top sky colour of raw_r
    top_r = raw_r.crop((0, 0, rw, 1)).resize((rw, r_lift))
    # Blend the top band so raw_r_shifted's top gradient matches raw_l seamlessly
    raw_r_l = raw_r.load()
    raw_rs_l = raw_r_shifted.load()
    for y in range(180):
        # Smoothly align upper sky gradient of raw_r_shifted with raw_r's unshifted vertical level
        t = 1.0 - y / 180.0
        t = t * t * (3.0 - 2.0 * t)
        for x in range(rw):
            raw_rs_l[x, y] = lerp_rgb(raw_rs_l[x, y], raw_r_l[x, y], t)

    overlap = 160
    step = rw - overlap  # 1280
    pano = Image.new("RGB", (TARGET_W, rh))
    pl = raw_l.load()
    pr = raw_r_shifted.load()
    po = pano.load()

    # Cross-fade with a gentle horizontal wave offset by y so there is zero straight vertical edge in clouds.
    for y in range(rh):
        wave = math.sin(y * 0.032) * 18.0 + math.sin(y * 0.075) * 8.0
        for x in range(step):
            if x < overlap:
                u_eff = max(0.0, min(1.0, (x + wave + 0.5) / float(overlap)))
                t = u_eff * u_eff * (3.0 - 2.0 * u_eff)
                po[x, y] = lerp_rgb(pr[step + x, y], pl[x, y], t)
            else:
                po[x, y] = pl[x, y]

        for u in range(step):
            x = step + u
            if u < overlap:
                u_eff = max(0.0, min(1.0, (u - wave + 0.5) / float(overlap)))
                t = u_eff * u_eff * (3.0 - 2.0 * u_eff)
                po[x, y] = lerp_rgb(pl[step + u, y], pr[u, y], t)
            else:
                po[x, y] = pr[u, y]

    # Lift upward by 325 px (of 810) so the 5 Angkor towers on the left and the burning rooftops,
    # sugar palms, smaller prangs, and smoke plumes on the right rise cleanly above y = 316..368.
    lift = 325
    out = Image.new("RGB", (TARGET_W, TARGET_H), UPPER_SKY_RGB)
    cropped = pano.crop((0, lift, TARGET_W, rh))  # height = 810 - 325 = 485
    out.paste(cropped, (0, 0))

    fill_bottom = ImageDraw.Draw(out)
    fill_bottom.rectangle((0, rh - lift, TARGET_W, TARGET_H), fill=(38, 32, 41))

    # Smoothly transition top 96 px into UPPER_SKY_RGB (#33203a) so UpperSkyFill has ZERO seam!
    top_fade_h = 96
    opx = out.load()
    for y in range(top_fade_h):
        u = 1.0 - y / float(top_fade_h)
        t = u * u * (3.0 - 2.0 * u)
        for x in range(TARGET_W):
            opx[x, y] = lerp_rgb(opx[x, y], UPPER_SKY_RGB, t)

    out.save(OUT_SKY)
    print(f"Wrote {OUT_SKY} ({out.size})")


def build_wall():
    raw = Image.open(RAW_WALL).convert("RGB")
    rw, rh = raw.size  # 1344 x 756

    # Uniform 1:1 aspect-preserving scale aligning:
    #   source walkway deck (y=416) -> target y=368 (world y=3.50 u)
    #   source floor curb  (y=684) -> target y=592 (world y=0.00 u)
    src_walkway_y = 416.0
    src_floor_y = 684.0
    scale = (FLOOR_Y - WALKWAY_Y) / (src_floor_y - src_walkway_y)  # 224 / 268 = 0.83582
    sw = int(round(rw * scale))  # 1123
    sh = int(round(rh * scale))  # 632
    dy = int(round(WALKWAY_Y - src_walkway_y * scale))  # +20 px

    # Cleanly remove JPEG compression noise in the magenta sky before resizing so edge bleed is zero.
    raw_clean = raw.copy()
    px = raw_clean.load()
    for y in range(rh):
        for x in range(rw):
            if is_magenta(px[x, y]):
                px[x, y] = MAGENTA

    # Resize using LANCZOS on an RGBA image where magenta became alpha=0 so resizing NEVER blends pink into stone!
    rgba = Image.new("RGBA", (rw, rh))
    rgba_px = rgba.load()
    for y in range(rh):
        for x in range(rw):
            c = px[x, y]
            if c == MAGENTA:
                rgba_px[x, y] = (0, 0, 0, 0)
            else:
                rgba_px[x, y] = (c[0], c[1], c[2], 255)

    scaled = rgba.resize((sw, sh), Image.Resampling.LANCZOS)

    # Check exact scaled x positions of landmarks:
    #   Left library door center:   235 * scale = 196 -> shift -4 px -> 192
    #   Left pavilion bounds:       ~52..342 (scaled)
    #   Clean middle repeating wall: source x = 442..870 -> scaled x = 369..727 (width 358, ~19 merlons, ~5 bays!)
    #   Right gopura arch center:   1109 * scale = 927
    #   Right gopura bounds:        source x = 942..1285 -> scaled x = 787..1074
    door_scaled_x = int(round(235 * scale))   # 196
    gate_scaled_x = int(round(1109 * scale))  # 927

    # Pick exact repeating middle-wall tile span between matching merlon troughs & window pillars:
    # Measured merlon pitch in source = 22.55 px -> 18.85 px scaled.
    # Measured windows in source: centers 462, 551, 632, 718, 803, 892 (~86 px = ~72 px scaled).
    # Source x = 496 (between win1 462 & win2 551) to x = 848 (between win5 803 & win6 892) = 352 px (~4 bays, ~15.6 merlons).
    # Better: find the two merlon troughs nearest 496 and 848 in the scaled RGBA image!
    def find_trough(img, approx_x, y_check):
        # Find column with transparent (alpha < 128) right between two merlons at y = y_check
        for delta in range(0, 18):
            for cand in (approx_x + delta, approx_x - delta):
                if 0 <= cand < img.width and img.getpixel((cand, y_check))[3] < 128:
                    return cand
        return approx_x

    merlon_y = int(round(368 * scale))
    tile_x0 = find_trough(scaled, int(round(496 * scale)), merlon_y)
    tile_x1 = find_trough(scaled, int(round(848 * scale)), merlon_y)
    tile_w = tile_x1 - tile_x0
    mid_tile = scaled.crop((tile_x0, 0, tile_x1, sh))
    print(f"Wall scale={scale:.5f} sw={sw} sh={sh} dy={dy} | mid_tile=[{tile_x0}..{tile_x1}] w={tile_w}")

    # Compose 2560 x 720 RGBA canvas:
    canvas = Image.new("RGBA", (TARGET_W, TARGET_H), (0, 0, 0, 0))

    # 1. Tile the repeating middle wall cleanly across the ENTIRE 2560 px width, phase-aligned
    #    so a solid stone pillar sits cleanly flush next to the Library Pavilion's right edge (x = 342).
    phase = 342 - (342 // tile_w) * tile_w  # aligns a clean pillar seam right at x = 342
    x = phase - tile_w
    while x < TARGET_W:
        canvas.paste(mid_tile, (x, dy))
        x += tile_w

    # Smooth any tiny brightness step at tile boundaries (every tile_w px) inside solid wall rows (below merlons)
    wall_top_y = dy + int(round(386 * scale))
    c_px = canvas.load()
    blend_half = 8
    seam_x = phase
    while seam_x < TARGET_W:
        if seam_x > blend_half:
            for y in range(wall_top_y, min(TARGET_H, dy + sh)):
                left_c = c_px[seam_x - blend_half, y]
                right_c = c_px[min(TARGET_W - 1, seam_x + blend_half), y]
                if left_c[3] < 128 or right_c[3] < 128:
                    continue
                for dx in range(-blend_half + 1, blend_half):
                    tx = seam_x + dx
                    if 0 <= tx < TARGET_W:
                        t = (dx + blend_half) / float(2 * blend_half)
                        orig = c_px[tx, y]
                        target = lerp_rgb(left_c[:3], right_c[:3], t)
                        w_blend = 1.0 - abs(dx) / float(blend_half)
                        blended = lerp_rgb(orig[:3], target, w_blend * 0.45)
                        c_px[tx, y] = (blended[0], blended[1], blended[2], orig[3])
        seam_x += tile_w

    # 2. Paste Left Library Pavilion so doorway center lands at EXACTLY LIBRARY_DOOR_X = 192!
    #    Left pavilion region in scaled image: x = 44..344 (just outside pavilion eaves on both sides)
    pav_x0 = int(round(52 * scale))
    pav_x1 = int(round(414 * scale))
    pav_dest_x = LIBRARY_DOOR_X - (door_scaled_x - pav_x0)
    pav_crop = scaled.crop((pav_x0, 0, pav_x1, sh))
    # Clear sky above pavilion region on canvas before pasting so background merlons don't peek through roof edges
    for y in range(0, dy + sh):
        for cx in range(max(0, pav_dest_x), min(TARGET_W, pav_dest_x + pav_crop.width)):
            c_px[cx, y] = (0, 0, 0, 0)
    canvas.paste(pav_crop, (pav_dest_x, dy))
    print(f"Library pavilion placed at x=[{pav_dest_x}..{pav_dest_x + pav_crop.width}] (door center={LIBRARY_DOOR_X})")

    # 3. Paste Right Grand Gopura Gate so glowing archway center lands at EXACTLY GATE_ARCH_X = 2240!
    gate_x0 = int(round(940 * scale))
    gate_x1 = int(round(1284 * scale))
    gate_dest_x = GATE_ARCH_X - (gate_scaled_x - gate_x0)
    gate_crop = scaled.crop((gate_x0, 0, gate_x1, sh))
    for y in range(0, dy + sh):
        for cx in range(max(0, gate_dest_x), min(TARGET_W, gate_dest_x + gate_crop.width)):
            c_px[cx, y] = (0, 0, 0, 0)
    canvas.paste(gate_crop, (gate_dest_x, dy))
    print(f"Gopura gate placed at x=[{gate_dest_x}..{gate_dest_x + gate_crop.width}] (arch center={GATE_ARCH_X})")

    # 4. Extend dark slate courtyard paving below dy + sh (652) cleanly down to TARGET_H (720)
    #    by tiling the slate brick rows from y = 608..650 (42 px band) downward.
    src_band_top = FLOOR_Y + 16  # 608
    src_band_bot = dy + sh - 2   # 650
    band_h = src_band_bot - src_band_top
    paving_band = canvas.crop((0, src_band_top, TARGET_W, src_band_bot))
    py = src_band_bot
    row_idx = 0
    while py < TARGET_H:
        # Offset alternating courses horizontally by 48 px so stone joints stagger naturally!
        shift = (row_idx % 2) * 48
        shifted = Image.new("RGBA", (TARGET_W, band_h))
        shifted.paste(paving_band.crop((shift, 0, TARGET_W, band_h)), (0, 0))
        shifted.paste(paving_band.crop((0, 0, shift, band_h)), (TARGET_W - shift, 0))
        canvas.paste(shifted, (0, py))
        py += band_h
        row_idx += 1

    # 5. Ensure horizontal wrap at x=0 and x=2559 is seamless by blending outer 10 px of solid wall/floor.
    c_px = canvas.load()
    wrap_w = 10
    for dx in range(wrap_w):
        strength = (1.0 - dx / float(wrap_w)) * 0.5
        for y in range(wall_top_y, TARGET_H):
            cl = c_px[dx, y]
            cr = c_px[TARGET_W - 1 - dx, y]
            if cl[3] > 128 and cr[3] > 128:
                avg = lerp_rgb(cl[:3], cr[:3], 0.5)
                nl = lerp_rgb(cl[:3], avg, strength * 2.0)
                nr = lerp_rgb(cr[:3], avg, strength * 2.0)
                c_px[dx, y] = (nl[0], nl[1], nl[2], 255)
                c_px[TARGET_W - 1 - dx, y] = (nr[0], nr[1], nr[2], 255)

    # 6. Flatten transparent sky pixels to exact #FF00FF chroma key so PixelArtConverter handles it cleanly.
    out_rgb = Image.new("RGB", (TARGET_W, TARGET_H), MAGENTA)
    out_px = out_rgb.load()
    for y in range(TARGET_H):
        for x in range(TARGET_W):
            r, g, b, a = c_px[x, y]
            if a >= 128:
                out_px[x, y] = (r, g, b)

    out_rgb.save(OUT_WALL)
    print(f"Wrote {OUT_WALL} ({out_rgb.size})")


if __name__ == "__main__":
    build_sky()
    build_wall()
