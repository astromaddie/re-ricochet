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

No original WAD, BSP, model or sound files were supplied. The [HL1 SDK license](https://github.com/ValveSoftware/halflife/blob/b1b5cf5/LICENSE) describes modified Valve games running on the Half-Life 1 engine. Do not assume it grants Source 2 distribution rights. Bankshift contains independently written C# and original geometry and effects.

## Design decisions

- **s&box** supplies a Source 2 editor, managed components, input and network transport. This project targets its game format. A CS2 or Alyx Workshop add-on needs its own host integration.
- **Bankshift** plays as a four-player free-for-all with replenishing throws, timed parries, aerial dashes and a rotating control point. Classic item behavior, tournament queues, team modes, VR support and original map layouts are outside this build.
- **The host** simulates 60 fixed steps per second. Clients send controls, never scores, hit results or player transforms. Full snapshots at 30 Hz let a late joiner recover state. The view extrapolates motion for up to 50 ms. There is no lag compensation or client movement prediction with reconciliation.
- **Procedural meshes** render the same grid and launch lanes used by the simulation. The orange walls reflect discs. Players can fall off the edge. The arena does not load BSP collision.

## Original material needed for further conversion

A WAD3 is a texture archive. Supply the WADs referenced by the desired maps and one or more BSP v30 files or editable map sources. The BSP audit distinguishes embedded textures from external references, reports spawn points and brush bounds, and lists entity links. It does not build Source 2 geometry. A WAD import creates editable materials only. Animated textures, trigger behavior, coordinate alignment and collision need separate validation.

For direct adaptation, supply the source revision to use and any models, animations, HUD graphics or sound assets to retain. Keep a record of permissions for distribution. No Steam files are fetched, installed or modified by this project.

## Verification

The managed checks used [Facepunch's public engine at 6028e39](https://github.com/Facepunch/sbox-public/tree/6028e3948a7818c1318275d4bb93685871d64336), the .NET 11 SDK and local .NET 11 framework metadata. The engine's native Source 2 runtime was unavailable.

- The s&box project reader loaded `local.bankshift`. Startup scene and project timing matched. The scene component types and property names resolved against the engine and compiled game.
- The s&box managed compiler accepted the client release, server release and debug builds with API restrictions enabled. A managed four-bot simulation run from the compiled game assembly produced a winner at tick 5,560.
- All 18 simulation checks passed. They cover the 24 directed launch routes, swept impacts, bank shots, parries, bot matches, modifier limits, seat changes, snapshots, scoring and round restart.
- Five WAD and four BSP checks passed using synthetic inputs. The original binary game assets were unavailable for inspection or conversion.
- The overview is an offline Blender render generated from the game's stage data. It verifies spatial layout and does not establish runtime rendering quality.

### Native playtest checklist

1. Open the startup scene and play. Check the camera, colored pilots, gold ring, sound cues and HUD after the countdown.
2. Cross using the cyan lanes. Verify that jumps, dashes and correctly timed parries behave consistently across frame rates.
3. Score through a rebound, hold the beacon and fall off unassisted. Verify score changes of two, one and zero. Check respawn and round restart.
4. Enable Vault Boost, play again and compare jump throws with ground throws.
5. With a second client and a private lobby, join mid-round. Check matching scores, parry ownership, reconnects, input latency and bot replacement after disconnect.
6. Test any user-supplied texture on the deck. Inspect the compiled material in the asset browser, including masked edges if applicable.
