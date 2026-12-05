#!/usr/bin/env python3
"""Paint the original Harbor HUD masks at export resolution."""
from pathlib import Path

import numpy as np
from fontTools.pens.basePen import BasePen
from fontTools.svgLib.path import parse_path
from PIL import Image, ImageDraw


OUTPUT = Path(__file__).resolve().parents[1] / "Assets/Resources/HarborHud"
CELL = 128
SAMPLES = 4

# Each glyph has a solid enamel silhouette, openings, and a recessed or beveled inset.
# Atlas order follows ThirdPersonGame.ActionGlyph.
MARKS = (
    (  # Fire: a jacketed projectile crossing two staggered speed cuts.
        "M20 45 L55 45 L69 31 C77 24 86 22 96 24 L94 39 C93 45 91 50 86 55 "
        "L60 81 L17 81 L17 70 L22 70 L22 59 L20 59 Z "
        "M13 34 L49 34 L41 41 L10 41 Z M12 86 L54 86 L44 93 L8 93 Z",
        "M27 62 L47 62 L47 67 L27 67 Z M53 52 L59 46 L69 56 L63 63 Z",
        "M69 37 C76 30 83 28 91 28 L88 36 L79 44 L72 44 Z "
        "M50 71 L61 71 L55 77 L43 77 Z",
    ),
    (  # Aim: locator shroud with four protected adjustment tabs and a floating aperture.
        "M42 11 L60 11 L60 21 L54 21 L54 29 L48 29 L48 21 L42 21 Z "
        "M42 81 L48 81 L48 89 L54 89 L54 81 L60 81 L60 98 L42 98 Z "
        "M12 43 L23 43 L23 49 L31 49 L31 57 L23 57 L23 63 L12 63 Z "
        "M80 43 L91 43 L91 63 L80 63 L80 57 L73 57 L73 49 L80 49 Z "
        "M28 33 L36 25 L42 25 L42 31 L36 31 L34 35 L34 43 L27 43 Z "
        "M62 25 L69 25 L77 33 L77 43 L70 43 L70 35 L66 31 L62 31 Z "
        "M27 65 L34 65 L34 72 L38 77 L42 77 L42 83 L35 83 L27 75 Z "
        "M70 65 L77 65 L77 75 L69 83 L62 83 L62 77 L66 77 L70 72 Z "
        "M51 35 L65 50 L65 56 L51 72 L37 56 L37 50 Z",
        "M51 43 L59 53 L51 63 L43 53 Z",
        "M44 13 L58 13 L58 17 L44 17 Z M14 45 L21 45 L21 50 L14 50 Z "
        "M51 37 L64 50 L60 50 L51 42 L44 50 L39 50 Z",
    ),
    (  # Dash: running boot with an articulated tread and a trailing heel.
        "M37 21 L62 21 L66 45 L75 58 L91 63 Q100 68 98 78 L88 86 L49 86 "
        "L41 81 L27 81 L27 68 L36 59 L35 43 L29 35 Z "
        "M12 47 L31 47 L32 52 L8 52 Z M8 58 L26 58 L21 64 L6 64 Z",
        "M43 34 L59 34 L60 39 L42 39 Z M45 45 L61 45 L63 50 L45 50 Z "
        "M48 56 L66 56 L70 61 L49 61 Z",
        "M53 72 L92 72 L92 77 L86 82 L52 82 L47 79 Z "
        "M31 72 L43 72 L43 77 L31 77 Z M41 24 L58 24 L59 28 L41 28 Z",
    ),
    (  # Stance: lowered operator, knee guard, and ground line.
        "M65 10 C80 10 82 27 70 33 L61 34 L54 28 L53 20 Z "
        "M40 34 L58 34 L65 40 L80 43 L89 38 L96 45 L85 54 L70 54 L56 49 "
        "L47 56 L68 56 Q76 57 75 65 L67 83 L87 83 L93 89 L51 89 L54 69 "
        "L38 76 L21 76 L14 70 L28 53 Z M10 92 L92 92 L95 97 L10 97 Z",
        "M42 42 L49 42 L43 50 L35 54 Z M58 65 L65 63 L62 73 L56 76 Z",
        "M60 21 Q65 17 75 20 L75 25 L60 25 Z M32 57 L41 55 L35 62 L24 67 Z",
    ),
    (  # Jump: angled boot above the launch rail with a detached lift chevron.
        "M11 31 L27 13 L44 13 L44 20 L31 20 L31 34 L23 41 L23 27 L15 36 Z "
        "M39 35 L60 24 L73 43 L85 46 L95 43 L101 52 L99 61 L74 76 "
        "L60 77 L49 70 L46 57 L38 53 Z M22 80 L42 80 L42 86 L20 86 Z "
        "M37 93 L93 93 L93 99 L37 99 Z",
        "M48 41 L62 35 L64 40 L51 47 Z M52 50 L67 42 L70 47 L54 55 Z",
        "M55 62 L66 67 L93 53 L96 57 L74 71 L62 72 L56 68 Z",
    ),
    (  # Reload: beveled magazine silhouette inside an open return arrow.
        "M35 25 L64 25 L64 35 L73 64 L66 80 L41 82 L33 74 L33 48 L28 42 L28 33 Z "
        "M23 18 C34 9 53 6 70 11 C85 15 94 29 97 40 L97 52 L91 57 L78 44 "
        "L83 39 L89 43 C84 27 74 21 68 19 C51 14 39 18 32 22 L25 26 Z "
        "M12 50 L25 57 L21 62 L15 59 C17 74 29 86 43 89 C55 93 67 92 78 84 "
        "L84 90 C69 103 50 104 33 96 C17 88 9 74 8 60 L7 54 Z",
        "M45 35 L53 35 L58 46 L50 46 Z M49 52 L58 52 L62 59 L53 59 Z "
        "M50 65 L61 65 L61 71 L49 73 Z",
        "M35 29 L59 29 L59 34 L35 34 Z M37 75 L65 73 L63 77 L41 79 Z",
    ),
    (  # Reserved technique: a relief-cut energy cell with an inset charge.
        "M36 10 L64 10 L68 18 L80 22 L91 35 L91 71 L81 84 L69 87 L64 95 "
        "L35 95 L31 87 L18 83 L9 71 L9 35 L19 23 L30 19 Z",
        "M37 21 L63 21 L77 31 L81 41 L81 66 L72 76 L63 83 L37 83 L25 75 L19 66 "
        "L19 40 L25 30 Z M12 43 L17 43 L17 63 L12 63 Z M83 43 L88 43 L88 63 L83 63 Z",
        "M51 29 L38 53 L49 53 L45 76 L64 48 L52 48 L57 29 Z M39 13 L62 13 L65 17 L36 17 Z",
    ),
    (  # Reserved changeover: two interlocking identification cards and a transfer arrow.
        "M17 14 L52 14 L63 24 L63 44 L56 49 L56 27 L50 22 L23 22 L17 29 L17 63 "
        "L23 68 L37 68 L37 76 L20 76 L9 66 L9 26 Z "
        "M56 77 L68 77 L68 67 L88 67 L88 45 L83 40 L65 40 L65 32 L87 32 L97 43 L97 72 "
        "L91 79 L75 79 L75 93 L64 93 L51 83 Z "
        "M25 54 Q26 42 36 42 Q47 42 48 54 Z M31 36 Q30 29 37 29 Q44 29 44 36 Q43 41 37 41 Q31 41 31 36 Z "
        "M63 61 Q64 49 74 49 Q84 49 86 61 Z M68 44 Q69 40 74 40 Q80 40 80 45 Q80 50 74 50 Q68 50 68 44 Z",
        "",
        "M19 17 L50 17 L53 20 L17 20 Z M82 74 L92 70 L92 75 L88 77 L80 77 Z",
    ),
)


