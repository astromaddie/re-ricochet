"""Generate the Re:Ricochet deck and wall materials from periodic fields, with no input art."""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image

DESTINATION = Path(__file__).resolve().parents[2] / "Assets/materials/arenas"
CHANNELS = {
    "color": "TextureColor",
    "normal": "TextureNormal",
    "rough": "TextureRoughness",
    "metal": "TextureMetalness",
    "ao": "TextureAmbientOcclusion",
}
ROOT2 = np.float32(np.sqrt(2))


def repeat(x, period):
    """Signed coordinate relative to the closest repeat center."""
    return (x + period / 2) % period - period / 2


def smooth(x, lo, hi):
    a = np.clip((x - lo) / (hi - lo), 0, 1)
    return a * a * (3 - 2 * a)


def box(x, y, half_width, half_height, radius=0):
    """Signed distance to a rounded rectangular cutout."""
    a = abs(x) - half_width + radius
    b = abs(y) - half_height + radius
    return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - radius


def noise(rng, size, nx, ny):
    """Interpolate a grid of random values across a torus, in two separable passes."""
    field = rng.uniform(-1, 1, (ny, nx)).astype(np.float32)
    for count in (nx, ny):
        p = np.arange(size, dtype=np.float32) * count / size
        i = p.astype(np.int32)
        t = smooth(p % 1, 0, 1)
        field = (field[:, i] * (1 - t) + field[:, (i + 1) % count] * t).T
    return field


def normals(height):
    # s&box Bitmap.HeightmapToNormalMap uses minus right-left and minus bottom-top.
    # Sample the opposite edge instead of clamping the height at the UV boundary.
    x = (np.roll(height, 1, 1) - np.roll(height, -1, 1)) * 0.5
    y = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * 0.5
    length = np.sqrt(x * x + y * y + 1)
    return 0.5 + 0.5 * np.stack((x, y, np.ones_like(x)), axis=-1) / length[..., None]


class Plate:
    def __init__(self, size, seed, color, roughness, metalness):
        self.color = np.empty((size, size, 3), np.float32)
        self.color[:] = color
        self.height = np.zeros((size, size), np.float32)
        self.rough = np.full_like(self.height, roughness)
        self.metal = np.full_like(self.height, metalness)
        axis = np.arange(size, dtype=np.float32) + 0.5 - size / 2
        self.x, self.y = np.meshgrid(axis, axis)
        rng = np.random.default_rng(seed)
        self.mottle = (noise(rng, size, 8, 8) * 0.56 + noise(rng, size, 27, 27) * 0.28
                       + noise(rng, size, 108, 108) * 0.16)
        self.brush = noise(rng, size, 9, size)
        self.grain = noise(rng, size, size, size)

    def layer(self, distance, color, height, roughness, metalness, bevel=1.6):
        """Blend a raised or inset part into all material channels along its bevel."""
        mask = smooth(distance, bevel, -bevel)
        self.color += (np.asarray(color, np.float32) - self.color) * mask[..., None]
        self.height += (height - self.height) * mask
        self.rough += (roughness - self.rough) * mask
        self.metal += (metalness - self.metal) * mask

    def fastener(self, x, y, radius):
        hole = np.hypot(x, y)
        self.layer(hole - radius, (38, 47, 58), -1.1, 0.56, 0.28, 1.0)
        self.layer(hole - radius * 0.73, (142, 153, 160), 0.25, 0.29, 0.83, 0.8)
        socket = np.maximum(abs(x), abs(x) * 0.5 + abs(y) * 0.866)
        self.layer(socket - radius * 0.32, (37, 43, 54), -1.2, 0.45, 0.28, 0.8)

    def finish(self, wear, grain, vertical=False):
        brush = self.brush.T if vertical else self.brush
        # Long tool marks affect sheen more than pigment. A shallow cavity term
        # darkens recesses under ambient light without baking a light direction.
        self.color += (self.mottle * wear + (brush + self.grain) * grain)[..., None]
        self.height += grain * (0.013 * self.grain + 0.023 * brush)
        self.rough += 0.052 * self.mottle + 0.018 * brush + 0.01 * self.grain
        ao = np.ones_like(self.height)
        for step, scale in ((2, 0.19), (7, 0.11)):
            for axis in (0, 1):
                for sign in (-1, 1):
                    neighbor = np.roll(self.height, sign * step, axis)
                    ao -= 0.25 * scale * np.maximum(neighbor - self.height, 0)
        return {
            "color": self.color / 255,
            "normal": normals(self.height),
            "rough": self.rough,
            "metal": self.metal,
            "ao": np.maximum(ao, 0.28),
        }


