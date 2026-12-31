using V = System.Numerics.Vector3;

namespace ReRicochet;

internal static partial class Courses
{
    // Two wings surround the low central hub. From each starting terrace,
    // run inward for the beacon or climb out to a balcony above the gates.
    static readonly Course Sun = new( ArenaId.Solstice, "Press E on either low violet gate to cross the arena",
        [new(490,0,0),new(245,424,128),new(-245,424,128),new(-490,0,0),
         new(-245,-424,128),new(245,-424,128),new(0,0,0),
         new(594,565,256),new(0,738,320),new(-594,565,256),
         new(-594,-565,256),new(0,-738,320),new(594,-565,256)],
        Course.DeckSides, 142, 12, 995, [4,1,2,5], [6,8,0,6,11,3],
        [(0,1),(1,2),(2,3),(3,4),(4,5),(5,0),
         (0,6),(1,6),(2,6),(3,6),(4,6),(5,6),
         (0,7),(7,8),(8,9),(9,3),(3,10),(10,11),(11,12),(12,0),
         (1,7),(2,9),(4,10),(5,12)],
        gates: [0,3], cells: [8,11] );

    // The low approaches pass beneath the two crosswalks. Side lifts offer
    // a direct climb to either crosswalk or the bridge between the stacks.
    static readonly Course Forge = new( ArenaId.Crucible, "Bank off the stacks or climb above them from either side",
        [new(-642,-458,0),new(0,-494,80),new(642,-458,0),new(692,0,168),
         new(642,458,0),new(0,494,80),new(-642,458,0),new(-692,0,168),
         new(-252,0,320),new(252,0,320),
         new(-327,-386,412),new(327,-386,412),new(327,386,412),new(-327,386,412)],
        Course.DeckSides, 126, 4, 885, [0,4,6,2], [8,12,1,9,10,5],
        [(0,1),(1,2),(2,3),(3,4),(4,5),(5,6),(6,7),(7,0),
         (7,8),(3,9),(8,9),(1,8),(1,9),(5,9),(5,8),
         (8,10),(10,11),(11,9),(9,12),(12,13),(13,8),
         (7,10),(7,13),(3,11),(3,12)],
        cells: [8,9], drums: [new( new(0,217,0), 56, 396 ),new( new(0,-217,0), 56, 396 )] );

    // The inner crossings pass at two heights. Farther out, pairs of
    // launchers cross diagonally to reach the four decks of the upper orbit.
    static readonly Course Orbit = new( ArenaId.Parallax, "Collect power-ups or take the side lanes to the top",
        [new(-591,-315,0),new(-200,-580,84),new(200,-580,84),new(591,-315,0),
         new(591,315,0),new(200,580,84),new(-200,580,84),new(-591,315,0),
         new(-295,0,165),new(0,-255,25),new(295,0,165),new(0,255,25),
         new(-936,-172,160),new(936,172,160),new(-300,-281,464),new(300,281,464),
         new(-300,281,464),new(300,-281,464),new(-936,172,160),new(936,-172,160)],
        Course.DeckSides, 119, 8, 1116, [0,4,7,3], [9,16,10,17,11,14,8,15],
        [(0,1),(1,2),(2,3),(3,4),(4,5),(5,6),(6,7),(7,0),
         (0,8),(7,8),(1,9),(2,9),(3,10),(4,10),(5,11),(6,11),
         (8,9),(9,10),(10,11),(11,8),(8,10),(9,11),
         (0,12),(4,13),(7,18),(3,19),(12,18),(13,19),
         (12,16),(18,14),(13,17),(19,15),
         (14,15),(15,16),(16,17),(17,14),(14,16),(15,17)],
        cells: [1,5] );
}
