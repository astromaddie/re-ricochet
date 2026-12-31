# Re:Ricochet in s&box

These captures predate the three-disc update. See the [current combat guide](combat.md) for the new controls, power-ups and displays.

[Project](../README.md) · [Arena guide](arenas.md) · [Build checks](migration.md#verification) · [Recorded results](native/results.txt)

**576 checks passed across the two test suites.** The [Linux s&box graphics host](https://github.com/Facepunch/sbox-public/blob/6028e3948a7818c1318275d4bb93685871d64336/engine/Sandbox.AppSystem/TestAppSystem.cs) ran the compiled game at 60 simulation ticks per second. Borealis.Vulkan rendered the captures at 1280 × 720 using Mesa llvmpipe. The table links to first-person views from the first crossing on each map.

## Six full rounds

The game’s pilot logic drove local desktop input against three host bots. All six rounds reached the usual 12-point target and reset after intermission. These are simulation times. The two groups of three use the rules saved in their dedicated scenes, with beacon scoring enabled on modern maps. Scores follow HUD order.

| Arena | Local / Rook / Mica / Echo | Play time | Observed throws | Observed banks |
| --- | --- | ---: | ---: | ---: |
| [Solstice](native/solstice.png) | 4 / 6 / 6 / 12 | 0m 59s | 138 | 103 |
| [Crucible](native/crucible.png) | 11 / 12 / 9 / 10 | 1m 31s | 238 | 262 |
| [Parallax](native/parallax.png) | 12 / 4 / 5 / 9 | 1m 07s | 173 | 133 |
| [rc_arena](native/rc_arena.png) | 8 / 6 / 9 / 12 | 2m 23s | 402 | 320 |
| [rc_deathmatch](native/rc_deathmatch.png) | 11 / 7 / 12 / 9 | 3m 26s | 674 | 277 |
| [rc_deathmatch2](native/rc_deathmatch2.png) | 8 / 12 / 11 / 8 | 4m 53s | 1023 | 284 |

The tests observed discs after each simulation tick. A disc that disappeared in the same tick as a throw or bounce could escape the counters. Separate tests staged match point to check the classic rotation, including the return to rc_arena.

## Room to dodge

![Solstice in s&box with the triangular launchers projecting from the black deck](native/launcher.png)

[The platform comparison](platforms.md) shows all six starting decks at a common scale. The host checked 42 level arrows, 66 climbs and 66 descents on the modern maps. Uphill tips tilt up, level tips stay flat and downhill tips dip 10°. The first launches began outside the furthest deck corner on Solstice, Crucible and Parallax. The graphics host checked one climb and one descent on each map, the arrow animation, both WAD colours and deck lighting. [Launcher checks](../tests/LauncherChecks.cs) cover every triangle, including its taper, trigger width, walking surface and disc rebounds.

The three imported levels have their own brush shapes, arrow positions and rail heights. Checks cover the animated arrows, original sky, spill lights, map selection and player launches. [Classic simulation checks](../tests/ClassicChecks.cs) exercise the 80 directed jumps, four portals, recharge pickups, stacked floors and rail impacts.

## Disc flight and rebounds

![An eight-point disc with an open grip, in flight on rc_arena](native/disc.png)

The throwing disc takes its proportions from the supplied 2002 models. Eight points retract into the grip and deploy during flight. The lit tracks, trailing glow and the pilot’s uniform share a colour. Banked discs glow gold and keep the pilot’s colour in their trail.

| Flight on Solstice | Bank on rc_arena |
| --- | --- |
| ![Moving disc with the pilot’s coloured trail](native/plasma.png) | ![A gold disc reflecting from a yellow rail](native/bank.png) |

These close-ups use staged camera positions. The bank test aimed an active throw at a known contact, checked the reflected velocity and verified the wake included the contact point. It also checked that the moving light followed the disc, that the flash faded, and that the trail disappeared after the disc left play. The classic bank tests were repeated after clamping the texture sampler to remove a line through the centre.

## Player model and uniforms

The imported player has 2,560 triangles and seven textures. A staged Solstice comparison changed each uniform using the host API and checked the suit, disc and light together.

![Four uniforms in the same scene](native/uniforms.png)

| Ready | Release | Parry |
| --- | --- | --- |
| ![Disc ready in hand](native/portrait.png) | ![Open hand on release](native/release.png) | ![Raised gold disc on parry](native/parry.png) |

## VR checks

The [OpenXR startup code](https://github.com/Facepunch/sbox-public/blob/6028e3948a7818c1318275d4bb93685871d64336/engine/Sandbox.Engine/Platform/VR/VRSystem.cs) requires Windows. The Linux host supplied simulated head and controller poses. The checks covered camera eye selection, leaning, pivoting around the head, recentering, hand tracking loss, release position, aim and return to desktop on all six maps. This single-camera capture shows the game’s spatial UI.

![Wrist display and controller aim on Parallax with simulated tracking](native/vr-wrist.png)

Physical headset comfort, runtime performance on target hardware, audio playback and a live multiplayer session remain untested.

### Check on a headset

1. Launch s&box on Windows with `-vr` and open the Circuit. Confirm a comfortable image in both eyes and correct tracking while leaning. Use `-vrdebug` for OpenXR diagnostics.
2. Check seated and standing recentering, wrist readability, aim at arm’s length and tracking recovery after putting a controller down.
3. Check snap turns, jumps, dashes, gate transitions and respawns for comfort. Confirm a held trigger repeats throws and a held parry does not retrigger.
4. Join from a second desktop client on the same build. Check shot placement, scores, controller latency and frame timing.
