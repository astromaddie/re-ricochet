"""Small synthetic tests for the classic importer. No game data required."""

from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from zipfile import ZIP_DEFLATED, ZipFile

if __package__:
    from . import import_levels, materials
else:
    import import_levels
    import materials


class ImportTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.inputs = self.root / "in"
        self.archive = self.root / "source.zip"
        self.output = self.root / "out"
        self.data = {name: name.encode() for name in import_levels.LIMITS}

    def write_zip(self):
        with ZipFile(self.archive, "w", compression=ZIP_DEFLATED) as package:
            for name, data in self.data.items():
                package.writestr("ricochet/" + name, data)
            package.writestr("ricochet/../../unexpected.txt", b"ignored")
            package.writestr("ricochet/cached.wad", b"ignored")

    def test_allowlist_and_folder(self):
        self.write_zip()
        import_levels.gather(self.archive, self.inputs)
        import_levels.gather(self.inputs, self.output)
        for directory in (self.inputs, self.output):
            actual = {p.relative_to(directory).as_posix(): p.read_bytes()
                      for p in directory.rglob("*") if p.is_file()}
            self.assertEqual(actual, self.data)
        self.assertFalse((self.root / "unexpected.txt").exists())

    def test_oversized_compressed_member(self):
        key = "gfx/env/discdn.tga"
        self.data[key] = bytes(import_levels.LIMITS[key] + 1)
        self.write_zip()
        with self.assertRaisesRegex(ValueError, "Invalid size"):
            import_levels.gather(self.archive, self.inputs)

    def test_failed_conversion_preserves_output(self):
        self.output.mkdir()
        existing = self.output / "layouts.json"
        existing.write_bytes(b"existing")
        self.write_zip()
        with self.assertRaises(ValueError):
            import_levels.build(self.archive, self.output)
        self.assertEqual(existing.read_bytes(), b"existing")
        self.assertEqual(list(self.output.iterdir()), [existing])

    def test_missing_bsp(self):
        del self.data["maps/rc_arena.bsp"]
        self.write_zip()
        with self.assertRaisesRegex(ValueError, "rc_arena"):
            import_levels.gather(self.archive, self.inputs)

    def test_material_names_and_cycles(self):
        self.assertEqual(materials.frames("+7ARROW1"), [f"anim_{i}arrow1" for i in range(8)])
        self.assertEqual(materials.frames("+ADISCBUT1"), ["anim_adiscbut1"])
        self.assertEqual(materials.frames("{blue"), ["mask_blue"])
        self.assertEqual(materials.frames("DISC_DUAL1"), ["disc_dual1"])
        with self.assertRaises(ValueError):
            materials.slug("../outside")

    def test_gold_emission(self):
        colours = [(255, 255, 204), (242, 180, 24), (0, 0, 0), (14, 12, 0),
                   (220, 220, 220), (255, 0, 0), (10, 150, 255), (0, 240, 0)]
        mask = materials.emission_palette([bytes(c) for c in zip(*colours)], gold=True)
        self.assertEqual(list(zip(*mask))[:len(colours)], colours[:2] + [(0, 0, 0)] * 6)

    def test_emission_keeps_hues_and_excludes_grey(self):
        palette = [bytes((255, 14, 180)), bytes((25, 116, 180)), bytes((25, 255, 180))]
        channels = materials.emission_palette(palette, gold=False)
        self.assertEqual([tuple(c[:3]) for c in channels], [(255, 14, 0), (25, 116, 0), (25, 255, 0)])


if __name__ == "__main__":
    unittest.main()
