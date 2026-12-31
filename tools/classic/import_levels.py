"""Rebuild the three classic Ricochet levels from a local 2002 archive or directory."""

import argparse
from collections import Counter
import json
from pathlib import Path
import stat
import struct
from tempfile import TemporaryDirectory
from zipfile import BadZipFile, ZipFile, ZIP_DEFLATED, ZIP_STORED
import zlib

if __package__:
    from . import geometry, layout, materials
else:
    import geometry
    import layout
    import materials


DEFAULT_OUTPUT = Path(__file__).resolve().parents[2] / "Assets" / "classic"
LIMITS = {
    "ricochet.wad": 4 * 1024 * 1024,
    **{f"maps/{name}.bsp": 2 * 1024 * 1024 for name in geometry.MAPS},
    **{f"gfx/env/{face}.tga": 256 * 1024 for face in materials.SKIES},
}


def copy_member(stream, destination, size, limit):
    data = stream.read(limit + 1)
    if len(data) != size or not 0 < len(data) <= limit:
        raise ValueError(f"Invalid input length for {destination.name}")
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(data)


def gather(source: Path, destination: Path):
    """Only open the ten listed files. All destination paths come from LIMITS."""
    if source.is_dir():
        for name, limit in LIMITS.items():
            path = source / name
            if not path.is_file() or path.resolve() != source.resolve() / name:
                raise ValueError(f"Missing or linked input {name}")
            size = path.stat().st_size
            if not 0 < size <= limit:
                raise ValueError(f"Invalid size for {name}")
            with path.open("rb") as stream:
                copy_member(stream, destination / name, size, limit)
        return

    with ZipFile(source) as archive:
        counts = Counter(archive.namelist())
        for name, limit in LIMITS.items():
            member = "ricochet/" + name
            if counts[member] != 1:
                raise ValueError(f"Expected one copy of {member} in the ZIP")
            info = archive.getinfo(member)
            mode = stat.S_IFMT(info.external_attr >> 16)
            if (mode not in (0, stat.S_IFREG) or info.flag_bits & 1
                    or info.compress_type not in (ZIP_STORED, ZIP_DEFLATED)):
                raise ValueError(f"Unsupported archive entry {member}")
            if not 0 < info.file_size <= limit or info.compress_size > limit * 2:
                raise ValueError(f"Invalid size for {member}")
            with archive.open(info) as stream:
                copy_member(stream, destination / name, info.file_size, limit)


def build(source: Path, output: Path):
    """Finish conversion and check every frame reference before replacing files."""
    with TemporaryDirectory() as tmp:
        inputs = Path(tmp)
        gather(source, inputs)
        output.parent.mkdir(parents=True, exist_ok=True)
        with TemporaryDirectory(dir=output.parent) as staging:
            generated = Path(staging)
            materials.build(inputs, generated)
            layout.build(inputs, generated)
            geometry.build(inputs, generated)
            available = {p.stem for p in (generated / "materials").glob("*.vmat")}
            for name in geometry.MAPS:
                scene = json.loads((generated / f"{name}.json").read_bytes())
                for surface in scene["Surfaces"]:
                    missing = set(surface["Frames"]) - available
                    if missing:
                        raise ValueError(f"Missing materials for {name} {sorted(missing)}")

            # Preserve unrelated files, editor metadata and local compiled caches.
            if output.is_symlink() or (output / "materials").is_symlink():
                raise ValueError("Expected regular output directories")
            files = sorted(p.relative_to(generated) for p in generated.rglob("*") if p.is_file())
            for name in files:
                path = output / name
                if path.is_symlink() or (path.exists() and not path.is_file()):
                    raise ValueError(f"Invalid output path {name}")
            (output / "materials").mkdir(exist_ok=True, parents=True)
            for name in files:
                (generated / name).replace(output / name)
            return len(files)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="ricochet_2002-07-12.zip or extracted ricochet folder")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT, help="Target folder (default Assets/classic)")
    args = parser.parse_args()
    try:
        count = build(args.source, args.output)
    except (OSError, ValueError, LookupError, BadZipFile, EOFError, zlib.error, struct.error) as error:
        parser.error(str(error))
    print(f"Generated {count} files in {args.output}")


if __name__ == "__main__":
    main()
