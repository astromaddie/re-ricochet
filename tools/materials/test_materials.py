"""Tests use the saved material maps as read-only references."""
import re
import unittest

import numpy as np
from PIL import Image

import generate as g


class SurfaceTests(unittest.TestCase):
    def test_signal_texture_constants(self):
        # The native compiler interprets integer texture literals as bytes.
        # White must be written as 1.0, since 1 produces a nearly black disc.
        text = (g.DESTINATION.parent / "signal.vmat").read_text(encoding="utf-8")
        self.assertRegex(text, r'"F_UNLIT"\s+"1"')
        constants = dict(re.findall(r'"(Texture\w+)"\s+"\[([^\]]+)\]"', text))
        for key, rgb in {
            "TextureColor": (1, 1, 1),
            "TextureNormal": (0.5, 0.5, 1),
            "TextureRoughness": (1, 1, 1),
            "TextureAmbientOcclusion": (1, 1, 1),
        }.items():
            with self.subTest(key=key):
                channels = constants[key].split()
                self.assertEqual(len(channels), 4)
                self.assertTrue(all("." in value for value in channels))
                np.testing.assert_allclose(list(map(float, channels[:3])), rgb, atol=0.002)

    def test_material_bindings(self):
        self.assertEqual(set(g.STYLES), {"solstice", "crucible", "parallax", "frame"})
        expected = {
            "TextureColor": "color", "TextureNormal": "normal", "TextureRoughness": "rough",
            "TextureMetalness": "metal", "TextureAmbientOcclusion": "ao",
        }
        for style in g.STYLES:
            with self.subTest(style=style):
                text = (g.DESTINATION / f"{style}.vmat").read_text(encoding="utf-8")
                self.assertEqual(text, g.material(style))
                self.assertIn('shader "shaders/standard.shader_c"', text)
                self.assertIn("F_METALNESS_TEXTURE 1", text)
                self.assertNotRegex(text, r"F_(TRANSLUCENT|ADDITIVE_BLEND|ALPHA_TEST|UNLIT)")
                bindings = dict(re.findall(r'(Texture\w+) "([^"]+)"', text))
                self.assertEqual(bindings, {key: f"materials/arenas/{style}_{suffix}.png"
                                            for key, suffix in expected.items()})

    def test_rebuild_matches_pngs(self):
        for style, build in g.STYLES.items():
            maps = build()
            self.assertEqual(set(maps), set(g.CHANNELS))
            size = 512 if style == "frame" else 1024
            for channel, field in maps.items():
                with self.subTest(style=style, channel=channel):
                    self.assertTrue(np.isfinite(field).all())
                    with Image.open(g.DESTINATION / f"{style}_{channel}.png") as source:
                        self.assertEqual(source.size, (size, size))
                        self.assertEqual(source.mode, "RGB" if channel in ("color", "normal") else "L")
                        # Allow one quantization step for platform differences in math functions.
                        np.testing.assert_allclose(g.pixels(field), np.asarray(source), rtol=0, atol=1)

    def test_seams_and_normals(self):
        for style in g.STYLES:
            for channel in g.CHANNELS:
                with self.subTest(style=style, channel=channel):
                    with Image.open(g.DESTINATION / f"{style}_{channel}.png") as source:
                        data = np.asarray(source, np.float32)
                    # The gap across a wrap should be comparable to ordinary adjacent samples.
                    # Duplicating the last row or column would flatten the pattern at tile joins.
                    for axis in (0, 1):
                        diff = abs(data - np.roll(data, 1, axis))
                        edge = np.moveaxis(diff, axis, 0).reshape(len(data), -1).mean(axis=1)
                        self.assertLessEqual(edge[0], np.percentile(edge[1:], 99) + 1)
                    if channel == "normal":
                        directions = data / 127.5 - 1
                        self.assertGreater(directions[..., 2].min(), 0)
                        lengths = np.linalg.norm(directions, axis=2)
                        np.testing.assert_allclose(lengths, 1, atol=0.007)

    def test_height_derivatives_wrap_both_axes(self):
        height = np.zeros((6, 6), np.float32)
        height[0, 0] = 1
        encoded = g.normals(height)
        self.assertLess(encoded[0, -1, 0], 0.5)
        self.assertGreater(encoded[0, 1, 0], 0.5)
        self.assertLess(encoded[-1, 0, 1], 0.5)
        self.assertGreater(encoded[1, 0, 1], 0.5)
        np.testing.assert_array_equal(encoded[2, 2], [0.5, 0.5, 1])


if __name__ == "__main__":
    unittest.main()
