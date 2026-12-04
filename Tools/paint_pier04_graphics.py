"""Paint the original Pier 04 industrial sign plates and high-res ZZZ enamel finish swatches."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import numpy as np

OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Pier04"
FONT = Path("/System/Library/Fonts/Supplemental")
INK, PAPER, TEAL, RED, GOLD = "#19394A", "#F4DEAC", "#267368", "#B53B29", "#EAAF3E"


def font(size, condensed=False):
    file = FONT / ("DIN Condensed Bold.ttf" if condensed else "Arial Bold.ttf")
    return ImageFont.truetype(str(file if file.exists() else "DejaVuSans-Bold.ttf"), size)


def label(draw, at, caption, size, fill=INK, condensed=False):
    draw.text(at, caption, font=font(size, condensed), anchor="lm", fill=fill)


def illustration(name, size, bg, paint):
    img = Image.new("RGB", size, bg)
    paint(ImageDraw.Draw(img), *size)
    img.save(OUT / f"{name}.png", optimize=True)


def directory(d, w, h):
    d.rectangle((8, 8, w - 9, h - 9), outline=INK, width=7)
    d.rectangle((20, 20, 270, h - 21), fill=INK)
    label(d, (43, h // 2 + 8), "04", 174, PAPER, True)
    d.line((302, h - 45, w - 29, h - 45), fill=TEAL, width=8)
    label(d, (305, 78), "KESTREL PORT AUTHORITY", 31, TEAL)
    label(d, (304, 154), "CUSTOMS  /  SOUTH QUAY", 84, INK, True)
    label(d, (308, h - 29), "FREIGHT CLEARANCE   •   PIER ROAD", 22, INK)
    d.polygon([(w - 102, 86), (w - 60, 86), (w - 32, 121), (w - 60, 154), (w - 102, 154), (w - 74, 121)], fill=RED)


def factory(d, w, h):
    d.rectangle((5, 8, w - 7, h - 9), outline=PAPER, width=5)
    d.rectangle((34, 15, 245, h - 16), fill=GOLD)
    label(d, (48, h // 2 + 4), "P04", 77, INK, True)
    label(d, (291, h // 2 - 3), "LANTERN HOUSE", 78, PAPER, True)
    d.line((925, 25, 925, h - 24), fill=GOLD, width=4)
    label(d, (959, h // 2 - 3), "FERRY OFFICE    /    CREW CANTEEN", 55, PAPER, True)
    for x in [1808, 1880, 1952]:
        d.polygon([(x, 30), (x + 35, 30), (x + 6, h - 30), (x - 30, h - 30)], fill=GOLD)


def lunch_plate(d, w, h):
    d.rounded_rectangle((12, 12, w - 13, h - 13), 36, fill=PAPER, outline=INK, width=8)
    d.rounded_rectangle((30, 30, w - 31, 376), 22, fill=RED)
    d.ellipse((80, 43, 359, 324), fill=GOLD)
    d.polygon(
        [
            (93, 231), (192, 231), (192, 142), (241, 89), (339, 89), (339, 102),
            (249, 108), (218, 147), (218, 233), (350, 233), (309, 287), (145, 287),
        ],
        fill=INK,
    )
    d.arc((75, 155, 367, 332), 0, 180, fill=PAPER, width=12)
    d.line((284, 106, 284, 188), fill=INK, width=4)
    d.arc((274, 175, 294, 196), 0, 165, fill=INK, width=5)
    for x in (135, 159):
        d.arc((x, 159, x + 18, 197), 62, 227, fill=PAPER, width=7)
    label(d, (48, 345), "K E S T R E L    /    0 4", 20, PAPER)
    label(d, (43, 427), "LANTERN", 100, INK, True)
    label(d, (45, 511), "MESS HALL", 91, INK, True)
    d.rectangle((30, 565, w - 30, 611), fill=TEAL)
    label(d, (52, 589), "CREW LUNCH   /   11—16", 28, PAPER, True)


def freight(d, w, h):
    d.rectangle((12, 12, w - 13, h - 13), outline=INK, width=6)
    d.rectangle((22, 24, w - 25, 73), fill=INK)
    label(d, (40, 52), "K E S T R E L   C A R G O", 35, PAPER, True)
    label(d, (43, 131), "KSX  04026", 105, INK, True)
    d.rectangle((31, 186, w - 33, 247), fill=TEAL)
    label(d, (48, 215), "SOUTH QUAY  •  ISO 22G1", 33, PAPER)
    for i in range(29):
        if (i * 13) % 17 < 9:
            x = 38 + i * 15
            d.line((x, h - 60, x, h - 31), fill=INK, width=4 + (i % 3))


def fleet(d, w, h):
    d.polygon([(0, 0), (w, 0), (w - 80, h), (0, h)], fill=PAPER)
    d.polygon([(w - 64, 0), (w, 0), (w - 68, h), (w - 128, h)], fill=RED)
    d.polygon([(33, 73), (79, 27), (127, 73), (79, 119)], fill=TEAL)
    d.polygon([(52, 73), (79, 49), (106, 73), (79, 94)], fill=PAPER)
    label(d, (150, 59), "PORT AUTHORITY", 61, INK, True)
    label(d, (153, 119), "TERN 04   /   QUAY SERVICE", 27, TEAL)


def hazard(d, w, h):
    d.rectangle((0, 0, w, h), fill=GOLD)
    for x in range(-70, w + 56, 91):
        d.polygon([(x, 0), (x + 33, 0), (x + 94, h), (x + 61, h)], fill=INK)
    d.rectangle((w // 2 - 96, 10, w // 2 + 96, h - 11), fill=GOLD, outline=INK, width=3)
    label(d, (w // 2 - 68, h // 2 + 2), "KEEP CLEAR", 33, INK, True)


def intake(d, w, h):
    d.rectangle((7, 7, w - 8, h - 8), outline=INK, width=5)
    d.rectangle((12, 11, 139, h - 12), fill=TEAL)
    label(d, (32, h // 2 + 5), "A1", 89, PAPER, True)
    label(d, (171, 67), "LOADING / INTAKE", 65, INK, True)
    label(d, (174, 126), "AUTHORIZED FREIGHT    3.8m CLEAR", 23, TEAL)
    d.polygon([(626, 63), (655, 63), (682, 86), (655, 110), (626, 110), (653, 86)], fill=RED)


def soda(d, w, h):
    d.rounded_rectangle((6, 6, w - 7, h - 7), radius=25, fill=TEAL, outline=PAPER, width=5)
    d.ellipse((28, 18, 122, 112), fill=GOLD)
    d.arc((37, 27, 114, 104), 15, 292, fill=INK, width=7)
    label(d, (146, h // 2), "DAY SHIFT  /  SODA", 72, PAPER, True)


def wayfinding(d, w, h, title, code, sub):
    d.rounded_rectangle((5, 5, w - 6, h - 6), radius=12, fill=PAPER, outline=INK, width=5)
    d.rectangle((13, 13, 141, h - 14), fill=TEAL)
    label(d, (24, 95), code, 85, PAPER, True)
    label(d, (164, 62), title, 58, INK, True)
    d.line((163, 110, w - 22, 110), fill=TEAL, width=4)
    label(d, (164, 137), sub, 25, INK, True)


def _tile_noise(rng, size, res):
    grid = rng.random((res, res), dtype=np.float32)
    ys, xs = np.mgrid[0:size, 0:size]
    fx = xs * res / size
    fy = ys * res / size
    ix = np.floor(fx).astype(np.int32)
    iy = np.floor(fy).astype(np.int32)
    dx, dy = fx - ix, fy - iy
    # Smoothstep interpolation for seamless tiling
    dx = dx * dx * (3.0 - 2.0 * dx)
    dy = dy * dy * (3.0 - 2.0 * dy)
    a = grid[iy % res, ix % res]
    b = grid[iy % res, (ix + 1) % res]
    c = grid[(iy + 1) % res, ix % res]
    d = grid[(iy + 1) % res, (ix + 1) % res]
    return (a * (1 - dx) + b * dx) * (1 - dy) + (c * (1 - dx) + d * dx) * dy


def enamel():
    # High-res 1024x1024 seamless painted industrial steel / enamel with panel seams,
    # subtle rivet rows, rain-wash weathering streaks, scuffs, and rolled-steel grain.
    size = 1024
    rng = np.random.default_rng(4026)

    # Multi-scale tileable base grain & tonal variation
    grain_fine = _tile_noise(rng, size, 128)
    grain_mid = _tile_noise(rng, size, 32)
    grain_macro = _tile_noise(rng, size, 8)
    steel_grain = 0.45 * grain_fine + 0.35 * grain_mid + 0.20 * grain_macro

    # Panel seams + fastener rivets + subtle runoff streaks
    seam_img = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(seam_img)

    # Main vertical & horizontal panel joints (tile cleanly on 256/512 intervals)
    for px in (0, 512):
        d.line([(px, 0), (px, size - 1)], fill=135, width=4)
        # Bevel highlight edge next to seam
        d.line([(px + 3, 0), (px + 3, size - 1)], fill=20, width=2)
    for py in (0, 256, 512, 768):
        d.line([(0, py), (size - 1, py)], fill=120, width=4)
        d.line([(0, py + 3), (size - 1, py + 3)], fill=18, width=2)

    # Fastener rivet heads & vertical rain-wash grime runs beneath each fastener
    streak_img = Image.new("L", (size, size), 0)
    ds = ImageDraw.Draw(streak_img)
    for py in (18, 238, 274, 494, 530, 750, 786, 1006):
        for px in range(32, size, 96):
            d.ellipse((px - 3, py - 3, px + 3, py + 3), fill=90)
            run_len = int(28 + rng.random() * 64)
            ds.line([(px, py + 2), (px + int(rng.integers(-2, 3)), min(size - 1, py + run_len))], fill=45, width=3)

    # Diagonal & curved industrial scuffs / paint chips
    for _ in range(28):
        x0 = int(rng.integers(24, size - 96))
        y0 = int(rng.integers(24, size - 96))
        dx = int(rng.integers(25, 110))
        dy = int(rng.integers(-22, 22))
        d.line([(x0, y0), (x0 + dx, y0 + dy)], fill=int(rng.integers(38, 85)), width=int(rng.integers(1, 3)))
        if rng.random() > 0.45:
            d.polygon([(x0 - 2, y0 - 2), (x0 + 4, y0 - 1), (x0 + 2, y0 + 5), (x0 - 3, y0 + 4)], fill=105)

    seam_wear = np.array(seam_img.filter(ImageFilter.GaussianBlur(0.85)), dtype=np.float32) / 255.0
    streak_grime = np.array(streak_img.filter(ImageFilter.GaussianBlur(2.2)), dtype=np.float32) / 255.0

    # Albedo: neutral weathered enamel with dark primer wear on seams & warm rust/grime runoff streaks
    val = 242.0 - (steel_grain - 0.5) * 18.0 - seam_wear * 96.0 - streak_grime * 54.0
    rust = np.clip(streak_grime * 1.4, 0.0, 1.0)
    r = np.clip(val + rust * 14.0, 32, 255).astype(np.uint8)
    g = np.clip(val - rust * 4.0, 30, 255).astype(np.uint8)
    b = np.clip(val + 3 - rust * 16.0, 28, 255).astype(np.uint8)
    Image.fromarray(np.stack([r, g, b], axis=-1)).save(OUT / "Industrial enamel.png", optimize=True)

    # Tangent-space normal map combining panel seams + fine rolled steel texture
    height_field = -seam_wear * 1.35 + (grain_fine - 0.5) * 0.12 + (grain_mid - 0.5) * 0.16
    grad_y, grad_x = np.gradient(height_field)
    strength = 3.1
    magn = np.sqrt(1.0 + (grad_x * strength) ** 2 + (grad_y * strength) ** 2)
    nx = -grad_x * strength / magn
    ny = grad_y * strength / magn
    nz = 1.0 / magn
    norm_rgb = np.rint((np.dstack((nx, ny, nz)) + 1.0) * 127.5).astype(np.uint8)
    Image.fromarray(norm_rgb).save(OUT / "Industrial enamel normal.png", optimize=True)

    # Packed surface mask: G = Crevice AO, A = Smoothness offset (sharp satin-vs-weathered contrast)
    ao = np.clip(255.0 - seam_wear * 185.0 - streak_grime * 90.0, 42, 255).astype(np.uint8)
    gloss = np.clip(174.0 + (grain_mid - 0.5) * 34.0 - seam_wear * 135.0 - streak_grime * 110.0, 18, 228).astype(np.uint8)
    Image.fromarray(np.stack([np.full_like(ao, 255), ao, np.full_like(ao, 255), gloss], axis=-1)).save(
        OUT / "Industrial enamel mask.png", optimize=True
    )


def contact_masks():
    y, x = np.mgrid[-1:1:128j, -1:1:128j]
    radius = np.hypot(x, y)
    angle = np.arctan2(y, x)
    rim = 0.54 + 0.18 * np.cos(angle * 5 + 0.6) + 0.07 * np.cos(angle * 3 - 1.1)
    coverage = np.clip((rim - radius) * 13, 0, 1)
    core = np.clip(1 - radius * 2.1, 0, 1)
    rgba = np.stack((np.ones_like(x), 0.59 + 0.41 * core, 0.25 + 0.75 * core, coverage), axis=2)
    Image.fromarray(np.rint(rgba * 255).astype("uint8")).save(OUT / "Emitter petal.png")
    sole = np.clip(1 - (x / 0.59) ** 2 - (y / 0.96) ** 2, 0, 1) ** 2
    Image.fromarray((np.dstack((np.ones_like(x), np.ones_like(x), np.ones_like(x), sole)) * 255).astype("uint8")).save(
        OUT / "Boot contact.png"
    )


if __name__ == "__main__":
    contact_masks()
    illustration("Lantern lunch plate", (448, 640), INK, lunch_plate)
    illustration("Pier directory", (1440, 256), PAPER, directory)
    illustration("Lantern House enamel", (2048, 128), TEAL, factory)
    illustration("Kestrel freight plate", (560, 320), PAPER, freight)
    illustration("Tern fleet identity", (768, 152), TEAL, fleet)
    illustration("Loading hazard ribbon", (768, 90), GOLD, hazard)
    illustration("Intake enamel", (710, 162), PAPER, intake)
    illustration("Day Shift Soda label", (712, 130), INK, soda)
    illustration(
        "Tide Market authority",
        (768, 176),
        PAPER,
        lambda d, w, h: wayfinding(d, w, h, "TIDE MARKET", "M2", "QUAY SERVICES  /  LOCAL TRANSIT"),
    )
    illustration(
        "North transfer authority",
        (768, 176),
        PAPER,
        lambda d, w, h: wayfinding(d, w, h, "NORTH TRANSFER", "N7", "FERRY WORKS  /  CONTROL POINT"),
    )
    illustration(
        "Customs services authority",
        (768, 176),
        PAPER,
        lambda d, w, h: wayfinding(d, w, h, "CUSTOMS SERVICES", "C4", "INSPECTION HALL  /  STAFF ACCESS"),
    )
    enamel()
    print("Regenerated Pier04 signage and 1024x1024 Industrial enamel maps")
