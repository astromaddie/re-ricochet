"""Verify the shipped WAD masks and spill light placement in texture space."""
import json
from pathlib import Path
import unittest

import numpy as np
from PIL import Image


CLASSIC = Path(__file__).resolve().parents[2] / "Assets" / "classic"
MATERIALS = CLASSIC / "materials"
DECKS = ["disc_dual1"] + [f"disc_{hue}{i}" for hue in ("red", "blue") for i in range(1, 4)]
GOLD = ["arrow1", "squareyel", "trim_yellow1", "bumper1"] + [
    f"anim_{i}{name}" for i in range(8) for name in ("arrow1", "square1")
]
PADS = DECKS + ["squarered", "squareblue", "trim_red1", "trim_blue1"]


def pixels(name):
    with Image.open(MATERIALS / f"{name}.png") as image:
        return np.asarray(image.convert("RGB"))


def uv_at(surface, point):
    """Interpolate the original BSP texture coordinates on the top-facing triangle."""
    vertices = np.array(surface["Vertices"]).reshape(-1, 12)
    for triangle in vertices[np.array(surface["Indices"]).reshape(-1, 3)]:
        if triangle[0, 5] < 0.99 or abs(triangle[0, 2] - point[2]) > 0.001:
            continue
        xy = triangle[:, :2]
        if np.any(point[:2] < xy.min(axis=0)) or np.any(point[:2] > xy.max(axis=0)):
            continue
        weights = np.linalg.solve(np.vstack([xy.T, np.ones(3)]), [*point[:2], 1])
        if weights.min() >= -1e-5:
            return (weights @ triangle[:, 10:12]) % 1
    return None


class NeonTests(unittest.TestCase):
    def test_neon_masks(self):
        for name in PADS + GOLD:
            with self.subTest(name=name):
                material = (MATERIALS / f"{name}.vmat").read_text()
                self.assertIn('"shaders/ricochet_neon.shader_c"', material)
                self.assertIn(f'"TextureColor" "classic/materials/{name}_emit.png"', material)
                self.assertEqual('"g_flGold" "1.000000"' in material, name in GOLD)
                source, mask = pixels(name), pixels(name + "_emit")
                dark = (source.max(axis=2) <= 16) | (source.max(axis=2) == source.min(axis=2))
                self.assertFalse(mask[dark].any())
                active = mask.any(axis=2)
                self.assertTrue(active.any())
                np.testing.assert_array_equal(mask[active], source[active])

    def test_gold_animation(self):
        for suffix in ("arrow1", "square1"):
            frames = set()
            for i in range(8):
                name = f"anim_{i}{suffix}"
                mask = pixels(name + "_emit")
                r, g, b = mask.transpose(2, 0, 1)
                active = r > 0
                self.assertTrue((np.minimum(r, g)[active] > b[active]).all())
                # The moving pale highlights must survive the colour cutoff.
                self.assertGreater(b.max(), 130)
                if suffix == "arrow1":
                    # The triangle centroid lies two thirds of the way down the tile.
                    self.assertFalse(mask[38:46, 28:36].any(), name)
                frames.add(mask.tobytes())
            self.assertEqual(len(frames), 8)

    def test_modern_strokes(self):
        for name in DECKS:
            mask = pixels(name + "_emit")
            for hue, x, y, channel in [("red", 74, 137, 0), ("blue", 194, 112, 2)]:
                if name == "disc_dual1" or hue in name:
                    self.assertGreater(mask[y, x, channel], 220, name)

    def test_classic_spill_on_matching_colour(self):
        for name in ("rc_arena", "rc_deathmatch", "rc_deathmatch2"):
            data = json.loads((CLASSIC / f"{name}.json").read_text())
            faces = [s for s in data["Surfaces"] if s["Frames"][0] in DECKS]
            self.assertTrue(data["Lights"])
            for x, y, z, red in data["Lights"]:
                with self.subTest(map=name, x=x, y=y):
                    for surface in faces:
                        uv = uv_at(surface, np.array([x, y, z - 18]))
                        if uv is None:
                            continue
                        mask = pixels(surface["Frames"][0] + "_emit")
                        u, v = (uv * 256).astype(int)
                        self.assertGreater(mask[v, u, 0 if red else 2], 220)
                        break
                    else:
                        self.fail("Light is not above a deck")