def solstice():
    """A circular solar collector hub, surrounded by four salt-resistant ceramic covers."""
    p = Plate(1024, 51, (110, 135, 138), 0.45, 0.54)
    x, y = abs(p.x), abs(p.y)
    a, b = np.maximum(x, y), np.minimum(x, y)
    radius = np.hypot(x, y)
    u, v = (a + b) / ROOT2, (a - b) / ROOT2
    teal = (63, 159, 150)
    # Radiused panel seams and a milled double inlay on each quadrant.
    edge = np.maximum.reduce((a - 505, u - 654, 3 - b, 260 - radius))
    p.layer(edge, (210, 206, 187), 2.2, 0.46, 0.02, 3.4)
    p.layer(np.maximum(edge + 9, radius - 307), (170, 200, 185), 2.1, 0.40, 0.06)
    p.layer(np.maximum(edge + 12, abs(radius - 282) - 5), teal, 1.3, 0.28, 0.33)
    p.layer(np.maximum(edge + 12, abs(radius - 296) - 1.4), teal, 1.8, 0.34, 0.25, 0.9)
    p.layer(np.maximum.reduce((a - 477, u - 610, 211 - b, 352 - radius)),
            (227, 222, 203), 2.7, 0.39, 0.04, 2.4)
    # Recessed air slots and stainless captive bolts, clear of the painted launch lanes.
    p.layer(box(u - 505, v, 42, 60, 14), (173, 184, 173), 1.7, 0.48, 0.18)
    p.layer(box(u - 505, v, 33, 50, 10), (74, 115, 116), 0.4, 0.52, 0.26)
    p.layer(np.maximum(box(u - 505, v, 29, 44, 7), abs(repeat(u - 505, 10)) - 3),
            (193, 210, 198), 1.9, 0.31, 0.46, 0.9)
    p.fastener(a - 453, b - 239, 9)
    p.fastener(a - 247, b - 172, 6)
    # Central plate with an interrupted etched scale around the spindle.
    p.layer(radius - 253, (234, 228, 211), 2.5, 0.39, 0.04, 3)
    p.layer(abs(radius - 222) - 1.4, (140, 173, 161), 1.8, 0.40, 0.18, 1)
    phase = np.arctan2(b, a) * (48 / np.pi)
    p.layer(np.maximum(abs(radius - 211) - 4, abs(repeat(phase, 1)) * 14 - 1.2),
            (97, 152, 146), 1.9, 0.39, 0.25, 0.8)
    p.layer(radius - 100, (206, 213, 196), 2.0, 0.46, 0.08)
    p.layer(abs(radius - 89) - 2.5, teal, 1.6, 0.28, 0.36)
    p.layer(radius - 83, (227, 224, 209), 2.2, 0.34, 0.04)
    p.fastener(a - 61, b, 6)
    return p.finish(wear=9, grain=1.5)


