# Re:Ricochet arena guide

[Back to the project](../README.md) · [In-engine captures](playtest.md) · [Source and archive review](migration.md) · [Material settings](../tools/materials/README.md)

Open [circuit.scene](../Assets/scenes/circuit.scene) to play Solstice, Crucible and Parallax in order. Open [classic.scene](../Assets/scenes/classic.scene) for the three imported Ricochet maps. Each rotation loops after its third round. For practice, the individual scenes below repeat a single arena.

Both rotations use Re:Ricochet’s four-player rules. A direct ring-out or decapitation earns one point. A banked one earns two. [All five power-ups](combat.md) appear in both rotations and on Switchyard. The modern Circuit also awards a point for holding the gold beacon alone for three seconds. **The beacon is off by default in the classic scenes.** Switching maps with a host shortcut keeps the current scene’s settings.

## Modern Circuit

Fight on the full black deck, right up to the edge. To cross a gap, run outward onto an animated yellow triangle. The launch line sits two units beyond the deck’s outermost corner. You can stop or walk back before crossing that line. A sideways dodge or an impact alone cannot trigger it.

The three arenas use different pairs of original red and blue geometric motifs on the tops and undersides. Solstice’s centre combines both colours. These patterns identify the platforms. Players keep their own uniform colours.

![Solstice deck with the launcher triangles outside the main play surface](native/launcher.png)

**Look at the tip.** A horizontal arrow leads straight across. A raised tip leads up, with steeper angles for higher climbs. A 10° dip marks a drop. [Compare the launchers from above and from the side](platforms.md). Every link works in both directions. An orange stripe marks the bank surface at eye height on the highest deck.

