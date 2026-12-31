using V = System.Numerics.Vector3;
using static ReRicochet.Arena;

namespace ReRicochet;

// A neutral description shared by the s&box client, headless host and simulation tests.
internal sealed class ClassicDefinition
{
    public sealed class Brush
    {
        public float[][] Poly { get; set; }
        public float[] Center { get; set; }
        public float Bottom { get; set; }
        public float Top { get; set; }
        public float[] Target { get; set; }
        public float Yaw { get; set; }
        public float Speed { get; set; }
        public float Height { get; set; }
        public int From { get; set; } = -1;
        public int To { get; set; } = -1;
        public int Next { get; set; } = -1;
    }

    public sealed class Spawn
    {
        public int Pad { get; set; }
    }

    public string Name { get; set; }
    public float[] Offset { get; set; }
    public Brush[] Pads { get; set; }
    public Brush[] Rails { get; set; }
    public Brush[] Jumps { get; set; }
    public Brush[] Teleports { get; set; }
    public Brush[] Pushes { get; set; }
    public Brush[] Returns { get; set; }
    public Spawn[] Spawns { get; set; }
    public float[][] Powerups { get; set; }
    public float FallZ { get; set; }
}

// BSP brushes here are convex vertical prisms. Cache the exact side planes
// (including diagonal and bevelled edges) and use the same planes in VR.
internal sealed class ClassicBrush
{
    public readonly V[] Poly, Normals;
    public readonly float[] Distances;
    public readonly V Center, Target;
    public readonly float Bottom, Top, Speed, Yaw, Height;
    public readonly int From, To, Next;
    readonly float radius;

    public ClassicBrush( ClassicDefinition.Brush input, V origin )
    {
        V Local( float[] p ) => new V( p[0], p[1], p[2] ) - origin;
        Center = Local( input.Center );
        Target = input.Target == null ? Center : Local( input.Target );
        Bottom = input.Bottom - origin.Z;
        Top = input.Top - origin.Z;
        From = input.From;
        To = input.To;
        Next = input.Next;
        Speed = input.Speed;
        Height = input.Height;
        Yaw = input.Yaw;
        Poly = input.Poly.Select( p => new V( p[0] - origin.X, p[1] - origin.Y, Top ) ).ToArray();
        Normals = new V[Poly.Length];
        Distances = new float[Poly.Length];
        for ( int i = 0; i < Poly.Length; i++ )
        {
            var edge = Poly[(i + 1) % Poly.Length] - Poly[i];
            Normals[i] = Unit( new V( edge.Y, -edge.X, 0 ) );
            Distances[i] = V.Dot( Normals[i], Poly[i] - Center );
            radius = MathF.Max( radius, Flat( Poly[i] - Center ).Length() );
        }
    }

    public bool Covers( V point, float hull = 0 )
    {
        var delta = Flat( point - Center );
        float limit = radius + hull * 1.415f;
        if ( delta.LengthSquared() > limit * limit + 0.01f ) return false;
        for ( int i = 0; i < Normals.Length; i++ )
        {
            var n = Normals[i];
            if ( V.Dot( delta, n ) > Distances[i] + hull * (MathF.Abs( n.X ) + MathF.Abs( n.Y )) + 0.001f )
                return false;
        }
        return true;
    }

    public bool Contains( V point ) => point.Z >= Bottom && point.Z <= Top && Covers( point );

    public void Sweep( Disc disc, float duration, ref float best, ref V normal )
    {
        float reach = radius + duration * Flat( disc.Velocity ).Length();
        float dz = duration * MathF.Abs( disc.Velocity.Z );
        if ( disc.Pos.Z + dz < Bottom || disc.Pos.Z - dz > Top ||
            Flat( Center - disc.Pos ).LengthSquared() > reach * reach ) return;
        Flight.Solid( disc, new V( Center.X, Center.Y, Top ), Top - Bottom, 0, Normals,
            ref best, ref normal, Distances );
    }
}

