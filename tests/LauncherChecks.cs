using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    static void ModernLaunchers()
    {
        foreach ( var (id, count) in new[] {
            (ArenaId.Solstice, 48), (ArenaId.Crucible, 50), (ArenaId.Parallax, 76) } )
        {
            var map = Courses.Get( id );
            Check( map.Exits.Sum( exits => exits.Length ) == count );
            Check( map.Normals.Length == 20 && Course.DeckDepth == 16, $"{map.Id} classic deck profile" );
            for ( int from = 0; from < map.Pads.Length; ++from )
                foreach ( var lane in map.Exits[from] )
                    CheckLauncher( map, from, lane );
        }
    }

    static void CheckLauncher( Course map, int from, Lane lane )
    {
        var origin = map.Pads[from];
        var axis = lane.Axis;
        string route = $"{map.Id} {from} to {lane.To}";
        V At( float distance ) => origin + axis * distance;

        float edge = lane.Start * map.Normals.Max( n => V.Dot( axis, n ) );
        Check( MathF.Abs( edge - map.Radius ) < 0.01f && lane.Start < lane.Trigger && lane.Trigger < lane.End,
            $"{route} misplaced launch tab" );
        // A polygon corner can extend past the rim measured on the launch axis.
        for ( int i = 0; i < map.Normals.Length; ++i )
        {
            var corner = Unit( map.Normals[i] + map.Normals[(i + 1) % map.Normals.Length] );
            var point = origin + corner * (map.CornerRadius - 0.01f);
            Check( map.Launch( from, point, axis ) == null, $"{route} fired on deck corner {i}" );
        }

        var tab = map.Tabs[from].Single( t => t.Lane == lane );
        float rise = map.Pads[lane.To].Z - origin.Z;
        float pitch = MathF.Atan( tab.Slope ) / Rad;
        Check( rise switch
        {
            < 0 => MathF.Abs( pitch + 10 ) < 0.001f && tab.Lift < -4,
            > 0 => tab.Lift > 6 && pitch > 15,
            _ => tab.Lift == 0 && pitch == 0
        }, $"{route} wrong arrow pitch {pitch}" );
        Check( tab.Height( lane.Trigger ) == 0, $"{route} tilted the deck" );
        var trigger = At( lane.Trigger + 0.1f );
        Check( map.Launch( from, At( lane.Trigger - 0.1f ), axis ) == null, $"{route} fired early" );
        Check( map.Launch( from, trigger, axis ) == lane, $"{route} missed firing line" );
        Check( map.Launch( from, trigger, V.Zero ) == null && map.Launch( from, trigger, -axis ) == null,
            $"{route} fired without outward input" );
        var side = V.Cross( V.UnitZ, axis );
        foreach ( float sign in new[] { -1, 1 } )
        {
            var edgePoint = trigger + side * (sign * tab.HalfWidth( lane.Trigger + 0.1f ));
            Check( map.Launch( from, edgePoint - side * (sign * 0.1f), axis ) == lane &&
                   map.Launch( from, edgePoint + side * (sign * 0.1f), axis ) != lane,
                $"{route} incorrect trigger width" );
        }
        Check( map.Launch( from, At( lane.End + 0.1f ), axis ) == null, $"{route} fired beyond tab" );
        CheckTabGeometry( map, from, lane, route );

        // Match tests launch eligibility at the start of each movement step.
        var game = Controlled( new Rules { FirstMap = map.Id, Objective = false } );
        var pilot = game.State.Players[0];
        pilot.Pos = origin;
        var aim = new Command( 1, 0, Heading( axis ), 0, Buttons.None );
        for ( int tick = 0; tick < 60; ++tick )
        {
            float distance = V.Dot( pilot.Pos - origin, axis );
            Check( map.Ground( pilot ) == from, $"{route} lost support at {distance}" );
            game.Submit( pilot.Owner, aim );
            game.Advance();
            if ( pilot.LaunchTime > 0 )
            {
                Check( distance >= lane.Trigger - 0.001f && distance <= lane.End,
                    $"{route} launched at {distance} outside firing zone" );
                return;
            }
            Check( distance < lane.Trigger + 0.001f, $"{route} walked past firing line" );
        }
        throw new InvalidOperationException( $"{route} never launched" );
    }

    static void CheckTabGeometry( Course map, int from, Lane lane, string route )
    {
        var tab = map.Tabs[from].Single( t => t.Lane == lane );
        var origin = map.Pads[from];
        var side = V.Cross( V.UnitZ, lane.Axis );
        var tip = origin + lane.Axis * lane.End + V.UnitZ * tab.Lift;
        float along = (lane.Trigger + lane.End) / 2;
        var top = origin + lane.Axis * along + V.UnitZ * tab.Height( along );
        float halfWidth = tab.HalfWidth( along );
        var run = lane.End - tab.Root;
        float depth = tab.Height( along ) - tab.Lift + (Course.DeckDepth + tab.Lift) * (lane.End - along) / run;
        Check( 2 * tab.HalfBase >= 0.59f * map.CornerRadius && lane.End - lane.Start <= 34,
            $"{route} arrow proportions" );
        float spoke = Heading( lane.Axis ) / 9;
        Check( MathF.Abs( spoke - MathF.Round( spoke ) ) < 0.001f, $"{route} skewed launcher" );
        var destination = Unit( Flat( map.Pads[lane.To] - origin ) );
        Check( V.Dot( lane.Axis, destination ) >= MathF.Cos( 4.51f * Rad ), $"{route} arrow misses route" );
        foreach ( float sign in new[] { -1, 1 } )
        {
            var corner = lane.Axis * tab.Root + sign * side * tab.HalfBase;
            Check( map.Normals.All( n => V.Dot( corner, n ) <= map.Radius + 0.001f ), $"{route} gap at base" );
            Check( !map.Tabs[from].Any( t => t != tab && t.Supports( corner ) ), $"{route} overlaps another arrow" );
        }

        var speed = -V.UnitZ * 180;
        var feet = map.MovePilot( top + V.UnitZ * 2, ref speed, Step, out bool landed );
        Check( landed && V.Distance( feet, top ) < 0.001f && speed.Z == 0, $"{route} failed to land on launch tab" );
        speed = V.UnitZ * 180;
        map.MovePilot( top - V.UnitZ * 2, ref speed, Step, out landed );
        Check( !landed, $"{route} snapped up through launch tab" );
        if ( tab.Lift != 0 )
        {
            var uphill = MathF.Sign( tab.Lift ) * lane.Axis;
            speed = uphill * 300 - V.UnitZ * 60;
            var diagonal = map.MovePilot( top + V.UnitZ * 0.5f, ref speed, Step, out landed );
            Check( landed && MathF.Abs( diagonal.Z - origin.Z - tab.Height( along + 5 * MathF.Sign( tab.Lift ) ) ) < 0.001f,
                $"{route} missed a diagonal landing from above" );
            speed = -uphill * 300 - V.UnitZ * 240;
            map.MovePilot( top - V.UnitZ * 0.5f, ref speed, Step, out landed );
            Check( !landed, $"{route} landed from below while moving downhill" );
        }
        Bank( top, Unit( V.UnitZ - lane.Axis * tab.Slope ) );
        Bank( top - V.UnitZ * depth, Unit( lane.Axis * (Course.DeckDepth + tab.Lift) - V.UnitZ * run ) );
        foreach ( float sign in new[] { -1, 1 } )
        {
            var edge = top + side * (sign * halfWidth);
            var normal = Unit( lane.Axis * tab.HalfBase + side * (sign * (lane.End - tab.Root)) );
            var step = (normal + V.UnitZ * (V.Dot( normal, lane.Axis ) * tab.Slope)) * 0.1f;
            Check( map.Below( edge - step ) == from && map.Below( edge + step ) != from,
                $"{route} incorrect taper at {edge}" );
            Bank( edge - V.UnitZ * (depth / 2), normal );
        }

        Check( map.Launch( from, tip - lane.Axis + side * 3, lane.Axis ) == null,
            $"{route} fired off the tapered edge" );
        Check( map.Below( tip - (lane.Axis + V.UnitZ * tab.Slope) * 0.1f ) == from, $"{route} tab ends early" );
        Check( map.Below( tip + lane.Axis * 0.1f ) != from, $"{route} invisible platform beyond tab" );
        // A pilot can reverse on either slope without losing ground contact.
        speed = -lane.Axis * 300;
        var back = map.MovePilot( feet, ref speed, Step, out landed );
        Check( landed && MathF.Abs( back.Z - origin.Z - tab.Height( along - 5 ) ) < 0.001f,
            $"{route} could not follow ramp back" );
        // A level shot just below the tip must hit the slope, never an invisible end cap.
        var skim = new Disc { Pos = tip + lane.Axis * 4 - V.UnitZ * 2, Velocity = -lane.Axis * 720 };
        var lowerNormal = Unit( lane.Axis * (Course.DeckDepth + tab.Lift) - V.UnitZ * run );
        var expected = V.Reflect( skim.Velocity, lowerNormal );
        Check( Flight.Advance( skim, [], new Rules(), null, map ) && skim.Banks == 1 &&
            V.Distance( skim.Velocity, expected ) < 0.1f, $"{route} failed to deflect below the tip" );
        if ( tab.Lift < 0 )
        {
            // This horizontal path would hit the old, flat arrow.
            var clear = new Disc { Pos = tip + lane.Axis * 4 + V.UnitZ * 2, Velocity = -lane.Axis * 720 };
            Check( Flight.Advance( clear, [], new Rules(), null, map ) && clear.Banks == 0,
                $"{route} phantom collision above descending tip" );
        }

        // A normal impact halfway through the step must return to the starting point.
        void Bank( V contact, V outward )
        {
            var start = contact + outward * 6;
            var disc = new Disc { Pos = start, Velocity = -outward * 720 };
            Check( Flight.Advance( disc, [], new Rules(), null, map ) && disc.Banks == 1 &&
                V.Distance( disc.Pos, start ) < 0.01f && V.Distance( disc.Velocity, outward * 720 ) < 0.1f,
                $"{route} failed to bank at {contact} on normal {outward}" );
        }
    }
}
