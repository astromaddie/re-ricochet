using V = System.Numerics.Vector3;
using static ReRicochet.Arena;

namespace ReRicochet;

// Values are serialized in scene files and host snapshots. Append new arenas here.
public enum ArenaId { Switchyard, Solstice, Crucible, Parallax, RcArena, RcDeathmatch, RcDeathmatch2 }

internal readonly record struct Lane( int To, V Axis, float Trigger, float Width, int Ticks, int Brush = -1,
    float Start = 0, float End = 0 )
{
    public float Across( V delta ) => MathF.Abs( V.Cross( Axis, delta ).Z );
}

// Each modern launcher is a small triangular shelf. Its wide end slots
// underneath the rim and its tip points straight at the destination pad.
internal sealed class LaunchTab
{
    public const float HalfBase = 36;
    public const float Depth = 8;
    public readonly Lane Lane;
    public readonly float Root;
    public readonly V[] Normals;
    public readonly float[] Distances;

    public LaunchTab( Lane lane, float root )
    {
        Lane = lane;
        Root = root;
        var side = V.Cross( V.UnitZ, lane.Axis );
        var slope = lane.Axis * (HalfBase / (lane.End - root));
        Normals = [-lane.Axis, Unit( slope + side ), Unit( slope - side )];
        float tip = V.Dot( Normals[1], lane.Axis ) * lane.End;
        Distances = [-root, tip, tip];
    }

    public bool Supports( V delta )
    {
        float along = V.Dot( delta, Lane.Axis );
        return along >= Root && along <= Lane.End &&
            Lane.Across( delta ) <= HalfBase * (Lane.End - along) / (Lane.End - Root) + 0.001f;
    }
}
internal readonly record struct Drum( V Center, float Radius, float Top );

// All polygons use the distance to a side, with the first face pointing +X.
// Shared plane normals keep the drawing, collisions and lane placement aligned.
internal sealed class Course
{
    public readonly ArenaId Id;
    public readonly ClassicLayout Classic;
    public readonly V[] Pads, Normals, Walls;
    public readonly int[] Spawns, Beacons, Gates, Cells;
    public readonly Drum[] Drums;
    public readonly float Radius, Rim, CornerRadius, DiscCeiling;
    public readonly Lane[][] Exits;
    public readonly LaunchTab[][] Tabs;
    public readonly float Reach;
    public readonly string Hint;
    readonly int[,] next;

    public Course( ArenaId id, string hint, V[] pads, int sides, float radius, int wallCount,
        float rim, int[] spawns, int[] beacons, (int, int)[] links,
        int[] gates = null, int[] cells = null, Drum[] drums = null, ClassicLayout classic = null )
    {
        Id = id;
        Classic = classic;
        Hint = hint;
        Pads = pads;
        Radius = radius;
        Rim = rim;
        CornerRadius = radius / MathF.Cos( MathF.PI / sides );
        Reach = classic == null && id != ArenaId.Switchyard ? CornerRadius + 40 : CornerRadius;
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
            // Even the furthest corner remains safe to strafe across.
            // Reserve a full running step of width past the firing line.
            float tip = Reach;
            float width = LaunchTab.HalfBase * (tip - CornerRadius - 12) / (tip - (Radius - 8));
            lanes[start].Add( id == ArenaId.Switchyard
                ? new Lane( end, axis, 93, 52, 41 )
                : new Lane( end, axis, CornerRadius + 6, width, ticks, Start: edge, End: tip ) );
        }

        Exits = classic?.Routes() ?? lanes.Select( l => l.ToArray() ).ToArray();
        if ( classic == null && id != ArenaId.Switchyard )
            Tabs = Exits.Select( group => group.Select( lane => new LaunchTab( lane, Radius - 8 ) ).ToArray() ).ToArray();
        // Compute the next shortest hop towards each goal once for every bot.
        next = new int[n,n];
        for ( int goal = 0; goal < n; goal++ )
        {
            var pending = new Queue<int>();
            var seen = new bool[n];
            pending.Enqueue( goal );
            seen[goal] = true;
            next[goal,goal] = goal;
            // The imported maps include directed drops and multi-stage launches.
            // Walk *incoming* links to build the route to each goal.
            while ( pending.Count > 0 )
            {
                int at = pending.Dequeue();
                foreach ( int from in classic == null ? Exits[at].Select( l => l.To )
                    : Enumerable.Range( 0, n ).Where( i => Exits[i].Any( l => l.To == at ) ) )
                {
                    if ( seen[from] ) continue;
                    seen[from] = true;
                    next[from,goal] = at;
                    pending.Enqueue( from );
                }
            }
            if ( classic?.Name == "rc_arena" )
            {
                // The two opposing loops and central pickup in Arena are separate.
                for ( int i = 0; i < n; i++ )
                    if ( !seen[i] ) next[i,goal] = i;
            }
            else if ( seen.Any( v => !v ) ) throw new InvalidOperationException( $"Disconnected arena {id}" );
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

    // Stand still or walk back along a tab to cancel. Only outward intent
    // across the firing line launches a pilot, including at a fork.
    public Lane? Launch( int from, V position, V wish )
    {
        var offset = position - Pads[from];
        float best = 0.72f;
        Lane? choice = null;
        foreach ( var lane in Exits[from] )
        {
            float alignment = V.Dot( wish, lane.Axis );
            if ( Classic != null )
            {
                if ( alignment < best || !Classic.Jumps[lane.Brush].Covers( position, 16 ) ) continue;
                best = alignment;
                choice = lane;
                continue;
            }
            if ( alignment < best || lane.Across( offset ) > lane.Width ) continue;
            float along = V.Dot( offset, lane.Axis );
            if ( along < lane.Trigger || (Tabs != null && along > lane.End) ) continue;
            best = alignment;
            choice = lane;
        }
        return choice;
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
        int below = Classic?.Deck( point, start.Z ) ?? Floor( point, start.Z );
        landed = below >= 0;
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
            float d = (Classic == null ? Flat( p - Pads[i] ) : p - Pads[i]).LengthSquared();
            if ( d >= distance ) continue;
            distance = d;
            best = i;
        }
        return best;
    }

