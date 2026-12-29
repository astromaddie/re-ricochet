#!/usr/bin/env python3
"""Inspect a local GoldSrc WAD3 or create editable materials for s&box."""

import argparse
import json
from pathlib import Path
import re
import struct
from tempfile import TemporaryDirectory
import zlib

HEADER = struct.Struct("<4sii")
ENTRY = struct.Struct("<iiiBB2x16s")
MIPTEX = struct.Struct("<16s6I")
MAX_BYTES = 256 * 1024 * 1024
MAX_ENTRIES = 16384
MAX_SIDE = 4096


def read_name(field):
    return field.partition(b"\0")[0].decode("latin-1")


def slug(name):
    # Prefix the result separately so even names like CON are safe on Windows.
    return re.sub("[^a-z0-9]+", "_", name.lower()).strip("_")[:48] or "unnamed"


def directory(data):
    if len(data) < HEADER.size:
        raise ValueError("incomplete WAD header")
    magic, count, offset = HEADER.unpack_from(data)
    if magic != b"WAD3":
        raise ValueError("expected a GoldSrc WAD3 archive")
    end = offset + count * ENTRY.size
    if not 0 <= count <= MAX_ENTRIES or offset < HEADER.size or end > len(data):
        raise ValueError("invalid WAD directory bounds or too many entries")
    ranges = [(0, HEADER.size), (offset, end)]
    entries = []
    for i in range(count):
        start, size, raw, kind, compression, name = ENTRY.unpack_from(data, offset + ENTRY.size * i)
        if min(start, size, raw) < 0 or start + size > len(data):
            raise ValueError(f"entry {i}: invalid lump bounds")
        if size:
            ranges.append((start, start + size))
        entries.append((start, size, raw, kind, compression, read_name(name)))
    ranges.sort()
    if any(a[1] > b[0] for a, b in zip(ranges, ranges[1:])):
        raise ValueError("overlapping WAD directory, header or lumps")
    return entries


def decode_texture(lump):
    if len(lump) < MIPTEX.size:
        raise ValueError("incomplete miptex header")
    field, width, height, *offsets = MIPTEX.unpack_from(lump)
    if any(n < 8 or n > MAX_SIDE or n % 8 for n in (width, height)):
        raise ValueError(f"unsupported texture dimensions {width}x{height}")
    end = MIPTEX.size
    for level, offset in enumerate(offsets):
        if offset < end:
            raise ValueError(f"missing or overlapping mip level {level}")
        end = offset + (width >> level) * (height >> level)
    if end + 2 > len(lump):
        raise ValueError("incomplete mip data or missing palette")
    colors, = struct.unpack_from("<H", lump, end)
    if not 1 <= colors <= 256 or end + 2 + colors * 3 > len(lump):
        raise ValueError("invalid or truncated RGB palette")
    palette = bytes(lump[end + 2:end + 2 + colors * 3])
    pixels = lump[offsets[0]:offsets[0] + width * height]
    if colors < 256 and max(pixels) >= colors:
        raise ValueError("pixel outside palette")
    return read_name(field), width, height, pixels, palette


def chunk(kind, data):
    return (struct.pack(">I", len(data)) + kind + data
            + struct.pack(">I", zlib.crc32(data, zlib.crc32(kind))))


def write_png(path, width, height, pixels, channels):
    # Each channel is a lookup table indexed by the original palette index.
    stride = len(channels)
    header = struct.pack(">IIBBBBB", width, height, 8, 6 if stride == 4 else 0, 0, 0, 0)
    row = bytearray(1 + stride * width)  # PNG filter 0 (None)
    compressor = zlib.compressobj()
    with path.open("xb") as file:
        file.write(b"\x89PNG\r\n\x1a\n")
        file.write(chunk(b"IHDR", header))
        for y in range(height):
            indices = bytes(pixels[y * width:(y + 1) * width])
            for index, table in enumerate(channels):
                row[1 + index::stride] = indices.translate(table)
            block = compressor.compress(row)
            if block:
                file.write(chunk(b"IDAT", block))
        file.write(chunk(b"IDAT", compressor.flush()))
        file.write(chunk(b"IEND", b""))


def write_material(folder, material, width, height, pixels, palette, masked):
    path = material.removesuffix(".vmat")
    name = Path(path).name
    rgb = [palette[i::3].ljust(256, b"\0") for i in range(3)]
    alpha = b"\xff" * 255 + (b"\0" if masked else b"\xff")
    write_png(folder / f"{name}_color.png", width, height, pixels, rgb + [alpha])
    lines = [
        "Layer0", "{", '    shader "shaders/standard.shader_c"',
        f'    TextureColor "{path}_color.png"',
    ]
    if masked:
        write_png(folder / f"{name}_trans.png", width, height, pixels, [alpha])
        lines += [
            '    F_ALPHA_TEST "1"', '    g_flAlphaTestReference "0.500"',
            f'    TextureTranslucency "{path}_trans.png"',
        ]
    (folder / f"{name}.vmat").write_text("\n".join(lines + ["}", ""]), encoding="utf-8")


def process(source, assets=None):
    with source.open("rb") as file:
        data = memoryview(file.read(MAX_BYTES + 1))
    if len(data) > MAX_BYTES:
        raise ValueError("archive exceeds 256 MiB")
    entries = directory(data)
    root = Path("materials", "imported_wad", "wad_" + slug(source.stem))
    textures, skipped = [], []
    manifest = {"source": source.name, "textures": textures, "skipped": skipped}
    decoded = []
    for i, (start, size, raw, kind, compression, name) in enumerate(entries):
        if kind != 0x43 or compression:
            skipped.append({"index": i, "name": name, "type": kind, "compression": compression})
            continue
        if size != raw:
            raise ValueError(f"entry {i}: inconsistent uncompressed size")
        try:
            internal, w, h, pixels, palette = decode_texture(data[start:start + size])
        except ValueError as error:
            raise ValueError(f"entry {i} ({name!r}): {error}") from error
        # Include the directory index so aliases and normalized names cannot collide.
        material = (root / f"t{i:04d}_{slug(internal or name)}.vmat").as_posix()
        masked = (internal or name).startswith("{")
        textures.append({"index": i, "name": name, "miptex": internal, "width": w,
                         "height": h, "masked": masked, "material": material})
        decoded.append((material, w, h, pixels, palette, masked))

    if assets is not None:
        if not decoded:
            raise ValueError("no supported textures to import")
        if not assets.is_dir():
            raise ValueError("--assets must point to an existing Assets directory")
        destination = assets / root
        for path in (destination.parent.parent, destination.parent, destination):
            if path.is_symlink():
                raise ValueError(f"refusing symlink in output path: {path}")
        if destination.exists():
            raise FileExistsError(f"output already exists: {destination}")
        destination.parent.mkdir(parents=True, exist_ok=True)
        with TemporaryDirectory(dir=destination.parent) as tmp:
            folder = Path(tmp)
            for texture in decoded:
                write_material(folder, *texture)
            (folder / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
            folder.rename(destination)
    return manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("wad", type=Path, help="WAD3 file to validate and inventory")
    parser.add_argument("--assets", type=Path, help="also import into this s&box Assets directory")
    args = parser.parse_args()
    try:
        manifest = process(args.wad, args.assets)
    except (OSError, ValueError) as error:
        parser.error(str(error))
    print(json.dumps(manifest, indent=2))


if __name__ == "__main__":
    main()