def crucible():
    """Staggered six-sided steel castings with copper rails and louvered vents."""
    p = Plate(1024, 78, (39, 42, 48), 0.73, 0.20)
    # Two offset lattices produce thirty complete cells per repeat.
    width = 1024 / 5
    def grid(shift):
        return (repeat(p.x / 1024 * 5 + shift, 1) * width,
                repeat(p.y / 1024 * 3 + shift, 1) * (width * np.sqrt(3.0)))
    x0, y0 = grid(0)
    x1, y1 = grid(0.5)
    alternate = x1*x1 + y1*y1 < x0*x0 + y0*y0
    x, y = np.where(alternate, x1, x0), np.where(alternate, y1, y0)
    x = np.where(alternate, -x, x)
    a, b = abs(x), abs(y)
    edge = np.maximum(a, a * 0.5 + b * 0.8660254) - width / 2
    p.layer(edge + 4, (132, 136, 139), 2.2, 0.36, 0.79, 2.8)
    p.layer(edge + 9, (80, 88, 98), 3.3, 0.50, 0.41, 2.8)
    p.layer(edge + 15, (39, 45, 53), 1.5, 0.65, 0.27)
    p.layer(edge + 19, (99, 107, 115), 3.8, 0.45, 0.49, 2.1)
    p.layer(edge + 23, (83, 91, 100), 4.2, 0.47, 0.39)
    # Broken copper strips, partly oxidized at their ends.
    copper = np.maximum.reduce((abs(edge + 12) - 3.5, 47 - b, a - 62))
    p.layer(copper, (200, 119, 73), 3.0, 0.33, 0.84, 1)
    p.layer(np.maximum(copper, 48 - a - p.mottle * 28), (70, 134, 126), 3.1, 0.63, 0.28)
    p.fastener(a - 68, b - 30, 6.5)
    # Air gaps have a secondary, deeper row of fins. Alternate the direction of the milling.
    slots = box(x + y * 0.34, repeat(y, 20), 39, 5.5, 4)
    slots = np.maximum(slots, b - 48)
    p.layer(slots - 2, (122, 127, 129), 4.0, 0.33, 0.74, 1)
    p.layer(slots, (28, 30, 37), -0.5, 0.65, 0.18, 2.5)
    p.layer(np.maximum(slots + 1.6, abs(repeat(x - 0.2*y, 9)) - 1.8),
            (90, 65, 57), 0.3, 0.59, 0.52, 0.85)
    oxidation = smooth(p.mottle + 0.14*p.grain, 0.26, 0.62)
    p.color += oxidation[..., None] * np.array([34, -2, -19], np.float32)
    p.rough += oxidation * 0.16
    return p.finish(wear=18, grain=4)


def parallax():
    """Laminated blue optical plates, violet tangent lines and fiducial marks."""
    p = Plate(1024, 104, (75, 96, 136), 0.46, 0.41)
    u, v = repeat(p.x + p.y, 512) / ROOT2, repeat(p.y - p.x, 512) / ROOT2
    x, y = abs(u), abs(v)
    a, b = np.maximum(x, y), np.minimum(x, y)
    edge = np.maximum(a - 178, (a + b - 307) / ROOT2)
    p.layer(edge, (195, 222, 234), 2.2, 0.23, 0.14, 2.5)
    p.layer(edge + 6, (133, 172, 204), 2.4, 0.30, 0.26)
    p.layer(edge + 9, (174, 203, 225), 2.9, 0.27, 0.10)
    # Faint angular color separation under the top coat. No painted lighting or transparency.
    phase = (u + 0.35*v) / 87 + p.mottle * 0.25
    facets = (smooth(x - y, -2, 2) - 0.5) * smooth(-edge, 10, 45)
    tint = np.sin(phase * np.pi) * smooth(-edge, 11, 15)
    p.color += facets[..., None] * np.array([19, 12, 7], np.float32)
    p.color += tint[..., None] * np.array([6, -4, 4], np.float32)
    p.rough += facets * 0.06
    # The racetrack is split into four offset blades with rotational symmetry.
    along = np.where(x >= y, v * np.sign(u), -u * np.sign(v))
    band = box(a - 145, along - 25, 7, 78, 3)
    p.layer(band - 2.2, (119, 137, 183), 1.9, 0.36, 0.42, 1.2)
    p.layer(band, (132, 105, 208), 2.6, 0.23, 0.38, 1.2)
    p.layer(box(a - 145, along - 36, 1.2, 59, 1), (210, 189, 247), 2.7, 0.24, 0.16, 0.9)
    p.layer(np.maximum(box(a - 145, along + 86, 5, 20), abs(repeat(along + 86, 9)) - 1.5),
            (112, 91, 171), 2.35, 0.31, 0.28, 0.8)
    p.layer(np.maximum(a - 117, (x + y - 202) / ROOT2), (158, 186, 218), 2.7, 0.28, 0.20)
    p.layer(np.maximum(a - 115, (x + y - 200) / ROOT2), (190, 215, 235), 2.85, 0.20, 0.07)
    # Concentric fine rulings in the polish only, plus captive expansion joints.
    p.rough += smooth(107-a, 0, 5) * (0.02 * np.cos(np.hypot(x, y)*0.8) + p.mottle * 0.05)
    joint = (x + y - 321) / ROOT2
    p.layer(-joint, (135, 153, 190), 1.4, 0.35, 0.62, 1)
    p.layer(6 - joint, (111, 99, 170), 2.1, 0.23, 0.26)
    p.fastener(181 - x, 181 - y, 8)
    return p.finish(wear=5, grain=0.95)


