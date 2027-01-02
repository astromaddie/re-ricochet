"""Bake the supplied BSP30 render faces into indexed, material-batched meshes.

Coordinates are still GoldSrc world coordinates. ClassicWorld subtracts the
gameplay origin only after the original texinfo projection has been applied.
"""

from collections import defaultdict
import json
import math
from pathlib import Path
import struct
import sys

if __package__:
    from . import materials
else:
    import materials

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "bsp"))
import bsp30
sys.path.pop(0)

MAPS = ("rc_arena", "rc_deathmatch", "rc_deathmatch2")
HIDDEN = {"sky", "clip", "aaatrigger", "origin", "null", "hint", "skip", "{blue"}


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def sub(a, b):
    return tuple(x - y for x, y in zip(a, b))


def cross(a, b):
    return (a[1]*b[2] - a[2]*b[1], a[2]*b[0] - a[0]*b[2], a[0]*b[1] - a[1]*b[0])


def compact(value):
    value = round(value, 6)
    return int(value) if value.is_integer() else value


def position(text):
    xyz = list(map(float, text.split()))
    if len(xyz) != 3 or not all(map(math.isfinite, xyz)):
        raise ValueError("Expected three finite coordinates")
    return xyz


class Surface:
    def __init__(self, name):
        self.frames = materials.frames(name)
        self.vertices = []
        self.indices = []
        self.lookup = {}

    def polygon(self, points, normal, info, texture):
        # Derive the tangent from the intersection of a constant-V plane
        # and the face. This also handles oblique and mirrored texinfo axes.
        s, t = info[:3], info[4:7]
        tangent = cross(t, normal)
        sign = 1 if dot(s, tangent) >= 0 else -1
        length = math.sqrt(dot(tangent, tangent))
        if length < 1e-8:
            raise ValueError("Degenerate BSP texture axis")
        tangent = tuple(v * sign / length for v in tangent)
        indices = []
        for p in points:
            u = (dot(s, p) + info[3]) / texture["width"]
            v = (dot(t, p) + info[7]) / texture["height"]
            # The same position can belong to several distinct UV seams.
            vertex = (*map(compact, (*p, *normal, *tangent)), -sign, compact(u), compact(v))
            if vertex not in self.lookup:
                self.lookup[vertex] = len(self.lookup)
                self.vertices.extend(vertex)
            indices.append(self.lookup[vertex])

        # BSP faces are convex, but splits along neighboring brushes can add
        # collinear vertices. Wind each nonzero triangle toward the plane front.
        for j in range(1, len(points) - 1):
            a, b = sub(points[j], points[0]), sub(points[j+1], points[0])
            area = dot(cross(a, b), normal)
            # Discard fan slivers thinner than the source coordinates' float
            # precision. Otherwise writing the mesh can reverse their winding.
            if abs(area) <= 0.0001 * max(math.sqrt(dot(a, a)), math.sqrt(dot(b, b))):
                continue
            pair = (indices[j], indices[j+1])
            self.indices.extend((indices[0], *(pair if area > 0 else reversed(pair))))

    def export(self):
        if len(self.lookup) > 65535 or not self.frames or not self.indices:
            raise ValueError("Empty or oversized classic surface")
        return {"Frames": self.frames, "Vertices": self.vertices, "Indices": self.indices}


def lights(panels):
    # Place each spill light above a coloured stroke, including rotated and
    # mirrored faces. Invert the BSP's planar texinfo at the nearest repeat
    # of the same mask coordinates used on modern decks (NeonDecks.cs).
    result = []
    for texture, groups in sorted(panels.items()):
        for points, mapping in groups:
            x, y, z = ((min(axis) + max(axis)) / 2 for axis in zip(*points))
            s, t = mapping[:3], mapping[4:7]
            det = s[0] * t[1] - s[1] * t[0]
            if abs(det) < 1e-8:
                raise ValueError(f"Invalid deck texinfo for {texture}")
            u = (dot(s, (x, y, z)) + mapping[3]) % 256
            v = (dot(t, (x, y, z)) + mapping[7]) % 256
            for hue, a, b in (("red", 74, 137), ("blue", 194, 112)):
                if texture not in ("disc_dual1", f"disc_{hue}1"):
                    continue
                du, dv = (a - u + 128) % 256 - 128, (b - v + 128) % 256 - 128
                px = x + (du * t[1] - dv * s[1]) / det
                py = y + (dv * s[0] - du * t[0]) / det
                result.append([compact(px), compact(py), compact(z + 18), int(hue == "red")])
    return result


