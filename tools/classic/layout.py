"""Extract collision prisms and gameplay entities from the supplied Ricochet BSPs.

Positions stay in BSP world coordinates. Poly is a counterclockwise XY footprint.
Pad centers are on the playable surface. Trigger and rail centers are mid-height.
From and To index Pads, Next indexes Jumps, and -1 means an airborne endpoint.
"""

from collections import defaultdict
import json
import math
from pathlib import Path
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "bsp"))
import bsp30
sys.path.pop(0)

MAPS = ("rc_arena", "rc_deathmatch", "rc_deathmatch2")
DECKS = {"disc_blue1", "disc_red1", "disc_dual1", "squareblue", "squarered"}


def number(v):
    if not math.isfinite(v):
        raise ValueError("Non-finite BSP coordinate")
    return int(v) if v == int(v) else round(v, 5)


def vector(text):
    x, y, z = map(float, text.split())
    return [number(x), number(y), number(z)]


def yaw(entity):
    return vector(entity["angles"])[1] if "angles" in entity else number(float(entity.get("angle", 0)))


def load(path):
    """Recover ordered brush-model faces including the invisible trigger volumes."""
    audit = bsp30.audit(path)
    textures = {t["index"]: t["name"].lower() for group in ("external", "embedded")
                for t in audit["textures"][group]}
    data = memoryview(path.read_bytes())
    directory = bsp30.HEADER.unpack_from(data)[1:]

    def lump(i):
        start, size = directory[i*2:i*2+2]
        return data[start:start+size]

    def rows(i, fmt):
        return list(struct.iter_unpack("<" + fmt, lump(i)))

    entities = list(bsp30.entity_records(bytes(lump(0))))
    vertices, texinfo = rows(3, "3f"), rows(6, "32xi4x")
    faces, edges, surfedges = rows(7, "4xiHH8x"), rows(12, "HH"), rows(13, "i")
    models = []
    for first, count in rows(14, "56xii"):
        if first < 0 or count < 1 or first + count > len(faces):
            raise ValueError(f"Invalid face range in {path.name}")
        model = []
        for start, size, mapping in faces[first:first+count]:
            if start < 0 or size < 3 or start + size > len(surfedges):
                raise ValueError(f"Invalid face in {path.name}")
            points = [vertices[edges[abs(e)][int(e < 0)]] for e, in surfedges[start:start+size]]
            model.append((textures[texinfo[mapping][0]], points))
        models.append(model)
    return entities, models


def turn(a, b, c):
    return (b[0]-a[0]) * (c[1]-a[1]) - (b[1]-a[1]) * (c[0]-a[0])


def area(poly):
    return sum(turn(poly[0], a, b) for a, b in zip(poly[1:], poly[2:])) * 0.5


def hull(points):
    def half(ordered):
        line = []
        for p in ordered:
            while len(line) >= 2 and turn(line[-2], line[-1], p) <= 0:
                line.pop()
            line.append(p)
        return line[:-1]

    points = sorted(set(points))
    ring = half(points) + half(reversed(points))
    if len(ring) < 3:
        raise ValueError("Empty BSP footprint")
    # BSP subdivisions on a straight edge can be a few thousandths off the line.
    while len(ring) > 3:
        for i, point in enumerate(ring):
            a, b = ring[i-1], ring[(i+1) % len(ring)]
            if turn(a, point, b) <= 0.025 * math.dist(a, b):
                ring.pop(i)
                break
        else:
            break
    return ring


def join_faces(faces):
    """Join neighboring pieces only when their union is convex.

    Retain split vertices until the last merge. This preserves both arms of
    bent rails and the four separate diamonds below rc_arena's pickup.
    """
    regions = [(set(poly), area(poly)) for poly in faces]
    while True:
        for i, (points, a) in enumerate(regions):
            for j, (other, b) in enumerate(regions[:i]):
                if len(points & other) < 2:
                    continue
                merged = points | other
                if abs(area(hull(merged)) - a - b) > max(1, (a + b) * 0.0001):
                    continue
                regions[j] = merged, a + b
                regions.pop(i)
                break
            else:
                continue
            break
        else:
            return [hull(points) for points, _ in regions]


def midpoint(points):
    return [number((min(axis) + max(axis)) / 2) for axis in zip(*points)]


def prism(model, poly, bottom, top):
    center = midpoint(poly) + [number((bottom + top) / 2)]
    return {"Model": model, "Center": center, "Bottom": number(bottom), "Top": number(top),
            "Poly": [[number(x), number(y)] for x, y in poly]}


def surfaces(world, textures):
    # The undersides have the complete footprint. Arrow insets split the tops.
    # GoldSrc faces wind clockwise as seen from outside the solid.
    bottoms, tops = defaultdict(list), set()
    for name, points in world:
        if name not in textures or len({p[2] for p in points}) != 1:
            continue
        z = points[0][2]
        poly = [(x, y) for x, y, _ in points]
        if area(poly) > 0:
            bottoms[z].append(poly)
        else:
            tops.add(z)
    for bottom in sorted(bottoms):
        top = min(z for z in tops if z > bottom)
        for poly in join_faces(bottoms[bottom]):
            yield prism(0, poly, bottom, top)


def trigger(entity, models):
    index = int(entity["model"][1:])
    points = [v for _, face in models[index] for v in face]
    levels = sorted({v[2] for v in points})
    if len(levels) != 2:
        raise ValueError(f"Trigger *{index} is not a vertical prism")
    footprints = [hull((x, y) for x, y, z in points if z == level) for level in levels]
    if footprints[0] != footprints[1]:
        raise ValueError(f"Sloped trigger *{index} needs a 3D hull")
    return prism(index, footprints[0], *levels)


