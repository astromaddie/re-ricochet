"""Synthetic WADs and independent checks of the emitted PNG payloads."""

import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
import unittest
import zlib

import wad3


def texture(name=b"panel", colors=256):
    header = struct.pack("<16s6I", name, 16, 16, 40, 296, 360, 376)
    indices = bytes(range(256)) + bytes(64 + 16 + 4)
    rgb = b"".join(bytes((i, 255 - i, 12)) for i in range(colors))
    return header + indices + struct.pack("<H", colors) + rgb + b"\0\0"


def archive(*entries):
    data, table = bytearray(), bytearray()
    for i, (payload, kind, compression) in enumerate(entries):
        table += struct.pack("<iiiBB2x16s", 12 + len(data), len(payload), len(payload),
                             kind, compression, f"label{i}".encode())
        data += payload
    return struct.pack("<4sii", b"WAD3", len(entries), len(data) + 12) + data + table


class WadTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.assets = Path(tmp.name, "Assets")
        self.assets.mkdir()
        self.wad = Path(tmp.name, "CON.wad")

    def read_png(self, path, mode):
        data = path.read_bytes()
        self.assertEqual(data[:8], b"\x89PNG\r\n\x1a\n")
        offset = 8
        compressed = bytearray()
        while offset < len(data):
            size, kind = struct.unpack_from(">I4s", data, offset)
            end = offset + size + 8
            self.assertEqual(zlib.crc32(data[offset + 4:end]), struct.unpack_from(">I", data, end)[0])
            body = data[offset + 8:end]
            if kind == b"IHDR":
                self.assertEqual(struct.unpack(">IIBBBBB", body), (16, 16, 8, mode, 0, 0, 0))
            if kind == b"IDAT":
                compressed += body
            offset = end + 4
        self.assertEqual(kind, b"IEND")
        return zlib.decompress(compressed)

    def test_scan_and_export(self):
        self.wad.write_bytes(archive((texture(b"{mask"), 67, 0), (texture(), 67, 0),
                                     (b"opaque", 66, 0), (b"packed", 67, 1)))
        report = wad3.process(self.wad)
        self.assertFalse(list(self.assets.iterdir()))
        self.assertEqual(len(report["skipped"]), 2)
        self.assertEqual(wad3.process(self.wad, self.assets), report)
        masked, plain = report["textures"]
        self.assertEqual(masked["name"], "label0")
        self.assertEqual(masked["miptex"], "{mask")
        for entry in (masked, plain):
            mat = self.assets / entry["material"]
            vm = mat.read_text()
            self.assertEqual(json.loads((mat.parent / "manifest.json").read_text()), report)
            self.assertIn('shader "shaders/standard.shader_c"', vm)
            tex = entry["material"][:-5]
            self.assertIn(f'TextureColor "{tex}_color.png"', vm)
            rgba = self.read_png(self.assets / f"{tex}_color.png", 6)
            self.assertEqual(len(rgba), 16 * 65)
            self.assertEqual(rgba[:5], bytes((0, 0, 255, 12, 255)))
            self.assertEqual(rgba[-4:], bytes((255, 0, 12, 0 if entry == masked else 255)))
            mask = self.assets / f"{tex}_trans.png"
            if entry == masked:
                self.assertIn('F_ALPHA_TEST "1"', vm)
                self.assertIn(f'TextureTranslucency "{tex}_trans.png"', vm)
                self.assertEqual(self.read_png(mask, 0), (b"\0" + b"\xff" * 16) * 15
                                 + b"\0" + b"\xff" * 15 + b"\0")
            else:
                self.assertNotIn("F_ALPHA_TEST", vm)
                self.assertFalse(mask.exists())
        with self.assertRaises(FileExistsError):
            wad3.process(self.wad, self.assets)

    def test_names_do_not_escape_or_collide(self):
        self.wad.write_bytes(archive(*[(texture(name), 67, 0)
                                       for name in (b"../CON", b"con", b'C:\\.."\n', b"/", b"\xff")]))
        report = wad3.process(self.wad, self.assets)
        paths = {entry["material"] for entry in report["textures"]}
        self.assertEqual(len(paths), 5)
        for path in paths:
            self.assertRegex(path, r"^materials/imported_wad/wad_con/t[0-9]+_[a-z0-9_]+\.vmat$")
            self.assertTrue((self.assets / path).is_file())

    def test_malformed_texture_aborts_before_writes(self):
        bad = bytearray(texture())
        struct.pack_into("<I", bad, 28, 50)  # second mip overlaps the first
        for payload in (bad, b"short", texture()[:-10], texture(colors=1)):
            self.wad.write_bytes(archive((texture(), 67, 0), (payload, 67, 0)))
            with self.assertRaisesRegex(ValueError, "entry 1"):
                wad3.process(self.wad, self.assets)
            self.assertFalse(list(self.assets.iterdir()))

    def test_container_bounds(self):
        for data in (b"WAD3", struct.pack("<4sii", b"WAD2", 0, 12),
                     struct.pack("<4sii", b"WAD3", 99999, 12),
                     struct.pack("<4sii", b"WAD3", 1, -1),
                     struct.pack("<4sii", b"WAD3", 1, 12) + struct.pack("<iiiBB2x16s", 4, 10, 10, 67, 0, b"a")):
            self.wad.write_bytes(data)
            with self.assertRaises(ValueError):
                wad3.process(self.wad)

    def test_symlink_guard(self):
        self.wad.write_bytes(archive((texture(), 67, 0)))
        try:
            (self.assets / "materials").symlink_to(self.assets.parent, target_is_directory=True)
        except OSError:
            self.skipTest("symlink creation unavailable")
        with self.assertRaisesRegex(ValueError, "symlink"):
            wad3.process(self.wad, self.assets)


if __name__ == "__main__":
    unittest.main()