class PolygonPen(BasePen):
    """Sample vector artwork for the supersampled masks."""

    def __init__(self):
        super().__init__(None)
        self.contours = []
        self.points = []

    def _moveTo(self, point):
        self.points = [point]

    def _lineTo(self, point):
        self.points.append(point)

    def _curveToOne(self, a, b, end):
        start = self.points[-1]
        for step in range(1, 17):
            t = step / 16
            s = 1 - t
            self.points.append(tuple(
                s**3 * p + 3 * s*s*t * q + 3 * s*t*t * r + t**3 * u
                for p, q, r, u in zip(start, a, b, end)
            ))

    def _closePath(self):
        self.contours.append(self.points)
        self.points = []

    def _endPath(self):
        self._closePath()


def mask_for(path, size):
    pen = PolygonPen()
    parse_path(path, pen)
    image = Image.new("L", (size, size))
    draw = ImageDraw.Draw(image)
    scale = size / 112
    for contour in pen.contours:
        draw.polygon([((x + 4) * scale, (y + 3) * scale) for x, y in contour], fill=255)
    return np.asarray(image, dtype=np.float32) / 255


def paint_icon(body, holes, insets):
    size = CELL * SAMPLES
    silhouette = mask_for(body, size) * (1 - mask_for(holes, size))
    detail = mask_for(insets, size)
    alpha = np.maximum(silhouette, detail)
    light = .72 + .28 * np.linspace(1, 0, size)[:, None]
    # The smallest marks use a darker enamel. Their shape remains readable in gray.
    face = np.where(detail > 0, light * .63, light)
    rgb = (np.clip(face, 0, 1) * 255).astype(np.uint8)
    image = Image.fromarray(np.dstack([rgb, rgb, rgb, (alpha * 255).astype(np.uint8)]))
    return image.resize((CELL, CELL), Image.Resampling.LANCZOS)


