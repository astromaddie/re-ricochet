using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    static void DiscPhysics()
    {
        foreach ( var id in new[] { ArenaId.Solstice, ArenaId.Crucible, ArenaId.Parallax } )
        {
            var map = Courses.Get( id );
            var top = map.Pads.MaxBy( p => p.Z );
            var rules = new Rules { FirstMap = id, Banks = 1 };
            for ( int i = 0; i < map.Normals.Length; i++ )
            {
                var side = map.Normals[i];
                CheckEdge( rules, top + side * map.Radius, side );
                var bisector = Unit( side + map.Normals[(i + 1) % map.Normals.Length] );
                CheckVertex( rules, top + bisector * (map.Radius / V.Dot( bisector, side )), bisector );
            }
            foreach ( var stack in map.Drums )
                CheckEdge( rules, stack.Center + V.UnitZ * stack.Top + V.UnitX * stack.Radius, V.UnitX );
        }
        AerialThrow();
    }

    // A 45-degree shot heading into the intersection of two faces must consume
    // just one bank. Shots a unit to either side must reflect off only that face.
    static void CheckEdge( Rules rules, V edge, V side )
    {
        var diagonal = side + V.UnitZ;
        foreach ( int shift in new[] { 0, -1, 1 } )
        {
            var start = edge + diagonal * 5 + V.UnitZ * shift;
            var d = new Disc { Pos = start, Velocity = -diagonal * 900 };
            int banks = 0;
            bool alive = Flight.Advance( d, [], rules, ( cue, _ ) => { if ( cue == Cue.Bank ) banks++; } );
            Check( alive && d.Banks == 1 && banks == 1, $"{rules.FirstMap} edge {edge}, shift {shift}: {d.Banks} banks, alive={alive}" );
            var expected = shift switch {
                -1 => side - V.UnitZ,
                1 => V.UnitZ - side,
                _ => diagonal
            };
            Check( V.Distance( d.Velocity, expected * 900 ) < 0.01f );
            if ( shift == 0 ) Check( V.Distance( d.Pos, edge + diagonal * 10 ) < 0.01f );
            Check( Flight.Advance( d, [], rules, null ) && d.Banks == 1 );
        }
    }

    // A steep shot into three faces can leave the corner still moving downward.
    // A second intersection of zero duration must not spend another bounce.
    static void CheckVertex( Rules rules, V vertex, V bisector )
    {
        var approach = bisector * 260 + V.UnitZ * 900;
        var d = new Disc { Pos = vertex + approach * 0.005f, Velocity = -approach };
        bool alive = Flight.Advance( d, [], rules, null );
        Check( alive && d.Banks == 1, $"{rules.FirstMap} corner {vertex}: {d.Banks} banks, alive={alive}" );
        Check( V.Dot( d.Velocity, bisector ) > 0 );
        Check( MathF.Abs( d.Velocity.Length() - approach.Length() ) < 0.01f );
    }

    static void AerialThrow()
    {
        // Drive the actual high crossing and dash at its apex. The pilot can
        // throw horizontally above the old absolute ceiling of 340 units.
        var game = Controlled( new Rules { FirstMap = ArenaId.Parallax } );
        var p = game.State.Players[0];
        var course = game.State.Course;
        var lane = course.Exits[8].Single( l => l.To == 10 );
        p.Pos = course.Pads[8] + lane.Axis * (lane.Trigger + 1);
        game.Submit( p.Owner, new( 1, 0, 0, 0, Buttons.None ) );
        Tick( game, lane.Ticks / 2 );
        game.Submit( p.Owner, new( 1, 0, 0, 0, Buttons.Dash ) );
        Tick( game, 6 );
        game.Submit( p.Owner, new( 0, 0, 0, 0, Buttons.Fire ) );
        game.Advance();
        Check( p.Charge == 1 && game.State.Discs.Count == 1, $"Aerial shot lost at eye height {p.Pos.Z + Eye}" );
        var shot = game.State.Discs.Single();
        Check( shot.Pos.Z == p.Pos.Z + Eye && shot.Pos.X > p.Pos.X );
        var initial = shot.Pos;
        game.Advance();
        Check( game.State.Discs.Count == 1 && shot.Pos.X > initial.X );
    }
}
