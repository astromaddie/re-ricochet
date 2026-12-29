# Arena materials

The project ships four opaque s&box Standard materials under [Assets/materials/arenas](../../Assets/materials/arenas). Each uses one UV tile per face. Use white model tint to preserve the authored colors. On the frame, a light tint with RGB values around 0.7–1 also works.

| VMAT | Size | Surface |
| --- | --- | --- |
| `solstice.vmat` | 1024² | Pearl ceramic with seafoam inlays, circular graduations and corner vents |
| `crucible.vmat` | 1024² | Raised hexagonal gunmetal grates with oxidized copper strips |
| `parallax.vmat` | 1024² | Glacier-blue laminated panels with violet alignment marks and fine circular polishing |
| `frame.vmat` | 512² | Dark fluted wall panels with reinforced mounting bars |

## Rebuild or customize

No Python packages are needed to use the existing materials in s&box. Regeneration uses Python with NumPy and Pillow. The generator reads no source images. Fixed seeds control the brush marks, oxidation and grain.

From the repository root, install the packages in your Python environment and run the generator. By default it overwrites all four VMATs and their 20 PNG files. To experiment, use the second generator command with a separate output directory.

```sh
python3 -m pip install numpy Pillow
python3 -B tools/materials/generate.py
python3 -B tools/materials/generate.py --style solstice --output .local/preview
python3 -B -m unittest discover -s tools/materials -v
```

Each style function builds layers from signed distances. Set a negative distance for pixels inside a shape. The other layer arguments set sRGB color, height in texels, roughness, metalness and bevel width. The same height field drives ambient occlusion and tangent-space normals. The derivative and occlusion samples wrap at both boundaries.

The VMAT points to `materials/arenas/<style>_<suffix>.png` relative to the project's Assets folder. Changing `--output` leaves those paths intact. Copy a complete set back to that location before loading it in s&box.

| Suffix | Interpretation |
| --- | --- |
| `color` | sRGB albedo, RGB with no alpha |
| `normal` | Linear tangent-space RGB, DirectX orientation. Flip the green channel for an OpenGL-style preview |
| `rough` | Linear roughness. White is rough |
| `metal` | Linear metalness. White is metallic |
| `ao` | Linear ambient occlusion. White is unoccluded |

The generator follows the SDK's [material generator](https://github.com/Facepunch/sbox-public/blob/6028e3948a7818c1318275d4bb93685871d64336/engine/Sandbox.Tools/Utility/MaterialGenerator.cs) for the metalness feature and [height conversion](https://github.com/Facepunch/sbox-public/blob/6028e3948a7818c1318275d4bb93685871d64336/engine/Sandbox.Graphics/Bitmap/Bitmap.Filters.cs) for normal orientation. The tests check bindings, regenerated pixels, boundary differences and normal direction. Verify lighting and texture compression in the s&box editor.
