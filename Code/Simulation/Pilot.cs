using V = System.Numerics.Vector3;
using static Bankshift.Arena;

namespace Bankshift;

// Route via adjacent launch lanes. Find a lead point for shots independently
// of movement, then add a repeatable aiming error instead of frame-rate noise.
internal static class Pilot
{
    public static Command Think( Frame f, int index, Rules rules )
    {
        var p = f.Players[index];
        int tile = Nearest( p.Pos );
        float time = f.Tick * Step;
        var goal = f.HotPad >= 0 ? f.HotPad : (index * 2 + f.Tick / 260) % 9;
        var offset = p.Pos - Pad( tile );
        int dx = goal / 3 - tile / 3, dy = goal % 3 - tile % 3;
        var target = Pad( tile );
        if ( dx != 0 && (dy == 0 || index % 2 == 0) )
        {
            if ( MathF.Abs( offset.Y ) < 38 ) target += V.UnitX * Math.Sign( dx ) * 146;
        }
        else if ( dy != 0 )
        {
            if ( MathF.Abs( offset.X ) < 38 ) target += V.UnitY * Math.Sign( dy ) * 146;
        }
        else
            target += Direction( time * 80 + index * 90 ) * 55;
        var move = Flat( target - p.Pos );
        move = Unit( move ) * MathF.Min( 1, move.Length() / 60 );
        Buttons actions = Buttons.None;
        if ( p.Pos.Z < -2 && p.Pos.Z > -45 && p.DashWait <= 0 ) actions |= Buttons.Dash;

        float best = float.PositiveInfinity;
        Runner enemy = null;
        foreach ( var r in f.Players )
        {
            if ( r == p || r.Respawn > 0 || r.Pos.Z < 0 ) continue;
            float distance = V.Distance( p.Pos, r.Pos );
            if ( distance >= best ) continue;
            best = distance;
            enemy = r;
        }
        float yaw = p.Yaw, pitch = 0;
        if ( enemy != null )
        {
            float lead = MathF.Min( 0.42f, best / rules.DiscSpeed );
            var aim = enemy.Pos - p.Pos + Flat( enemy.Velocity ) * lead * rules.BotPrecision;
            yaw = Heading( aim ) + MathF.Sin( time * 3.7f + index * 5 ) * (1 - rules.BotPrecision) * 14;
            pitch = MathF.Atan2( 13 - aim.Z, Flat( aim ).Length() ) / Rad;
            if ( (f.Tick + index * 21) % (80 - (int)(rules.BotPrecision * 38)) == 0 && enemy.Shield <= 0 )
                actions |= Buttons.Fire;
        }
        if ( p.GuardWait <= 0 && (f.Tick + index * 7) % 18 == 0 )
        {
            foreach ( var disc in f.Discs )
            {
                if ( disc.Owner == index || V.Distance( disc.Pos, p.Pos + V.UnitZ * Eye ) > 180 ) continue;
                if ( V.Dot( disc.Velocity, p.Pos - disc.Pos ) > 0 ) actions |= Buttons.Guard;
            }
        }
        return new( V.Dot( move, Direction( yaw ) ), V.Dot( move, Direction( yaw + 90 ) ), yaw, pitch, actions );
    }
}
