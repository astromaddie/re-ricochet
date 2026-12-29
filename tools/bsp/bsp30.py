#!/usr/bin/env python3
"""Read a standard GoldSrc v30 BSP and print a JSON resource and entity audit."""

import argparse
from collections import Counter
import json
import math
from pathlib import Path
import re
import struct

HEADER = struct.Struct("<i" + "ii" * 15)
# Lump order in the header, with record widths for fixed-size tables.
TABLES = (
    ("entities", 0), ("planes", 20), ("textures", 0), ("vertices", 12),
    ("visibility", 0), ("nodes", 24), ("texinfo", 40), ("faces", 20),
    ("lighting", 0), ("clipnodes", 8), ("leaves", 28), ("marksurfaces", 2),
    ("edges", 4), ("surfedges", 4), ("models", 64),
)
TOKEN = re.compile(r'\s+|//[^\n]*|[{}]|"([^"]*)"')


def entity_records(data):
    text = data.rstrip(b"\0").decode("latin-1")
    if "\0" in text:
        raise ValueError("unexpected NUL in entity text")
    pos, fields, key = 0, None, None
    while pos < len(text):
        match = TOKEN.match(text, pos)
        if not match:
            raise ValueError(f"invalid entity token at byte {pos}")
        char = text[pos]
        pos = match.end()
        if char.isspace() or char == "/":
            continue
        if char == "{" and fields is None:
            fields = {}
        elif char == "}" and fields is not None and key is None:
            if not fields.get("classname"):
                raise ValueError("entity without classname")
            yield fields
            fields = None
        elif char == '"' and fields is not None and len(match[1]) <= 65536:
            if key is None:
                key = match[1].lower()
            else:
                fields[key] = match[1]
                key = None
                if len(fields) > 4096:
                    raise ValueError("too many fields in entity")
        else:
            raise ValueError(f"invalid entity structure near byte {pos}")
    if fields is not None:
        raise ValueError("unterminated entity")


def model_bounds(data):
    models = []
    for row in struct.iter_unpack("<9f28x", data):
        low, high, origin = row[:3], row[3:6], row[6:]
        size = [b - a for a, b in zip(low, high)]
        if not all(map(math.isfinite, row)) or min(size) < 0:
            raise ValueError(f"invalid bounds for model {len(models)}")
        models.append({"mins": list(low), "maxs": list(high), "size": size, "origin": list(origin)})
    if not models:
        raise ValueError("missing world model")
    return models


def texture_inventory(data):
    report = {"embedded": [], "external": [], "missing_indices": []}
    if not data:
        return report
    if len(data) < 4:
        raise ValueError("truncated texture directory")
    count, = struct.unpack_from("<i", data)
    start = 4 + count * 4
    if not 0 <= count <= 65536 or start > len(data):
        raise ValueError("invalid texture count")
    offsets = struct.unpack_from(f"<{count}i", data, 4)
    ranges = []
    for index, offset in enumerate(offsets):
        if offset == -1:
            report["missing_indices"].append(index)
            continue
        if offset < start or offset + 40 > len(data):
            raise ValueError(f"invalid offset for texture {index}")
        name, w, h, *mips = struct.unpack_from("<16s6I", data, offset)
        name = name.split(b"\0", 1)[0].decode("latin-1")
        end = 40
        if any(mips):
            for level, pos in enumerate(mips):
                if pos < end or min(w, h) < 8:
                    raise ValueError(f"invalid mip layout for texture {index}")
                end = pos + (w >> level) * (h >> level)
            if offset + end > len(data):
                raise ValueError(f"truncated mip data for texture {index}")
        ranges.append((offset, offset + end))
        report["embedded" if any(mips) else "external"].append(
            {"index": index, "name": name, "width": w, "height": h})
    check_ranges(ranges)
    return report


def check_ranges(ranges):
    ranges.sort()
    if any(a[1] > b[0] for a, b in zip(ranges, ranges[1:])):
        raise ValueError("overlapping BSP records")


def audit(path):
    counts, lumps, ranges = {}, {}, [(0, HEADER.size)]
    with path.open("rb") as file:
        length = file.seek(0, 2)
        file.seek(0)
        header = file.read(HEADER.size)
        if len(header) < HEADER.size:
            raise ValueError("truncated BSP header")
        version, *directory = HEADER.unpack(header)
        if version != 30:
            raise ValueError(f"expected GoldSrc BSP version 30, got {version}")
        for i, (name, width) in enumerate(TABLES):
            offset, size = directory[i * 2:i * 2 + 2]
            if min(offset, size) < 0 or offset + size > length or (width and size % width):
                raise ValueError(f"invalid {name} lump bounds or record size")
            if size:
                ranges.append((offset, offset + size))
            if width:
                counts[name] = size // width
            lumps[name] = offset, size
        check_ranges(ranges)

        def read(name, limit):
            offset, size = lumps[name]
            if size > limit:
                raise ValueError(f"{name} lump exceeds {limit} bytes")
            file.seek(offset)
            data = file.read(size)
            if len(data) != size:
                raise ValueError(f"short read in {name} lump")
            return data

        models = model_bounds(read("models", 64 * 16384))
        textures = texture_inventory(read("textures", 256 * 1024 * 1024))
        records = entity_records(read("entities", 8 * 1024 * 1024))

    counts.update(entities=0, spawns=0, texture_slots=sum(map(len, textures.values())))
    classes, entities, wads = Counter(), [], []
    for index, fields in enumerate(records):
        if index >= 65536:
            raise ValueError("too many entities")
        kind = fields["classname"].lower()
        classes[kind] += 1
        counts["entities"] += 1
        if index == 0:
            if kind != "worldspawn":
                raise ValueError("first entity must be worldspawn")
            for item in fields.get("wad", "").split(";"):
                base = item.strip().replace("\\", "/").split("/")[-1]
                if base and base not in (".", ".."):
                    wads.append(base)
            continue
        model = fields.get("model", "")
        spawn = kind.startswith("info_player_")
        counts["spawns"] += int(spawn)
        keys = ("classname", "targetname", "target", "killtarget", "master", "origin",
                "angle", "angles", "speed", "spawnflags")
        item = {k: fields[k] for k in keys if k in fields}
        if model.startswith("*"):
            if not re.fullmatch(r"\*[0-9]{1,6}", model) or int(model[1:]) >= len(models):
                raise ValueError(f"invalid model reference on entity {index}")
            item.update(model=model, bounds=models[int(model[1:])])
        if (spawn or model.startswith("*") or kind.startswith(("trigger_", "func_"))
                or any(k in fields for k in ("target", "targetname", "killtarget", "master"))):
            entities.append({"index": index, **item})
    if not counts["entities"]:
        raise ValueError("missing worldspawn")
    return {"file": path.name, "version": version, "counts": counts, "world": models[0],
            "wads": wads, "textures": textures, "classes": classes, "entities": entities}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bsp", type=Path)
    args = parser.parse_args()
    try:
        report = audit(args.bsp)
    except (OSError, ValueError) as error:
        parser.error(str(error))
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
