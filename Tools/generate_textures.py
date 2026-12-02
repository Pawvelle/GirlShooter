#!/usr/bin/env python3
"""Generate AAA anime character textures and vibrant neon signage textures for GirlShooter."""

import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHINO_TEX = os.path.join(ROOT, "Assets", "Characters", "Shino", "Shino.Textures")
VESPER_TEX = os.path.join(ROOT, "Assets", "Characters", "Vesper", "Textures")
NEON_DIR = os.path.join(ROOT, "Assets", "Env", "Harbor", "NeonArt")

os.makedirs(VESPER_TEX, exist_ok=True)
os.makedirs(NEON_DIR, exist_ok=True)


def load_cjk_font(size):
    candidates = [
        "/System/Library/Fonts/Hiragino Sans GB.ttc",
        "/System/Library/Fonts/STHeiti Medium.ttc",
        os.path.join(ROOT, "Assets", "Env", "Harbor", "Operation", "Harbor Title.ttf"),
        os.path.join(ROOT, "Assets", "Env", "Harbor", "Operation", "Harbor Interface.ttf"),
    ]
    for path in candidates:
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, size)
            except Exception:
                pass
    return ImageFont.load_default()


def load_display_font(size):
    candidates = [
        os.path.join(ROOT, "Assets", "Env", "Harbor", "Operation", "BarlowCondensed-Bold.ttf"),
        "/System/Library/Fonts/Avenir Next.ttc",
        "/System/Library/Fonts/Helvetica.ttc",
    ]
    for path in candidates:
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, size)
            except Exception:
                pass
    return ImageFont.load_default()


