using V = System.Numerics.Vector3;
using static ReRicochet.Arena;

namespace ReRicochet;

internal static class Flight
{
    const float ContactTolerance = 0.000001f; // seconds

    // Sweep a disc against the expanded player cylinder. Intersect the XY and
    // vertical time intervals so a high shot can clear a grounded player.
    static float Contact( V offset, V velocity )
    {
        float a = Flat( velocity ).LengthSquared();
        float b = V.Dot( Flat( offset ), velocity );
        float c = Flat( offset ).LengthSquared() - 29 * 29;
        float discriminant = b * b - a * c;
        if ( discriminant < 0 ) return float.PositiveInfinity;
        float enter = 0, exit = float.PositiveInfinity;
        if ( a > 0.001f )
        {
            float root = MathF.Sqrt( discriminant );
            enter = MathF.Max( 0, (-b - root) / a );
            exit = (-b + root) / a;
        }
        else if ( c > 0 ) return float.PositiveInfinity;

        if ( MathF.Abs( velocity.Z ) > 0.001f )
        {
            float low = (-5 - offset.Z) / velocity.Z;
            float high = (80 - offset.Z) / velocity.Z;
            enter = MathF.Max( enter, MathF.Min( low, high ) );
            exit = MathF.Min( exit, MathF.Max( low, high ) );
        }
        else if ( offset.Z < -5 || offset.Z > 80 ) return float.PositiveInfinity;
        return enter <= exit ? enter : float.PositiveInfinity;
    }

    // Clip a swept point against the planes of a solid polygonal prism.
    // A shot leaving a surface cannot immediately hit that surface again.
    internal static void Solid( Disc d, V top, float depth, float radius, V[] planes, ref float time, ref V normal,
        float[] distances = null, LaunchTab ramp = null )
    {
        var local = d.Pos - top;
        var v = d.Velocity;
        float enter = float.NegativeInfinity, leave = time;
        var face = V.Zero;
        for ( int side = -2; side < planes.Length; side++ )
        {
            V n = side == -2 ? ramp?.RampNormal ?? V.UnitZ : side == -1 ? -V.UnitZ : planes[side];
            float distance = side == -2 ? ramp?.RampDistance ?? 0 : side == -1 ? depth : distances?[side] ?? radius;
            float gap = distance - V.Dot( n, local );
            float speed = V.Dot( n, v );
            if ( MathF.Abs( speed ) < 0.0001f )
            {
                if ( gap < 0 ) return;
                continue;
            }
            float t = gap / speed;
            if ( speed > 0 ) leave = MathF.Min( leave, t );
            else
            {
                // Faces entered together form a single edge or vertex hit.
                if ( t > enter + ContactTolerance ) face = n;
                else if ( MathF.Abs( t - enter ) <= ContactTolerance ) face += n;
                enter = MathF.Max( enter, t );
            }
            // A reflected shot can still touch an adjacent face at t=0.
            // It must enter the solid for a nonzero interval to bank again.
            if ( enter >= leave - ContactTolerance ) return;
        }
        if ( enter >= -ContactTolerance && enter < time )
        {
            time = MathF.Max( 0, enter );
            normal = Unit( face );
        }
    }

    static readonly V[] StackFaces = Enumerable.Range( 0, 16 ).Select( i => Direction( 22.5f * i ) ).ToArray();

    // A deck and its tabs have one continuous top. A side or corner buried
    // inside another part cannot bank a shot. Let that part supply the
    // exposed surface instead, irrespective of the order of the sweeps.
    static void DeckPart( Disc d, Course map, int index, LaunchTab tab, ref float best, ref V normal )
    {
        var pad = map.Pads[index];
        float time = best;
        var face = V.Zero;
        Solid( d, pad, Course.DeckDepth, map.Radius, tab?.Normals ?? map.Normals,
            ref time, ref face, tab?.Distances );
        // The lip and rising face share a tapered underside. The union of
        // the two convex parts gives the first true contact on either face.
        if ( tab != null && tab.Lift > 0 )
            Solid( d, pad, Course.DeckDepth, 0, tab.Normals, ref time, ref face, tab.Distances, tab );
        if ( time >= best ) return;
        // An inbound shot exactly level with the lip grazes the bend of a
        // descending arrow. It never enters the solid below that plane.
        if ( tab != null && tab.Lift < 0 && d.Pos.Z == pad.Z && d.Velocity.Z == 0 &&
            V.Dot( face, tab.RampNormal ) > 0.999f ) return;
        if ( face != V.UnitZ )
        {
            var hit = d.Pos - pad + d.Velocity * time;
            if ( tab != null && hit.Z <= 0.001f && Inside( hit, map.Normals, map.Radius ) ) return;
            foreach ( var other in map.Tabs[index] )
                if ( other != tab && Inside( hit, other.Normals, 0, other.Distances ) ) return;
        }
        best = time;
        normal = face;

        static bool Inside( V point, V[] planes, float radius, float[] distances = null )
        {
            for ( int i = 0; i < planes.Length; ++i )
                if ( V.Dot( point, planes[i] ) >= (distances?[i] ?? radius) - 0.001f ) return false;
            return true;
        }
    }

