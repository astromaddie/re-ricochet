using V = System.Numerics.Vector3;
using static ReRicochet.Arena;

namespace ReRicochet;

// Values are serialized in scene files and host snapshots. Append new arenas here.
public enum ArenaId { Switchyard, Solstice, Crucible, Parallax }

internal readonly record struct Lane( int To, V Axis, float Trigger, float Width, int Ticks );
internal readonly record struct Drum( V Center, float Radius, float Top );

// All polygons use the distance to a side, with the first face pointing +X.
// Shared plane normals keep the drawing, collisions and lane placement aligned.
internal sealed class Course
{
    public readonly ArenaId Id;
    public readonly V[] Pads, Normals, Walls;
    public readonly int[] Spawns, Beacons, Gates, Cells;
    public readonly Drum[] Drums;
    public readonly float Radius, Rim, CornerRadius, DiscCeiling;
    public readonly Lane[][] Exits;
    public readonly string Hint;
    readonly int[,] next;

    public Course( ArenaId id, string hint, V[] pads, int sides, float radius, int wallCount,
        float rim, int[] spawns, int[] beacons, (int, int)[] links,
        int[] gates = null, int[] cells = null, Drum[] drums = null )
    {
        Id = id;
        Hint = hint;
        Pads = pads;
        Radius = radius;
        Rim = rim;
        CornerRadius = radius / MathF.Cos( MathF.PI / sides );
        DiscCeiling = Pads.Max( p => p.Z ) + 340;
        Spawns = spawns;
        Beacons = beacons;
        Gates = gates ?? [];
        Cells = cells ?? [];
        Drums = drums ?? [];
        Normals = Planes( sides );
        Walls = Planes( wallCount );

        int n = Pads.Length;
        var lanes = new List<Lane>[n];
        for ( int i = 0; i < n; i++ ) lanes[i] = new();
        foreach ( var (a, b) in links )
        {
            Add( a, b );
            Add( b, a );
        }

        void Add( int start, int end )
        {
            V d = Pads[end] - Pads[start];
            V axis = Unit( Flat( d ) );
            float edge = Radius / Normals.Max( normal => V.Dot( axis, normal ) );
            int ticks = Math.Clamp( (int)MathF.Round( Flat( d ).Length() / 10 ), 36, 56 );
            if ( MathF.Abs( d.Z ) > 100 ) ticks = Math.Max( ticks, 48 );
            lanes[start].Add( id == ArenaId.Switchyard
                ? new Lane( end, axis, 93, 52, 41 )
                : new Lane( end, axis, edge - 52, 32, ticks ) );
        }

        Exits = lanes.Select( l => l.ToArray() ).ToArray();
        // Compute the next shortest hop towards each goal once for every bot.
        next = new int[n,n];
        for ( int goal = 0; goal < n; goal++ )
        {
            var pending = new Queue<int>();
            var seen = new bool[n];
            pending.Enqueue( goal );
            seen[goal] = true;
            next[goal,goal] = goal;
            while ( pending.Count > 0 )
            {
                int at = pending.Dequeue();
                foreach ( var route in Exits[at] )
                {
                    if ( seen[route.To] ) continue;
                    seen[route.To] = true;
                    next[route.To,goal] = at;
                    pending.Enqueue( route.To );
                }
            }
            if ( seen.Any( v => !v ) ) throw new InvalidOperationException( $"Disconnected arena {id}" );
        }
    }

    static V[] Planes( int sides ) => sides == 4
        ? [V.UnitX, V.UnitY, -V.UnitX, -V.UnitY]
        : Enumerable.Range( 0, sides ).Select( i => Direction( i * 360f / sides ) ).ToArray();

    public int Next( int from, int goal ) => next[from,goal];

    public float SpawnYaw( int seat )
    {
        int pad = Spawns[seat];
        var inward = -Pads[pad];
        if ( Id == ArenaId.Switchyard ) return Heading( inward );

        // The arena center can lie between launchers. Face the closest heading
        // with a marked route so forward movement takes the first crossing.
        return Heading( Exits[pad].MaxBy( lane => V.Dot( lane.Axis, inward ) ).Axis );
    }

    // At a fork, the edges of two painted lanes may overlap. Choose by intended
    // direction before testing the launch line, regardless of link order.
    public Lane? Launch( int from, V position, V wish )
    {
        var offset = position - Pads[from];
        float best = 0.72f;
        Lane? choice = null;
        foreach ( var lane in Exits[from] )
        {
            float alignment = V.Dot( wish, lane.Axis );
            if ( alignment < best || MathF.Abs( V.Cross( offset, lane.Axis ).Z ) > lane.Width ) continue;
            best = alignment;
            choice = lane;
        }
        return choice is Lane selected && V.Dot( offset, selected.Axis ) >= selected.Trigger ? choice : null;
    }

