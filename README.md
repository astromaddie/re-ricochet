# Bankshift

A first-person disc sport for [s&box](https://sbox.game/), built on Source 2. Four pilots fight over a moving beacon. Knock a rival into the void for one point, or bounce the disc off an orange wall first for two. Hold the gold pad alone for three seconds to earn a point. First to 12 wins.

![Offline render of Switchyard with nine landing pads, blue launch arrows and a gold scoring pad](docs/switchyard.png)

*Blender overview made from the same geometry and colors the game builds at runtime. Lighting differs from s&box.*

This is an original project with its own arena, rules, characters and effects. It includes a [review of the GoldSrc source](docs/migration.md), a [texture inventory for the archived builds](docs/migration.md#archive-findings), a WAD importer and a BSP inspection tool. No Valve game code, Steam assets or original maps are included. The game does not need a GoldSrc installation.

## Run in the editor

1. Install the [s&box editor](https://sbox.game/learn/getting-started). Extract the project, keeping its folders together.
2. In the project manager, open **bankshift.sbproj**. Open **Assets/scenes/switchyard.scene** and press **Play**. Scenery and the camera are created when play starts. An empty edit view is expected.
3. After the countdown, turn toward a cyan arrow and run straight along it. It launches you across the gap. The corners have no launch assist. Watch the small map for the gold pad.
4. For private play with others, stop, select **Switchyard**, enable **Host Lobby** and play again. Use the s&box invite controls. Verify the editor's lobby privacy setting before hosting, since the editor can override the requested privacy. Use the same project revision on all clients.

The default scene runs locally with three bots. Joining players replace bots. A departing player's seat resets to a bot, and a hosted session ends when its host leaves. Clients use s&box networking and cannot join GoldSrc servers.

| Default control | Action |
| --- | --- |
| WASD and mouse | Move and aim |
| Left mouse | Throw, or hold to keep throwing. Two charges refill over time |
| Right mouse | Parry a front-facing disc for 0.22 seconds and redirect it along your aim |
| Space | Jump |
| Shift | Dash, including in midair |
| Tab | Show standings and controls |

## Mod the game

Select the **Switchyard** object and edit the component before pressing Play. Tune the score limit, disc speed, knockback, maximum bounces, bot precision, field of view and effects volume. Disable **Enable Beacon** to score only on ring-outs. Set **Deck Material** to replace the top plates with a VMAT. Changes to gameplay settings take effect on the host at scene startup.

Try adding the **Vault Boost** component to the same object. Set **Speed Scale** to 1.5, then compare standing and airborne throws. Removing the component restores the default rules. [VaultBoost.cs](Code/VaultBoost.cs) is a complete example of a mod.

For another mod, implement [IDiscModifier](Code/Simulation/IDiscModifier.cs) in a component in `Code/`. The host finds enabled components on Switchyard at startup and calls them in order on each throw. The context provides the thrower's seat, current pad, airborne state and whether they are standing on the beacon. In flight, `Pad` is −1. Set `Speed` in world units per second and scale `PushMultiplier`. The host clamps the results, and the projectile keeps its tuning through a parry.

| Change | Start here |
| --- | --- |
| Platform layout, launch directions, world scale | [Arena.cs](Code/Simulation/Arena.cs) and [Blueprints.cs](Code/Presentation/Blueprints.cs) |
| Movement, abilities, scoring and round progression | [Match.cs](Code/Simulation/Match.cs) |
| Swept collisions, reflections and parries | [Flight.cs](Code/Simulation/Flight.cs) |
| Bot navigation and aim | [Pilot.cs](Code/Simulation/Pilot.cs) |
| Networking, input and snapshots | [Switchyard.cs](Code/Switchyard.cs) and [FrameWire.cs](Code/Simulation/FrameWire.cs) |
| Models, HUD and sound effects | [Presentation](Code/Presentation/) |

The arena uses custom collision math on a three-by-three grid. Adding a visible mesh does not automatically give it gameplay collision. Update the simulation and bot routing when changing topology. Keep the scene and simulation at 60 Hz together.

## Local asset tools

Use Python 3.9 or later. The first two commands print JSON inventories. The third creates a new folder of PNGs, VMATs and a manifest under `Assets/materials/imported_wad/`.

```sh
python3 tools/bsp/bsp30.py "/path/to/map.bsp"
python3 tools/wad/wad3.py "/path/to/textures.wad"
python3 tools/wad/wad3.py "/path/to/textures.wad" --assets Assets
```

See the [BSP audit](tools/bsp/README.md) and [WAD3 importer](tools/wad/README.md) for supported formats and limits. Use material you have permission to use. Imported assets are ignored by Git, but assigning a material to the scene can still include it in an s&box publish. Check the package contents before distribution.

## Test

The simulation tests run independently with the .NET 10 SDK, without Steam or an engine install. The Python tests use synthetic archives.

```sh
dotnet run --project tests/Simulation.csproj -c Release
python3 -B -m unittest discover -s tools/wad -v
python3 -B -m unittest discover -s tools/bsp -v
```

The project passed managed compilation and headless simulation checks. Native gameplay, graphics, audio and network sessions still need an editor playtest. See the [verification notes](docs/migration.md#verification).
