using V = System.Numerics.Vector3;
using static ReRicochet.Arena;

namespace ReRicochet;

// Route via adjacent launch lanes. Find a lead point for shots independently
// of movement, then add a repeatable aiming error instead of frame-rate noise.
internal static class Pilot
{
    public static Command Think( Frame f, int index, Rules rules )
    {
        var p = f.Players[index];
        var map = f.Course;
        int tile = map.Ground( p );
        if ( tile < 0 ) tile = map.NearestPad( p.Pos );
        float time = f.Tick * Step;
        int goal = f.HotPad >= 0 ? f.HotPad : (index * 2 + f.Tick / 260) % map.Pads.Length;
        var offset = p.Pos - map.Pads[tile];
        var target = map.Pads[tile];
        Buttons actions = Buttons.None;
        if ( map.GateExit( tile ) == goal && p.GateWait <= 0 )
        {
            // Approach the opening from the pad, looking independently at rivals.
            var outward = map.GateOut( tile );
            var center = map.GateCenter( tile );
            if ( MathF.Abs( V.Cross( offset, outward ).Z ) < 30 && V.Dot( p.Pos - center, outward ) < 0 )
                target = center + outward * 60;
        }
        else if ( tile != goal )
        {
            int next = map.Next( tile, goal );
            var dir = Unit( Flat( map.Pads[next] - target ) );
            if ( map.Classic != null && map.Exits[tile].Length > 0 )
            {
                var lanes = map.Exits[tile];
                dir = next == tile ? lanes[(index + f.Tick / 260) % lanes.Length].Axis
                    : lanes.First( l => l.To == next ).Axis;
            }
            if ( map.Tabs != null )
            {
                var lane = map.Exits[tile].First( l => l.To == next );
                if ( lane.Across( offset ) < lane.Width * 0.75f )
                    target += lane.Axis * (lane.Trigger + 72);
            }
            else if ( MathF.Abs( V.Cross( offset, dir ).Z ) < 23 )
                target += dir * (map.Radius + (map.Classic == null ? 8 : 55));
        }
        else
            target += Direction( time * 80 + index * 90 ) * 46;
        var move = Flat( target - p.Pos );
        move = Unit( move ) * MathF.Min( 1, move.Length() / 60 );
        if ( p.LaunchTime <= 0 && offset.Z < -2 && offset.Z > -45 && p.DashWait <= 0 ) actions |= Buttons.Dash;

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
            float lead = MathF.Min( 0.42f, best / (rules.DiscSpeed * (p.Power == Power.Fast ? 1.5f : 1)) );
            var aim = enemy.Pos - p.Pos + Flat( enemy.Velocity ) * lead * rules.BotPrecision;
            yaw = Heading( aim ) + MathF.Sin( time * 3.7f + index * 5 ) * (1 - rules.BotPrecision) * 14;
            pitch = MathF.Atan2( (map.Classic == null ? 13 : 0) - aim.Z, Flat( aim ).Length() ) / Rad;
            if ( (f.Tick + index * 21) % (80 - (int)(rules.BotPrecision * 38)) == 0 && enemy.Shield <= 0 )
            {
                bool linedUp = p.Vertical || MathF.Abs( aim.Z ) < 22;
                bool commit = enemy.Frozen > 0 || (f.Tick / 90 + index) % 3 == 0;
                actions |= linedUp && commit && p.Power != Power.Hard && p.Charge >= Powers.DecapCost( p )
                    ? Buttons.Decap : Buttons.Fire;
            }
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