    // Keep pilots, their first-person disc and the extrapolated client view on
    // the inner side of the rails. A glancing contact slides and still falls.
    public V MovePilot( V start, ref V velocity, float duration, out bool landed )
    {
        V point = start + velocity * duration;
        const float clearance = 32;
        foreach ( var face in Walls )
        {
            float overlap = V.Dot( point, face ) - (Rim - clearance);
            if ( overlap <= 0 ) continue;
            point -= face * overlap;
            velocity -= face * MathF.Max( 0, V.Dot( velocity, face ) );
        }
        foreach ( var stack in Drums )
        {
            if ( point.Z >= stack.Top ) continue;
            var offset = Flat( point - stack.Center );
            float limit = stack.Radius + 16;
            if ( offset.LengthSquared() >= limit * limit ) continue;
            var outward = offset.LengthSquared() < 0.001f ? V.UnitX : Unit( offset );
            point += outward * limit - offset;
            velocity -= outward * MathF.Min( 0, V.Dot( velocity, outward ) );
        }

        // One-way decks permit a recovery dash from underneath.
        int below = Below( point );
        landed = below >= 0 && start.Z >= Pads[below].Z && point.Z <= Pads[below].Z;
        if ( landed )
        {
            point.Z = Pads[below].Z;
            velocity.Z = 0;
        }
        return point;
    }

    public int NearestPad( V p )
    {
        int best = 0;
        float distance = float.PositiveInfinity;
        for ( int i = 0; i < Pads.Length; i++ )
        {
            float d = Flat( p - Pads[i] ).LengthSquared();
            if ( d >= distance ) continue;
            distance = d;
            best = i;
        }
        return best;
    }

    public int Below( V p )
    {
        int index = NearestPad( p );
        var delta = p - Pads[index];
        foreach ( var normal in Normals )
            if ( V.Dot( delta, normal ) > Radius + 0.001f ) return -1;
        return index;
    }

    public int Ground( Runner p )
    {
        if ( p.Velocity.Z != 0 || p.Respawn > 0 ) return -1;
        int index = Below( p.Pos );
        return index >= 0 && p.Pos.Z == Pads[index].Z ? index : -1;
    }

    public int GateExit( int tile ) => Gates.Length == 2
        ? tile == Gates[0] ? Gates[1] : tile == Gates[1] ? Gates[0] : -1
        : -1;
}

internal static class Courses
{
    public static ArenaId Next( ArenaId id ) => id switch {
        ArenaId.Solstice => ArenaId.Crucible,
        ArenaId.Crucible => ArenaId.Parallax,
        _ => ArenaId.Solstice
    };

    public static Course Get( ArenaId id ) => id switch {
        ArenaId.Solstice => Sun,
        ArenaId.Crucible => Forge,
        ArenaId.Parallax => Orbit,
        _ => Yard
    };

    static readonly Course Yard = new( ArenaId.Switchyard, "Run along the arrows to cross the gaps",
        Enumerable.Range( 0, 9 ).Select( Pad ).ToArray(), 4, HalfPad, 4, Boundary, Home, Arena.Rotation,
        [(0,1),(1,2),(3,4),(4,5),(6,7),(7,8),(0,3),(3,6),(1,4),(4,7),(2,5),(5,8)] );

    // Six outside decks, one central contest, two paired phase gates.
    static readonly Course Sun = new( ArenaId.Solstice, "Press E on a violet gate to cross the arena",
        [new(490,0,0),new(245,424,0),new(-245,424,0),new(-490,0,0),
         new(-245,-424,0),new(245,-424,0),new(0,0,0)],
        24, 153, 12, 696, [4,1,2,5], [6,0,6,3],
        [(0,1),(1,2),(2,3),(3,4),(4,5),(5,0),(0,6),(1,6),(2,6),(3,6),(4,6),(5,6)],
        gates: [0,3] );

    // The hexagonal crowns overlook a lower loop. Two cylindrical heat
    // exchangers split lines of fire while leaving a bank lane through the middle.
    static readonly Course Forge = new( ArenaId.Crucible, "Bank shots off the two striped furnace stacks",
        [new(-554,-404,0),new(0,-494,80),new(554,-404,0),new(596,0,0),
         new(554,404,0),new(0,494,80),new(-554,404,0),new(-596,0,0),
         new(-224,0,160),new(224,0,160)],
        6, 138, 4, 795, [0,4,6,2], [8,5,9,1],
        [(0,1),(1,2),(2,3),(3,4),(4,5),(5,6),(6,7),(7,0),(7,8),(3,9),
         (8,9),(1,8),(1,9),(5,9),(5,8)],
        drums: [new( new(0,217,0), 56, 269 ),new( new(0,-217,0), 56, 269 )] );

    // Interlocking orbits. The two shortcuts across the empty core cross at
    // different heights, with a recharge cell on each side of the long route.
    static readonly Course Orbit = new( ArenaId.Parallax, "Collect mint cells for ammo and instant ability resets",
        [new(-591,-315,0),new(-200,-580,84),new(200,-580,84),new(591,-315,0),
         new(591,315,0),new(200,580,84),new(-200,580,84),new(-591,315,0),
         new(-295,0,165),new(0,-255,25),new(295,0,165),new(0,255,25)],
        8, 122, 8, 850, [0,4,7,3], [9,10,11,8],
        [(0,1),(1,2),(2,3),(3,4),(4,5),(5,6),(6,7),(7,0),
         (0,8),(7,8),(1,9),(2,9),(3,10),(4,10),(5,11),(6,11),
         (8,9),(9,10),(10,11),(11,8),(8,10),(9,11)],
        cells: [1,5] );
}
