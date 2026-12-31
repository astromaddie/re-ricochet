# Re:Ricochet arena guide

[Back to the project](../README.md) · [In-engine captures](playtest.md) · [Source and archive review](migration.md) · [Material settings](../tools/materials/README.md)

The three original Ricochet maps suggested different ways to control a fight. We used their elevation patterns, launch density and special interactions as references. Re:Ricochet has new platform arrangements, environments, materials and rules. The images below are offline Blender renders of the game meshes and surface maps. The lighting is approximate. Deck views use the 56-unit eye height with no players or HUD.

| Reference | Design cue | Re:Ricochet arena | Pads | Launch directions |
| --- | --- | --- | ---: | ---: |
| `rc_arena` | Level sightlines and teleport shortcuts | [Solstice](#solstice) | 7 | 24 |
| `rc_deathmatch` | Vertical movement between tiers | [Crucible](#crucible) | 10 | 30 |
| `rc_deathmatch2` | Dense routes and two pickup locations | [Parallax](#parallax) | 12 | 44 |

## Solstice

![Solstice from above, with six decks around the central beacon, a pair of gates and a solar marina](solstice.png)

**One level, two gates.** The six outer decks each have a direct route to the center and a launch to either neighbor. Follow the outer ring to stay mobile, or take the middle to threaten all six approaches. The beacon alternates between the middle and a gate deck.

Press **E** while standing on either violet deck to cross instantly. Each pilot has a 2.2-second gate cooldown. Your aim carries through and your momentum resets. If someone is waiting for the exit, turn toward them before crossing and time a parry.

Pearl ceramic, seafoam trim and a warm sun keep the center readable against the water. Violet lights pick out the gates, even when a gate deck also holds the gold beacon.

![A view from the near gate to the central pad, opposite gate, sailcloth and turbines](solstice-pilot.png)

## Crucible

![Crucible from above, showing an outer loop of eight platforms and a raised pair between the furnaces](crucible.png)

**Three tiers, two bank surfaces in the middle.** The low loop gives access to mid-level transfer pads and two high platforms. A white bar at the start of a cyan lane signals a climb. The four beacon positions alternate between the high pair and the transfer pads.

The two striped stacks block direct throws and stop a dash from cutting through the furnace. Throw off a flat side of a stack to catch a pilot crossing the gap. Shots can also bounce from the sides, tops and undersides of the raised platforms. A single bank is enough to double the ring-out score.

Rough metal grates and copper seams separate the landing pads from the molten channel. Warm furnace lights illuminate the undersides of nearby decks.

![A view across the high route between the two striped furnace stacks](crucible-pilot.png)

## Parallax

![Parallax from above with two crossing orbits, an orbital telescope and a ringed planet](parallax.png)

**Four deck heights, two intersecting shortcuts.** The center has a high crossing and a low crossing. A pilot on the high route can attack the lower landing, while a pilot underneath can bank a disc up into the fight. The beacon moves among the four inner pads.

To recover quickly, land near the center of a deck with a mint diamond. A cell refills both throws and clears the dash and parry cooldowns. A fully stocked pilot leaves it available. Each cell returns after seven seconds. The mint dot disappears from the radar while the station recharges.

Glacier-blue panels, polished rings and violet edge lights outline the platforms against the night sky. The telescope and planet give you fixed landmarks when you turn in midair.

![A high-deck view of three distinct launches, a mint pickup and the observatory](parallax-pilot.png)

## Editing a course

1. Open [Courses.cs](../Code/Simulation/Courses.cs). Pad coordinates use X and Y for the floor plane and Z for elevation. The radius is the center-to-side distance of the regular polygon. Each link creates two launch directions. The spawn array assigns the four seats. The beacon array controls rotation and can revisit a pad.
2. Move a pad or change a link. The lane directions and launch speeds, bot routes, radar, editor arcs and game meshes all derive from that definition. Keep four distinct spawn pads, a connected route graph and clear space for the full arc. The current snapshot carries two cell timers. Extend it before adding a third cell.
3. Select the arena controller with gizmos visible. Check the pad labels and the cyan route arcs. Each arc represents a launch from one end of the connection. Air dashes and enemy hits can alter a real flight.
4. Run `dotnet run --project tests/Simulation.csproj -c Release` from the project root. Traversal checks start in the middle and at 95% of either half-width of every lane. Then open the dedicated scene and check sightlines and landing readability during play.
5. To change the surface, edit the matching VMAT under [materials/arenas](../Assets/materials/arenas/) or use the [procedural texture generator](../tools/materials/README.md). The four materials use base color, normal, roughness, metalness and ambient occlusion maps. Light colors, ambient fill, bloom and local lights are set in [Stadium.cs](../Code/Presentation/Stadium.cs).