    // The nearest centre in plan view can be on a different tier from
    // the tab under a pilot's feet. Intersect the actual vertical interval.
    int Floor( V p, float startZ )
    {
        int best = -1;
        for ( int i = 0; i < Pads.Length; i++ )
        {
            float z = Pads[i].Z;
            if ( z > startZ || z < p.Z || (best >= 0 && z <= Pads[best].Z) ) continue;
            var delta = Flat( p - Pads[i] );
            if ( delta.LengthSquared() > Reach * Reach + 0.1f ) continue;
            bool inside = true;
            foreach ( var normal in Normals )
                if ( V.Dot( delta, normal ) > Radius + 0.001f ) { inside = false; break; }
            if ( !inside && Tabs != null )
                foreach ( var tab in Tabs[i] )
                    if ( tab.Supports( delta ) ) { inside = true; break; }
            if ( inside ) best = i;
        }
        return best;
    }

    public int Below( V p ) => Classic?.Deck( p, p.Z ) ?? Floor( p, p.Z );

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

internal static partial class Courses
{
    static class Original
    {
        public static readonly Dictionary<ArenaId, Course> Maps = ReadLayouts().ToDictionary(
            data => data.Name switch {
                "rc_arena" => ArenaId.RcArena, "rc_deathmatch" => ArenaId.RcDeathmatch,
                "rc_deathmatch2" => ArenaId.RcDeathmatch2, _ => throw new InvalidOperationException( data.Name )
            }, Make );
        static Course Make( ClassicDefinition data )
        {
            var layout = new ClassicLayout( data );
            var id = Enum.Parse<ArenaId>( data.Name.Replace( "_", "" ), true );
            var pads = layout.Pads.Select( p => p.Center ).ToArray();
            var beacon = Enumerable.Range( 0, pads.Length ).Where( i => layout.Jumps.Any( j => j.From == i ) ).ToArray();
            var cells = layout.Pickups.Select( v => Enumerable.Range( 0, pads.Length )
                .MinBy( i => V.DistanceSquared( v, pads[i] ) ) ).ToArray();
            string hint = id switch {
                ArenaId.RcArena => "Bank off the rails or send a disc through a violet portal",
                ArenaId.RcDeathmatch => "Corner launchers relay you to the upper decks",
                _ => "Follow the arrows between three stacked levels"
            };
            return new Course( id, hint, pads, 20, 128, 0, layout.Extent, layout.Spawns,
                beacon, [], cells: cells, classic: layout );
        }
    }

    public static string FileName( ArenaId id ) => id switch {
        ArenaId.RcArena => "rc_arena", ArenaId.RcDeathmatch => "rc_deathmatch",
        ArenaId.RcDeathmatch2 => "rc_deathmatch2", _ => id.ToString().ToLowerInvariant()
    };

    public static ArenaId Next( ArenaId id ) => id switch {
        ArenaId.RcArena => ArenaId.RcDeathmatch,
        ArenaId.RcDeathmatch => ArenaId.RcDeathmatch2,
        ArenaId.RcDeathmatch2 => ArenaId.RcArena,
        ArenaId.Solstice => ArenaId.Crucible,
        ArenaId.Crucible => ArenaId.Parallax,
        _ => ArenaId.Solstice
    };

    public static Course Get( ArenaId id ) => id switch {
        ArenaId.RcArena or ArenaId.RcDeathmatch or ArenaId.RcDeathmatch2 => Original.Maps[id],
        ArenaId.Solstice => Sun,
        ArenaId.Crucible => Forge,
        ArenaId.Parallax => Orbit,
        _ => Yard
    };

    static readonly Course Yard = new( ArenaId.Switchyard, "Run along the arrows to cross the gaps",
        Enumerable.Range( 0, 9 ).Select( Pad ).ToArray(), 4, HalfPad, 4, Boundary, Home, Arena.Rotation,
        [(0,1),(1,2),(3,4),(4,5),(6,7),(7,8),(0,3),(3,6),(1,4),(4,7),(2,5),(5,8)] );
}