| Host shortcut | Arena | Pads | Heights in units | Launch directions |
| --- | --- | ---: | --- | ---: |
| Tab + 1 | [Solstice](#solstice) | 13 | 0, 128, 256, 320 | 48 |
| Tab + 2 | [Crucible](#crucible) | 14 | 0, 80, 168, 320, 412 | 50 |
| Tab + 3 | [Parallax](#parallax) | 20 | 0, 25, 84, 160, 165, 464 | 76 |

**Tab + 4** selects [Switchyard](../Assets/scenes/switchyard.scene), a separate practice grid. See [in-engine captures](playtest.md) for the first-person views.

## Changing the sky

In the s&box editor, open [circuit.scene](../Assets/scenes/circuit.scene) and select **Circuit** in the hierarchy. On the **Re:Ricochet Arena** component, enable **Use Previous Skyboxes** to restore the [earlier scenery and lighting](#archived-blender-gallery). Clear the checkbox to return to the nebula. Press **Play** after changing the setting.

In a dedicated modern scene, select the object named after the arena. Each scene saves its own `UsePreviousSkyboxes` value. The choice applies when the arena loads and leaves the routes, collisions and scoring unchanged. The classic maps always use their six original sky faces.

## Solstice

![The approach to the gold central deck on Solstice](native/solstice.png)

[Play Solstice](../Assets/scenes/solstice.scene) · **Tab + 1**

From any starting terrace, run forward to drop 128 units into the central fight. For a flank, turn outward and climb to a balcony. Each wing connects two balconies across a summit 320 units above the hub. A power-up spawns on each summit. The beacon visits the center, the summits and both low gates.

Press **E** on a violet gate deck to cross instantly. Your aim carries through, your momentum resets and the gate locks for 2.2 seconds for you. Turn toward a waiting opponent before crossing and be ready to parry. From either gate, the steepest arrows mark direct climbs to the balconies.

## Crucible

![The lower approach beneath Crucible’s elevated paths](native/crucible.png)

[Play Crucible](../Assets/scenes/crucible.scene) · **Tab + 2**

The two striped stacks protect the lower lanes. Launch between them to contest the central bridge at 320 units, or take a side platform to reach the two higher crossings. At 412 units, those decks clear the 396-unit stacks. The beacon cycles between the bridge, high crossings and low transfer pads.

Bank a disc off a stack to intercept a landing. A stack also stops a dash. When a rival goes overhead, the sides, tops and undersides of the elevated decks give you additional bank angles.

## Parallax

![Parallax’s inner crossings beneath the upper orbit](native/parallax.png)

[Play Parallax](../Assets/scenes/parallax.scene) · **Tab + 3**

Take the inner crossings at 25 and 165 units for the shortest way through the middle. On either outer flank, two launchers send pilots diagonally up to a four-deck orbit at 464 units. Up there you can cross straight through the center or follow the perimeter to avoid an incoming shot. The beacon alternates between the inner and upper routes.

Look for two power-ups at height 84 on opposite sides of the lower orbit. Hold Tab to check the radar. Each dot takes the colour of the current power-up and disappears for ten seconds after collection.

## Classic rotation

The classic maps use the [supplied BSP layouts and WAD artwork](migration.md#classic-level-import). Follow the original animated arrows. Some routes are one-way. The three maps contain 84 jump brushes, the invisible volumes that trigger launches. Four of these catch players in midair, leaving **80 directed routes** that start on decks.

| Host shortcut | Dedicated scene | Landing surfaces | Heights in units | Directed launches |
| --- | --- | ---: | --- | ---: |
| Tab + 5 | [rc_arena](../Assets/scenes/rc_arena.scene) | 8 decks and 4 pickup tiles | 0 | 16 |
| Tab + 6 | [rc_deathmatch](../Assets/scenes/rc_deathmatch.scene) | 9 decks | 0, 256 | 20 |
| Tab + 7 | [rc_deathmatch2](../Assets/scenes/rc_deathmatch2.scene) | 18 decks | 0, 256, 512 | 44 |

### rc_arena

![The original red and blue routes on rc_arena](native/rc_arena.png)

Two loops of four decks face each other. From either inner deck, walk onto the small diamond tiles to collect the central power-up. Use a violet side portal to cross to the other loop or throw a disc through it to attack the far side. Entering a portal activates it automatically. Solstice’s **E** control applies only to its own gates.

### rc_deathmatch

![The two tiers of rc_deathmatch](native/rc_deathmatch.png)

The four outer decks on the lower floor each offer a direct run to the center and a corner launch to the upper floor. The corner route redirects you in midair. Let the second launch carry you before dashing. Look for the floating pickup above the middle deck where the upper routes cross.

### rc_deathmatch2

![The stacked routes of rc_deathmatch2](native/rc_deathmatch2.png)

Each of the three levels has six decks. Several share the same horizontal position, so check the arrows and look up before committing to a jump. Two routes drop directly from the top floor to the bottom. Watch for two power-ups near the elevated routes.

## Editing a course

1. Open [ModernCourses.cs](../Code/Simulation/ModernCourses.cs) for the modern Circuit. [Courses.cs](../Code/Simulation/Courses.cs) defines Switchyard and builds the route graph. Pad coordinates use X and Y for the floor plane and Z for elevation. The radius is the center-to-side distance of the regular polygon. Each link creates two launch directions. Arrows align with a face or a corner every 9 degrees. Leave at least 36 degrees between neighbouring arrows after rounding. The spawn array assigns the four seats. The beacon array controls rotation and can revisit a pad.
2. Move a pad or change a link. The lane directions and launch speeds, bot routes, radar, editor arcs and game meshes all derive from that definition. Keep four distinct spawn pads, a connected route graph and clear space for the full arc. The current snapshot carries two cell timers. Extend it before adding a third cell.
3. Select the arena controller with gizmos visible. Check the pad labels and the cyan route arcs. Each arc represents a launch from one end of the connection. Air dashes and enemy hits can alter a real flight.
4. Run `dotnet run --project tests/Simulation.csproj -c Release` from the project root. Traversal checks start in the middle and at 95% of either half-width of every lane. Then open the dedicated scene and check sightlines and landing readability during play.
5. [NeonDecks.cs](../Code/Presentation/NeonDecks.cs) picks the platform motif and projects the WAD materials onto the decks and launch tabs. Assign **Deck Material** to use a custom finish. The [earlier deck materials](../Assets/materials/arenas/) and [procedural texture generator](../tools/materials/README.md) are still available. Light colors, ambient fill, bloom and local lights are set in [Stadium.cs](../Code/Presentation/Stadium.cs).

For the classic maps, see the [level importer](../tools/classic/README.md). The editor draws their rail outlines, pickup locations, portals and directed launch arcs from the converted map data.

## Archived Blender gallery

These offline Blender renders show the **previous physical skyboxes** built by [Backdrops.cs](../Code/Presentation/Backdrops.cs). The marina, forge and orbital observatory remain available through [Use Previous Skyboxes](#changing-the-sky). The renders show the earlier 7-, 10- and 12-pad layouts. Changing the sky keeps the current courses. Blender approximates the lighting. The deck views use a 56-unit eye height with players and HUD hidden.

| Arena | Overhead | Deck view |
| --- | --- | --- |
| Solstice | ![Six decks arranged around a central beacon over a solar marina](solstice.png) | ![The gate approach with sails and turbines beyond the landing](solstice-pilot.png) |
| Crucible | ![Eight outer platforms and a raised pair above a molten channel](crucible.png) | ![The high route between the two striped stacks](crucible-pilot.png) |
| Parallax | ![Two crossing orbits, a telescope and a ringed planet](parallax.png) | ![Three launch lanes and a mint pickup above the observatory](parallax-pilot.png) |

The [archived Switchyard overview](switchyard.png) shows the practice grid with its earlier skyline.
