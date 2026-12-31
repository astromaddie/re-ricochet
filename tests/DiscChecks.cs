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
            var rules = new Rules { FirstMap = id, Banks = 1 };
            var pads = Enumerable.Range( 0, map.Pads.Length ).OrderByDescending( i => map.Pads[i].Z ).ToArray();
            for ( int i = 0; i < map.Normals.Length; i++ )
            {
                var side = map.Normals[i];
                CheckRim( side * map.Radius, side, CheckEdge );
                var bisector = Unit( side + map.Normals[(i + 1) % map.Normals.Length] );
                CheckRim( bisector * (map.Radius / V.Dot( bisector, side )), bisector, CheckVertex );
            }

            // Keep every exposed edge and corner orientation covered on the
            // highest available pad. Test every covered join as a flat top.
            void CheckRim( V offset, V outward, Action<Rules, V, V> exposed )
            {
                var highest = pads.First( p => !map.Tabs[p].Any( t => t.Supports( offset ) ) );
                exposed( rules, map.Pads[highest] + offset, outward );
                foreach ( int p in pads )
                    if ( map.Tabs[p].Any( t => t.Supports( offset ) ) )
                        CheckFlush( rules, map.Pads[p] + offset, outward );
            }

            foreach ( int p in pads )
                foreach ( var tab in map.Tabs[p] )
                {
                    var axis = tab.Lane.Axis;
                    CheckFlush( rules, map.Pads[p] + axis * tab.Root, -axis );
                    // A level shot follows the flat lip in either direction.
                    // Beyond the hinge it should bank up on climbing routes.
                    if ( tab.Lift > 0 )
                    {
                        var low = new Disc { Pos = map.Pads[p] + axis * (tab.Lane.Trigger - 3), Velocity = axis * 480 };
                        Check( Flight.Advance( low, [], rules, null ) && low.Banks == 1 && low.Velocity.Z > 200,
                            $"{id} missed raised arrow {p} to {tab.Lane.To}" );
                    }
                    var seam = map.Pads[p] + axis * tab.Lane.Start;
                    foreach ( var direction in new[] { axis, -axis } )
                    {
                        float span = tab.Lift > 0 ? 1.5f : 4;
                        var disc = new Disc { Pos = seam - direction * span, Velocity = direction * (2 * span / Step) };
                        Check( Flight.Advance( disc, [], rules, null ) && disc.Banks == 0,
                            $"{id} hidden wall at {seam}" );
                    }
                }
            foreach ( var stack in map.Drums )
                CheckEdge( rules, stack.Center + V.UnitZ * stack.Top + V.UnitX * stack.Radius, V.UnitX );
        }
        AerialThrow();
    }

    static void CheckFlush( Rules rules, V point, V outward )
    {
        var approach = outward * 260 + V.UnitZ * 900;
        var disc = new Disc { Pos = point + approach * 0.005f, Velocity = -approach };
        var reflected = V.Reflect( -approach, V.UnitZ );
        Check( Flight.Advance( disc, [], rules, null ) && disc.Banks == 1 &&
            V.Distance( disc.Velocity, reflected ) < 0.01f &&
            V.Distance( disc.Pos, point + reflected * (Step - 0.005f) ) < 0.01f,
            $"{rules.FirstMap} covered join {point} produced {disc.Banks} banks at {disc.Velocity}" );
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
        Check( p.Charge == MaxCharge - 1 && game.State.Discs.Count == 1, $"Aerial shot lost at eye height {p.Pos.Z + Eye}" );
        var shot = game.State.Discs.Single();
        Check( shot.Pos.Z == p.Pos.Z + Eye && shot.Pos.X > p.Pos.X );
        var initial = shot.Pos;
        game.Advance();
        Check( game.State.Discs.Count == 1 && shot.Pos.X > initial.X );
    }
}