def beams(entities):
    targets = {e["targetname"]: position(e["origin"]) for e in entities
               if e["classname"] == "info_target" and "targetname" in e}
    for e in entities:
        if e["classname"] != "env_beam" or not int(e.get("spawnflags", 0)) & 1:
            continue
        yield {
            "Start": targets[e["lightningstart"]], "End": targets[e["lightningend"]],
            "Color": position(e["rendercolor"]), "Brightness": int(e["renderamt"]),
            "Width": int(e["boltwidth"]) / 10, "Noise": int(e.get("noiseamplitude", 0)) / 10,
            "Scroll": int(e.get("texturescroll", 0)),
        }


def convert(path):
    audit = bsp30.audit(path)
    data = memoryview(path.read_bytes())
    directory = bsp30.HEADER.unpack_from(data)[1:]

    def lump(number):
        offset, length = directory[2*number:2*number+2]
        return data[offset:offset+length]

    def rows(number, layout):
        return list(struct.iter_unpack("<" + layout, lump(number)))

    entities = list(bsp30.entity_records(bytes(lump(0))))
    if entities[0].get("skyname") != "disc":
        raise ValueError(f"{path.name} needs a different sky")
    textures = {t["index"]: t for source in ("embedded", "external") for t in audit["textures"][source]}
    planes, vertices, texinfo = rows(1, "4fi"), rows(3, "3f"), rows(6, "8fii")
    faces, edges, surfedges = rows(7, "HhiHH4Bi"), rows(12, "HH"), rows(13, "i")
    models = rows(14, "9f7i")
    # Only static brushes. The three supplied maps use {blue, an entirely
    # transparent texture, on the func_wall seals at the bottom of the void.
    visible = [0] + [int(e["model"][1:]) for e in entities if e["classname"] == "func_wall"
                     and e.get("model", "").startswith("*") and int(e.get("renderamt", 255)) > 0]
    batches = {}
    panels = defaultdict(list)
    for model in visible:
        first, count = models[model][-2:]
        if first < 0 or count < 0 or first + count > len(faces):
            raise ValueError(f"Invalid face range on model {model}")
        for plane, side, start, size, info, *_ in faces[first:first+count]:
            mapping = texinfo[info]
            texture = textures[mapping[8]]
            name = texture["name"].lower()
            if name in HIDDEN:
                continue
            if start < 0 or size < 3 or start + size > len(surfedges):
                raise ValueError("Invalid BSP polygon")
            points = [vertices[edges[abs(e)][int(e < 0)]] for e, in surfedges[start:start+size]]
            normal = tuple(-x if side else x for x in planes[plane][:3])
            if name not in batches:
                batches[name] = Surface(name)
            batches[name].polygon(points, normal, mapping, texture)
            if name in ("disc_red1", "disc_blue1", "disc_dual1") and normal[2] > 0.99:
                patch = set(points)
                for group in panels[name][:]:
                    if not group[0].isdisjoint(patch):
                        patch.update(group[0])
                        panels[name].remove(group)
                panels[name].append((patch, mapping))

    return {"Surfaces": [batches[name].export() for name in sorted(batches)],
            "Beams": list(beams(entities)), "Lights": lights(panels)}


def build(source: Path, output: Path):
    """Read the original ricochet directory and write only the three mesh files."""
    output.mkdir(parents=True, exist_ok=True)
    for name in MAPS:
        world = convert(source / "maps" / f"{name}.bsp")
        text = json.dumps(world, separators=(",", ":"), allow_nan=False)
        (output / f"{name}.json").write_text(text + "\n", encoding="utf-8")
