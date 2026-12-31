# Re:Ricochet

**The unofficial spiritual successor nobody asked for.**

Valve’s most frequently installed, least frequently played multiplayer game gets a second bounce. Now powered by Source 2.

A first-person disc sport for [s&box](https://sbox.game/) on Source 2. Four pilots fight over a moving beacon. Knock a rival into the void for one point, or bounce your disc off a surface first for two. Hold the gold pad alone for three seconds to earn a point. First to 12 wins.

![Parallax from the first launch, with the HUD, the held disc, pilots and the beacon visible](docs/native/parallax.png)

*Captured in s&box during a scripted playtest. [See all three arenas and the test results](docs/playtest.md).*

## Play the Circuit

1. Clone or extract the project and open [**re-ricochet.sbproj**](re-ricochet.sbproj) in the [s&box editor](https://sbox.game/learn/getting-started). Open **Assets/scenes/circuit.scene** and press **Play**.
2. Start on Solstice with three bots. Hold **W** for the first crossing. Run along a cyan arrow to launch toward another platform. At forks, aim your movement along the lane you want. A white bar marks a climb. Find the gold beacon on the radar.
3. Play through the rotation below, or hold **Tab** and press a number as host to switch immediately. Changing arenas starts a fresh round and keeps the players. Select a dedicated scene in **Assets/scenes/** to practice one map on repeat.

| Shortcut | Arena | How to play it |
| --- | --- | --- |
| Tab + 1 | [Solstice](docs/arenas.md#solstice) | Fight across seven level decks. Press E on either violet gate pad to flank through the opposite gate. |
| Tab + 2 | [Crucible](docs/arenas.md#crucible) | Reach the upper pair of hexagons. Use striped furnace stacks for cover and bank shots. |
| Tab + 3 | [Parallax](docs/arenas.md#parallax) | Cross above or below a rival. Collect a mint cell to refill throws and reset dash and parry. |
| Tab + 4 | [Switchyard](docs/switchyard.png) | Practice on the original Re:Ricochet grid, available separately from the three-map rotation. |

[See overhead and deck-level views, route details and design references](docs/arenas.md). Re:Ricochet is an independent fan project inspired by Valve’s Ricochet. The arena layouts, space panorama and gameplay code were built for this project. The [player mesh and seven textures](tools/player/README.md) come from Valve’s Ricochet. No GoldSrc installation is needed.

| Default control | Action |
| --- | --- |
| WASD and mouse | Move and aim |
| Left mouse | Throw, or hold to keep throwing. Two charges refill over time |
| Right mouse | Parry a front-facing disc for 0.22 seconds and redirect it along your aim |
| Space | Jump |
| Shift | Dash, including in midair |
| E | Use a Solstice gate while grounded on its pad |
| Tab | View standings, controls and the next arena |

For private play, stop the game, select the object named after the scene and enable **Host Lobby** on its **Re:Ricochet Arena** component. Start play and use the s&box invite controls. Check the editor's lobby privacy setting, which can override the requested privacy. Use the same revision on every client. Joining players replace bots. A departing player's seat resets to a bot, and the lobby ends when the host leaves.

## Play in VR

**Experimental Windows OpenXR support.** Connect the headset and both controllers, set the active OpenXR runtime, then start s&box with the `-vr` launch option and play the project. The game uses the desktop controls above when no VR session is active. The tested SDK requires Windows for headset output.

| Controller | Action |
| --- | --- |
| Left stick | Move relative to the direction you’re looking. Click to recenter |
| Right stick | Flick left or right to turn 30°. Return to center between turns |
| Right trigger | Aim with the right controller and squeeze to throw. Hold to repeat |
| Left trigger | Squeeze to parry. Release before the next parry |
| Right A / B | Jump / dash |
| Left X / Y | Use gate / hold for scoreboard and controls |

On Index controllers, use the left A and B buttons for X and Y. Turn your left wrist toward you for ammo, score and cooldowns. The dotted line shows your throwing direction. The host limits hand reach to 32 units and checks for obstructions between your pilot and the release point. Both desktop and VR clients must use the same project revision.

[Verification and headset checklist](docs/playtest.md#vr-checks). This build has been tested with simulated poses. Physical headset testing is still pending.

## Player uniforms

![Staged s&box comparison of the four uniforms with matching discs on Solstice](docs/native/uniforms.png)

Select **Re:Ricochet Arena → Uniforms** in the editor to set the four seat colours. Each seat keeps its colour when a pilot replaces a bot or the arena changes. Matching held discs, trails and scoreboard labels identify the seats in desktop and VR play.

A host mod can change a colour mid-match. For example, a component on the arena controller can make the first uniform cyan with one call.

```csharp
GetComponent<ReRicochet.Switchyard>().SetUniformColor( 0, new Color( 0.12f, 0.88f, 1f ) );
```

The API accepts zero-based seats 0 to 3. It returns false for invalid seats, non-finite RGB values or client calls. Each full snapshot carries the four opaque RGB colours, including for late joiners. Choose contrasting colours that remain legible against the night sky. The game reserves gold for parries and banked shots.

The [cloth shader](Assets/shaders/ricochet_cloth.shader) dyes the original orange panels while keeping the harness, skin and armour intact. The supplied T-pose now has a [ten-bone rig](Code/Presentation/ClassicPilot.cs). The game drives the head, arms, knees and throwing hand from movement, aim, guard and cooldown. Assign **Pilot Model** to use a custom model in place of the built-in rig. Its materials control how it accepts tint.

## Mod the game

With editor gizmos visible, select the arena controller to see pad indices, spawn positions and launch arcs. Change **Starting Arena** to preview another course. The full scene, lighting and camera are built at play time. Disable **Rotate Arenas** to repeat the current course. The component also controls the score limit, disc speed, knockback, maximum bounces, bot precision, field of view and effects volume. Disable **Enable Beacon** to score only on ring-outs. Enable **Use Previous Skyboxes** to restore the earlier backdrops and lighting. Assign **Deck Material** to override the arena's floor VMAT.

For an example mod, add [Vault Boost](Code/VaultBoost.cs) to the same object and set **Speed Scale** to 1.5. Compare ground and aerial throws. To create another mod, implement [IDiscModifier](Code/Simulation/IDiscModifier.cs) in a component in `Code/`. The host calls enabled modifiers in order when a pilot throws. The context includes the arena ID, seat, pad index (−1 in flight), airborne status and beacon occupancy. Set `Speed` in world units per second and scale `PushMultiplier`. The host clamps the results. A parried disc keeps the tuning.

| Change | Start here |
| --- | --- |
| Pads, launch connections, rim, spawns and beacon sequence | [Courses.cs](Code/Simulation/Courses.cs) |
| Geometry, gates, pickups, furnace stacks and rails | [Coursescapes.cs](Code/Presentation/Coursescapes.cs) |
| Scenery and lighting | [Nebula.cs](Code/Presentation/Nebula.cs), [Backdrops.cs](Code/Presentation/Backdrops.cs) and [Stadium.cs](Code/Presentation/Stadium.cs) |
| Deck and frame textures | [Material generator and VMAT guide](tools/materials/README.md) |
| Movement, abilities, scoring and round progression | [Match.cs](Code/Simulation/Match.cs) |
| Swept collisions, reflections and parries | [Flight.cs](Code/Simulation/Flight.cs) |
| Bot navigation and aim | [Pilot.cs](Code/Simulation/Pilot.cs) |
| Networking, input and snapshots | [Switchyard.cs](Code/Switchyard.cs) and [FrameWire.cs](Code/Simulation/FrameWire.cs) |
| OpenXR poses, controls and spatial displays | [VrRig.cs](Code/Presentation/VrRig.cs), [VrControls.cs](Code/Simulation/VrControls.cs) and [VrHud.cs](Code/Presentation/VrHud.cs) |
| HUD and editor preview | [MatchHud.cs](Code/Presentation/MatchHud.cs) and [CoursePreview.cs](Code/Presentation/CoursePreview.cs) |

The host runs at 60 Hz. Keep [Physics.config](ProjectSettings/Physics.config), the project tick rate and `Arena.Step` in sync. Extra scenery has no gameplay collision by itself. The [arena guide](docs/arenas.md#editing-a-course) explains how to change a layout and rerun traversal checks.

## Local asset tools

Read the [GoldSrc source review and archive findings](docs/migration.md) for background. Use Python 3.9 or later. The first two commands print JSON inventories. The third creates a folder of PNGs, VMATs and a manifest under `Assets/materials/imported_wad/`.

```sh
python3 tools/bsp/bsp30.py "/path/to/map.bsp"
python3 tools/wad/wad3.py "/path/to/textures.wad"
python3 tools/wad/wad3.py "/path/to/textures.wad" --assets Assets
```

See the [BSP audit](tools/bsp/README.md) and [WAD3 importer](tools/wad/README.md) for supported formats and limits. Use material you have permission to use. The WAD importer’s output directory is ignored by Git, but assigning a material to the scene can still include it in an s&box publish. Check the package contents before distribution.

## Test

The simulation and scene checks use the .NET 10 SDK. Archive tests use synthetic inputs. Install NumPy and Pillow for the material tests.

```sh
dotnet run --project tests/Simulation.csproj -c Release
python3 -B -m unittest discover -s tools/wad -v
python3 -B -m unittest discover -s tools/bsp -v
python3 -B -m unittest discover -s tools/materials -v
```

All three arenas completed first-to-12 rounds in the [native s&box playtest](docs/playtest.md). The graphics host used scripted inputs and software Vulkan. Live multiplayer, audio playback, hardware performance and human play feel still need a separate check. See the [verification notes](docs/migration.md#verification).
