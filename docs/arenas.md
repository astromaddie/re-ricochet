# Re:Ricochet arena guide

[Back to the project](../README.md) · [In-engine captures](playtest.md) · [Source and archive review](migration.md) · [Material settings](../tools/materials/README.md)

The Circuit opens on Solstice, climbs through Crucible and finishes on Parallax. Each arena faces a different part of the same blue and violet nebula. Look for cyan launches on the dark decks and a gold ring over the active beacon. The three first-person screenshots are [captures from s&box](playtest.md).

The original Ricochet maps suggested different ways to control a fight. We used their elevation patterns, launch density and special interactions as references for new layouts.

| Reference | Design cue | Re:Ricochet arena | Pads | Launch directions |
| --- | --- | --- | ---: | ---: |
| `rc_arena` | Level sightlines and teleport shortcuts | [Solstice](#solstice) | 7 | 24 |
| `rc_deathmatch` | Vertical movement between tiers | [Crucible](#crucible) | 10 | 30 |
| `rc_deathmatch2` | Dense routes and two pickup locations | [Parallax](#parallax) | 12 | 44 |

## Changing the sky

In the s&box editor, open [circuit.scene](../Assets/scenes/circuit.scene) and select **Circuit** in the hierarchy. On the **Re:Ricochet Arena** component, enable **Use Previous Skyboxes** to restore the [earlier scenery and lighting](#archived-blender-gallery). Clear the checkbox to return to the nebula. Press **Play** after changing the setting.

In a dedicated scene, select the object named after the arena. Each scene saves its own `UsePreviousSkyboxes` value. The choice applies when the arena loads and leaves the routes, collisions and scoring unchanged.

## Solstice

![The first launch toward the central gold deck in Solstice](native/solstice.png)

**One level, two gates.** The six outer decks each have a direct route to the center and a launch to either neighbor. Follow the outer ring to stay mobile, or take the middle to threaten all six approaches. The beacon alternates between the middle and a gate deck.

Press **E** while standing on either violet deck to cross instantly. Each pilot has a 2.2-second gate cooldown. Your aim carries through and your momentum resets. If someone is waiting for the exit, turn toward them before crossing and time a parry.

Violet lights pick out the gates even when a gate deck also holds the gold beacon.

## Crucible

![A rising launch toward the striped furnace stacks in Crucible](native/crucible.png)

**Three tiers, two bank surfaces in the middle.** The low loop gives access to mid-level transfer pads and two high platforms. A white bar at the start of a cyan lane signals a climb. The four beacon positions alternate between the high pair and the transfer pads.

The two striped stacks block direct throws and stop a dash from cutting through the furnace. Throw off a flat side of a stack to catch a pilot crossing the gap. Shots can also bounce from the sides, tops and undersides of the raised platforms. A single bank is enough to double the ring-out score.

## Parallax

![The approach to the high and low crossings in Parallax](native/parallax.png)

**Four deck heights, two intersecting shortcuts.** The center has a high crossing and a low crossing. A pilot on the high route can attack the lower landing, while a pilot underneath can bank a disc up into the fight. The beacon moves among the four inner pads.

To recover quickly, land near the center of a deck with a mint diamond. A cell refills both throws and clears the dash and parry cooldowns. A fully stocked pilot leaves it available. Each cell returns after seven seconds. The mint dot disappears from the radar while the station recharges.

## Editing a course

1. Open [Courses.cs](../Code/Simulation/Courses.cs). Pad coordinates use X and Y for the floor plane and Z for elevation. The radius is the center-to-side distance of the regular polygon. Each link creates two launch directions. The spawn array assigns the four seats. The beacon array controls rotation and can revisit a pad.
2. Move a pad or change a link. The lane directions and launch speeds, bot routes, radar, editor arcs and game meshes all derive from that definition. Keep four distinct spawn pads, a connected route graph and clear space for the full arc. The current snapshot carries two cell timers. Extend it before adding a third cell.
3. Select the arena controller with gizmos visible. Check the pad labels and the cyan route arcs. Each arc represents a launch from one end of the connection. Air dashes and enemy hits can alter a real flight.
4. Run `dotnet run --project tests/Simulation.csproj -c Release` from the project root. Traversal checks start in the middle and at 95% of either half-width of every lane. Then open the dedicated scene and check sightlines and landing readability during play.
5. To change the surface, edit the matching VMAT under [materials/arenas](../Assets/materials/arenas/) or use the [procedural texture generator](../tools/materials/README.md). The four materials use base color, normal, roughness, metalness and ambient occlusion maps. Light colors, ambient fill, bloom and local lights are set in [Stadium.cs](../Code/Presentation/Stadium.cs).

## Archived Blender gallery

These offline Blender renders show the **previous physical skyboxes** built by [Backdrops.cs](../Code/Presentation/Backdrops.cs). The marina, forge and orbital observatory remain available through [Use Previous Skyboxes](#changing-the-sky). Blender approximates the lighting. The deck views use a 56-unit eye height with players and HUD hidden.

| Arena | Overhead | Deck view |
| --- | --- | --- |
| Solstice | ![Six decks arranged around a central beacon over a solar marina](solstice.png) | ![The gate approach with sails and turbines beyond the landing](solstice-pilot.png) |
| Crucible | ![Eight outer platforms and a raised pair above a molten channel](crucible.png) | ![The high route between the two striped stacks](crucible-pilot.png) |
| Parallax | ![Two crossing orbits, a telescope and a ringed planet](parallax.png) | ![Three launch lanes and a mint pickup above the observatory](parallax-pilot.png) |

The [archived Switchyard overview](switchyard.png) shows the practice grid with its earlier skyline.
