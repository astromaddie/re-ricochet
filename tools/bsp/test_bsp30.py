"""Audit a tiny synthetic BSP with no playable map content."""

from pathlib import Path
import struct
from tempfile import TemporaryDirectory
import unittest

import bsp30


ENTITIES = br'''
{
"classname" "worldspawn"
"wad" "D:\old\alpha.wad;/games/beta.wad;"
}
// A point, a brush and a named destination
{"classname" "info_player_deathmatch" "origin" "1 2 3"}
{"classname" "trigger_push" "model" "*1" "target" "dest" "speed" "700"}
{"classname" "info_target" "targetname" "dest"}
{"classname" "light"}
''' + b"\0"
MODELS = (struct.pack("<9f28x", -32, -32, 0, 32, 32, 64, 0, 0, 0)
          + struct.pack("<9f28x", -8, -8, -4, 8, 8, 4, 1, 2, 3))
TEXTURES = (struct.pack("<4i", 3, 16, -1, 56)
            + struct.pack("<16s6I", b"external", 16, 32, 0, 0, 0, 0)
            + struct.pack("<16s6I", b"embedded", 8, 8, 40, 104, 120, 124)
            + bytes(85) + struct.pack("<H", 256) + bytes(768))


def fixture(entities=ENTITIES, textures=TEXTURES, models=MODELS):
    lumps = {0: entities, 2: textures, 3: bytes(36), 7: bytes(20), 14: models}
    header = bytearray(124)
    struct.pack_into("<i", header, 0, 30)
    for i, payload in lumps.items():
        struct.pack_into("<ii", header, 4 + 8 * i, len(header), len(payload))
        header += payload
    return header


class BspTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.path = Path(tmp.name, "input.bsp")

    def read(self, data):
        self.path.write_bytes(data)
        return bsp30.audit(self.path)

    def test_inventory(self):
        data = fixture()
        result = self.read(data)
        self.assertEqual(self.path.read_bytes(), data)
        self.assertEqual(list(self.path.parent.iterdir()), [self.path])
        self.assertEqual(result["wads"], ["alpha.wad", "beta.wad"])
        self.assertEqual(result["world"]["size"], [64, 64, 64])
        self.assertEqual(result["counts"]["faces"], 1)
        self.assertEqual(result["counts"]["vertices"], 3)
        self.assertEqual(result["counts"]["spawns"], 1)
        self.assertEqual(result["counts"]["entities"], 5)
        self.assertEqual(result["classes"]["light"], 1)
        spawn, brush, dest = result["entities"]
        self.assertEqual(spawn["origin"], "1 2 3")
        self.assertEqual(brush["target"], dest["targetname"])
        self.assertEqual(brush["bounds"]["origin"], [1, 2, 3])
        self.assertEqual(brush["bounds"]["size"], [16, 16, 8])
        self.assertEqual(result["counts"]["texture_slots"], 3)
        textures = result["textures"]
        self.assertEqual(textures["missing_indices"], [1])
        self.assertEqual(textures["embedded"][0]["name"], "embedded")
        self.assertEqual(textures["external"][0]["name"], "external")
        self.assertEqual(textures["external"][0]["height"], 32)

    def test_bad_directory(self):
        for offset, value in ((0, 29), (4, -1), (8, 99999999), (20, 124), (32, 1)):
            data = fixture()
            struct.pack_into("<i", data, offset, value)
            with self.assertRaises(ValueError):
                self.read(data)
        with self.assertRaises(ValueError):
            self.read(b"truncated")

    def test_bad_entities_and_models(self):
        for text in (b"", b"{", b'{"classname" "worldspawn" "target"}',
                     ENTITIES.replace(b"*1", b"*2"), ENTITIES.replace(b"*1", b"*-1")):
            with self.assertRaises(ValueError):
                self.read(fixture(entities=text))
        with self.assertRaises(ValueError):
            self.read(fixture(models=struct.pack("<f", float("nan")) + MODELS[4:]))

    def test_bad_texture_tables(self):
        for offset, value in ((0, -1), (4, 1), (12, 16), (80, 0), (92, 99999)):
            data = bytearray(TEXTURES)
            struct.pack_into("<i", data, offset, value)
            with self.assertRaises(ValueError):
                self.read(fixture(textures=data))


if __name__ == "__main__":
    unittest.main()
