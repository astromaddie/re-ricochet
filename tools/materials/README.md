# Arena materials

The [arena guide](../../docs/arenas.md) shows the default nebula in s&box and the [archived Blender views](../../docs/arenas.md#archived-blender-gallery) of the earlier scenery. All textures ship with the project. Python is only needed to regenerate them.

## Nebula

[Nebula.cs](../../Code/Presentation/Nebula.cs) wraps a [4096 × 2048 panorama](../../Assets/materials/nebula_color.png) around the camera on a sphere with a radius of 16,000 units. The [unlit Standard material](../../Assets/materials/nebula.vmat) keeps the sky independent of the arena lights. [Stadium.cs](../../Code/Presentation/Stadium.cs) turns the sphere to give each map a distinct view.

To substitute your own panorama, use an equirectangular RGB image twice as wide as it is tall. Before the arena rotation, the horizon runs from +X at the left edge through +Y a quarter of the way across, then back to +X at the right edge. The top points up. Match colors across the seam and along each pole.

Run these commands from the repository root to make a small preview. The generator accepts widths of 1024, 2048 and 4096 pixels.

```sh
python3 -m pip install numpy scipy Pillow
python3 -B tools/materials/nebula.py --width 1024 --output nebula-preview.png
```

Running `python3 -B tools/materials/nebula.py` without arguments overwrites the shipped panorama at full resolution. The [generator](nebula.py) samples a 3D noise field on the sphere and bakes the stars and glow into the PNG.

To compare the earlier lighting and scenery, enable **Use Previous Skyboxes** on the **Re:Ricochet Arena** component before starting the scene. Clear it to return to the nebula. See [Changing the sky](../../docs/arenas.md#changing-the-sky).

## Decks and frames

The modern Circuit uses the original red and blue [WAD materials](../../Assets/classic/materials) by default. [NeonDecks.cs](../../Code/Presentation/NeonDecks.cs) assigns the first motif to Solstice, the second to Crucible and the third to Parallax. The central Solstice platform uses the split design. Yellow triangles use eight animation frames on the projecting launchers. Rebuild these surfaces with the [classic importer](../classic/README.md).

The earlier deck finishes are still under [Assets/materials/arenas](../../Assets/materials/arenas). Assign one as **Deck Material** to change the modern deck faces. Leave the field empty to restore the WAD patterns. The frame material remains in use on walls and furnace stacks.

| VMAT | Size | Surface |
| --- | --- | --- |
| `solstice.vmat` | 1024² | Pearl ceramic with seafoam inlays, circular graduations and corner vents |
| `crucible.vmat` | 1024² | Raised hexagonal gunmetal grates with oxidized copper strips |
| `parallax.vmat` | 1024² | Glacier-blue laminated panels with violet alignment marks and fine circular polishing |
| `frame.vmat` | 512² | Dark fluted wall panels with reinforced mounting bars |

### Rebuild or customize

The [surface generator](generate.py) uses Python with NumPy and Pillow. It reads no source images. Fixed seeds control the brush marks, oxidation and grain.

From the repository root, install the packages in your Python environment and run the generator. By default it overwrites the four arena VMATs and their 20 PNG files. The nebula stays intact. To experiment, use the second generator command with a separate output directory.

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
