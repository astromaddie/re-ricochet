# Read-only GoldSrc map audit

Run `python3 tools/bsp/bsp30.py "/path/to/example.bsp"` from the project root. The tool reads one standard GoldSrc BSP v30 and prints JSON to stdout. It never opens referenced files, exports geometry or textures, or modifies the map.

- `counts`, `classes` and `world` describe record counts, entity classes and the world model's axis-aligned bounds in GoldSrc units.
- `entities` lists `info_player_*` spawns, triggers, functions, brush models and entities with target links. Map fields such as `origin` are raw strings. A brush's `bounds` comes directly from its BSP model, before any entity transforms or movement.
- `wads` contains basenames declared by worldspawn. This list can include unused archives. Compare `textures.external` names with the [WAD inventory](../wad/README.md) to identify dependencies. `textures.embedded` indicates stored mip levels. `missing_indices` are unnamed slots with no texture record.

This is a metadata check. It does not validate rendering, palettes or collision. It expects the standard lump order and quoted entity fields. Limits are 8 MiB of entity text, 256 MiB of texture data, 16,384 models and 65,536 entities or texture slots.

Run `python3 -B -m unittest discover -s tools/bsp -v` for synthetic tests.
