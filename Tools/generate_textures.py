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


def make_vesper_face_sdf():
    """Generate 1024x1024 HoYoverse-style symmetric Face SDF threshold map aligned to Shino face UV."""
    size = 1024
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    nx = xx / size
    ny = yy / size

    # Base directional cheek sweep: high on left side (nx<0.5, lit first), low on right side (nx>0.5, shadows first)
    dx = (nx - 0.50) / 0.42
    base_sweep = 0.50 - 0.38 * np.clip(dx, -1.15, 1.15)

    # Sculpted MiHoYo nose-bridge & philtrum contour along nx = 0.50 (ny = 0.53..0.69)
    nose_dy = np.clip((ny - 0.53) / 0.15, 0.0, 1.0)
    nose_w = 0.015 + 0.045 * nose_dy
    nose_ridge = np.exp(-((nx - 0.495) / nose_w) ** 2) * np.exp(-((ny - 0.625) / 0.085) ** 2)

    # Cheekbone / under-eye orbital softness so eye sockets never catch harsh jagged shadows
    cheek_lobe = np.exp(-(((nx - 0.34) / 0.14) ** 2 + ((ny - 0.63) / 0.11) ** 2)) * 0.085
    far_cheek_cut = np.exp(-(((nx - 0.66) / 0.14) ** 2 + ((ny - 0.63) / 0.11) ** 2)) * 0.075

    # Forehead smooth dome & chin contour
    forehead_smooth = np.exp(-((ny - 0.36) / 0.16) ** 2)
    sdf = base_sweep + nose_ridge * 0.14 + cheek_lobe - far_cheek_cut
    sdf = sdf * (1.0 - forehead_smooth * 0.18) + (0.52 - 0.25 * dx) * (forehead_smooth * 0.18)

    # Ears (top corners) stay shaded slightly deeper
    ear_mask = (ny < 0.23) & ((nx < 0.24) | (nx > 0.76))
    sdf = np.where(ear_mask, 0.28, np.clip(sdf, 0.04, 0.96))

    img = Image.fromarray(np.rint(sdf * 255.0).astype(np.uint8), "L")
    img = img.filter(ImageFilter.GaussianBlur(radius=6.0))
    img.convert("RGB").save(os.path.join(VESPER_TEX, "Vesper_FaceSDF.png"), optimize=True)


def make_vesper_toon_ramp():
    """Generate 256x16 4-row HoYoverse stylized Toon Ramp LUT (Skin, Hair, Cloth, Metal/Leather)."""
    w, h = 256, 16
    ramp = np.zeros((h, w, 3), dtype=np.float32)
    t = np.linspace(0.0, 1.0, w, dtype=np.float32)[:, None]  # 0=deep shadow, 1=direct sunlit

    def smooth_ramp(c_shad, c_mid, c_lit, mid_pos=0.45):
        s0 = np.clip(t / mid_pos, 0.0, 1.0)
        s0 = s0 * s0 * (3.0 - 2.0 * s0)
        s1 = np.clip((t - mid_pos) / (1.0 - mid_pos), 0.0, 1.0)
        s1 = s1 * s1 * (3.0 - 2.0 * s1)
        out = np.where(t < mid_pos, c_shad * (1.0 - s0) + c_mid * s0, c_mid * (1.0 - s1) + c_lit * s1)
        return out

    # Row 0 (top 4 rows, UV v = 0.875): Skin (rosy-lavender shadow -> warm coral-peach SSS terminator -> porcelain sunlit)
    ramp[0:4, :, :] = smooth_ramp(
        np.array([0.74, 0.62, 0.72]),
        np.array([0.96, 0.72, 0.66]),
        np.array([1.00, 0.98, 0.96]),
        mid_pos=0.46,
    )
    # Row 1 (rows 4..8, UV v = 0.625): Silver-Platinum Hair (rich periwinkle-indigo shadow -> cool pearl -> crisp white)
    ramp[4:8, :, :] = smooth_ramp(
        np.array([0.52, 0.58, 0.78]),
        np.array([0.78, 0.82, 0.94]),
        np.array([1.00, 0.99, 0.97]),
        mid_pos=0.42,
    )
    # Row 2 (rows 8..12, UV v = 0.375): Technical Cloth / Skirt (cool indigo-slate shadow -> grounded neutral -> sunlit)
    ramp[8:12, :, :] = smooth_ramp(
        np.array([0.42, 0.48, 0.64]),
        np.array([0.74, 0.77, 0.86]),
        np.array([1.00, 0.99, 0.96]),
        mid_pos=0.44,
    )
    # Row 3 (rows 12..16, UV v = 0.125): Leather & Anodized Metal (deep cool shadow -> sharp mid -> bright highlight)
    ramp[12:16, :, :] = smooth_ramp(
        np.array([0.34, 0.39, 0.52]),
        np.array([0.68, 0.72, 0.80]),
        np.array([1.02, 1.00, 0.96]),
        mid_pos=0.40,
    )

    Image.fromarray(np.rint(np.clip(ramp, 0.0, 1.0) * 255.0).astype(np.uint8), "RGB").save(
        os.path.join(VESPER_TEX, "Vesper_ToonRamp.png"), optimize=True
    )