    static float Rebound( Disc d, Course map, float duration, out V normal )
    {
        float best = float.PositiveInfinity;
        normal = V.Zero;
        if ( map.Classic is {} classic )
        {
            foreach ( var pad in classic.Pads ) pad.Sweep( d, duration, ref best, ref normal );
            foreach ( var rail in classic.Rails ) rail.Sweep( d, duration, ref best, ref normal );
            return best;
        }
        foreach ( var face in map.Walls )
        {
            float closing = V.Dot( face, d.Velocity );
            if ( closing <= 0.0001f ) continue;
            float t = MathF.Max( 0, (map.Rim - V.Dot( face, d.Pos )) / closing );
            if ( MathF.Abs( best - t ) < ContactTolerance )
            {
                // At a rim vertex reflect in the corner bisector.
                normal = Unit( normal + face );
                best = MathF.Min( t, best );
            }
            else if ( t < best ) { best = t; normal = face; }
        }
        if ( map.Id != ArenaId.Switchyard )
        {
            foreach ( var stack in map.Drums )
                Solid( d, stack.Center + V.UnitZ * stack.Top, stack.Top + 325, stack.Radius, StackFaces, ref best, ref normal );
            float reach = map.Reach + Flat( d.Velocity ).Length() * duration;
            float height = MathF.Max( Course.DeckDepth, map.Reach - map.CornerRadius ) + MathF.Abs( d.Velocity.Z ) * duration;
            for ( int i = 0; i < map.Pads.Length; ++i )
            {
                var pad = map.Pads[i];
                if ( MathF.Abs( d.Pos.Z - pad.Z ) > height ||
                    Flat( d.Pos - pad ).LengthSquared() > reach * reach ) continue;
                DeckPart( d, map, i, null, ref best, ref normal );
                foreach ( var tab in map.Tabs[i] ) DeckPart( d, map, i, tab, ref best, ref normal );
            }
        }
        return best;
    }

    public static V LimitReach( V offset )
    {
        float length = offset.Length();
        if ( !float.IsFinite( length ) ) return V.Zero;
        return length > 32 ? offset * (32 / length) : offset;
    }

    // Reuse the disc sweep so a tracked throw cannot start through a wall,
    // a deck or a furnace. Stop one unit short of the first contact.
    public static V ReleasePoint( V eye, V offset, Course map )
    {
        offset = LimitReach( offset );
        float length = offset.Length();
        if ( length < 0.001f ) return eye;
        var ray = new Disc { Pos = eye, Velocity = offset / length };
        float contact = Rebound( ray, map, length + 1, out _ );
        return eye + ray.Velocity * Math.Clamp( contact - 1, 0, length );
    }

    // Between host snapshots, stop a wake at its first surface. Only the host
    // can decide that a disc survived the collision and changed direction.
    public static V DisplayPosition( Disc d, Course map, float age )
    {
        if ( age <= 0 ) return d.Pos;
        return d.Pos + d.Velocity * MathF.Min( age, Rebound( d, map, age, out _ ) );
    }