def frame():
    """Fluted anodized wall with reinforced ends and flush retaining bars."""
    p = Plate(512, 392, (36, 42, 57), 0.64, 0.29)
    x, y = abs(p.x), abs(p.y)
    flutes = abs(repeat(p.x + 16, 32))
    p.layer(box(flutes, y, 12, 237, 8), (76, 87, 103), 3.1, 0.46, 0.52, 3.6)
    p.layer(box(flutes, y, 7, 232, 6), (65, 75, 93), 3.4, 0.51, 0.48)
    p.layer(box(x-216, y, 22, 252, 7), (22, 30, 42), 2.0, 0.61, 0.32)
    p.layer(box(x-216, y, 18, 248, 5), (85, 96, 110), 4.4, 0.47, 0.56, 2.0)
    p.layer(box(x-216, y, 13, 212, 6), (55, 66, 80), 3.3, 0.53, 0.49)
    p.layer(box(x-216, y, 2, 184, 2), (99, 112, 121), 3.8, 0.42, 0.64)
    p.fastener(x - 216, y - 230, 8)
    p.layer(box(x, y - 187, 188, 20, 8), (46, 53, 66), 3.5, 0.61, 0.45, 1.8)
    p.layer(box(x, y - 187, 183, 16, 6), (89, 98, 113), 5.4, 0.39, 0.62)
    p.fastener(x - 165, y - 187, 7)
    p.layer(box(x, y - 187, 120, 4, 4), (51, 58, 74), 4.0, 0.4, 0.42)
    return p.finish(wear=10, grain=2, vertical=True)


STYLES = {f.__name__: f for f in (solstice, crucible, parallax, frame)}


def material(name):
    fields = [
        "Layer0", "{", '    shader "shaders/standard.shader_c"',
        "    F_METALNESS_TEXTURE 1", '    g_flModelTintAmount "1.000"',
        '    g_vColorTint "[1 1 1 0]"', '    g_vTexCoordScale "[1 1]"',
    ]
    for suffix, key in CHANNELS.items():
        fields.append(f'    {key} "materials/arenas/{name}_{suffix}.png"')
    return "\n".join([*fields, "}", ""])


def pixels(values):
    return np.rint(np.clip(values, 0, 1) * 255).astype(np.uint8)


def generate(name, folder):
    folder.mkdir(parents=True, exist_ok=True)
    for channel, field in STYLES[name]().items():
        Image.fromarray(pixels(field)).save(folder / f"{name}_{channel}.png")
    (folder / f"{name}.vmat").write_text(material(name), encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=DESTINATION)
    parser.add_argument("--style", choices=STYLES, help="regenerate one set instead of all four")
    args = parser.parse_args()
    for style in [args.style] if args.style else STYLES:
        generate(style, args.output)
        print(f"Wrote {style} to {args.output}")
