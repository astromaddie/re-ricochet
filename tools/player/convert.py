"""Bake the supplied MilkShape player export into the ReRicochet T-pose mesh."""

import json
import math
from pathlib import Path

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "source" / "Player (Male).obj"
OUTPUT = HERE.parents[1] / "Assets" / "models" / "ricochet" / "player.json"
SCALE = 74 / 78.92
CHROME = {"armchrome", "bootchrome", "hosechrome"}


def smoothstep(low, high, value):
    t = min(1, max(0, (value - low) / (high - low)))
    return t * t * (3 - 2 * t)


def skin(position, head):
    """Derive two bone indices and the second bone's weight before splitting UV seams."""
    x, y, _ = position
    if head:
        return 9, 9, 0

    left = x > 0
    reach = abs(x)
    if y < 40:
        thigh = 7 if left else 5
        if y <= 25:
            return thigh, thigh + 1, 1 - smoothstep(20.7, 25, y)
        # Keep the center of the pelvis stationary when the legs swing apart.
        weight = (1 - smoothstep(33, 40, y)) * smoothstep(0, 1.3, reach)
        return 0, thigh, weight

    if y > 55 and reach > 6.9:
        arm = 3 if left else 1
        if reach >= 18:
            return arm, arm + 1, smoothstep(18, 21.8, reach)
        weight = smoothstep(6.9, 11.5, reach) * smoothstep(55, 60, y)
        # The high left shoulder guard sits over the joint, attached to the collar.
        if left and reach < 12.2:
            weight *= 1 - 0.8 * smoothstep(63, 66.8, y)
        return 0, arm, weight
    return 0, 0, 0


def pack_vertex(position, normal, uv, material):
    x, y, z = position
    nx, ny, nz = normal
    u, v = uv
    if material in CHROME:
        # GoldSrc chrome has a single placeholder UV. Use a static sphere map
        # projected along the rest pose's forward axis, inset from the wrap edge.
        u, v = 0.5 + nx * 0.49, 0.5 + ny * 0.49
    bone0, bone1, weight = skin(position, material == "head")
    values = ((z - 2) * SCALE, x * SCALE, (y + 0.41) * SCALE, nz, nx, ny, u, 1 - v)
    return [*(round(n, 6) for n in values), bone0, bone1, round(weight, 6)]


def convert(path):
    """Read positive, one-based v/vt/vn triangles from the supplied OBJ."""
    positions, normals, uvs = [], [], []
    tables = {"v": (positions, 3), "vt": (uvs, 2), "vn": (normals, 3)}
    surfaces = {}
    lookups = {}
    material = None
    for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        fields = line.partition("#")[0].split()
        if not fields:
            continue
        tag, *args = fields
        if tag in tables:
            table, size = tables[tag]
            values = tuple(map(float, args))
            if len(values) != size or not all(map(math.isfinite, values)):
                raise ValueError(f"Invalid {tag} on line {number}")
            table.append(values)
        elif tag == "usemtl":
            material = Path(args[0]).stem.lower()
            surface = surfaces.setdefault(material, {"Material": material, "Vertices": [], "Indices": []})
            lookup = lookups.setdefault(material, {})
        elif tag == "f":
            if material is None or len(args) != 3:
                raise ValueError(f"Expected a triangle with a material on line {number}")
            for corner in args:
                key = tuple(int(i) - 1 for i in corner.split("/"))
                if len(key) != 3 or min(key) < 0:
                    raise ValueError(f"Expected positive v/vt/vn indices on line {number}")
                if key not in lookup:
                    i, j, k = key
                    vertex = pack_vertex(positions[i], normals[k], uvs[j], material)
                    lookup[key] = len(lookup)
                    surface["Vertices"].extend(vertex)
                surface["Indices"].append(lookup[key])

    expected = {"dm_base", "agparts", "head", "neckmeat"} | CHROME
    if set(surfaces) != expected or any(not s["Indices"] for s in surfaces.values()):
        raise ValueError("Expected all seven player materials")
    return {"Surfaces": list(surfaces.values())}


if __name__ == "__main__":
    model = convert(SOURCE)
    payload = json.dumps(model, separators=(",", ":"), allow_nan=False)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_bytes((payload + "\n").encode("utf-8"))
    for surface in model["Surfaces"]:
        print(surface["Material"], len(surface["Vertices"]) // 11, "vertices,",
              len(surface["Indices"]) // 3, "triangles")
