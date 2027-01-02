# Re:Ricochet

**The unofficial spiritual successor nobody asked for.**

Valve’s most frequently installed, least frequently played multiplayer game gets a second bounce. Now powered by Source 2.

A first-person disc sport for [s&box](https://sbox.game/) on Source 2. Four pilots, three discs each. Knock a rival into the void or take their head off for one point. Bank the shot first for two. In the modern Circuit you can also hold the gold pad alone for three seconds to earn a point. First to 12 wins.

[![Red, blue and split pads on Solstice in s&box](docs/neon/solstice-after.png)](docs/neon.md)

*Captured in s&box. [Neon, discs and walk-through gates](docs/neon.md) · [Decapitators and power-ups](docs/combat.md) · [What changed from Ricochet?](docs/ricochet.md) · [Compare all six arenas on your phone](docs/compare.md) · [See the test results](docs/playtest.md)*

## Play the Circuit

1. Clone or extract the project and open [**re-ricochet.sbproj**](re-ricochet.sbproj) in the [s&box editor](https://sbox.game/learn/getting-started). Open **Assets/scenes/circuit.scene** and press **Play**.
2. Start on Solstice with three bots. Hold **W** for the first crossing. Use the entire black deck to dodge. To launch, run outward onto a yellow triangle beyond the rim. [Read the arrow tips](docs/platforms.md). They tilt up for climbs, stay flat for level crossings and dip 10° for drops. Hold **Tab** to locate the gold beacon.
3. Play through the rotation below, or hold **Tab** and press a number as host to switch immediately. Changing arenas starts a fresh round and keeps the players. Select a dedicated scene in **Assets/scenes/** to practice one map on repeat.

| Shortcut | Arena | How to play it |
| --- | --- | --- |
| Tab + 1 | [Solstice](docs/arenas.md#solstice) | Climb from the central hub to either high balcony. Walk through either violet ring to flank from the opposite pad. |
| Tab + 2 | [Crucible](docs/arenas.md#crucible) | Take the high walkways or slip underneath. Use striped furnace stacks for cover and bank shots. |
| Tab + 3 | [Parallax](docs/arenas.md#parallax) | Cross beneath the four-deck upper orbit or take a side route to the top. Look for power-ups on the middle tier. |
| Tab + 4 | [Switchyard](docs/switchyard.png) | Practice on the original Re:Ricochet grid, available separately from the three-map rotation. |
| Tab + 5 | [rc_arena](Assets/scenes/rc_arena.scene) | Work the two loops, bank off the yellow rails or throw through a violet portal. |
| Tab + 6 | [rc_deathmatch](Assets/scenes/rc_deathmatch.scene) | Take a corner launcher and let the second jump carry you to the upper tier. |
| Tab + 7 | [rc_deathmatch2](Assets/scenes/rc_deathmatch2.scene) | Drop through three levels of decks and intercept opponents at the two power-ups. |

## Play the Classic Circuit

Open [**Assets/scenes/classic.scene**](Assets/scenes/classic.scene) to cycle through the three imported maps. Score through ring-outs and decapitations. The beacon is off by default. Host shortcuts change the arena and keep your session’s rules. Run along the animated yellow arrows to launch. Level desktop shots line up with the thin reflective rails.

Both circuits use the original red and blue geometric patterns on black. Only the coloured markings emit light. The classic decks keep their original texture coordinates. The six original sky faces surround the play space. The modern Circuit keeps its own nebula and the optional earlier backdrops. [Explore all six layouts](docs/arenas.md).

Re:Ricochet is an independent fan project. The original maps, WAD textures, sky and [player model](tools/player/README.md) come from Valve’s Ricochet. The new disc is modelled after the held and flying models in the supplied July 2002 archive. All converted assets needed to play are included.

## Controls

| Default control | Action |
| --- | --- |
| WASD and mouse | Move and look freely. Throws and parries start level |
| Left mouse | Throw, or hold to keep throwing. Three discs recharge at one every 0.9 seconds |
| R | Fire a Decapitator. Costs all three discs, or one with Fast Shot |
| Right mouse | Parry a front-facing disc for 0.22 seconds and redirect it along your aim |
| Space | Jump |
| Shift | Dash, including in midair |
| Tab | Show radar, scores and controls |

**A Decapitator can come back at you.** Parrying a red blade transfers the shot and its score to the defender. Look up or down freely and follow the ring on the horizon. Collect the gold double arrow to unlock vertical throws and parries for 12 seconds. [See the five power-ups and their combinations](docs/combat.md).

For private play, stop the game, select the object named after the scene and enable **Host Lobby** on its **Re:Ricochet Arena** component. Start play and use the s&box invite controls. Check the editor's lobby privacy setting, which can override the requested privacy. Use the same revision on every client. Joining players replace bots. A departing player's seat resets to a bot, and the lobby ends when the host leaves.

## Play in VR

**Experimental Windows OpenXR support.** Connect the headset and both controllers, set the active OpenXR runtime, then start s&box with the `-vr` launch option and play the project. The game uses the desktop controls above when no VR session is active. The tested SDK requires Windows for headset output.

| Controller | Action |
| --- | --- |
| Left stick | Move relative to the direction you’re looking. Click to recenter |
| Right stick | Flick left or right to turn 30°. Return to center between turns. Click to fire a Decapitator |
| Right trigger | Aim with the right controller and squeeze to throw. Hold to repeat |
| Left trigger | Squeeze to parry. Release before the next parry |
| Right A / B | Jump / dash |
| Left Y | Hold for scoreboard and controls |

On Index controllers, use left B for the scoreboard. Turn your left wrist toward you for ammo, cooldowns and active powers. The dotted line shows your throwing direction. The host limits hand reach to 32 units and checks for obstructions between your pilot and the release point. Both desktop and VR clients must use the same project revision.

[Verification and headset checklist](docs/playtest.md#vr-checks). This build has been tested with simulated poses. Physical headset testing is still pending.

## Disc and plasma

![The eight deployed points and glowing inner and outer tracks of a disc in flight](docs/neon/flight.png)

On desktop, you hold the disc low on the right. Throws still follow the reticle. Enter `rr_showdisc false` in the console for Ricochet’s [HUD-only view](docs/neon.md#discs). Use `rr_showdisc true` to bring the disc back. VR follows your right hand.

The [disc mesh](Code/Presentation/DiscModel.cs) has a hollow 16-sided grip and eight swept points that extend in flight. A [metal shader](Assets/shaders/disc_metal.shader) lights the rim in the pilot’s colour. A travelling point light illuminates nearby surfaces. A bank throws sparks away from the contact and turns an ordinary disc gold. Lethal discs have a red cutting edge even after a bank.

The [wake and burst code](Code/Presentation/Plasma.cs) uses a 0.21-second position history and keeps the exact contact in the path. A portal breaks the path. The [alpha profiles](Code/Presentation/PlasmaMaterials.cs) soften each layer. The host sends the bounce point and normal, and each client draws the effect locally.

## Player uniforms

![A pilot in the original uniform on Solstice](docs/combat/pilot.png)

Select **Re:Ricochet Arena → Uniforms** in the editor to set the four seat colours. Each seat keeps its colour when a pilot replaces a bot or the arena changes. Matching unpowered discs, trails and scoreboard labels identify the seats in desktop and VR play.

A host mod can change a colour mid-match. For example, a component on the arena controller can make the first uniform cyan with one call.

```csharp
GetComponent<ReRicochet.Switchyard>().SetUniformColor( 0, new Color( 0.12f, 0.88f, 1f ) );
```

The API accepts zero-based seats 0 to 3. It returns false for invalid seats, non-finite RGB values or client calls. Each full snapshot carries the four opaque RGB colours, including for late joiners. Choose contrasting colours that remain legible against the night sky. Gold marks parries, banked shots, the beacon and the Vertical Aim pickup.

The [cloth shader](Assets/shaders/ricochet_cloth.shader) dyes the original orange panels while keeping the harness, skin and armour intact. The supplied T-pose now has a [ten-bone rig](Code/Presentation/ClassicPilot.cs). The game drives the head, arms, knees and throwing hand from movement, aim, guard and cooldown. Assign **Pilot Model** to use a custom model in place of the built-in rig. Its materials control how it accepts tint. Decapitations use the built-in rig so the head and suit can separate.

## Mod the game

With editor gizmos visible, select the arena controller to see pad indices, spawn positions and launch arcs. Change **Starting Arena** to preview another course. The full scene, lighting and camera are built at play time. Disable **Rotate Arenas** to repeat the current course. The component also controls the score limit, disc speed, knockback, maximum bounces, bot precision, field of view and effects volume. Disable **Enable Beacon** to score only on ring-outs and decapitations. On the modern maps, enable **Use Previous Skyboxes** to restore the earlier backdrops and lighting. Assign **Deck Material** to override the modern floor VMAT.

For an example mod, add [Vault Boost](Code/VaultBoost.cs) to the same object and set **Speed Scale** to 1.5. Compare ground and aerial throws. To create another mod, implement [IDiscModifier](Code/Simulation/IDiscModifier.cs) in a component in `Code/`. The host calls enabled modifiers in order when a pilot throws. The context includes the arena ID, seat, pad index (−1 in flight), airborne status and beacon occupancy. Set `Speed` in world units per second and scale `PushMultiplier`. The host clamps the results. A parried disc keeps the tuning.

| Change | Start here |
| --- | --- |
| Pads, launch connections, rim, spawns and beacon sequence | [ModernCourses.cs](Code/Simulation/ModernCourses.cs) and [Courses.cs](Code/Simulation/Courses.cs) |
| Classic geometry, launchers and lighting | [Importer](tools/classic/README.md), [ClassicLayout.cs](Code/Simulation/ClassicLayout.cs) and [ClassicWorld.cs](Code/Presentation/ClassicWorld.cs) |
| Geometry, gates, furnace stacks and rails | [Coursescapes.cs](Code/Presentation/Coursescapes.cs) |
| Scenery and lighting | [Nebula.cs](Code/Presentation/Nebula.cs), [Backdrops.cs](Code/Presentation/Backdrops.cs) and [Stadium.cs](Code/Presentation/Stadium.cs) |
| Deck patterns, launcher surfaces and custom finishes | [NeonDecks.cs](Code/Presentation/NeonDecks.cs), [WAD materials](Assets/classic/materials/) and [optional deck finishes](tools/materials/README.md) |
| Pickup rotation, combat effects and icon meshes | [Powers.cs](Code/Simulation/Powers.cs), [CombatView.cs](Code/Presentation/CombatView.cs) and [PowerModels.cs](Code/Presentation/PowerModels.cs) |
| Movement, abilities, scoring and round progression | [Match.cs](Code/Simulation/Match.cs) |
| Swept collisions, reflections and parries | [Flight.cs](Code/Simulation/Flight.cs) |
| Bot navigation and aim | [Pilot.cs](Code/Simulation/Pilot.cs) |
| Networking, input and snapshots | [Switchyard.cs](Code/Switchyard.cs) and [FrameWire.cs](Code/Simulation/FrameWire.cs) |
| OpenXR poses, controls and spatial displays | [VrRig.cs](Code/Presentation/VrRig.cs), [VrControls.cs](Code/Simulation/VrControls.cs) and [VrHud.cs](Code/Presentation/VrHud.cs) |
| HUD and editor preview | [MatchHud.cs](Code/Presentation/MatchHud.cs) and [CoursePreview.cs](Code/Presentation/CoursePreview.cs) |

The host runs at 60 Hz. Keep [Physics.config](ProjectSettings/Physics.config), the project tick rate and `Arena.Step` in sync. Extra scenery has no gameplay collision by itself. The [arena guide](docs/arenas.md#editing-a-course) explains how to change a layout and rerun traversal checks.

## Local asset tools

The [classic importer](tools/classic/README.md) rebuilds the three levels, all 65 WAD materials and six sky faces with Python 3.10 or later. To compare the output with the included assets, use a separate destination.

```sh
python3 tools/classic/import_levels.py /path/to/ricochet_2002-07-12.zip --output /tmp/classic-check
diff -qr Assets/classic /tmp/classic-check
```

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
python3 -B -m unittest discover -s tools/classic -v
python3 -B -m unittest discover -s tools/wad -v
python3 -B -m unittest discover -s tools/bsp -v
python3 -B -m unittest discover -s tools/materials -v
```

See the [combat checks](docs/combat.md#verification) and the [native s&box playtest](docs/playtest.md) for results and in-game captures. The graphics host used scripted inputs and software Vulkan. Live multiplayer, audio playback, hardware performance and human play feel still need a separate check. See the [verification notes](docs/migration.md#verification).
