"""Generate 1024x1024 ZZZ-grade weathered Steel Deck & Paneled Concrete PBR texture sets."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Pier04"


def _tile_noise(rng, size, res):
    grid = rng.random((res, res), dtype=np.float32)
    ys, xs = np.mgrid[0:size, 0:size]
    fx = xs * res / size
    fy = ys * res / size
    ix = np.floor(fx).astype(np.int32)
    iy = np.floor(fy).astype(np.int32)
    dx, dy = fx - ix, fy - iy
    dx = dx * dx * (3.0 - 2.0 * dx)
    dy = dy * dy * (3.0 - 2.0 * dy)
    a = grid[iy % res, ix % res]
    b = grid[iy % res, (ix + 1) % res]
    c = grid[(iy + 1) % res, ix % res]
    d = grid[(iy + 1) % res, (ix + 1) % res]
    return (a * (1 - dx) + b * dx) * (1 - dy) + (c * (1 - dx) + d * dx) * dy


def _normal_from_height(h, strength=3.0):
    gy, gx = np.gradient(h)
    magn = np.sqrt(1.0 + (gx * strength) ** 2 + (gy * strength) ** 2)
    nx = -gx * strength / magn
    ny = gy * strength / magn
    nz = 1.0 / magn
    return np.rint((np.dstack((nx, ny, nz)) + 1.0) * 127.5).astype(np.uint8)


def steel_deck():
    """Brant Street (ZZZ Ref 2) modular bolted diamond-tread steel deck plates."""
    size = 1024
    rng = np.random.default_rng(2026)

    fine = _tile_noise(rng, size, 128)
    mid = _tile_noise(rng, size, 32)
    macro = _tile_noise(rng, size, 8)
    dust_noise = _tile_noise(rng, size, 24)

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    # 2x2 modular steel plate seams at 512px intervals
    dist_x = np.minimum(xx % 512.0, 512.0 - (xx % 512.0))
    dist_y = np.minimum(yy % 512.0, 512.0 - (yy % 512.0))
    seam = np.exp(-(np.minimum(dist_x, dist_y) / 3.5) ** 2)
    chamfer = np.exp(-((np.minimum(dist_x, dist_y) - 6.0) / 3.0) ** 2) * 0.35

    # Alternating diagonal diamond-tread lug pattern (64px cell)
    cell_u = (xx % 64.0) / 64.0 - 0.5
    cell_v = (yy % 64.0) / 64.0 - 0.5
    parity = (((xx // 64.0).astype(np.int32) + (yy // 64.0).astype(np.int32)) % 2) == 0
    ru = np.where(parity, cell_u + cell_v, cell_u - cell_v)
    rv = np.where(parity, -cell_u + cell_v, cell_u + cell_v)
    lug = np.clip(1.0 - (np.abs(ru) / 0.28) ** 4, 0.0, 1.0) * np.clip(1.0 - (np.abs(rv) / 0.09) ** 4, 0.0, 1.0)
    # Mask lugs away from plate perimeter seams & bolt zones
    border_clear = np.clip((np.minimum(dist_x, dist_y) - 22.0) / 10.0, 0.0, 1.0)
    lug *= border_clear

    # Recessed corner hex bolts on each 512x512 plate
    bolt_img = Image.new("L", (size, size), 0)
    db = ImageDraw.Draw(bolt_img)
    for px in (0, 512):
        for py in (0, 512):
            for ox, oy in ((26, 26), (486, 26), (26, 486), (486, 486), (256, 24), (256, 488), (24, 256), (488, 256)):
                bx, by = (px + ox) % size, (py + oy) % size
                db.ellipse((bx - 9, by - 9, bx + 9, by + 9), fill=220)
                db.ellipse((bx - 5, by - 5, bx + 5, by + 5), fill=85)
    bolts = np.array(bolt_img.filter(ImageFilter.GaussianBlur(0.8)), dtype=np.float32) / 255.0

    # Albedo: cool slate-steel with warm dust in recesses & bright scuffed tread peaks
    dust = np.clip((dust_noise - 0.45) * 1.4, 0.0, 1.0) * (1.0 - lug * 0.7) * 0.35 + seam * 0.45
    base_val = 0.56 + (fine - 0.5) * 0.08 + (mid - 0.5) * 0.10 + lug * 0.18 + chamfer * 0.12 - seam * 0.36
    r = np.clip(base_val * 0.94 + dust * 0.14, 0.08, 0.95)
    g = np.clip(base_val * 0.98 + dust * 0.11, 0.09, 0.96)
    b = np.clip(base_val * 1.05 + dust * 0.07, 0.10, 0.98)
    Image.fromarray(np.rint(np.stack([r, g, b], axis=-1) * 255.0).astype(np.uint8)).save(
        OUT / "ZZZ_SteelDeck_Albedo.png", optimize=True
    )

    height = lug * 0.32 + chamfer * 0.15 - seam * 0.75 - bolts * 0.35 + (fine - 0.5) * 0.05
    Image.fromarray(_normal_from_height(height, 3.2)).save(OUT / "ZZZ_SteelDeck_Normal.png", optimize=True)

    ao = np.clip(1.0 - seam * 0.78 - bolts * 0.32 - (1.0 - border_clear) * 0.08, 0.18, 1.0)
    gloss = np.clip(0.54 + lug * 0.36 + (mid - 0.5) * 0.18 - seam * 0.45 - dust * 0.55, 0.08, 0.94)
    mask = np.stack([np.full_like(ao, 255, np.uint8), np.rint(ao * 255).astype(np.uint8),
                     np.full_like(ao, 255, np.uint8), np.rint(gloss * 255).astype(np.uint8)], axis=-1)
    Image.fromarray(mask).save(OUT / "ZZZ_SteelDeck_Mask.png", optimize=True)


def concrete_panel():
    """Hollow Industrial Yard (ZZZ Ref 4) architectural expansion-joint concrete panels."""
    size = 1024
    rng = np.random.default_rng(4408)

    fine = _tile_noise(rng, size, 160)
    mid = _tile_noise(rng, size, 32)
    macro = _tile_noise(rng, size, 6)
    grime = _tile_noise(rng, size, 14)

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    # 512x256 cast architectural wall panels with crisp recessed expansion joints
    dx = np.minimum(xx % 512.0, 512.0 - (xx % 512.0))
    dy = np.minimum(yy % 256.0, 256.0 - (yy % 256.0))
    joint = np.exp(-(np.minimum(dx, dy) / 2.8) ** 2)

    # Formwork tie-rod conical holes inside each 512x256 panel + subtle vertical rain runoff
    tie_img = Image.new("L", (size, size), 0)
    rain_img = Image.new("L", (size, size), 0)
    dt = ImageDraw.Draw(tie_img)
    dr = ImageDraw.Draw(rain_img)
    for px in (0, 512):
        for py in (0, 256, 512, 768):
            for ox in (64, 256, 448):
                for oy in (48, 208):
                    tx, ty = (px + ox) % size, (py + oy) % size
                    dt.ellipse((tx - 5, ty - 5, tx + 5, ty + 5), fill=180)
                    run = int(28 + rng.random() * 52)
                    dr.line([(tx, ty + 4), (tx + int(rng.integers(-2, 3)), min(size - 1, ty + run))], fill=68, width=3)
    ties = np.array(tie_img.filter(ImageFilter.GaussianBlur(0.8)), dtype=np.float32) / 255.0
    rain = np.array(rain_img.filter(ImageFilter.GaussianBlur(2.6)), dtype=np.float32) / 255.0

    # Horizontal seam runoff stain just beneath every y-joint
    seam_run = np.exp(-((yy % 256.0) / 14.0)) * (0.45 + 0.55 * grime) * 0.14

    val = 0.84 + (macro - 0.5) * 0.08 + (mid - 0.5) * 0.09 + (fine - 0.5) * 0.06
    val -= joint * 0.34 + ties * 0.22 + rain * 0.22 + seam_run
    r = np.clip(val * 1.00, 0.15, 0.96)
    g = np.clip(val * 0.99, 0.15, 0.95)
    b = np.clip(val * 0.96, 0.14, 0.93)
    Image.fromarray(np.rint(np.stack([r, g, b], axis=-1) * 255.0).astype(np.uint8)).save(
        OUT / "ZZZ_ConcretePanel_Albedo.png", optimize=True
    )

    height = -joint * 0.85 - ties * 0.45 + (fine - 0.5) * 0.14 + (mid - 0.5) * 0.10
    Image.fromarray(_normal_from_height(height, 2.7)).save(OUT / "ZZZ_ConcretePanel_Normal.png", optimize=True)

    ao = np.clip(1.0 - joint * 0.72 - ties * 0.40 - seam_run * 0.85, 0.22, 1.0)
    gloss = np.clip(0.32 + (mid - 0.5) * 0.16 - joint * 0.25 - rain * 0.25, 0.08, 0.65)
    mask = np.stack([np.full_like(ao, 255, np.uint8), np.rint(ao * 255).astype(np.uint8),
                     np.full_like(ao, 255, np.uint8), np.rint(gloss * 255).astype(np.uint8)], axis=-1)
    Image.fromarray(mask).save(OUT / "ZZZ_ConcretePanel_Mask.png", optimize=True)


if __name__ == "__main__":
    steel_deck()
    concrete_panel()
    print("Generated ZZZ SteelDeck and ConcretePanel PBR sets (1024x1024).")
