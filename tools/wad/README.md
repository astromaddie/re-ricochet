# WAD3 texture tools

Run from the project root with Python 3.9+ and a local WAD3 you can use. The first command only prints a JSON inventory. The second creates editable s&box materials under `Assets`.

```sh
python3 tools/wad/wad3.py "/path/to/example.wad"
python3 tools/wad/wad3.py "/path/to/example.wad" --assets Assets
```

For `example.wad`, open `Assets/materials/imported_wad/wad_example/manifest.json` to match each original name to its asset-relative `material` path. Find the corresponding VMAT in the s&box Asset Browser and apply it in the editor. Existing output folders are preserved. Move a previous import aside before reimporting. Keep game files and generated materials local unless you have redistribution rights.

The importer reads uncompressed type 0x43 miptex lumps, expands their highest-resolution indexed image to PNG and creates a standard material. For names starting with `{`, palette index 255 becomes transparent and a grayscale opacity map drives alpha testing. Animated frames are separate materials. The inventory lists compressed and other lump types under `skipped`. The tool rejects malformed bounds, overlapping lumps, invalid mipmaps, archives larger than 256 MiB or 16,384 entries, and dimensions outside 8–4096 or indivisible by eight. The WAD contains textures. Map geometry and entities require separate map files.

To check the importer with synthetic archives, run `python3 -B -m unittest discover -s tools/wad -v`.