def paint_bezel():
    size = 256
    axis = (np.arange(size) + .5) * 2 / size - 1
    x, y = np.meshgrid(axis, axis)
    radius = np.hypot(x, y)
    angle = np.arctan2(y, x)
    direction = np.clip(.5 + (-x * .25 - y * .75), 0, 1)
    rim = (radius >= .72) & (radius < .93)
    glint = np.exp(-((radius - .871) / .013)**2)
    shoulder = np.clip(1 - np.abs(radius - .83) * 14, 0, 1)
    brushed = np.cos(radius * 870 + np.sin(angle * 21) * .5) * .016
    gray = np.where(rim, .095 + .185 * shoulder + .34 * direction**3 * glint + brushed, .029)
    outer_lip = np.exp(-((radius - .923) / .009)**2)
    gray += outer_lip * (.10 + .21 * direction)
    gray = np.where((radius > .699) & (radius < .721), .06 + .19 * direction, gray)
    gray = np.where(radius < .687, .12 + .067 * direction + .01 * np.cos((x - y) * 181), gray)
    # Reliefs remain dark against the brushed ring. Avoid a continuous chrome reflection.
    groove = np.abs(np.sin((angle - .63) * 2)) < .15
    gray = np.where(groove & (radius > .752) & (radius < .896), gray * .43, gray)
    micro_notch = (np.abs(np.sin((angle - .44) * 14)) < .22) & (np.cos(angle + 2.35) > .70)
    gray = np.where(micro_notch & (radius > .77) & (radius < .80), gray + .075, gray)
    alpha = np.clip((.988 - radius) * size / 2, 0, 1)
    return Image.fromarray(np.uint8(np.clip(np.dstack([gray * .96, gray, gray * 1.04, alpha]), 0, 1) * 255))


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    atlas = Image.new("RGBA", (CELL * 4, CELL * 2))
    for index, mark in enumerate(MARKS):
        atlas.paste(paint_icon(*mark), (index % 4 * CELL, index // 4 * CELL))
    atlas.save(OUTPUT / "Marks.png", optimize=True)
    paint_bezel().save(OUTPUT / "Bezel.png", optimize=True)


if __name__ == "__main__":
    main()
