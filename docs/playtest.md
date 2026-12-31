# Re:Ricochet in s&box

[Project](../README.md) · [Arena guide](arenas.md) · [Build checks](migration.md#verification) · [Native check results](native/results.txt)

The Linux [s&box graphics test host](https://github.com/Facepunch/sbox-public/blob/6028e3948a7818c1318275d4bb93685871d64336/engine/Sandbox.AppSystem/TestAppSystem.cs) ran the compiled game with the Source 2 runtime and Borealis.Vulkan on Mesa llvmpipe. The first-person views below are 1280 × 720 captures from the game camera with the in-game HUD.

**All 179 checks passed.** The run covered 89 desktop gameplay checks, 42 player and uniform checks, nine checks with the previous skyboxes and 39 checks with simulated VR poses.

A scripted local pilot played against the three bots through a complete Circuit. Each round ended at the default 12-point target and the Circuit returned to Solstice. The final scores below follow the HUD order.

| Arena | Local | Rook | Mica | Echo | First crossing from spawn |
| --- | ---: | ---: | ---: | ---: | --- |
| Solstice | 6 | 5 | 6 | **12** | Center deck, level |
| Crucible | 11 | 10 | 11 | **12** | South deck, up 80 units |
| Parallax | 4 | **12** | 8 | 11 | West crossing, up 165 units |

## What changed

- **Clock speed.** The engine defaulted to 50 Hz despite the 60 Hz scene settings. In the first test, 185 frames at 60 fps advanced the match by just 154 ticks. [Physics.config](../ProjectSettings/Physics.config) sets the current SDK’s fixed rate to 60 Hz. Each three-second sample now advances 180 ticks. A 1,160-unit-per-second disc therefore travels at its intended speed.
- **Spawns.** Aiming at the center on Crucible sent a forward-moving pilot between two lanes and into the furnace. Spawn and respawn now face an inward launch lane. Holding forward produced a clean first crossing on all three maps. The [simulation checks](../tests/Arenas.cs) repeat the test from all 12 seats before and after a fall.
- **Lighting.** The native material compiler treated integer texture constants as bytes. The white base behind the arrows, discs and scenery came out nearly black. [Signal](../Assets/materials/signal.vmat) now uses normalized decimal values. The nebula lighting uses a cool fill, a warm key on Crucible, and luminous markings against darker decks. The previous backdrops retain their lighting when enabled.
- **Throw visibility.** The wake used to cross the camera at launch. The local outgoing disc clears the eye before its model appears and the wake starts farther away. A segmented grip distinguishes the held disc from the background. Collision detection remains active throughout release.

## Solstice

![The central gold deck, both approach lanes and the right-hand gate during a Solstice launch](native/solstice.png)

The forward launch landed within seven units of the center. A separate route reached the west gate, crossed to the east gate, rejected an immediate return and reopened after the 2.2-second cooldown.

## Crucible

![A first-person crossing toward the striped stacks and the elevated beacon in Crucible](native/crucible.png)

The first raised landing was within one unit of the target. Direct throws at the two furnace stacks registered their first bank after 28 and 41 simulation ticks. Both shots retained the configured speed.

## Parallax

![Blue and violet nebula, high and low crossings, pilots and gold beacon in Parallax](native/parallax.png)

The first launch reached the high deck. A level throw after a dash on the upper crossing stayed in play at a height of 345.16 units. On a different route, a mint cell restored the spent charge and reset parry. The cell returned after seven seconds.

## Player model and uniforms

The source model has 2,560 triangles and seven textures. Each original PNG matches the supplied file byte for byte. The [cloth shader](../Assets/shaders/ricochet_cloth.shader) uses the orange panels as the dye region. The folds keep their shading, and the dark harness stays teal. The head, hands and armour use their own materials.

A close-up caught a double transform in the first rig. The revised model uses root-relative joint positions. The test host checks the head, elbows and knees relative to the pilot, then changes the same pilot's colour during the match. The host rejects out-of-range seat numbers. A separate [snapshot test](../tests/Program.cs) checks colour updates, replacement players, late joins and fallback to the default palette on older packets.

The first close-up showed a bright edge where the disc should be. The third-person model now holds the segmented grip at 49° and raises it to 78° on a parry. The rim and disc both disappear during release and when both charges are spent. These staged camera views isolate the poses.

| Ready | Release | Parry |
| --- | --- | --- |
| ![Tilted orange disc in hand](native/portrait.png) | ![Open hand on release](native/release.png) | ![Upright gold disc on parry](native/parry.png) |

[Compare the four uniforms in a staged lineup on Solstice](native/uniforms.png).

## How the checks ran

The s&box compiler built the game assembly and the native content worker compiled the 13 materials. The SDK’s Slang compiler built the uniform shader. The host mounted the project settings and compiled assets, loaded each scene, and drove movement, aim and buttons through s&box input. The camera rendered selected frames to bitmaps. The clock sample began halfway between fixed updates to avoid counting a partial tick at the boundary.

For each arena, the pilot also jumped, parried and dashed in the air. A throw perpendicular to the rim reversed at 1,160 units per second with one bank. An outward dash stopped 32 units inside the rail and still allowed a fall and respawn. The host cycled through all three arenas with the scoreboard shortcuts and checked for one active camera and the expected lights.

The gate, stack, pickup and high-shot checks used stationary opponents to isolate the interactions. The full Circuit used Re:Ricochet’s pilot logic to drive local inputs against active bots. The test host ran without a Steam session. Live networking, audio playback, human control feel and hardware frame rates remain untested.

## VR checks

The [engine’s OpenXR startup](https://github.com/Facepunch/sbox-public/blob/6028e3948a7818c1318275d4bb93685871d64336/engine/Sandbox.Engine/Platform/VR/VRSystem.cs) requires Windows. The Linux graphics host supplied synthetic headset and controller poses at the input boundary. It rendered the world-space UI to a single camera image. It did not connect a headset or submit frames to an OpenXR compositor.

All three arenas passed the same 13 checks, including camera eye selection, lean, snap-turn pivot, recentering, loss of hand tracking, throw origin and direction, and switching back to desktop. [Five simulation tests](../tests/VrChecks.cs) also check analog thresholds, movement, aim, charge consumption and collisions between the pilot and the release point.

![Parallax wrist display and controller aim with simulated tracking](native/vr-wrist.png)

### Check on a headset

1. Launch s&box on Windows with `-vr` and open the Circuit. Confirm a comfortable image in both eyes and correct tracking while leaning. Use `-vrdebug` for OpenXR diagnostics.
2. Check seated and standing recentering, wrist readability, aim at arm’s length and tracking recovery after putting a controller down.
3. Check snap turns, jumps, dashes, gate transitions and respawns for comfort. Confirm a held trigger repeats throws and a held parry does not retrigger.
4. Join from a second desktop client on the same build. Check shot placement, scores, controller latency and frame timing.