internal sealed class ClassicLayout
{
    public readonly string Name;
    public readonly V Offset;
    public readonly ClassicBrush[] Pads, Rails, Jumps, Teleports, Pushes, Returns;
    public readonly V[] Pickups;
    public readonly int[] Spawns;
    public readonly float FallZ, Extent;

    public ClassicLayout( ClassicDefinition definition )
    {
        Name = definition.Name;
        var o = definition.Offset;
        Offset = new V( o[0], o[1], o[2] );
        ClassicBrush[] Read( ClassicDefinition.Brush[] items ) =>
            items.Select( item => new ClassicBrush( item, Offset ) ).ToArray();
        Pads = Read( definition.Pads );
        Rails = Read( definition.Rails );
        Jumps = Read( definition.Jumps );
        Pushes = Read( definition.Pushes );
        Teleports = Read( definition.Teleports );
        Returns = Read( definition.Returns );
        FallZ = definition.FallZ - Offset.Z;
        Pickups = definition.Powerups.Select( p => new V( p[0], p[1], p[2] ) - Offset ).ToArray();
        // Choose four distinct starting decks. Spread the larger map over all tiers.
        var spawns = definition.Spawns.Select( s => s.Pad ).Distinct().ToArray();
        Spawns = Name == "rc_deathmatch2" ? [spawns[0], spawns[1], spawns[4], spawns[11]] : spawns[..Seats];
        Extent = Returns.Max( b => MathF.Max( MathF.Abs( b.Center.X ), MathF.Abs( b.Center.Y ) ) );
    }

    public int Deck( V point, float startZ )
    {
        int best = -1;
        for ( int i = 0; i < Pads.Length; i++ )
        {
            var pad = Pads[i];
            if ( pad.Top > startZ + 0.001f || pad.Top < point.Z - 0.001f ||
                (best >= 0 && Pads[best].Top >= pad.Top) || !pad.Covers( point, 16 ) ) continue;
            best = i;
        }
        return best;
    }

    // Choose a duration whose fixed-step parabola has the authored jump height
    // above the midpoint. The endpoint is the receiving deck, or an air relay.
    public int Duration( int brush )
    {
        var j = Jumps[brush];
        float start = j.From < 0 ? j.Center.Z : Pads[j.From].Top;
        float end = j.To < 0 ? j.Target.Z - 36 : Pads[j.To].Top;
        float peak = MathF.Max( MathF.Max( start, end ) + 28, (start + end) / 2 + j.Height - 15 );
        float t = MathF.Sqrt( 2 * (peak - start) / Gravity ) + MathF.Sqrt( 2 * (peak - end) / Gravity );
        return Math.Max( 1, (int)MathF.Round( t / Step ) );
    }

    public Lane[][] Routes()
    {
        var lanes = Pads.Select( p => new List<Lane>() ).ToArray();
        for ( int i = 0; i < Jumps.Length; i++ )
        {
            var j = Jumps[i];
            if ( j.From < 0 ) continue;
            var delta = Flat( j.Center - Pads[j.From].Center );
            int to = j.Next < 0 ? j.To : Jumps[j.Next].To;
            int ticks = Duration( i ) + (j.Next < 0 ? 0 : Duration( j.Next ));
            lanes[j.From].Add( new Lane( to, Unit( delta ), delta.Length() - 23, 48, ticks, i ) );
        }
        return lanes.Select( x => x.ToArray() ).ToArray();
    }

    public void Jump( int index, Runner p, ref V lateral, ref float vertical )
    {
        var j = Jumps[index];
        int ticks = Duration( index );
        float duration = ticks * Step;
        var target = j.Target;
        target.Z = j.To < 0 ? j.Target.Z - 36 : Pads[j.To].Top;
        lateral = Flat( target - p.Pos ) / duration;
        vertical = (target.Z - p.Pos.Z) / duration + Gravity * (duration + Step) / 2;
        p.LaunchTime = duration;
        p.Relay = j.Next;
        p.RelayTicks = ticks;
    }

    public bool Returned( V point )
    {
        foreach ( var brush in Returns )
            if ( brush.Contains( point ) ) return true;
        return false;
    }
}
