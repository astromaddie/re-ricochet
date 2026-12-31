"""Generate an original seamless sky in spherical coordinates. Requires NumPy, SciPy and Pillow."""
from argparse import ArgumentParser
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates, gaussian_filter

TARGET = Path(__file__).resolve().parents[2] / "Assets/materials/nebula_color.png"


def cloud_field(directions, volume):
    # Sample a 3D noise volume along unit rays, so the sky shares both poles
    # and wraps in longitude. Warping the rays creates filaments and dark lanes.
    x, y, z = directions

    def noise(p, scale, phase=0):
        coord = p * scale + phase
        # Ease between random lattice values, including across the tile boundary.
        base = np.floor(coord)
        t = coord - base
        uv = base + t * t * (3 - 2 * t)
        return map_coordinates(volume, uv, order=1, mode="grid-wrap", prefilter=False)

    def fbm(p, scale, phase, layers, decay=0.58):
        return sum(noise(p, scale * 2.08**i, phase + i * 7.31) * decay**i for i in range(layers))

    warp = np.stack([fbm(directions, 2.4, seed, 5, 0.5) for seed in (4, 11, 27)])
    p = directions + warp * 0.135
    plume = fbm(p, 4.2, 31, 8, 0.63)
    dust = fbm(p, 8.4, 52, 8, 0.64)
    eddies = fbm(p, 16, 16, 7)
    height = z - 0.26 * x - 0.09 * y - 0.20 * x * y + 0.16 * warp[1]
    ribbon = np.exp(-((height + 0.11 * plume) / 0.32)**2)
    haze = np.exp(-((height + 0.05 * dust) / 0.54)**2)
    cloud = np.clip(0.52 + 0.33 * plume + 0.12 * dust, 0, 1.4)
    light = (0.22 * haze + 0.88 * ribbon) * cloud**1.6
    glow = np.exp(-np.abs(plume + height * 2.3 + eddies * 0.32) * 5)
    filaments = (0.25 + 0.75 * glow) * np.clip(0.68 + dust * 0.41, 0, 1.3)
    ash = np.clip(0.48 - 0.39 * dust + 0.19 * eddies, 0.03, 1)
    density = (light * (0.5 + ash * 0.7) + ribbon * filaments * 0.67) * np.exp(-np.maximum(dust - 0.48, 0) * 1.45)
    # Cool blue gas folds around brighter purple and rose emission clouds.
    mix = np.clip(0.53 + 0.49 * y - 0.17 * x + 0.28 * warp[2] + 0.16 * eddies, 0, 1)
    veil = np.clip(0.30 + plume * 0.25 + 0.2 * eddies, 0, 1)
    red = 4 + 10 * veil + density * (31 + 128 * mix) + 60 * light**2
    green = 5 + 8 * veil + density * (90 - 66 * mix) + 42 * light**2
    blue = 17 + 21 * veil + density * (173 - 50 * mix) + 43 * light**2
    return np.stack([red, green, blue], axis=-1)


def generate(w):
    h = w // 2
    rng = np.random.default_rng(11473)
    volume = rng.standard_normal((64, 64, 64), dtype=np.float32)
    rgb = np.empty((h, w, 3), dtype=np.float32)
    longitude = (np.arange(w, dtype=np.float32) + 0.5) * (2 * np.pi / w)
    for row in range(0, h, 96):
        end = min(row + 96, h)
        lat = (0.5 - (np.arange(row, end, dtype=np.float32)[:, None] + 0.5) / h) * np.pi
        xy = np.cos(lat)
        directions = np.stack([xy * np.cos(longitude), xy * np.sin(longitude),
                               np.broadcast_to(np.sin(lat), (end - row, w))])
        rgb[row:end] = cloud_field(directions, volume)
    # Distribute stars uniformly over solid angle. Soft bloom, hot cores and
    # diffraction spikes are baked once, with no runtime particle systems.
    scale = w / 4096
    stars = np.zeros_like(rgb)
    n = int(24000 * scale**1.3)
    cx = rng.integers(0, w, n)
    cy = (np.arccos(rng.uniform(-1, 1, n)) / np.pi * h).astype(int)
    spectra = np.array([[0.60,0.76,1], [0.91,0.92,1], [1,0.80,0.65], [0.72,0.68,1]])
    colors = spectra[rng.integers(0, len(spectra), n)]
    power = 44 + 208 * rng.random(n)**3 + 750 * rng.random(n)**32
    stars[cy, cx] = colors * power[:,None]
    for width, strength in ((0.63, 1.0), (1.5, 1.15), (3.8, 1.5)):
        rgb += gaussian_filter(stars, (width, width, 0), mode="wrap") * strength
    for i in range(int(95 * scale)):
        if cy[i] < h * 0.13 or cy[i] > h * 0.87:
            continue
        r = max(6, int(rng.uniform(11, 32) * scale))
        v, u = np.mgrid[-r:r+1, -r:r+1]
        distance = np.hypot(v, u)
        glint = np.exp(-distance * 6 / r) * 218 + np.exp(-(distance * 2.1 / r)**2) * 31
        glint += 130 * np.exp(-distance * 3.4 / r - np.abs(v * u) * 0.42)
        rgb[cy[i] + v, (cx[i] + u) % w] += glint[:,:,None] * colors[i]
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=TARGET)
    parser.add_argument("--width", type=int, default=4096, choices=[1024, 2048, 4096])
    options = parser.parse_args()
    generate(options.width).save(options.output)
