using V = System.Numerics.Vector3;
using static Bankshift.Arena;

namespace Bankshift;

internal static class Flight
{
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

    static float Wall( float pos, float velocity ) => MathF.Abs( velocity ) < 0.001f
        ? float.PositiveInfinity : ((velocity > 0 ? Boundary : -Boundary) - pos) / velocity;

    public static bool Advance( Disc d, Runner[] players, Rules rules, Action<Cue, V> sound )
    {
        float left = Step;
        if ( (d.Lifetime -= Step) <= 0 || MathF.Abs( d.Pos.X ) > Boundary + 0.01f || MathF.Abs( d.Pos.Y ) > Boundary + 0.01f )
            return false;

        // Consume residual time on a bounce instead of snapping to a wall.
        for ( int pass = 0; pass < 5 && left > 0; ++pass )
        {
            float x = Wall( d.Pos.X, d.Velocity.X );
            float y = Wall( d.Pos.Y, d.Velocity.Y );
            float wall = MathF.Min( x, y );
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
            if ( d.Pos.Z < -50 || d.Pos.Z > 340 ) return false;
            if ( victim >= 0 )
            {
                var p = players[victim];
                var dir = Unit( Flat( d.Velocity ) );
                if ( p.Guard > 0 && V.Dot( Direction( p.Yaw ), dir ) < -0.2f )
                {
                    p.Guard = 0;
                    p.HitFlash = 0.2f;
                    d.Owner = victim;
                    d.Velocity = Direction( p.Yaw, p.Pitch ) * d.Velocity.Length();
                    sound?.Invoke( Cue.Guard, d.Pos );
                    continue;
                }
                p.Velocity = dir * rules.Impulse * d.PushMultiplier * (d.Banks > 0 ? 1.32f : 1) + V.UnitZ * 155;
                p.Stun = 0.22f;
                p.LaunchTime = 0;
                p.CreditTime = 2.5f;
                p.LastHit = d.Owner;
                p.Banked = d.Banks > 0;
                players[d.Owner].HitFlash = 0.2f;
                sound?.Invoke( Cue.Impact, d.Pos );
                return false;
            }
            if ( wall > t ) break;
            if ( ++d.Banks > rules.Banks ) return false;
            if ( x <= wall + 0.000001f ) d.Velocity = V.Reflect( d.Velocity, V.UnitX );
            if ( y <= wall + 0.000001f ) d.Velocity = V.Reflect( d.Velocity, V.UnitY );
            sound?.Invoke( Cue.Bank, d.Pos );
        }
        return true;
    }
}
