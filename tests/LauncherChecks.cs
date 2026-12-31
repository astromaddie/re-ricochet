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

        var trigger = At( lane.Trigger + 0.1f );
        Check( map.Launch( from, At( lane.Trigger - 0.1f ), axis ) == null, $"{route} fired early" );
        Check( map.Launch( from, trigger, axis ) == lane, $"{route} missed firing line" );
        Check( map.Launch( from, trigger, V.Zero ) == null && map.Launch( from, trigger, -axis ) == null,
            $"{route} fired without outward input" );
        var side = V.Cross( V.UnitZ, axis );
        foreach ( float sign in new[] { -1, 1 } )
        {
            var edgePoint = trigger + side * (sign * lane.Width);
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
        var tip = origin + lane.Axis * lane.End;
        float along = (lane.Trigger + lane.End) / 2;
        var top = origin + lane.Axis * along;
        float halfWidth = LaunchTab.HalfBase * (lane.End - along) / (lane.End - tab.Root);
        float depth = LaunchTab.Depth;

        var speed = -V.UnitZ * 180;
        var feet = map.MovePilot( top + V.UnitZ * 2, ref speed, Step, out bool landed );
        Check( landed && feet == top && speed.Z == 0, $"{route} failed to land on launch tab" );
        speed = V.UnitZ * 180;
        map.MovePilot( top - V.UnitZ * 2, ref speed, Step, out landed );
        Check( !landed, $"{route} snapped up through launch tab" );
        Bank( top, V.UnitZ );
        Bank( top - V.UnitZ * depth, -V.UnitZ );
        foreach ( float sign in new[] { -1, 1 } )
        {
            var edge = top + side * (sign * halfWidth);
            var normal = Unit( lane.Axis * LaunchTab.HalfBase + side * (sign * (lane.End - tab.Root)) );
            Check( map.Below( edge - normal * 0.1f ) == from && map.Below( edge + normal * 0.1f ) != from,
                $"{route} incorrect taper at {edge}" );
            Bank( edge - V.UnitZ * (depth / 2), normal );
        }

        Check( map.Below( tip - lane.Axis * 0.1f ) == from, $"{route} tab ends early" );
        Check( map.Below( tip + lane.Axis * 0.1f ) != from, $"{route} invisible platform beyond tab" );
        Bank( tip - V.UnitZ * (depth / 2), lane.Axis );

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
