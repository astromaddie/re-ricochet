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

// The lip stays flush with the rim. The signed incline begins beyond
// the deck at the firing line. The underside tapers to the point.
internal sealed class LaunchTab
{
    public readonly Lane Lane;
    public readonly float Root, HalfBase, Slope, Lift;
    public readonly V RampNormal;
    public readonly float RampDistance;
    public readonly V[] Normals;
    public readonly float[] Distances;

    // The classic 80 by 36 arrow is slightly narrower here so neighbouring
    // launches still have separate bases when they are only 36 degrees apart.
    public static float BaseHalfWidth( float radius ) => radius * 0.304f;
    public static float BaseDistance( float radius ) =>
        MathF.Sqrt( radius * radius - BaseHalfWidth( radius ) * BaseHalfWidth( radius ) );

    public LaunchTab( Lane lane, float radius, float rise )
    {
        Lane = lane;
        HalfBase = BaseHalfWidth( radius );
        // The entire base fits inside the incircle, even between corners.
        Root = BaseDistance( radius );
        var side = V.Cross( V.UnitZ, lane.Axis );
        var run = lane.End - Root;
        var slope = lane.Axis * (HalfBase / run);
        // A shallow, consistent dip keeps the top visible from the deck.
        float degrees = rise switch
        {
            < 0 => -10,
            > 0 => Math.Clamp( 15 + rise / 16, 15, 32 ),
            _ => 0
        };
        Slope = MathF.Tan( degrees * Rad );
        Lift = Height( lane.End );
        RampNormal = Unit( V.UnitZ - lane.Axis * Slope );
        RampDistance = V.Dot( RampNormal, lane.Axis ) * lane.Trigger;
        var underside = Unit( lane.Axis * (Course.DeckDepth + Lift) - V.UnitZ * run );
        Normals = [-lane.Axis, Unit( slope + side ), Unit( slope - side ), underside];
        float tip = V.Dot( Normals[1], lane.Axis ) * lane.End;
        Distances = [-Root, tip, tip, V.Dot( underside, lane.Axis * lane.End + V.UnitZ * Lift )];
        // A descending wedge is convex. Clip it against both the flat lip
        // and the sloped top so a disc can clear the space above the tip.
        if ( Lift < 0 )
        {
            Normals = [.. Normals, RampNormal];
            Distances = [.. Distances, RampDistance];
        }
    }

    public float Height( float along ) => Slope * MathF.Max( 0, along - Lane.Trigger );
    public float HalfWidth( float along ) => HalfBase * (Lane.End - along) / (Lane.End - Root);

    public bool Supports( V delta )
    {
        float along = V.Dot( delta, Lane.Axis );
        return along >= Root && along <= Lane.End && Lane.Across( delta ) <= HalfWidth( along ) + 0.001f;
    }
}
internal readonly record struct Drum( V Center, float Radius, float Top );

