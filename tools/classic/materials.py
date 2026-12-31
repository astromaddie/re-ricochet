"""Convert a local Ricochet WAD3 and its six disc sky faces to Source 2 materials."""

import argparse
from pathlib import Path
import re
import struct
import sys
from tempfile import TemporaryDirectory
import zlib

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "wad"))
import wad3
sys.path.pop(0)


SKIES = ("discrt", "disclf", "discbk", "discft", "discup", "discdn")
TOOLS = {"aaatrigger", "clip", "sky"}
ANIMATED = {"arrow1", "square1", "light1", "light2", "light3"}
WHITE = "[1.000000 1.000000 1.000000 0.000000]"


def slug(texture_name):
    name = texture_name.lower().partition("\0")[0]
    if name.startswith("+"):
        name = "anim_" + name[1:]
    elif name.startswith("{"):
        name = "mask_" + name[1:]
    if not re.fullmatch("[a-z0-9_]+", name):
        raise ValueError(f"Unexpected Ricochet texture name {texture_name!r}")
    return name


def frames(texture_name):
    """Material stems in cycle order. Button A is a state, not a timed frame."""
    name = slug(texture_name)
    if name.startswith("anim_") and name[6:] in ANIMATED:
        return [f"anim_{index}{name[6:]}" for index in range(8)]
    return [name]


def sky_png(path, destination):
    """Transcode the supplied uncompressed bottom-left BGR TGAs to top-left RGB PNG."""
    data = path.read_bytes()
    if len(data) < 18:
        raise ValueError(f"Incomplete TGA header in {path}")
    skip, indexed, kind, w, h, bits, flags = struct.unpack_from("<3B9xHHBB", data)
    if (indexed, kind, w, h, bits, flags) != (0, 2, 256, 256, 24, 0):
        raise ValueError(f"Expected a Ricochet 256x256 BGR sky face in {path}")
    offset, stride = 18 + skip, w * 3
    if len(data) < offset + h * stride:
        raise ValueError(f"Incomplete TGA pixels in {path}")
    rows = bytearray()
    for y in reversed(range(h)):
        start = offset + y * stride
        bgr = data[start:start + stride]
        rgb = bytearray(stride)
        rgb[0::3], rgb[1::3], rgb[2::3] = bgr[2::3], bgr[1::3], bgr[0::3]
        rows.append(0)
        rows.extend(rgb)
    header = struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)
    destination.write_bytes(b"\x89PNG\r\n\x1a\n" + wad3.chunk(b"IHDR", header)
                            + wad3.chunk(b"IDAT", zlib.compress(rows)) + wad3.chunk(b"IEND", b""))


def emission_palette(rgb, gold):
    # Keep the palette's hue and brightness in the mask. In particular, the two
    # sides of disc_dual1 emit different colours from a single draw call.
    result = [bytearray(256) for _ in range(3)]
    for index, (red, green, blue) in enumerate(zip(*rgb)):
        if gold:
            neon = red > 80 and red > 1.5 * blue and green > blue
        else:
            neon = (red > 80 and red > 1.4 * max(green, blue)
                    or blue > 80 and blue > 1.4 * red and blue > 1.12 * green)
        if neon:
            for channel, value in zip(result, (red, green, blue)):
                channel[index] = value
    return result


def material(folder, name, *, masked=False, brightness=None):
    path = "classic/materials/" + name
    params = {
        "shader": "shaders/standard.shader_c",
        "g_flModelTintAmount": "1.0",
        "g_vColorTint": WHITE,
        "TextureColor": path + ".png",
        "TextureNormal": "[0.501961 0.501961 1.000000 0.000000]",
        "TextureAmbientOcclusion": WHITE,
        "TextureRoughness": "[0.660000 0.660000 0.660000 0.000000]",
    }
    if name in SKIES or name in TOOLS or masked:
        params.update(F_UNLIT="1", g_bFogEnabled="0")
    else:
        params["g_flMetalness"] = "0.300000"
    if masked or name in TOOLS:
        params.update(F_ALPHA_TEST="1", g_flAlphaTestReference="0.500000",
                      TextureTranslucency=path + "_alpha.png")
    if brightness is not None:
        # standard.shader multiplies the sRGB mask in linear space by 2^brightness.
        # AlbedoFactor zero prevents applying the source colours a second time.
        params.update(F_SELF_ILLUM="1", TextureSelfIllumMask=path + "_emit.png",
                      g_vSelfIllumTint=WHITE, g_flSelfIllumScale="1.000000",
                      g_flSelfIllumAlbedoFactor="0.000000", g_flSelfIllumBrightness=brightness)
    lines = ['"Layer0"', '{', *(f'    "{k}" "{v}"' for k, v in params.items()), '}', '']
    (folder / (name + ".vmat")).write_bytes("\n".join(lines).encode("ascii"))


def export_texture(folder, name, w, h, pixels, palette):
    rgb = [palette[i::3].ljust(256, b"\0") for i in range(3)]
    masked = name.startswith("mask_")
    alpha = b"\xff" * 255 + (b"\0" if masked else b"\xff")
    wad3.write_png(folder / (name + ".png"), w, h, pixels, rgb + [alpha])
    if masked or name in TOOLS:
        # {blue is entirely index 255. Tool faces also stay invisible if previewed.
        opacity = alpha if masked else bytes(256)
        wad3.write_png(folder / (name + "_alpha.png"), w, h, pixels, [opacity])

    neon = name.startswith(("disc_", "trim_red", "trim_blue", "scrollplas")) or name in {
        "squareblue", "squarered", "anim_0discbut1", "anim_adiscbut1"}
    gold = name.endswith(("arrow1", "square1")) or name in {"squareyel", "trim_yellow1", "bumper1"}
    brightness = None
    if neon or gold:
        channels = emission_palette(rgb, gold) + [b"\xff" * 256]
        wad3.write_png(folder / (name + "_emit.png"), w, h, pixels, channels)
        # The gold guidance marks glow more gently than the red and blue emitters.
        brightness = "1.600000" if neon else "-1.000000"
    material(folder, name, masked=masked, brightness=brightness)


def build(source: Path, output: Path):
    """Read the extracted ricochet folder and write under Assets/classic/materials."""
    with (source / "ricochet.wad").open("rb") as file:
        data = memoryview(file.read(wad3.MAX_BYTES + 1))
    if len(data) > wad3.MAX_BYTES:
        raise ValueError("WAD too large")
    output.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=output) as staging:
        folder = Path(staging)
        names = set()
        for start, size, raw, kind, compressed, label in wad3.directory(data):
            if kind != 0x43 or compressed or size != raw:
                raise ValueError(f"Expected an uncompressed miptex for {label}")
            internal, w, h, pixels, palette = wad3.decode_texture(data[start:start + size])
            name = slug(internal)
            if name != slug(label) or name in names or name in SKIES:
                raise ValueError(f"Conflicting WAD texture {label}")
            names.add(name)
            export_texture(folder, name, w, h, pixels, palette)
        for cycle in ANIMATED:
            if not names.issuperset(frames("+0" + cycle)):
                raise ValueError(f"Missing animation frames for {cycle}")
        for name in SKIES:
            sky_png(source / "gfx" / "env" / (name + ".tga"), folder / (name + ".png"))
            material(folder, name)
        destination = output / "materials"
        destination.mkdir(exist_ok=True)
        for generated in folder.iterdir():
            generated.replace(destination / generated.name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Extracted ricochet folder")
    parser.add_argument("output", type=Path, help="Project Assets/classic directory")
    args = parser.parse_args()
    build(args.source, args.output)