    // Freeze Shot can bend toward a pilot before its first bank. Only steer
    // the horizontal component, so tracking cannot grant vertical aim.
    static void Guide( Disc d, Runner[] players )
    {
        var horizontal = Flat( d.Velocity );
        var forward = Unit( horizontal );
        float best = 0.6f;
        var target = V.Zero;
        for ( int i = 0; i < players.Length; ++i )
        {
            var p = players[i];
            if ( i == d.Owner || p.Respawn > 0 || p.Shield > 0 ) continue;
            var delta = Flat( p.Pos - d.Pos );
            float height = d.Pos.Z + d.Velocity.Z * delta.Length() / MathF.Max( horizontal.Length(), 1 ) - p.Pos.Z;
            if ( height < -5 || height > 80 ) continue;
            var bearing = Unit( delta );
            float dot = V.Dot( forward, bearing );
            if ( dot <= best ) continue;
            best = dot;
            target = bearing;
        }
        if ( target != V.Zero )
            d.Velocity = Unit( forward + target * 0.035f ) * horizontal.Length() + V.UnitZ * d.Velocity.Z;
    }

    public static bool Advance( Disc d, Runner[] players, Rules rules, Action<Cue, V> sound, Course map = null,
        Action<Disc, V> onBank = null, Action<int, Disc> onDecap = null )
    {
        map ??= Courses.Get( rules.FirstMap );
        float left = Step;
        if ( (d.Lifetime -= Step) <= 0 ) return false;
        foreach ( var face in map.Walls )
            if ( V.Dot( face, d.Pos ) > map.Rim + 0.01f ) return false;

        if ( d.Power == Power.Freeze && d.Banks == 0 ) Guide( d, players );

        // Consume residual time on a bounce instead of snapping to a wall.
        for ( int pass = 0; pass < 5 && left > 0; ++pass )
        {
            float wall = Rebound( d, map, left, out var normal );
            float t = MathF.Min( left, wall );
            int victim = -1;
            for ( int i = 0; i < players.Length; ++i )
            {
                var p = players[i];
                if ( i == d.Owner || p.Shield > 0 || p.Respawn > 0 ) continue;
                float hit = Contact( d.Pos - p.Pos, d.Velocity );
                if ( hit > t ) continue;
                t = hit;
                victim = i;
            }
            d.Pos += d.Velocity * t;
            left -= t;
            if ( d.Pos.Z < -50 || d.Pos.Z > map.DiscCeiling || map.Classic?.Returned( d.Pos ) == true ) return false;
            if ( victim >= 0 )
            {
                var p = players[victim];
                var dir = Unit( Flat( d.Velocity ) );
                if ( p.Guard > 0 && V.Dot( Direction( p.Yaw ), dir ) < -0.2f )
                {
                    p.Guard = 0;
                    p.HitFlash = 0.2f;
                    d.Owner = victim;
                    d.Velocity = Direction( p.Yaw, p.AimPitch ) * d.Velocity.Length();
                    sound?.Invoke( Cue.Guard, d.Pos );
                    continue;
                }
                players[d.Owner].HitFlash = 0.2f;
                sound?.Invoke( Cue.Impact, d.Pos );
                if ( d.Lethal )
                {
                    p.Decapitated = true;
                    p.Shattered = p.Frozen > 0 || d.Power == Power.Freeze;
                    p.DeathDirection = Unit( d.Velocity );
                    p.Die();
                    onDecap?.Invoke( victim, d );
                    return false;
                }
                if ( d.Power == Power.Freeze && p.Frozen <= 0 )
                {
                    p.Frozen = Powers.FreezeDuration;
                    return false;
                }
                p.Velocity = dir * rules.Impulse * d.PushMultiplier * (d.Banks > 0 ? 1.32f : 1) + V.UnitZ * 155;
                p.Stun = 0.22f;
                p.LaunchTime = 0;
                p.Relay = -1;
                p.CreditTime = 2.5f;
                p.LastHit = d.Owner;
                p.Banked = d.Banks > 0;
                return false;
            }
            if ( wall > t )
            {
                if ( map.Classic != null )
                {
                    foreach ( var portal in map.Classic.Teleports )
                    {
                        if ( !portal.Contains( d.Pos ) ) continue;
                        d.Pos = portal.Target;
                        d.Velocity = Direction( portal.Yaw ) * d.Velocity.Length();
                        break;
                    }
                }
                break;
            }
            if ( ++d.Banks > rules.Banks ) return false;
            d.Velocity = V.Reflect( d.Velocity, normal );
            if ( onBank == null ) sound?.Invoke( Cue.Bank, d.Pos );
            else onBank( d, V.Dot( d.Velocity, normal ) >= 0 ? normal : -normal );
        }
        return true;
    }
}