def make_vesper_face():
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_Face_00.png")).convert("RGBA")
    arr = np.array(src, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = xx / w
    ny = yy / h

    # Cool-ivory refined skin tone (slight porcelain clarity)
    arr[..., 0] = np.clip(arr[..., 0] * 1.01, 0, 1)
    arr[..., 1] = np.clip(arr[..., 1] * 0.99, 0, 1)
    arr[..., 2] = np.clip(arr[..., 2] * 1.00, 0, 1)

    # Mature rose-crimson soft lip tint centered around mouth UV (~0.50, ~0.688)
    lip_dx = (nx - 0.50) / 0.048
    lip_dy = (ny - 0.688) / 0.014
    lip_mask = np.exp(-(lip_dx * lip_dx + lip_dy * lip_dy) * 1.6)
    lip_color = np.array([0.82, 0.34, 0.41], dtype=np.float32)
    arr[..., :3] = arr[..., :3] * (1.0 - lip_mask[..., None] * 0.48) + lip_color * (lip_mask[..., None] * 0.48)

    # Subtle upper-cheek & nose-bridge mature blush
    for cx in (0.37, 0.63):
        bdx = (nx - cx) / 0.065
        bdy = (ny - 0.615) / 0.032
        blush = np.exp(-(bdx * bdx + bdy * bdy) * 1.5)
        blush_col = np.array([0.96, 0.68, 0.68], dtype=np.float32)
        arr[..., :3] = arr[..., :3] * (1.0 - blush[..., None] * 0.14) + blush_col * (blush[..., None] * 0.14)

    # Subtle lower-lid beauty mark on left cheek below eye (signature onee-san charm)
    mdx = (nx - 0.358) / 0.0042
    mdy = (ny - 0.592) / 0.0042
    mole = np.exp(-(mdx * mdx + mdy * mdy) * 2.4)
    arr[..., :3] *= (1.0 - mole[..., None] * 0.68)

    out = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
    out.save(os.path.join(VESPER_TEX, "Vesper_Face.png"))


def make_vesper_eye_iris():
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_EyeIris_00.png")).convert("RGBA")
    arr = np.array(src, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ny = yy / h

    # Detect non-white iris pixels from Shino's iris layout
    lum = arr[..., :3].mean(axis=-1)
    iris_mask = np.clip((0.97 - lum) * 12.0, 0.0, 1.0)

    # Paint deep jewel violet-to-crimson-amber gradient across each iris
    # Top of iris (~ny=0.25): deep midnight violet; Middle (~0.50): royal ruby/magenta; Bottom (~0.75): luminous amber-rose
    t = np.clip((ny - 0.25) / 0.50, 0.0, 1.0)
    top_col = np.array([0.09, 0.06, 0.24], dtype=np.float32)
    mid_col = np.array([0.55, 0.12, 0.42], dtype=np.float32)
    bot_col = np.array([1.00, 0.42, 0.48], dtype=np.float32)

    grad = np.where(
        t[..., None] < 0.52,
        top_col * (1.0 - t[..., None] / 0.52) + mid_col * (t[..., None] / 0.52),
        mid_col * (1.0 - (t[..., None] - 0.52) / 0.48) + bot_col * ((t[..., None] - 0.52) / 0.48),
    )

    # Preserve pupil darkness & crisp outer limbal ring from source luminance
    detail = np.clip(lum * 1.45, 0.12, 1.15)[..., None]
    painted = np.clip(grad * detail * 1.25, 0.0, 1.0)

    # Add crisp cyan-silver inner catchlight arcs at the lower iris crescent
    for cx_norm in (0.250, 0.745):
        dx = (xx / w - cx_norm) / 0.085
        dy = (ny - 0.52) / 0.22
        r = np.sqrt(dx * dx + dy * dy)
        pupil = np.exp(-((dx / 0.36) ** 2 + ((ny - 0.49) / 0.10) ** 2) * 3.0)
        painted *= (1.0 - pupil[..., None] * 0.85)
        glow_ring = np.exp(-((r - 0.58) ** 2) / 0.018) * np.clip((ny - 0.54) * 5.0, 0.0, 1.0)
        painted += np.array([0.35, 0.88, 1.00], dtype=np.float32) * glow_ring[..., None] * 0.45

    arr[..., :3] = arr[..., :3] * (1.0 - iris_mask[..., None]) + np.clip(painted, 0, 1) * iris_mask[..., None]
    out = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
    out.save(os.path.join(VESPER_TEX, "Vesper_EyeIris.png"))


def make_vesper_hair():
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_Hair_00_01.png")).convert("RGBA")
    arr = np.array(src, dtype=np.float32) / 255.0
    h, _, _ = arr.shape
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]

    # Luminous platinum silver-white hair with soft cool pearl-violet shadow roots (matches reference silhouette)
    strand = arr[..., 0:1]
    root_col = np.array([0.64, 0.67, 0.76], dtype=np.float32)
    mid_col = np.array([0.80, 0.83, 0.90], dtype=np.float32)
    tip_col = np.array([0.91, 0.93, 0.97], dtype=np.float32)

    base = np.where(
        yy < 0.70,
        root_col * (1.0 - yy / 0.70) + mid_col * (yy / 0.70),
        mid_col * (1.0 - (yy - 0.70) / 0.30) + tip_col * ((yy - 0.70) / 0.30),
    )
    colored = base * (0.76 + 0.32 * strand)
    arr[..., :3] = np.clip(colored, 0.0, 1.0)
    out = Image.fromarray((arr * 255.0).astype(np.uint8), "RGBA")
    out.save(os.path.join(VESPER_TEX, "Vesper_Hair.png"))


def make_vesper_body():
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_Body_00.png")).convert("RGBA")
    arr = np.array(src, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = xx / w
    ny = yy / h

    # Keep natural smooth skin on bare thighs/knees below fitted tactical shorts; darken only inner hip/briefs liner
    briefs = (nx > 0.25) & (nx < 0.75) & (ny > 0.47) & (ny < 0.625)
    arr[..., :3] = np.where(briefs[..., None], arr[..., :3] * 0.14 + np.array([0.045, 0.055, 0.095]), arr[..., :3])

    out = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
    out.save(os.path.join(VESPER_TEX, "Vesper_Body.png"))


def make_outfit_fabric_textures():
    size = 1024
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    # Fine technical ripstop + twill micro-weave
    u = xx * (2.0 * math.pi / 8.0)
    v = yy * (2.0 * math.pi / 8.0)
    grid_x = np.cos(xx * (2.0 * math.pi / 32.0)) ** 8
    grid_y = np.cos(yy * (2.0 * math.pi / 32.0)) ** 8
    ripstop = np.maximum(grid_x, grid_y)

    weave = 0.5 * np.sin(u + v) + 0.35 * np.cos(u - v) + 0.45 * ripstop
    albedo = np.clip(0.88 + weave * 0.06, 0.72, 1.0)
    alb_rgb = np.stack([albedo, albedo, np.clip(albedo * 1.02, 0, 1)], axis=-1)
    Image.fromarray((alb_rgb * 255.0).astype(np.uint8), "RGB").save(
        os.path.join(VESPER_TEX, "Vesper_Outfit_Albedo.png")
    )

    # Normal map from weave derivatives
    dx = np.cos(u + v) * 0.16 - np.sin(u - v) * 0.12
    dy = np.cos(u + v) * 0.16 + np.sin(u - v) * 0.12
    nz = np.ones_like(dx)
    norm = np.stack([dx, dy, nz], axis=-1)
    norm /= np.linalg.norm(norm, axis=-1, keepdims=True)
    n_rgb = np.clip(norm * 0.5 + 0.5, 0.0, 1.0)
    Image.fromarray((n_rgb * 255.0).astype(np.uint8), "RGB").save(
        os.path.join(VESPER_TEX, "Vesper_Outfit_Normal.png")
    )


def draw_industrial_sign(filename, w, h, bg_top, bg_bot, accent1, accent2, title, sub, tag_text, vertical=False):
    # Grounded weathered brushed-steel & smoked glass panel (non-cartoony)
    rng = np.random.default_rng(abs(hash(filename)) % (2 ** 31))
    arr = np.zeros((h, w, 4), dtype=np.float32)
    t = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
    arr[..., :3] = np.array(bg_top, dtype=np.float32) * (1.0 - t) + np.array(bg_bot, dtype=np.float32) * t

    # Fine horizontal brushed aluminum grain + subtle edge vignette
    brush = rng.normal(0.0, 2.2, (h, 1, 1)).astype(np.float32) + rng.normal(0.0, 1.1, (h, w, 1)).astype(np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    vx = (xx / w - 0.5) * 2.0
    vy = (yy / h - 0.5) * 2.0
    vig = 1.0 - 0.24 * np.clip(vx * vx + vy * vy, 0.0, 1.2)
    arr[..., :3] = np.clip((arr[..., :3] + brush) * vig[..., None], 0.0, 255.0)
    arr[..., 3] = 255.0
    img = Image.fromarray(arr.astype(np.uint8), "RGBA")

    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    pad = 20
    # Crisp thin anodized metal frame + inner hairline + corner rivets
    d.rectangle([pad, pad, w - pad, h - pad], outline=(92, 104, 120, 230), width=4)
    d.rectangle([pad + 10, pad + 10, w - pad - 10, h - pad - 10], outline=accent1 + (175,), width=2)
    for rx in (pad + 22, w - pad - 22):
        for ry in (pad + 22, h - pad - 22):
            d.ellipse([rx - 4, ry - 4, rx + 4, ry + 4], fill=(128, 138, 152, 220))

    if vertical:
        # Stacked uppercase words with clean divider bar for architectural blade signage
        words = title.split(" ")
        f_main = load_display_font(int(w * 0.175))
        f_sub = load_display_font(int(w * 0.115))
        f_tag = load_display_font(int(w * 0.095))
        d.rectangle([pad + 24, pad + 26, w - pad - 24, pad + 64], fill=accent2 + (220,))
        d.text((w // 2, pad + 45), tag_text, font=f_tag, fill=(14, 16, 20, 255), anchor="mm")

        lines = words if len(words) <= 3 else [title]
        block_h = len(lines) * int(w * 0.22)
        start_y = int(h * 0.44) - block_h // 2 + int(w * 0.11)
        for idx, line in enumerate(lines):
            d.text((w // 2, start_y + idx * int(w * 0.22)), line, font=f_main, fill=(238, 240, 244, 248), anchor="mm")

        d.line([(pad + 44, h - 138), (w - pad - 44, h - 138)], fill=accent1 + (190,), width=3)
        d.text((w // 2, h - 86), sub, font=f_sub, fill=accent1 + (240,), anchor="mm")
    else:
        f_main = load_display_font(int(h * 0.24))
        f_sub = load_display_font(int(h * 0.095))
        f_tag = load_display_font(int(h * 0.068))

        d.rectangle([pad + 28, pad + 26, pad + 178, pad + 62], fill=accent2 + (225,))
        d.text((pad + 103, pad + 44), tag_text, font=f_tag, fill=(14, 16, 20, 255), anchor="mm")
        d.line([(pad + 196, pad + 44), (w - pad - 32, pad + 44)], fill=(86, 98, 114, 180), width=2)

        d.text((w // 2, int(h * 0.45)), title, font=f_main, fill=(238, 240, 244, 250), anchor="mm")
        d.line([(w // 2 - 220, int(h * 0.65)), (w // 2 + 220, int(h * 0.65))], fill=accent1 + (165,), width=2)
        d.text((w // 2, int(h * 0.77)), sub, font=f_sub, fill=accent1 + (238,), anchor="mm")

    # Subtle realistic backlight diffusion halo (never cartoony blow-out)
    halo = layer.filter(ImageFilter.GaussianBlur(radius=5))
    halo_arr = np.array(halo, dtype=np.float32)
    halo_arr[..., 3] *= 0.42
    img = Image.alpha_composite(img, Image.fromarray(halo_arr.astype(np.uint8), "RGBA"))
    img = Image.alpha_composite(img, layer)
    img.convert("RGB").save(os.path.join(NEON_DIR, filename))


def make_vending_front():
    w, h = 512, 1024
    img = Image.new("RGBA", (w, h), (22, 26, 32, 255))
    d = ImageDraw.Draw(img)

    # Anodized gunmetal header with clean English branding
    d.rectangle([28, 28, w - 28, 122], fill=(28, 34, 42, 255), outline=(110, 124, 142, 255), width=3)
    d.rectangle([28, 114, w - 28, 122], fill=(224, 168, 82, 240))
    f_hdr = load_display_font(34)
    d.text((w // 2, 72), "BEVERAGE & RATION  ·  24H", font=f_hdr, fill=(236, 238, 242, 255), anchor="mm")

    # Realistic soft-lit interior glass shelf display
    d.rectangle([36, 144, w - 36, 560], fill=(152, 168, 180, 255), outline=(66, 76, 90, 255), width=5)
    palette = [
        (178, 62, 68), (64, 118, 152), (196, 148, 64),
        (82, 112, 104), (156, 84, 62), (96, 104, 124),
    ]
    for row in range(3):
        ry = 176 + row * 124
        d.rectangle([44, ry + 86, w - 44, ry + 102], fill=(38, 44, 52, 255))
        for col in range(6):
            cx = 62 + col * 68
            col_can = palette[(row * 3 + col) % len(palette)]
            d.rounded_rectangle([cx, ry + 16, cx + 44, ry + 84], radius=6, fill=col_can + (255,))
            d.rectangle([cx + 6, ry + 32, cx + 38, ry + 46], fill=(234, 234, 230, 195))
        d.rectangle([44, ry + 90, w - 44, ry + 96], fill=(210, 198, 170, 200))

    # Brushed steel lower placard + keypad
    d.rectangle([36, 584, 300, 748], fill=(26, 32, 40, 255), outline=(88, 98, 112, 255), width=3)
    f_ad = load_display_font(32)
    f_sm = load_display_font(22)
    d.text((168, 642), "COLD / HOT", font=f_ad, fill=(228, 174, 88, 255), anchor="mm")
    d.text((168, 694), "HARBOR VEND 04", font=f_sm, fill=(208, 218, 230, 255), anchor="mm")

    d.rectangle([324, 584, w - 36, 748], fill=(20, 24, 30, 255), outline=(74, 84, 98, 255), width=3)
    for r in range(3):
        for c in range(3):
            bx = 342 + c * 42
            by = 606 + r * 42
            d.rectangle([bx, by, bx + 30, by + 30], fill=(78, 96, 118, 220), outline=(140, 160, 182, 200), width=1)

    # Dark pickup chute
    d.rectangle([44, 780, w - 44, 940], fill=(10, 12, 16, 255), outline=(65, 75, 88, 255), width=4)
    d.rectangle([58, 794, w - 58, 810], fill=(130, 146, 164, 150))

    img.convert("RGB").save(os.path.join(NEON_DIR, "Sign_VendingFront.png"))


def make_holo_banner():
    w, h = 512, 1024
    img = Image.new("RGBA", (w, h), (18, 23, 31, 242))
    d = ImageDraw.Draw(img)
    d.rectangle([16, 16, w - 16, h - 16], outline=(104, 118, 138, 240), width=5)
    d.rectangle([30, 30, w - 30, h - 30], outline=(216, 164, 82, 200), width=2)

    # Subtle industrial warning chevrons at top
    for y in range(62, 165, 32):
        d.line([(62, y), (w // 2, y + 22), (w - 62, y)], fill=(216, 164, 82, 195), width=4)

    f_title = load_display_font(78)
    f_sub = load_display_font(50)
    f_small = load_display_font(38)
    d.text((w // 2, 310), "HARBOR", font=f_title, fill=(236, 240, 245, 255), anchor="mm")
    d.text((w // 2, 415), "PATROL", font=f_title, fill=(236, 240, 245, 255), anchor="mm")
    d.line([(92, 505), (w - 92, 505)], fill=(216, 164, 82, 220), width=3)
    d.text((w // 2, 600), "SECTOR 04", font=f_sub, fill=(224, 172, 88, 255), anchor="mm")
    d.text((w // 2, 685), "PIER AVENUE", font=f_small, fill=(182, 196, 214, 245), anchor="mm")
    d.text((w // 2, 865), "MARITIME DIV.", font=f_small, fill=(156, 174, 196, 235), anchor="mm")

    img.convert("RGB").save(os.path.join(NEON_DIR, "Sign_HoloBanner.png"))


def main():
    make_vesper_face()
    make_vesper_eye_iris()
    make_vesper_hair()
    make_vesper_body()
    make_outfit_fabric_textures()

    draw_industrial_sign(
        "Sign_NeonHarbor.png", 1024, 512,
        (16, 20, 26), (24, 30, 38),
        (232, 176, 88), (186, 204, 224),
        "HARBOR SECTOR 04", "MARITIME SECURITY CHECKPOINT  ·  PIER 04", "AUTH-04"
    )
    draw_industrial_sign(
        "Sign_TideMarket.png", 1024, 512,
        (18, 21, 26), (28, 26, 26),
        (235, 178, 86), (222, 218, 208),
        "TIDE MARKET", "WHARF PROVISIONS & EXCHANGE  ·  24H", "DOCK 04"
    )
    draw_industrial_sign(
        "Sign_Arcade.png", 512, 1024,
        (18, 20, 26), (26, 22, 28),
        (212, 92, 98), (224, 186, 128),
        "DOCKSIDE LOUNGE", "PIER 04", "24H", vertical=True
    )
    draw_industrial_sign(
        "Sign_Cafe.png", 512, 1024,
        (20, 22, 26), (28, 24, 20),
        (224, 174, 96), (220, 210, 194),
        "NIGHT ROASTERS", "ESPRESSO", "OPEN", vertical=True
    )
    draw_industrial_sign(
        "Sign_Mecha.png", 1024, 512,
        (15, 21, 28), (22, 30, 38),
        (152, 198, 228), (228, 166, 78),
        "MECHA BAY 02", "AUTOMATON SERVICE & CUSTOMS INSPECTION", "BAY-02"
    )
    draw_industrial_sign(
        "Sign_Supply.png", 1024, 512,
        (18, 20, 26), (25, 22, 26),
        (214, 220, 232), (206, 84, 92),
        "TACTICAL ARMORY", "ORDNANCE & FIELD LOGISTICS DEPOT", "SEC-04"
    )
    make_vending_front()
    make_holo_banner()

    # Architectural backlit signage & stenciled harbor placards (eliminates bare TextMesh stickers)
    draw_industrial_sign(
        "Sign_VendingHeader.png", 1024, 256,
        (20, 24, 34), (28, 34, 48),
        (238, 178, 86), (92, 210, 248),
        "BEVERAGE & RATION", "COLD / HOT  ·  CREDITS ACCEPTED", "24H"
    )
    draw_industrial_sign(
        "Sign_CustomsPier04.png", 1024, 512,
        (16, 20, 28), (24, 30, 42),
        (236, 174, 84), (104, 204, 244),
        "CUSTOMS PIER 04", "FREIGHT CLEARANCE & PORT INSPECTION", "BERTH-04"
    )
    draw_industrial_sign(
        "Sign_NorthGantry.png", 1024, 512,
        (16, 22, 30), (22, 32, 44),
        (110, 214, 248), (236, 174, 84),
        "NORTH GANTRY", "HEAVY CRANE SECTOR  ·  RESTRICTED", "ZONE-N"
    )
    draw_industrial_sign(
        "Sign_LanternHouse.png", 1024, 512,
        (20, 20, 28), (32, 24, 34),
        (238, 168, 88), (224, 96, 110),
        "LANTERN HOUSE", "HARBOR BISTRO & LATE PROVISIONS", "OPEN"
    )
    draw_industrial_sign(
        "Sign_Signal02.png", 1024, 512,
        (16, 22, 32), (24, 32, 46),
        (96, 214, 248), (236, 176, 86),
        "SIGNAL 02", "VESSEL TRAFFIC & PIER CHECKPOINT", "NAV-02"
    )
    draw_industrial_sign(
        "Sign_MarketTransit.png", 1024, 512,
        (18, 22, 30), (26, 28, 40),
        (236, 176, 88), (112, 212, 244),
        "MARKET TRANSIT", "EAST PIER CORRIDOR  ·  PASSAGE 02", "ROUTE-02"
    )
    draw_industrial_sign(
        "Sign_Container04.png", 1024, 384,
        (28, 38, 54), (20, 28, 42),
        (230, 172, 82), (214, 222, 232),
        "KESTREL FREIGHT", "INTERMODAL UNIT HBR-0442  ·  TARE 24T", "ISO-40"
    )
    print("Generated all Vesper and grounded English Harbor textures successfully.")


if __name__ == "__main__":
    main()