// All polygons use the distance to a side, with the first face pointing +X.
// Shared plane normals keep the drawing, collisions and lane placement aligned.
internal sealed class Course
{
    public const float DeckDepth = 16;
    public const int DeckSides = 20;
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
        bool modern = classic == null && id != ArenaId.Switchyard;
        Reach = modern ? CornerRadius * 1.22f : CornerRadius;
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
            if ( id == ArenaId.Switchyard )
            {
                lanes[start].Add( new Lane( end, axis, 93, 52, 41 ) );
                return;
            }
            // Seat the arrow squarely on a face or symmetrically over a vertex.
            // The flight still targets the exact centre of the destination.
            float step = 180f / sides;
            axis = Direction( MathF.Round( Heading( axis ) / step ) * step );
            float edge = Radius / Normals.Max( normal => V.Dot( axis, normal ) );
            int ticks = Math.Clamp( (int)MathF.Round( Flat( d ).Length() / 10 ), 36, 56 );
            if ( MathF.Abs( d.Z ) > 100 ) ticks = Math.Max( ticks, 48 );
            // Width is the guaranteed approach for bots even with a full step
            // past the line. Actual launch checks use the complete triangle.
            float trigger = CornerRadius + 2;
            float width = LaunchTab.BaseHalfWidth( Radius ) * (Reach - trigger - 6) / (Reach - LaunchTab.BaseDistance( Radius ));
            lanes[start].Add( new Lane( end, axis, trigger, width, ticks, Start: edge, End: Reach ) );
        }

        Exits = classic?.Routes() ?? lanes.Select( l => l.ToArray() ).ToArray();
        if ( modern )
            Tabs = Exits.Select( (group, from) => group.Select( lane =>
                new LaunchTab( lane, Radius, Pads[lane.To].Z - Pads[from].Z ) ).ToArray() ).ToArray();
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
        for ( int i = 0; i < Exits[from].Length; ++i )
        {
            var lane = Exits[from][i];
            float alignment = V.Dot( wish, lane.Axis );
            if ( Classic != null )
            {
                if ( alignment < best || !Classic.Jumps[lane.Brush].Covers( position, 16 ) ) continue;
                best = alignment;
                choice = lane;
                continue;
            }
            if ( alignment < best || V.Dot( offset, lane.Axis ) < lane.Trigger ) continue;
            if ( Tabs == null ? lane.Across( offset ) > lane.Width : !Tabs[from][i].Supports( offset ) ) continue;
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
        float height = 0;
        int below = Classic?.Deck( point, start.Z ) ?? Floor( point, start, out height );
        landed = below >= 0;
        if ( landed )
        {
            point.Z = Classic == null ? height : Pads[below].Z;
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

    float Surface( int pad, V point )
    {
        var delta = Flat( point - Pads[pad] );
        if ( delta.LengthSquared() > Reach * Reach + 0.1f ) return float.NegativeInfinity;
        foreach ( var normal in Normals )
        {
            if ( V.Dot( delta, normal ) <= Radius + 0.001f ) continue;
            if ( Tabs != null )
                foreach ( var tab in Tabs[pad] )
                    if ( tab.Supports( delta ) )
                        return Pads[pad].Z + tab.Height( V.Dot( delta, tab.Lane.Axis ) );
            return float.NegativeInfinity;
        }
        return Pads[pad].Z;
    }

    // Follow an incline in either direction only when already standing on
    // that pad. Airborne players can still cross through it from underneath.
    int Floor( V point, V start, out float height )
    {
        height = float.NegativeInfinity;
        int best = -1;
        for ( int i = 0; i < Pads.Length; ++i )
        {
            float z = Surface( i, point );
            if ( z <= height ) continue;
            // Compare both ends of the step against the surface under that
            // end. An uphill landing can finish above the initial world Z.
            float previous = Tabs == null ? z : Surface( i, start );
            if ( !float.IsFinite( previous ) ) previous = z;
            if ( start.Z < previous - 0.001f ) continue;
            bool following = MathF.Abs( previous - start.Z ) <= 0.001f && point.Z <= start.Z;
            if ( point.Z > z + 0.001f && !following ) continue;
            best = i;
            height = z;
        }
        return best;
    }

    public int Below( V p ) => Classic?.Deck( p, p.Z ) ?? Floor( p, p, out _ );

    public int Ground( Runner p )
    {
        if ( p.Velocity.Z != 0 || p.Respawn > 0 ) return -1;
        if ( Classic == null ) return Floor( p.Pos, p.Pos, out _ );
        int index = Below( p.Pos );
        return index >= 0 && p.Pos.Z == Pads[index].Z ? index : -1;
    }

    // Solstice's two gates face one another. The ring mesh, spill light,
    // bot target and swept player crossing all share this plane.
    public const float GateRadius = 47;
    public V GateOut( int tile ) => Unit( Flat( Pads[tile] ) );
    public V GateCenter( int tile ) => Pads[tile] + GateOut( tile ) * (Radius - 21) + V.UnitZ * 65;

    public bool CrossGate( V from, V to, out V destination )
    {
        destination = to;
        foreach ( int tile in Gates )
        {
            var center = GateCenter( tile );
            var normal = GateOut( tile );
            float start = V.Dot( from - center, normal );
            float end = V.Dot( to - center, normal );
            if ( start > 0 || end < 0 || end <= start ) continue;

            // Sample the pilot's chest where the step crosses the opening.
            // Sweeping catches a dash without catching a launch above the rim.
            var hit = V.Lerp( from, to, -start / (end - start) );
            if ( hit.Z < Pads[tile].Z || V.DistanceSquared( hit + V.UnitZ * 44, center ) > GateRadius * GateRadius )
                continue;
            // Carry the lateral offset, height and unspent step through. Put
            // the player clear of the far rim, facing back into the arena.
            destination = GateCenter( GateExit( tile ) ) + (to - center) + normal * 32;
            return true;
        }
        return false;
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
        [(0,1),(1,2),(3,4),(4,5),(6,7),(7,8),(0,3),(3,6),(1,4),(4,7),(2,5),(5,8)], cells: [1,7] );
}
