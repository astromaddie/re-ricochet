# Import the classic levels

From the project root, run either command with Python 3.10 or later. The importer uses only the standard library.

```sh
python3 tools/classic/import_levels.py /path/to/ricochet_2002-07-12.zip
python3 tools/classic/import_levels.py /path/to/ricochet --output /tmp/classic-check
```

The first command rebuilds `Assets/classic`. The second takes an extracted game directory and writes to a separate folder. The importer reads only `ricochet.wad`, the three BSPs under `maps` and the six `gfx/env/disc*.tga` sky faces. ZIP paths start with `ricochet/`. The limits are 4 MiB for the WAD, 2 MiB per BSP and 256 KiB per sky face.

- `layouts.json` contains the collision footprints, spawn points, triggers and links for all three maps.
- `rc_arena.json`, `rc_deathmatch.json` and `rc_deathmatch2.json` contain the visible geometry, original texture coordinates, beam settings and light positions.
- `materials/` contains 65 WAD materials and six sky materials with their PNGs. Each pad mask preserves the red and blue markings in one RGB image. The gold masks preserve the moving highlights in all eight launcher frames. The six sky faces are unlit. The eight-frame animation sequences begin at frame zero. The two button states remain separate.

The importer validates frame references before replacing generated files. Unrelated files stay in place. The s&box editor compiles the VMATs and textures from the project’s `Assets` directory.

The 11 red and blue materials and 20 gold materials use the project’s [neon shader](../../Assets/shaders/ricochet_neon.shader). Keep this file when moving the imported assets. The importer writes the RGB mask to `*_emit.png` and binds it to `TextureColor`. The shader leaves the black backing unlit. To change the glow, adjust `g_flNeonGain` in [materials.py](materials.py) and reimport. The defaults are 4 for red and blue faces and tiles, 3 for their trim, 3.8 for gold markings and 2.4 for the animated launcher sides.

Run the synthetic tests with `python3 -B -m unittest discover -s tools/classic -v`. To check the supplied release, use the second command above and compare the output with `diff -qr Assets/classic /tmp/classic-check` on a clean checkout.

## Credits

The maps, WAD textures and sky artwork come from Valve’s *Ricochet*, using the project owner’s supplied July 12, 2002 build. Re:Ricochet adds the Source 2 conversion, material masks and lighting.