def overlaps(poly, point, half_width=16):
    """XY overlap of a convex trigger and a standing GoldSrc player hull."""
    for coord in (0, 1):
        axis = [p[coord] for p in poly]
        if not min(axis) - half_width <= point[coord] <= max(axis) + half_width:
            return False
    for a, b in zip(poly, poly[1:] + poly[:1]):
        if turn(a, b, point) < -half_width * (abs(b[0]-a[0]) + abs(b[1]-a[1])):
            return False
    return True


def convert(path):
    entities, models = load(path)
    pads = list(surfaces(models[0], DECKS))
    rails = list(surfaces(models[0], {"strip1a"}))
    for pad in pads:
        pad["Center"][2] = pad["Top"]
    pads.sort(key=lambda p: (len(p["Poly"]) < 8, p["Top"], p["Center"]))
    rails.sort(key=lambda r: (r["Bottom"], r["Center"]))
    centers = [p["Center"] for p in pads]
    offset = midpoint(centers)[:2] + [min(p["Top"] for p in pads)]
    targets = {e["targetname"]: e for e in entities
               if e["classname"] in ("info_target", "info_teleport_destination")}
    jumps, pushes, returns, teleports, spawns, powerups = [], [], [], [], [], []
    result = {"Name": path.stem, "Offset": offset, "Pads": pads, "Rails": rails,
              "Jumps": jumps, "Pushes": pushes, "Returns": returns, "Teleports": teleports,
              "Spawns": spawns, "Powerups": powerups}

    for i, pad in enumerate(pads):
        pad["Name"] = f"tile_{i}"

    for e in entities:
        kind = e["classname"]
        if kind.startswith("info_player_"):
            pos = vector(e["origin"])
            pad = max((i for i, p in enumerate(pads)
                       if p["Top"] <= pos[2] and overlaps(p["Poly"], pos, 0)),
                      key=lambda i: pads[i]["Top"], default=-1)
            spawn = {"Origin": pos, "Yaw": yaw(e), "Team": int(e.get("team", 0)), "Pad": pad}
            if kind == "info_player_deathmatch":
                if pad == -1:
                    raise ValueError(f"Spawn over empty space at {pos}")
                spawns.append(spawn)
            elif kind == "info_player_start":
                result["Start"] = spawn
            elif kind == "info_player_spectator":
                result["Spectator"] = {**spawn, "Pitch": number(float(e.get("pitch", 0)))}
        elif kind == "item_powerup":
            powerups.append(vector(e["origin"]))
        elif kind.startswith("trigger_"):
            brush = trigger(e, models)
            if kind == "trigger_fall":
                result.update(Fall=brush, FallZ=brush["Top"])
            elif kind == "trigger_discreturn":
                returns.append(brush)
            elif kind == "trigger_push":
                pushes.append(dict(brush, Yaw=yaw(e), Speed=number(float(e.get("speed", 0)) or 100)))
            elif kind in ("trigger_teleport", "trigger_jump"):
                dest = targets[e["target"]]
                target = vector(dest["origin"])
                to = min(range(len(pads)), key=lambda i: math.dist(centers[i], target))
                brush.update(Target=target, TargetName=e["target"], To=to)
                if kind == "trigger_teleport":
                    teleports.append(dict(brush, Yaw=yaw(dest)))
                    continue
                if math.dist(centers[to], target) > 32:
                    brush["To"] = -1
                else:
                    pads[to]["Name"] = e["target"]
                # Ground triggers are just outside the pad perimeter. The four
                # corner relays in rc_deathmatch are suspended at mid-height.
                center = brush["Center"]
                origins = [i for i, p in enumerate(pads)
                           if p["Top"] == brush["Bottom"] and len(p["Poly"]) == 20
                           and math.dist(p["Center"][:2], center[:2]) <= 180]
                if len(origins) > 1:
                    raise ValueError(f"Ambiguous launch from {center}")
                src = origins[0] if origins else -1
                a, b = (centers[src], center) if src >= 0 else (center, target)
                heading = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))
                jumps.append(dict(brush, From=src, Next=-1, Height=number(float(e.get("height", 0)) or 150),
                                  BrushYaw=yaw(e), Yaw=number(heading)))
            else:
                raise ValueError(f"Unrecognized trigger {kind}")

    for jump in jumps:
        if jump["To"] < 0:
            target = jump["Target"]
            relay, = [i for i, other in enumerate(jumps)
                      if other["From"] < 0 and other["Bottom"] <= target[2] <= other["Top"]
                      and overlaps(other["Poly"], target)]
            jump["Next"] = relay
    if {j["Next"] for j in jumps if j["Next"] >= 0} != {i for i, j in enumerate(jumps) if j["From"] < 0}:
        raise ValueError(f"Unconnected airborne trigger in {path.name}")
    if not spawns or not jumps or "FallZ" not in result:
        raise ValueError(f"Missing gameplay entities in {path.name}")
    return result


def build(source: Path, output: Path):
    """Read a ricochet directory and emit only the three-map gameplay layout."""
    layouts = [convert(source / "maps" / f"{name}.bsp") for name in MAPS]
    output.mkdir(parents=True, exist_ok=True)
    data = json.dumps(layouts, separators=(",", ":"), allow_nan=False)
    (output / "layouts.json").write_text(data + "\n", encoding="utf-8")
