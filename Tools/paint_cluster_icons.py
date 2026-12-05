#!/usr/bin/env python3
"""Original combat-cluster icons. Recreates the layout language of the reference
HUD with new geometry; it does not sample or crop the reference screenshots.
"""
import math
import os
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "HarborHud")
SRC = 1024
DST = 256


def grid(n):
    y, x = np.mgrid[0:n, 0:n]
    return x.astype(np.float32) + 0.5, y.astype(np.float32) + 0.5


def cov(dist):
    return np.clip(0.5 - dist, 0, 1).astype(np.float32)


def over(dst, src_rgb, alpha):
    a = np.clip(alpha, 0, 1).astype(np.float32)
    dst_a = dst[..., 3]
    out_a = a + dst_a * (1.0 - a)
    safe = np.maximum(out_a, 1e-4)
    prem = src_rgb * a[..., None] + dst[..., :3] * (dst_a * (1.0 - a))[..., None]
    dst[..., :3] = prem / safe[..., None]
    dst[..., 3] = out_a


def lerp(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return a * (1 - t) + b * t


def stroke_discs(n, points, radius):
    """Union of discs along a polyline. points: (N,2) in pixel space."""
    x, y = grid(n)
    dist = np.full((n, n), 1e6, np.float32)
    pts = np.asarray(points, np.float32)
    for i in range(len(pts) - 1):
        p, q = pts[i], pts[i + 1]
        d = q - p
        L = float(np.hypot(d[0], d[1])) + 1e-6
        t = ((x - p[0]) * d[0] + (y - p[1]) * d[1]) / (L * L)
        t = np.clip(t, 0, 1)
        px = p[0] + d[0] * t
        py = p[1] + d[1] * t
        dist = np.minimum(dist, np.hypot(x - px, y - py))
    # round caps are included because t hits the endpoints
    return dist - radius


def bezier(p0, p1, p2, p3, steps=48):
    t = np.linspace(0, 1, steps, dtype=np.float32)[:, None]
    return ((1 - t) ** 3) * p0 + 3 * ((1 - t) ** 2) * t * p1 + 3 * (1 - t) * (t ** 2) * p2 + (t ** 3) * p3


def poly_dist(x, y, verts):
    """Signed distance to a closed polygon. Negative inside."""
    dist = np.full(x.shape, 1e6, np.float32)
    inside = np.zeros(x.shape, np.bool_)
    n = len(verts)
    for i in range(n):
        x1, y1 = verts[i]
        x2, y2 = verts[(i + 1) % n]
        dx, dy = x2 - x1, y2 - y1
        L2 = dx * dx + dy * dy + 1e-6
        t = np.clip(((x - x1) * dx + (y - y1) * dy) / L2, 0, 1)
        dist = np.minimum(dist, np.hypot(x - (x1 + dx * t), y - (y1 + dy * t)))
        cross = ((y1 > y) != (y2 > y)) & ((x - x1) < (x2 - x1) * (y - y1) / (y2 - y1 + 1e-12))
        inside ^= cross
    return np.where(inside, -dist, dist)


def diamond_dist(x, y, cx, cy, r):
    return (np.abs(x - cx) + np.abs(y - cy)) - r


def base_disc(n, gold=False):
    x, y = grid(n)
    c = (n - 1) / 2
    r = np.hypot(x - c, y - c)
    outer = n * 0.485
    inner = n * 0.355
    img = np.zeros((n, n, 4), np.float32)
    # soft contact shadow
    shadow = cov(r - (outer + n * 0.03))
    over(img, np.array([0, 0, 0], np.float32), shadow * 0.45)
    body = cov(r - outer)
    if gold:
        # black outer lip, gold molded ring, black core
        lip = cov(r - outer) * (1 - cov(r - (outer - n * 0.018)))
        ring_in = outer - n * 0.145
        ring = cov(r - (outer - n * 0.012)) * (1 - cov(r - ring_in))
        core = cov(r - (ring_in - n * 0.01))
        light = np.clip(0.55 - (y - c) / outer, 0, 1)
        gold_hi = np.array([255, 214, 64], np.float32)
        gold_lo = np.array([214, 132, 12], np.float32)
        ring_rgb = lerp(gold_lo, gold_hi, light)
        over(img, np.array([8, 8, 10], np.float32), body)
        over(img, ring_rgb, ring * body)
        # inner edge shade so the ring looks thick
        edge = np.clip(1 - np.abs(r - ring_in) / (n * 0.012), 0, 1) * core
        over(img, np.array([0, 0, 0], np.float32), edge * 0.55)
        over(img, np.array([6, 6, 8], np.float32), core)
        over(img, np.array([0, 0, 0], np.float32), lip * 0.85)
    else:
        lip = np.array([6, 7, 9], np.float32)
        bevel = np.clip(0.42 - (y - c) / outer, 0, 1)
        bezel_rgb = lerp(np.array([8, 9, 11], np.float32), np.array([42, 46, 52], np.float32), bevel * 0.85)
        disc_rgb = lerp(np.array([14, 15, 18], np.float32), np.array([28, 30, 34], np.float32),
                        np.clip(0.65 - (y - c) / inner, 0, 1))
        over(img, bezel_rgb, body)
        over(img, lip, (cov(r - outer) * (1 - cov(r - (outer - n * 0.012)))) * 0.9)
        core = cov(r - inner)
        over(img, disc_rgb, core)
        # inner shadow under the bezel lip
        lip_shadow = np.clip((inner + n * 0.02 - r) / (n * 0.02), 0, 1) * core * (1 - cov(r - (inner - n * 0.02)))
        over(img, np.array([0, 0, 0], np.float32), lip_shadow * 0.55)
    img[..., 3] = np.maximum(img[..., 3], body)
    return img


def paint_attack():
    n = SRC
    img = base_disc(n)
    x, y = grid(n)
    c = (n - 1) / 2
    white = np.array([246, 248, 250], np.float32)
    r = np.hypot(x - c, y - c)
    # Two concentric rings with a crossed burst inside, and four short ticks breaking the outer ring.
    outer = cov(np.abs(r - n * 0.255) - n * 0.022)
    inner = cov(np.abs(r - n * 0.145) - n * 0.018)
    # Cardinal cross, stopped between the rings, with a round hole at the hub.
    cross = cov(np.minimum(np.abs(x - c), np.abs(y - c)) - n * 0.030)
    cross *= cov(r - n * 0.228)
    cross *= 1.0 - cov(r - n * 0.048)
    # Diagonal slash pair, shorter, so the mark reads as an impact and not a wheel.
    diag = np.minimum(np.abs((x - c) - (y - c)), np.abs((x - c) + (y - c))) / math.sqrt(2)
    slash = cov(diag - n * 0.015) * cov(r - n * 0.125) * (1.0 - cov(r - n * 0.055))
    ticks = np.zeros((n, n), np.float32)
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        p0 = np.array([c + math.cos(a) * n * 0.228, c + math.sin(a) * n * 0.228])
        p1 = np.array([c + math.cos(a) * n * 0.318, c + math.sin(a) * n * 0.318])
        ticks = np.maximum(ticks, cov(stroke_discs(n, [p0, p1], n * 0.013)))
    icon = np.clip(outer + inner + cross + slash + ticks, 0, 1)
    over(img, white, icon * cov(r - n * 0.345))
    return img


def paint_dash():
    n = SRC
    img = base_disc(n)
    x, y = grid(n)
    c = (n - 1) / 2
    white = np.array([244, 246, 248], np.float32)
    # three stacked upward chevrons, rank-insignia weight
    span = n * 0.188
    drop = n * 0.070
    thick = n * 0.030
    gap = n * 0.112
    icon = np.zeros((n, n), np.float32)
    for i in range(3):
        tip_y = c - gap + i * gap
        tip = np.array([c, tip_y])
        left = np.array([c - span, tip_y + drop])
        right = np.array([c + span, tip_y + drop])
        icon = np.maximum(icon, cov(stroke_discs(n, [left, tip, right], thick)))
    r = np.hypot(x - c, y - c)
    over(img, white, icon * cov(r - n * 0.34))
    return img


def paint_skill():
    n = SRC
    img = base_disc(n)
    x, y = grid(n)
    c = (n - 1) / 2
    outer, inner = n * 0.312, n * 0.150
    verts = []
    for i in range(8):
        ang = -math.pi / 2 + i * math.pi / 4
        rad = outer if i % 2 == 0 else inner
        verts.append((c + math.cos(ang) * rad, c + math.sin(ang) * rad))
    star = cov(poly_dist(x, y, verts))
    # Magenta at the lower left, cyan at the upper right, purple through the middle.
    t = np.clip((x - c) / (n * 0.42) * 0.62 + (c - y) / (n * 0.42) * 0.38 + 0.5, 0, 1)
    magenta = np.array([255, 45, 156], np.float32)
    violet = np.array([124, 48, 255], np.float32)
    cyan = np.array([40, 220, 255], np.float32)
    rgb = np.where(t[..., None] < 0.48,
                    lerp(magenta, violet, t / 0.48),
                    lerp(violet, cyan, (t - 0.48) / 0.52))
    over(img, rgb, star)
    dia = cov(diamond_dist(x, y, c, c, n * 0.058))
    over(img, np.array([255, 255, 255], np.float32), dia)
    return img


def paint_switch():
    n = SRC
    img = base_disc(n, gold=True)
    c = (n - 1) / 2
    # Two thick hooks on the black core. The upper one rides the top and turns
    # down on the right; the lower one is its point reflection, with a gap between.
    rad = n * 0.175
    ang = np.linspace(math.pi * 1.08, math.pi * 1.92, 42)
    upper = np.stack([c - n * 0.02 + np.cos(ang) * rad, c - n * 0.07 + np.sin(ang) * rad], axis=1)
    tail = np.stack([
        upper[-1],
        upper[-1] + np.array([n * 0.01, n * 0.09]),
    ])
    upper = np.vstack([upper, tail])
    pts2 = (2 * c) - upper[::-1]
    thick = n * 0.046
    x, y = grid(n)
    r = np.hypot(x - c, y - c)
    gold = np.array([255, 206, 32], np.float32)
    icon = np.maximum(cov(stroke_discs(n, upper, thick)), cov(stroke_discs(n, pts2, thick)))
    over(img, gold, icon * cov(r - n * 0.30))
    return img


def paint_ult():
    n = SRC
    img = base_disc(n)
    x, y = grid(n)
    c = (n - 1) / 2
    # two fat commas chasing each other, muted steel, with a star in the eye
    ink = np.array([176, 182, 190], np.float32)
    icon = np.zeros((n, n), np.float32)
    for i in range(2):
        samples = []
        radii = []
        for t in np.linspace(0, 1, 72):
            ang = i * math.pi + 0.15 + t * 1.35 * math.pi
            rad = n * (0.05 + 0.22 * (t ** 0.85))
            samples.append([c + math.cos(ang) * rad, c + math.sin(ang) * rad])
            radii.append(n * (0.018 + 0.055 * math.sin(t * math.pi) ** 0.6))
        # variable width: stamp per sample (stroke_discs is constant width)
        pts = np.array(samples, np.float32)
        # approximate variable width by two passes
        icon = np.maximum(icon, cov(stroke_discs(n, pts, n * 0.028)))
        # thicken the outer half
        icon = np.maximum(icon, cov(stroke_discs(n, pts[len(pts) // 3:], n * 0.048)))
    r = np.hypot(x - c, y - c)
    over(img, ink, icon * (1 - cov(r - n * 0.055)) * cov(r - n * 0.34))
    # punch a clean eye so the star sits in a hole
    eye = cov(r - n * 0.07)
    img[..., :3] = np.where(eye[..., None] > 0.5,
                            lerp(img[..., :3], np.array([16, 17, 20], np.float32), eye) ,
                            img[..., :3])
    outer, inner = n * 0.070, n * 0.026
    verts = []
    for i in range(8):
        ang = -math.pi / 2 + i * math.pi / 4
        rad = outer if i % 2 == 0 else inner
        verts.append((c + math.cos(ang) * rad, c + math.sin(ang) * rad))
    over(img, np.array([236, 240, 244], np.float32), cov(poly_dist(x, y, verts)))
    return img


def paint_mouse():
    n = 256
    img = np.zeros((n, n, 4), np.float32)
    x, y = grid(n)
    cx, cy = n * 0.50, n * 0.56
    # Rounded mouse body: wider shoulder, narrower base.
    rx, ry = n * 0.34, n * 0.40
    e = np.hypot((x - cx) / rx, (y - cy) / ry)
    body = cov((e - 1.0) * n * 0.28)
    gold = np.array([255, 208, 40], np.float32)
    over(img, gold, body)
    # Mark the left button so the glyph reads as left-click, then cut the seam.
    left = body * cov(x - (cx - n * 0.02)) * cov(y - (cy + n * 0.06))
    over(img, np.array([255, 246, 196], np.float32), left * 0.9)
    seam = cov(np.abs(x - cx) - n * 0.04) * cov(y - (cy + n * 0.08)) * body
    over(img, np.array([16, 14, 10], np.float32), seam)
    return img


def down(img):
    rgba = np.empty_like(img, np.uint8)
    rgba[..., :3] = np.clip(np.rint(img[..., :3]), 0, 255)
    rgba[..., 3] = np.clip(np.rint(img[..., 3] * 255.0), 0, 255)
    im = Image.fromarray(rgba, "RGBA")
    im = im.resize((DST, DST), Image.Resampling.LANCZOS)
    return im


def main():
    os.makedirs(OUT, exist_ok=True)
    buttons = {
        "ClusterAttack": paint_attack(),
        "ClusterDash": paint_dash(),
        "ClusterSkill": paint_skill(),
        "ClusterSwitch": paint_switch(),
        "ClusterUlt": paint_ult(),
    }
    mouse = down(paint_mouse())
    mouse.save(os.path.join(OUT, "ClusterMouse.png"))
    sheet_buttons = []
    for name, img in buttons.items():
        im = down(img)
        im.save(os.path.join(OUT, name + ".png"))
        sheet_buttons.append(im)
    # contact sheet on concrete
    pad = 28
    d = 180
    w = pad + 5 * (d + pad)
    h = pad + d + 70 + pad
    sheet = Image.new("RGBA", (w, h), (120, 128, 132, 255))
    for i, im in enumerate(sheet_buttons):
        big = im.resize((d, d), Image.Resampling.LANCZOS)
        sheet.alpha_composite(big, (pad + i * (d + pad), pad))
    sheet.alpha_composite(mouse.resize((48, 48), Image.Resampling.LANCZOS), (pad, pad + d + 12))
    preview = os.path.join("/tmp", "cluster_sheet.png")
    sheet.convert("RGB").save(preview)
    print(preview)


if __name__ == "__main__":
    main()
