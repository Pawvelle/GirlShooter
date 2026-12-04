"""Bake the pier's ZZZ-grade cloud transport panorama and freight apron wear masks (NumPy/Pillow)."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Pier04"


def _fbm_2d(rng, h, w, octaves):
    """Seamless horizontal periodic FBM in (elevation, azimuth) space."""
    ys = np.arange(h, dtype=np.float32)[:, None] / h
    xs = np.arange(w, dtype=np.float32)[None, :] / w
    acc = np.zeros((h, w), dtype=np.float32)
    amp_sum = 0.0
    amp = 1.0
    for fx, fy in octaves:
        grid = rng.random((fy + 2, fx), dtype=np.float32)
        gx = xs * fx
        gy = ys * fy
        ix = np.floor(gx).astype(np.int32)
        iy = np.floor(gy).astype(np.int32)
        dx, dy = gx - ix, gy - iy
        dx = dx * dx * (3.0 - 2.0 * dx)
        dy = dy * dy * (3.0 - 2.0 * dy)
        a = grid[iy, ix % fx]
        b = grid[iy, (ix + 1) % fx]
        c = grid[iy + 1, ix % fx]
        d = grid[iy + 1, (ix + 1) % fx]
        n = (a * (1 - dx) + b * dx) * (1 - dy) + (c * (1 - dx) + d * dx) * dy
        acc += amp * n
        amp_sum += amp
        amp *= 0.52
    return acc / amp_sum


def clouds():
    rng = np.random.default_rng(7704)
    width, height = 2048, 512

    # Elevation in radians: bottom row = 0 deg, top row = 90 deg
    el = (1.0 - (np.arange(height, dtype=np.float32) + 0.5) / height) * (np.pi * 0.5)
    az = (np.arange(width, dtype=np.float32) + 0.5) / width * 2.0 * np.pi - np.pi
    el2d = el[:, None]
    az2d = az[None, :]

    # Sculpted cauliflower FBM + subtle domain warp for painterly ZZZ cumulus puffs
    warp_x = (_fbm_2d(rng, height, width, [(10, 4), (20, 8)]) - 0.5) * 0.08
    warp_y = (_fbm_2d(rng, height, width, [(10, 4), (20, 8)]) - 0.5) * 0.06
    detail = _fbm_2d(rng, height, width, [(16, 6), (32, 12), (64, 24), (128, 48)])
    fine_puffs = _fbm_2d(rng, height, width, [(48, 18), (96, 36), (192, 64)])

    # Compose authentic ZZZ bulbous cauliflower cumulus towers from overlapping billow lobes
    puffs = np.zeros((height, width), dtype=np.float32)

    def puff_lobe(az_deg, el_deg, rx_deg, ry_deg, weight=1.0):
        da = ((az2d - np.deg2rad(az_deg) + np.pi) % (2.0 * np.pi)) - np.pi
        de = el2d - np.deg2rad(el_deg)
        d = np.sqrt((da / np.deg2rad(rx_deg)) ** 2 + (de / np.deg2rad(ry_deg)) ** 2)
        d += (detail - 0.50) * 0.92 + (fine_puffs - 0.50) * 0.44 + warp_x * 1.6
        return np.clip((1.08 - d) * 2.9, 0.0, 1.0) * weight

    def cumulus_cluster(center_az_deg, scale=1.0, seed=1):
        lrng = np.random.default_rng(seed)
        c = np.zeros((height, width), dtype=np.float32)
        # Sculpted coastal ZZZ cloud banks reaching higher (12..46 deg) so visible over buildings & waterfront
        for i in range(16):
            u = (i / 15.0 - 0.5) * 2.0
            daz = (u * 24.0 + lrng.uniform(-3.6, 3.6)) * scale
            arch = max(0.30, 1.0 - (u * 0.88) ** 2)
            cel = 12.0 + lrng.uniform(5.0, 26.0) * arch * scale
            rx = lrng.uniform(7.0, 14.5) * scale
            ry = lrng.uniform(5.5, 11.5) * scale
            w = lrng.uniform(0.84, 1.02)
            c = np.maximum(c, puff_lobe(center_az_deg + daz, cel, rx, ry, w))
        floor_el = np.deg2rad(6.2 + 2.4 * (detail - 0.5))
        c *= np.clip((el2d - floor_el) / np.deg2rad(2.5), 0.0, 1.0)
        return c

    density = np.zeros((height, width), dtype=np.float32)
    # Hero Port Elpis towering cumulus cluster right across north harbor sky + waterfront northwest vista
    density = np.maximum(density, cumulus_cluster(12.0, 1.18, 101))
    density = np.maximum(density, cumulus_cluster(-42.0, 1.05, 202))
    density = np.maximum(density, cumulus_cluster(58.0, 0.85, 303))
    # East / West / South coastal clusters
    density = np.maximum(density, cumulus_cluster(114.0, 1.00, 404))
    density = np.maximum(density, cumulus_cluster(-104.0, 0.96, 505))
    density = np.maximum(density, cumulus_cluster(-158.0, 0.92, 606))
    density = np.maximum(density, cumulus_cluster(164.0, 0.82, 707))

    # Crisp wispy mid-to-high-altitude ZZZ stratus ribbons
    cirrus_noise = _fbm_2d(rng, height, width, [(24, 12), (48, 24), (96, 48)])
    cirrus = np.clip((cirrus_noise - 0.56) * 3.6, 0.0, 1.0) * np.clip(
        np.exp(-((el2d - np.deg2rad(33.0)) / np.deg2rad(12.0)) ** 2), 0.0, 1.0
    ) * 0.34

    # Sculpted internal puff billow & opacity
    cloud_thickness = np.clip(density * (0.66 + 0.52 * fine_puffs + 0.34 * detail), 0.0, 1.0)
    alpha = np.clip(cloud_thickness * 1.15 + cirrus * (1.0 - cloud_thickness), 0.0, 1.0)
    alpha *= np.clip((el2d - np.deg2rad(2.5)) / np.deg2rad(4.0), 0.0, 1.0)

    # March toward afternoon sun (up & right in panorama) for strong volumetric self-shadowing
    sx = int(round(width * (38.0 / 360.0) * 0.06))
    sy = -2
    shadow_acc = np.zeros_like(cloud_thickness)
    for step in range(1, 18):
        shifted = np.roll(cloud_thickness, shift=sx * step, axis=1)
        row_shift = max(0, min(height - 1, -sy * step))
        if row_shift > 0:
            shifted_up = np.zeros_like(shifted)
            shifted_up[:-row_shift, :] = shifted[row_shift:, :]
        else:
            shifted_up = shifted
        shadow_acc += shifted_up * (0.105 * (1.0 - step / 20.0))

    # High-contrast sunlit tops & cauliflower crests vs cool periwinkle undersides
    puff_crest = np.clip(0.32 + 0.78 * fine_puffs + 0.35 * np.clip((el2d - np.deg2rad(6.0)) / np.deg2rad(26.0), 0.0, 1.0), 0.0, 1.0)
    direct = np.clip(np.exp(-shadow_acc * 1.55) * puff_crest, 0.06, 1.0) * np.clip(alpha * 1.35, 0.0, 1.0)
    edge_band = np.clip((1.0 - cloud_thickness * 0.72) * alpha * (0.50 + 0.50 * fine_puffs), 0.0, 1.0)

    mask = np.zeros((height, width, 3), np.uint8)
    mask[:, :, 0] = np.rint(alpha * 255.0)
    mask[:, :, 1] = np.rint(direct * 255.0)
    mask[:, :, 2] = np.rint(edge_band * 255.0)
    Image.fromarray(mask).save(OUT / "Maritime cumulus.png", optimize=True)


def apron():
    x, z = np.meshgrid(
        (np.arange(512) + 0.5) / 512.0 * 14.0 - 7.0,
        33.0 - (np.arange(1536) + 0.5) / 1536.0 * 66.0,
    )
    tire = np.zeros_like(x)
    # Main haul tracks and arcing turns into service bays
    for center, weight in [(-1.65, 0.56), (1.72, 0.62)]:
        path = center + 0.16 * np.sin(z * 0.17 + center) + 0.11 * np.sin(z * 0.39)
        for wheel in (-0.83, 0.83):
            d = x - path - wheel
            tire += weight * np.exp(-(d / 0.38) ** 2) * (0.72 + 0.28 * np.cos(z * 0.32 + center))
    for start, hand in [(-17.5, 1), (-3.7, -1), (11.2, 1)]:
        progress = np.clip((z - start) / 7.0, 0.0, 1.0)
        path = hand * (1.1 + 4.7 * progress ** 1.75)
        envelope = np.clip((z - start + 3.0) / 3.0, 0.0, 1.0) * np.clip((start + 8.0 - z) / 1.8, 0.0, 1.0)
        for wheel in (-0.76, 0.76):
            tire += 0.76 * np.exp(-((x - path - wheel) / 0.16) ** 2) * envelope

    dust = np.exp(-((np.abs(x) - 4.18) / 0.52) ** 2) * (0.64 + 0.28 * np.cos(z * 0.44 + x))
    # Subtle aggregate oil/damp variation in B channel for ZZZ specular breakup
    sheen_patch = 0.5 + 0.5 * np.sin(x * 0.85 + np.cos(z * 0.31)) * np.cos(z * 0.23 - x * 0.42)
    sheen_patch *= np.clip(1.0 - np.abs(x) / 6.2, 0.0, 1.0)
    data = np.stack((np.clip(tire, 0, 1), np.clip(dust, 0, 1), np.clip(sheen_patch, 0, 1)), axis=2)
    Image.fromarray(np.uint8(data * 255)).save(OUT / "Apron wheel paths.png", optimize=True)


if __name__ == "__main__":
    apron()
    clouds()
    print("Regenerated Apron wheel paths.png and Maritime cumulus.png")