def make_vesper_face():
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_Face_00.png")).convert("RGBA")
    src = src.resize((2048, 2048), Image.Resampling.LANCZOS)
    arr = np.array(src, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = xx / w
    ny = yy / h

    # Clean, translucent HoYoverse porcelain skin tone + soften harsh VRoid baked nose-bridge smudge
    nose_patch = np.exp(-(((nx - 0.50) / 0.022) ** 2 + ((ny - 0.66) / 0.028) ** 2))
    clean_skin = np.array([0.965, 0.845, 0.800], dtype=np.float32)
    arr[..., :3] = arr[..., :3] * (1.0 - nose_patch[..., None] * 0.58) + clean_skin * (nose_patch[..., None] * 0.58)

    # Crisp delicate anime nose highlight & tiny refined shadow stroke
    nose_stroke = np.exp(-(((nx - 0.502) / 0.0022) ** 2 + ((ny - 0.662) / 0.011) ** 2))
    arr[..., :3] *= (1.0 - nose_stroke[..., None] * 0.32)
    nose_tip = np.exp(-(((nx - 0.498) / 0.004) ** 2 + ((ny - 0.652) / 0.004) ** 2))
    arr[..., :3] = np.clip(arr[..., :3] + np.array([0.04, 0.03, 0.02]) * nose_tip[..., None], 0, 1)

    # Glossy coral-rose ZZZ gradient lips (mouth at ny ~ 0.746)
    lip_dx = (nx - 0.50) / 0.044
    lip_dy = (ny - 0.746) / 0.014
    lip_mask = np.exp(-(lip_dx * lip_dx + lip_dy * lip_dy) * 1.5)
    lip_color = np.array([0.86, 0.40, 0.46], dtype=np.float32)
    arr[..., :3] = arr[..., :3] * (1.0 - lip_mask[..., None] * 0.46) + lip_color * (lip_mask[..., None] * 0.46)

    # Soft peach-coral anime blush across cheekbones with faint diagonal ZZZ hash strokes
    for cx in (0.33, 0.67):
        bdx = (nx - cx) / 0.072
        bdy = (ny - 0.665) / 0.032
        blush = np.exp(-(bdx * bdx + bdy * bdy) * 1.4)
        blush_col = np.array([0.98, 0.62, 0.60], dtype=np.float32)
        arr[..., :3] = arr[..., :3] * (1.0 - blush[..., None] * 0.20) + blush_col * (blush[..., None] * 0.20)

    # Signature beauty tear-mole under left eye
    mdx = (nx - 0.342) / 0.0038
    mdy = (ny - 0.630) / 0.0038
    mole = np.exp(-(mdx * mdx + mdy * mdy) * 2.8)
    arr[..., :3] *= (1.0 - mole[..., None] * 0.72)

    # Subtle bang-cast cool-indigo ambient occlusion on upper forehead (HoYoverse front-hair shadow)
    forehead_mask = np.clip((0.46 - ny) / 0.14, 0.0, 1.0) * np.exp(-((nx - 0.50) / 0.28) ** 2)
    bang_tint = np.array([0.84, 0.85, 0.94], dtype=np.float32)
    arr[..., :3] = arr[..., :3] * (1.0 - forehead_mask[..., None] * 0.18 + forehead_mask[..., None] * 0.18 * bang_tint)

    out = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
    out.save(os.path.join(VESPER_TEX, "Vesper_Face.png"), optimize=True)


def make_vesper_eye_iris():
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_EyeIris_00.png")).convert("RGBA")
    src = src.resize((1024, 1024), Image.Resampling.LANCZOS)
    arr = np.array(src, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ny = yy / h

    lum = arr[..., :3].mean(axis=-1)
    iris_mask = np.clip((0.97 - lum) * 12.0, 0.0, 1.0)

    # Luminous ZZZ Sunset-Amber / Molten-Gold crystal iris (contrasts midnight-sapphire hair)
    t = np.clip((ny - 0.24) / 0.52, 0.0, 1.0)
    top_col = np.array([0.16, 0.10, 0.24], dtype=np.float32)
    mid_col = np.array([0.88, 0.42, 0.14], dtype=np.float32)
    bot_col = np.array([1.00, 0.84, 0.36], dtype=np.float32)

    grad = np.where(
        t[..., None] < 0.50,
        top_col * (1.0 - t[..., None] / 0.50) + mid_col * (t[..., None] / 0.50),
        mid_col * (1.0 - (t[..., None] - 0.50) / 0.50) + bot_col * ((t[..., None] - 0.50) / 0.50),
    )

    detail = np.clip(lum * 1.42, 0.16, 1.15)[..., None]
    painted = np.clip(grad * detail * 1.32, 0.0, 1.0)

    for cx_norm in (0.250, 0.745):
        dx = (xx / w - cx_norm) / 0.085
        dy = (ny - 0.52) / 0.22
        r = np.sqrt(dx * dx + dy * dy)
        angle = np.arctan2(dy, dx)
        # Radial ZZZ crystal iris striations
        striation = 0.88 + 0.22 * np.sin(angle * 28.0) * np.clip(r * 1.4, 0.0, 1.0)
        painted *= striation[..., None]
        pupil = np.exp(-((dx / 0.34) ** 2 + ((ny - 0.49) / 0.095) ** 2) * 3.2)
        painted *= (1.0 - pupil[..., None] * 0.90)
        glow_ring = np.exp(-((r - 0.56) ** 2) / 0.014) * np.clip((ny - 0.54) * 5.0, 0.0, 1.0)
        painted += np.array([1.00, 0.90, 0.56], dtype=np.float32) * glow_ring[..., None] * 0.55
        # Crisp jewel catchlights
        catch_big = np.exp(-(((dx + 0.36) / 0.18) ** 2 + ((ny - 0.38) / 0.06) ** 2) * 3.0)
        catch_tiny = np.exp(-(((dx - 0.38) / 0.10) ** 2 + ((ny - 0.62) / 0.035) ** 2) * 3.2)
        painted += (catch_big[..., None] * 0.95 + catch_tiny[..., None] * 0.72)

    arr[..., :3] = arr[..., :3] * (1.0 - iris_mask[..., None]) + np.clip(painted, 0, 1) * iris_mask[..., None]
    out = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
    out.save(os.path.join(VESPER_TEX, "Vesper_EyeIris.png"), optimize=True)


def make_vesper_hair():
    # Restyle Shino's hand-painted F00_000_Hair_00_01 strand map into ZZZ Midnight-Sapphire / Obsidian-Indigo
    # so UV coordinates align 1:1 with the artist-sculpted Hair001 & HairBack locks.
    size = 1024
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_Hair_00_01.png")).convert("RGBA")
    src = src.resize((size, size), Image.Resampling.LANCZOS)
    src_arr = np.array(src, dtype=np.float32) / 255.0

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = xx / size
    v = yy / size  # 0=top root, 1=bottom tip

    lum = src_arr[..., :3].mean(axis=-1)
    # Subtle micro-fiber crispness layered onto artist strand painting
    micro = 1.0 + 0.055 * np.sin(u * 2.0 * math.pi * 160.0 + 0.7 * np.sin(v * 14.0))
    strand_lum = np.clip(np.power(np.clip(lum * 1.05, 0.08, 1.0), 0.78) * micro, 0.10, 1.08)

    root_col = np.array([0.10, 0.13, 0.28], dtype=np.float32)
    mid_col = np.array([0.24, 0.34, 0.62], dtype=np.float32)
    tip_col = np.array([0.16, 0.22, 0.44], dtype=np.float32)

    base = np.where(
        v[..., None] < 0.28,
        root_col * (1.0 - v[..., None] / 0.28) + mid_col * (v[..., None] / 0.28),
        np.where(
            v[..., None] < 0.72,
            mid_col,
            mid_col * (1.0 - (v[..., None] - 0.72) / 0.28) + tip_col * ((v[..., None] - 0.72) / 0.28),
        ),
    )

    # Luminous cobalt-azure ZZZ anime hair sheen band across crown/mid locks
    sheen = np.exp(-((v - 0.42) / 0.13) ** 2) * np.clip((lum - 0.52) * 1.9, 0.0, 1.0)
    rgb = base * strand_lum[..., None] + np.array([0.22, 0.42, 0.78], dtype=np.float32) * sheen[..., None] * 0.45
    rgba = np.dstack([np.clip(rgb, 0.0, 1.0), src_arr[..., 3]])
    Image.fromarray((rgba * 255.0).astype(np.uint8), "RGBA").save(
        os.path.join(VESPER_TEX, "Vesper_Hair.png"), optimize=True
    )


def make_vesper_body():
    src = Image.open(os.path.join(SHINO_TEX, "F00_000_Body_00.png")).convert("RGBA")
    arr = np.array(src, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = xx / w
    ny = yy / h

    # Keep natural smooth porcelain skin on arms/legs; darken inner briefs liner safely beneath shorts/skirt
    briefs = (nx > 0.24) & (nx < 0.76) & (ny > 0.47) & (ny < 0.63)
    arr[..., :3] = np.where(briefs[..., None], arr[..., :3] * 0.12 + np.array([0.045, 0.055, 0.088]), arr[..., :3])

    out = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
    out.save(os.path.join(VESPER_TEX, "Vesper_Body.png"), optimize=True)


def make_outfit_fabric_textures():
    """Generate 2048x2048 Albedo, Normal, and 4-channel MiHoYo LightMap with AAA fine diagonal micro-twill (zero grid squares)."""
    size = 2048
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    # Fine AAA technical ripstop & diagonal twill micro-weave (no blocky checkerboard grid seams)
    u = xx * (2.0 * math.pi / 6.0)
    v = yy * (2.0 * math.pi / 6.0)
    micro_x = np.cos(xx * (2.0 * math.pi / 24.0)) ** 10
    micro_y = np.cos(yy * (2.0 * math.pi / 24.0)) ** 10
    ripstop = np.maximum(micro_x, micro_y)

    weave = 0.52 * np.sin(u + v) + 0.30 * np.cos(u - v) + 0.36 * ripstop
    albedo = np.clip(0.955 + weave * 0.032, 0.86, 1.0)
    alb_rgb = np.stack([albedo, albedo, np.clip(albedo * 1.015, 0, 1)], axis=-1)
    Image.fromarray((alb_rgb * 255.0).astype(np.uint8), "RGB").save(
        os.path.join(VESPER_TEX, "Vesper_Outfit_Albedo.png"), optimize=True
    )

    # Crisp subtle diagonal weave normal map
    dx = np.cos(u + v) * 0.12 - np.sin(u - v) * 0.09
    dy = np.cos(u + v) * 0.12 + np.sin(u - v) * 0.09
    nz = np.ones_like(dx)
    norm = np.stack([dx, dy, nz], axis=-1)
    norm /= np.linalg.norm(norm, axis=-1, keepdims=True)
    n_rgb = np.clip(norm * 0.5 + 0.5, 0.0, 1.0)
    Image.fromarray((n_rgb * 255.0).astype(np.uint8), "RGB").save(
        os.path.join(VESPER_TEX, "Vesper_Outfit_Normal.png"), optimize=True
    )

    # 4-channel MiHoYo LightMap: R=subtle weave AO, G=silky SpecMask, B=Metal=0, A=200
    lm_r = np.clip(0.94 + weave * 0.045, 0.84, 1.0)
    lm_g = np.clip(0.56 + ripstop * 0.16, 0.44, 0.78)
    lm_b = np.zeros_like(lm_r)
    lm_a = np.full_like(lm_r, 0.78)
    lightmap = np.stack([lm_r, lm_g, lm_b, lm_a], axis=-1)
    Image.fromarray(np.rint(lightmap * 255.0).astype(np.uint8), "RGBA").save(
        os.path.join(VESPER_TEX, "Vesper_Outfit_LightMap.png"), optimize=True
    )


def make_vesper_sneaker():
    """Generate 1024x1024 anti-aliased ZZZ streetwear sneaker texture (u: heel->toe, v_up: outsole->collar)."""
    size = 1024
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = xx / size            # 0.0 = heel, 1.0 = toe
    v = 1.0 - yy / size      # 0.0 = bottom outsole, 1.0 = upper collar (matches Unity/glTF V)

    def smoothstep(e0, e1, x):
        t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    # Ergonomic sneaker panel height boundaries in UV V space
    mid_top = 0.37 - 0.06 * np.clip((u - 0.15) / 0.75, 0.0, 1.0) + 0.04 * np.exp(-((u - 0.92) / 0.12) ** 2)
    outsole_top = 0.16 + 0.045 * np.exp(-((u - 0.08) / 0.10) ** 2) + 0.08 * np.exp(-((u - 0.96) / 0.08) ** 2)

    navy_upper = np.array([0.14, 0.17, 0.24], dtype=np.float32)
    dark_rubber = np.array([0.085, 0.095, 0.125], dtype=np.float32)
    ivory_mid = np.array([0.94, 0.925, 0.885], dtype=np.float32)
    vermilion = np.array([0.93, 0.29, 0.15], dtype=np.float32)
    trim_silver = np.array([0.78, 0.83, 0.90], dtype=np.float32)

    rgb = np.broadcast_to(navy_upper, (size, size, 3)).copy()

    # Fine ballistic nylon micro-mesh weave on upper vamp
    mesh_pat = 0.024 * np.sin(u * 2.0 * math.pi * 64.0) * np.sin(v * 2.0 * math.pi * 64.0)
    rgb = np.clip(rgb + mesh_pat[..., None], 0.0, 1.0)

    # Sculpted curved pearl-ivory lateral quarter panel + slanted strap graphic
    q_mask = (
        smoothstep(0.24, 0.27, u)
        * (1.0 - smoothstep(0.67 - 0.08 * (v - 0.36), 0.70 - 0.08 * (v - 0.36), u))
        * smoothstep(0.32, 0.35, v)
        * (1.0 - smoothstep(0.76, 0.79, v))
    )
    rgb = rgb * (1.0 - q_mask[..., None]) + ivory_mid * q_mask[..., None]

    # Vermilion rear heel stabilizer wrap (u < 0.28, rising along heel spine)
    heel_edge = 0.29 - 0.07 * np.clip((v - 0.20) / 0.55, 0.0, 1.0)
    heel_mask = (1.0 - smoothstep(heel_edge - 0.015, heel_edge + 0.015, u)) * smoothstep(0.18, 0.21, v) * (1.0 - smoothstep(0.74, 0.77, v))
    rgb = rgb * (1.0 - heel_mask[..., None]) + vermilion * heel_mask[..., None]

    # Protective dark toe mudguard wrapping toe front
    toe_mask = smoothstep(0.73, 0.76, u) * smoothstep(0.26, 0.29, v) * (1.0 - smoothstep(0.56, 0.59, v))
    rgb = rgb * (1.0 - toe_mask[..., None]) + dark_rubber * toe_mask[..., None]

    # Sculpted ergonomic pearl-ivory athletic midsole + thin subtle shadow bevel crease
    mid_mask = smoothstep(outsole_top - 0.012, outsole_top + 0.012, v) * (1.0 - smoothstep(mid_top - 0.012, mid_top + 0.012, v))
    mid_shade = 0.95 + 0.05 * np.sin(((v - outsole_top) / np.maximum(0.05, mid_top - outsole_top)) * math.pi)
    mid_crease = np.exp(-((v - (outsole_top + mid_top) * 0.50) / 0.014) ** 2) * 0.08
    rgb = rgb * (1.0 - mid_mask[..., None]) + np.clip(ivory_mid * (mid_shade - mid_crease)[..., None], 0.0, 1.0) * mid_mask[..., None]

    # Crisp thin vermilion accent pill on heel midsole
    pill_mask = smoothstep(0.08, 0.10, u) * (1.0 - smoothstep(0.24, 0.26, u)) * smoothstep(0.19, 0.21, v) * (1.0 - smoothstep(0.27, 0.29, v))
    rgb = rgb * (1.0 - pill_mask[..., None]) + vermilion * pill_mask[..., None]

    # Lugged charcoal rubber outsole + bottom tread ribs
    out_mask = 1.0 - smoothstep(outsole_top - 0.010, outsole_top + 0.010, v)
    tread = 1.0 - 0.22 * (v < 0.075).astype(np.float32) * (0.5 + 0.5 * np.sin(u * 2.0 * math.pi * 22.0))
    rgb = rgb * (1.0 - out_mask[..., None]) + (dark_rubber * tread[..., None]) * out_mask[..., None]

    # Crisp dark seam borders at midsole & quarter panel + 4 brushed metallic lace eyelets along upper vamp
    seam = np.exp(-((v - outsole_top) / 0.008) ** 2) + np.exp(-((v - mid_top) / 0.008) ** 2)
    rgb *= (1.0 - np.clip(seam, 0.0, 1.0)[..., None] * 0.45)
    for k in range(4):
        eu = 0.44 + k * 0.068
        ev = 0.72 - k * 0.042
        dist = np.sqrt(((u - eu) / 0.014) ** 2 + ((v - ev) / 0.016) ** 2)
        eyelet = np.exp(-np.maximum(0.0, dist - 0.55) ** 2 * 6.0) * (1.0 - np.exp(-dist * dist * 8.0))
        rgb = rgb * (1.0 - eyelet[..., None] * 0.85) + trim_silver * (eyelet[..., None] * 0.85)

    rgba = np.dstack([np.clip(rgb, 0.0, 1.0), np.ones((size, size), dtype=np.float32)])
    Image.fromarray((rgba * 255.0).astype(np.uint8), "RGBA").save(
        os.path.join(VESPER_TEX, "Vesper_Sneaker.png"), optimize=True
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
    make_vesper_face_sdf()
    make_vesper_toon_ramp()
    make_vesper_face()
    make_vesper_eye_iris()
    make_vesper_hair()
    make_vesper_body()
    make_outfit_fabric_textures()
    make_vesper_sneaker()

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
