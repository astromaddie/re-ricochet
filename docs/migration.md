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

The [HL1 SDK license](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/LICENSE) describes modified Valve games running on the Half-Life 1 engine. Do not assume it grants Source 2 distribution rights. Bankshift contains independently written C# and original geometry and effects.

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

For original mods, group numbered frames by material when planning animations. The importer currently writes each frame separately. Bankshift builds its own lane markings, beacon and models. The archive supplied design references and metadata. All playable layouts and materials were created for Bankshift. See the [three new arenas](arenas.md) for the design cues taken from each map.

## Design decisions

- **s&box** supplies a Source 2 editor, managed components, input and network transport. This project targets its game format. A CS2 or Alyx Workshop add-on needs its own host integration.
- **Bankshift** plays as a four-player free-for-all with replenishing throws, timed parries, aerial dashes and a rotating control point. Classic item behavior, tournament queues, team modes, VR support and original map layouts are outside this build.
- **The host** simulates 60 fixed steps per second. Clients send controls, never scores, hit results or player transforms. Full snapshots at 30 Hz let a late joiner recover state. The view extrapolates motion for up to 50 ms. There is no lag compensation or client movement prediction with reconciliation.
- **Procedural meshes** use the same pad coordinates, side counts and launch graph as the simulation. Orange walls reflect discs. The new courses also support rebounds off raised decks and the Crucible stacks. The host tracks the selected arena, both cell timers and each pilot's gate cooldown in every snapshot. The game uses no BSP collision.

## Asset tools

The [WAD tool](../tools/wad/README.md) inventories textures and can create editable materials from your own archives. The [BSP tool](../tools/bsp/README.md) identifies embedded textures, external references, spawns, brush bounds and entity links. Geometry, animation and collision require separate work. No Steam files are fetched, installed or modified by this project.

## Verification

The managed checks used [Facepunch's public engine at 6028e39](https://github.com/Facepunch/sbox-public/tree/6028e3948a7818c1318275d4bb93685871d64336), the .NET 11 SDK and local .NET 11 framework metadata. The s&box graphics test host built successfully. Linux startup stopped at the missing native Source 2 library `bin/linuxsteamrt64/libengine2.so`, before any scene loaded. The figures below come from managed code and mesh data.

- The project reader loaded `local.bankshift` and the startup scene at 60 Hz. All five scenes resolved their component types, properties and arena selections. The compiler accepted client release, server release and debug builds with API restrictions enabled.
- Four bots in the compiled managed assembly reached the 12-point target in all four dedicated scenes. A further three rounds completed the Circuit, including its return to Solstice.
- All 33 simulation and scene checks passed in Debug and Release. They include 122 directed launches from three approach positions per lane, 366 traversals in total. Other checks cover rim faces, solid furnace stacks, deck rebounds, gates, pickups, modifiers, retries after a fall, round transitions and network snapshots.
- All 13 Python checks passed, including four material, five WAD and four BSP tests. The SDK's VMAT reader resolved the four new materials and all 20 maps. Earlier archive checks matched WAD names and dimensions against the BSP texture tables in both archived builds.
- Mesh export used the managed SDK's vertex buffers. The 63 surface groups across the three new courses passed checks for index ranges, finite vertex coordinates, triangle area, face orientation and UV area. The Blender images use those meshes and the new textures. Native s&box rendering, sound and multiplayer remain unverified.

### Arena regression results

The outward dash check starts once from the center of each pad, runs away from the arena center and records crossings of the perimeter plane. The normal map check compares the tangent basis in the SDK vertex buffers against the UV directions on the deck and frame prisms. Counts show failures before and after the fixes.

| Arena | Dashes crossing the wall | Incorrect normal map orientation on triangles |
| --- | ---: | ---: |
| Solstice | 6 → 0 of 7 | 1,008 → 0 of 1,344 |
| Crucible | 10 → 0 of 10 | 456 → 0 of 608 |
| Parallax | 8 → 0 of 12 | 576 → 0 of 768 |

- [Movement checks](../tests/MovementChecks.cs) verify that glancing contacts retain sideways motion, pilots can still fall and knockouts still receive credit. At 50 ms of client extrapolation, pilots stop at the rails, stacks and deck tops. Displayed discs stop at first contact until the host confirms the rebound.
- [Disc checks](../tests/DiscChecks.cs) cover 120 edge and near-edge shots, 38 three-face corner shots and a throw after an aerial dash on Parallax. Simultaneous contacts now spend one bank. The flight ceiling is 340 units above the highest deck in the active arena.
- The camera uses a five-unit near plane to separate close markings at distance. A reflection probe supplies the metallic surfaces. The beacon pulses with light intensity, glowing effects no longer cast shadows, and arena switches disable the old camera and lights before the new rig is built. Brightness and readability still require visual inspection in s&box.

### Native playtest checklist

1. Open `circuit.scene`. Check the editor overlay with the controller selected. Press Play and verify the camera, colored pilots, gold ring, textures, sound cues and HUD.
2. Use **Tab + 1**, **2** and **3** as host. Check that the current arena and radar change together, the old lights disappear and every new round starts with the correct beacon. Use **Tab + 4** for Switchyard.
3. Dash toward the perimeter on each arena and check that the camera stays inside while you fall. On Solstice, cross a gate twice and check the 2.2-second lockout. On Crucible, bank a disc off each stack. On Parallax, launch through both crossings, spend a charge and collect each mint cell. Check the seven-second return on the radar.
4. On Parallax, take the high crossing from pad 8 to pad 10, dash at the apex and throw level. Watch the projectile through the landing. Set Max Banks to 1 and aim at a raised platform edge to check for one visible rebound and one sound cue. Check scoring for a banked knockout, a solo beacon capture and an unassisted fall. Expect two, one and zero points.
5. Enable Vault Boost and compare ground and aerial throws. Assign a custom deck VMAT and inspect its compiled texture maps under all three lighting setups.
6. In a private lobby, have a second client join mid-round. Check map changes, pickup visibility, scoring, ownership after a parry, input latency, disconnects and bot replacement.
