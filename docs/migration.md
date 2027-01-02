# GoldSrc review and Source 2 scope

## What was available

The public [Valve Half-Life SDK at b1b5cf5](https://github.com/ValveSoftware/halflife/tree/b1b5cf5/ricochet) and the [Steam Frame fork at e180d26](https://github.com/astromaddie/ricochet-vr/tree/e180d2616135152b5cc5d9990391dda134541df4/game/ricochet) share seven verified gameplay files. Their Git blob IDs matched for each of the files below. This comparison identifies source responsibilities. It does not assert gameplay parity with a retail build.

| GoldSrc file, relative to `ricochet/` | Responsibility |
| --- | --- |
| [dlls/wpn_shared/disc_weapon_disc.cpp](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/wpn_shared/disc_weapon_disc.cpp) | Disc weapon, projectile contacts, returns and firing |
| [dlls/disc_arena.cpp](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/disc_arena.cpp) | Arena player management and rounds |
| [dlls/disc_powerups.cpp](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/disc_powerups.cpp) | Power-up entities |
| [dlls/discwar.h](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/discwar.h) | Shared game definitions |
| [dlls/triggers.cpp](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/triggers.cpp) | Map triggers and player interactions |
| [dlls/multiplay_gamerules.cpp](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/multiplay_gamerules.cpp) | Multiplayer rules and match lifecycle |
| [pm_shared/pm_shared.c](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/pm_shared/pm_shared.c) | Shared movement |

The [fork's build](https://github.com/astromaddie/ricochet-vr/blob/e180d2616135152b5cc5d9990391dda134541df4/game/CMakeLists.txt) targets GoldSrc-compatible client and server libraries. Its [Steam Frame notes](https://github.com/astromaddie/ricochet-vr/blob/e180d2616135152b5cc5d9990391dda134541df4/docs/STEAM_FRAME.md) describe an external Steam installation for the game assets. The native controller, display and account integration are specific to that platform.

The [HL1 SDK license](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/LICENSE) describes modified Valve games running on the Half-Life 1 engine. Do not assume it grants Source 2 distribution rights. Re:Ricochet combines independently written C# and original modern courses with two sets of owner-supplied assets. The [player model and textures](../tools/player/README.md) came from a separate mesh export. The classic maps, WAD and sky came from Valve’s July 12, 2002 build of *Ricochet*.

## Archive findings

The [Valve Archive build directory](https://valvearchive.com/Games/Ricochet/Builds/) contains ZIPs dated November 2, 2000 and July 12, 2002. Both include `ricochet/ricochet.wad` directly. The WAD and each of the three BSPs matched byte for byte across the two builds. No GCF was needed.

The WAD is 1,233,312 bytes and contains 65 uncompressed WAD3 texture entries. The SHA-256 digest of the WAD in both builds is `779da7ed44c25a40a11dd86701e1faea1bd76a819bb9bd09d6d0d5095e1c5518`. The [texture inventory](ricochet-inventory.json) records both archive URLs, hashes, texture names, sizes, frame groups and map references. It contains metadata only.

Each BSP is version 30 and lists only `ricochet.wad` in its worldspawn WAD field. All external texture names and pixel dimensions matched the WAD. Names were compared without regard to case.

| Map | External textures | Embedded textures | Entries unique to this map among the three |
| --- | ---: | ---: | --- |
| rc_arena | 29 | 0 | `squareblue`, `squarered` |
| rc_deathmatch | 28 | 0 | `disc_dual1` |
| rc_deathmatch2 | 27 | 0 | None |

Together the maps reference 30 distinct entries. All three share 27, including the eight frames each of `arrow1` and `square1`. The remaining 35 WAD entries do not appear in these maps' texture tables. These counts include utility surfaces such as `clip` and `aaatrigger`. A texture table describes dependencies, so the counts alone cannot establish which surfaces appear on screen.

## Classic level import

Open [classic.scene](../Assets/scenes/classic.scene) for a three-map rotation starting with `rc_arena`. The classic scenes default to ring-outs with the beacon disabled. Hosts can select [rc_arena](../Assets/scenes/rc_arena.scene) with **Tab + 5**, [rc_deathmatch](../Assets/scenes/rc_deathmatch.scene) with **Tab + 6** and [rc_deathmatch2](../Assets/scenes/rc_deathmatch2.scene) with **Tab + 7**. A shortcut changes the map and retains the active scene’s rules.

The [level importer](../tools/classic/README.md) reads ten files from a local copy of the supplied ZIP or its extracted `ricochet` directory. To inspect the output separately, run this from the project root.

```sh
python3 tools/classic/import_levels.py /path/to/ricochet_2002-07-12.zip --output /tmp/classic-check
```

Omit `--output` to rebuild [Assets/classic](../Assets/classic/). The ZIP and directory imports each produced 185 files that matched byte for byte. The game reads the converted data directly.

| Map | Landing surfaces | Jump brushes | Directed launches | Distinct deck heights |
| --- | ---: | ---: | ---: | ---: |
| rc_arena | 12 | 16 | 16 | 1 |
| rc_deathmatch | 9 | 24 | 20 | 2 |
| rc_deathmatch2 | 18 | 44 | 44 | 3 |

Four of the 84 jump brushes are midair relays on `rc_deathmatch`. Each extends an existing jump, giving **80 directed launch routes** across the three maps. On `rc_arena`, eight decks form two launch loops. Players can walk onto the four small tiles around the central pickup. The four side portals carry pilots and discs between loops. These connections are separate from the launch count.

- [Layout conversion](../tools/classic/layout.py) records deck and rail footprints, heights, spawns, triggers and pickup positions in [layouts.json](../Assets/classic/layouts.json). [ClassicLayout.cs](../Code/Simulation/ClassicLayout.cs) uses those convex shapes for the host simulation. Checking both the footprint and height lets a pilot land on the right floor where decks overlap.
- [Geometry conversion](../tools/classic/geometry.py) triangulates visible BSP faces, projects the original texture axes and groups surfaces by material. Each map gets a mesh JSON with light positions and beam endpoints. The archive lacks the shared laser sprite, so [ClassicWorld.cs](../Code/Presentation/ClassicWorld.cs) draws additive ribbons at those endpoints.
- [Material conversion](../tools/classic/materials.py) produces 65 WAD materials and six unlit sky faces. Each animation frame has its own VMAT. The arrow and square animations run at five frames per second. The [neon shader](../Assets/shaders/ricochet_neon.shader) reads red, blue and gold from colour masks. The importer uses the BSP texture coordinates to position spill lights above the matching markings. The `{blue` texture consists entirely of transparent palette index 255, so the renderer skips its faces.

## Modern courses

[The modern Circuit](../Assets/scenes/circuit.scene) still opens on Solstice. The imported maps informed the gates, elevated routes and stacked crossings. [ModernCourses.cs](../Code/Simulation/ModernCourses.cs) defines 47 pads and 87 two-way connections. The [arena guide](arenas.md) shows how to play both rotations.

| Course | Earlier pads | Current pads | Earlier vertical span | Current vertical span | Two-way links |
| --- | ---: | ---: | ---: | ---: | ---: |
| Solstice | 7 | 13 | 0 | 320 | 24 |
| Crucible | 10 | 14 | 160 | 412 | 25 |
| Parallax | 12 | 20 | 165 | 464 | 38 |

The modern decks use the original WAD motifs across their top and bottom faces. [NeonDecks.cs](../Code/Presentation/NeonDecks.cs) projects one pattern per polygon and uses the animated arrow and square frames on the outboard launchers. The modern pads use the classic 20-sided profile and 16-unit depth. A single animated texture spans each launcher. The flat lip reaches the launch line, where uphill arrows tilt by 15 degrees plus one degree per 16 units of rise, capped at 32 degrees. Level arrows remain horizontal. Descending tips dip 10 degrees, and the collision planes follow the dip so discs can skim above the tip. The flight targets the destination centre even when the arrow points a few degrees away to line up with the rim. All 174 wedges support players and reflect shots off both the top and the sloping underside. [Launcher tests](../tests/LauncherChecks.cs) check every route for walkable space, launch intent, tip and side boundaries, and rebounds. [Disc checks](../tests/DiscChecks.cs) cover the flat joins between the wedges and the decks.

## Design decisions

- **s&box** supplies a Source 2 editor, managed components, input and network transport. This project targets its game format. A CS2 or Alyx Workshop add-on needs its own host integration.
- **Re:Ricochet** plays as a four-player free-for-all with replenishing throws, timed parries, aerial dashes and an optional rotating control point. The [combat rules](combat.md) include decapitations, four classic weapon powers and a timed Vertical Aim pickup. Tournament queues and team modes remain outside this build.
- **The host** simulates 60 fixed steps per second. Clients send controls, never scores, hit results or player transforms. Full snapshots at 30 Hz let a late joiner recover state. The view extrapolates motion for up to 50 ms. There is no lag compensation or client movement prediction with reconciliation.
- **Modern course meshes** use the same pad coordinates, side counts and launch graph as the simulation. Orange walls reflect discs. The new courses also support rebounds off raised decks and the Crucible stacks. The host tracks the selected arena, pickup types and timers, active powers, freeze time, decapitations, disc lethality and each pilot's gate cooldown in every snapshot. Classic maps use collision data extracted from the BSPs at import time.

## Asset tools

The [WAD tool](../tools/wad/README.md) inventories textures and can create editable materials from your own archives. The [BSP tool](../tools/bsp/README.md) identifies embedded textures, external references, spawns, brush bounds and entity links. The [classic importer](../tools/classic/import_levels.py) combines these readers with map-specific geometry, animation and collision conversion. No Steam files are fetched, installed or modified by this project.

## Verification

The [native playtest](playtest.md) used [Facepunch’s public engine at 6028e39](https://github.com/Facepunch/sbox-public/tree/6028e3948a7818c1318275d4bb93685871d64336), the Linux Source 2 runtime, the .NET 11 SDK and software Vulkan. It exercised scene startup, inputs, movement, disc collisions, rendering and full rounds. The following separate checks cover builds, data and simulation.

- The s&box project reader loaded `local.re-ricochet` at 60 Hz. Client release, server release and debug builds passed with the API whitelist enabled. The content worker compiled all 71 classic materials and the disc material. The SDK shader compiler built the disc, pad, arena light and plasma gate shaders. A [lighting check](neon.md) covered all six arenas in s&box.
- All 55 simulation and scene checks passed in Debug and Release. [Combat tests](../tests/PowerChecks.cs) cover the five pickups, decapitations, parries, aiming, scoring and network snapshots. The suite covers nine scene files, 198 launch directions across the three modern arenas and Switchyard, and 80 directed classic launches. Three approach positions for each modern direction give 594 traversals. The classic checks also cover all 34 full-height rail faces, four portals, relays, recovery and collection during real airborne crossings.
- Four bots completed both three-map rotations to 12 points in the simulation, including the return to each opening map. See the [native results](playtest.md) for separate matches played through desktop inputs in the Linux renderer.
- All 25 Python checks passed across the classic importer, material generator, WAD and BSP tools. Imports from the supplied ZIP and its extracted game directory each reproduced all 185 files in `Assets/classic` byte for byte.
- Converted render meshes contain 2,146 triangles on `rc_arena`, 1,626 on `rc_deathmatch` and 2,989 on `rc_deathmatch2`. The conversion checks included vertex indices, winding, tangent frames and material references.

### Disc reconstruction

Valve’s [client setup](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/client.cpp#L263) schedules [`r_drawviewmodel 0`](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/player.cpp#L1879-L1886). The [viewport](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/cl_dll/vgui_TeamFortressViewport.cpp#L1342-L1353) centres three disc icons along the bottom. [Full ammo](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/cl_dll/vgui_discobjects.cpp#L107-L120) selects glowing artwork. The [throw](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/ricochet/dlls/wpn_shared/disc_weapon_disc.cpp#L536-L541) starts 16 units forward with no sideways offset.

Re:Ricochet adds an optional [desktop disc](neon.md#discs) held low on the right. The camera compensates for perspective to keep the rim tilted about 30° at rest. Its pose has no effect on the host’s release point or tracked VR hands.

The supplied `disc.mdl` and `p_disc.mdl` use a 16-sided ring with an inner radius of about 4.03 and an outer radius of 6.68. Eight tips extend to about 11.83 in flight. [DiscModel.cs](../Code/Presentation/DiscModel.cs) uses that profile for a new bevelled mesh. Re:Ricochet thickens the edge to keep level throws visible and animates the blades over 0.2 seconds. The held version retracts them. The [shader](../Assets/shaders/disc_metal.shader) separates the polished metal from the lit tracks, so changing a uniform also changes the light.

Each [wake](../Code/Presentation/Plasma.cs) stores up to 32 positions and expires them after 0.21 seconds. The host supplies the exact bank point and normal. Clients draw ten independently moving sparks, a short flash and reflected light, with a pool capped at eight simultaneous impacts. Only the flight simulation determines collisions. The point lights, mesh and trail have no gameplay collision.

### Arena regression results

These historical measurements cover the earlier layouts shown in the [archived gallery](arenas.md#archived-blender-gallery). The outward dash check starts once from the center of each pad, runs away from the arena center and records crossings of the perimeter plane. The normal map check compares the tangent basis in the SDK vertex buffers against the UV directions on the deck and frame prisms. Counts show failures before and after the fixes.

| Arena | Dashes crossing the wall | Incorrect normal map orientation on triangles |
| --- | ---: | ---: |
| Solstice | 6 → 0 of 7 | 1,008 → 0 of 1,344 |
| Crucible | 10 → 0 of 10 | 456 → 0 of 608 |
| Parallax | 8 → 0 of 12 | 576 → 0 of 768 |

- [Movement checks](../tests/MovementChecks.cs) verify that glancing contacts retain sideways motion, pilots can still fall and knockouts still receive credit. At 50 ms of client extrapolation, pilots stop at the rails, stacks and deck tops. Displayed discs stop at first contact until the host confirms the rebound.
- [Disc checks](../tests/DiscChecks.cs) cover 120 edge and near-edge shots, 38 three-face corner shots and a throw after an aerial dash on Parallax. Simultaneous contacts now spend one bank. The flight ceiling is 340 units above the highest deck in the active arena.
- The camera uses a five-unit near plane to separate close markings at distance. A reflection probe supplies the metallic surfaces. The beacon pulses with light intensity, glowing effects no longer cast shadows, and arena switches disable the old camera and lights before the new rig is built. See the [native camera views](playtest.md) for the updated lighting.

### Editor and multiplayer checklist

1. Open `circuit.scene`. Check the editor overlay with the controller selected. Press Play and verify the camera, colored pilots, gold ring, textures, sound cues and HUD.
2. Use **Tab + 1**, **2** and **3** as host. Check that the current arena and radar change together, the old lights disappear and every new round starts with the correct beacon. Use **Tab + 4** for Switchyard. Open `classic.scene` and try **Tab + 5**, **6** and **7** with the beacon off.
3. Dash toward the perimeter on each arena and check that the camera stays inside while you fall. On Solstice, cross a gate twice and check the 2.2-second lockout. On Crucible, bank a disc off each stack. On Parallax, try both inner crossings and climb to the upper orbit. Collect a power-up at each site. Check the ten-second return on the radar.
4. On Parallax, take the inner crossing from pad 8 to pad 10, dash at the apex and throw level. Watch the projectile through the landing. Set Max Banks to 1 and aim at a raised platform edge to check for one visible rebound and one sound cue. Check scoring for a banked knockout, a solo beacon capture and an unassisted fall. Expect two, one and zero points.
5. On `rc_arena`, walk onto the central tiles, collect a power-up and throw a disc through a side portal. Test a corner relay on `rc_deathmatch` and a top-to-bottom jump on `rc_deathmatch2`.
6. Enable Vault Boost and compare ground and aerial throws. Assign a custom deck VMAT and inspect its compiled texture maps under all three lighting setups.
7. In a private lobby, have a second client join mid-round. Check map changes, pickup visibility, scoring, ownership after a parry, input latency, disconnects and bot replacement.
