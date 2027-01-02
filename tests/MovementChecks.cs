using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    static void PerimeterMovement()
    {
        foreach ( var id in new[] { ArenaId.Solstice, ArenaId.Crucible, ArenaId.Parallax } )
        {
            var map = Courses.Get( id );
            for ( int i = 0; i < map.Pads.Length; ++i )
            {
                var game = Controlled( new Rules { FirstMap = id } );
                var p = game.State.Players[0];
                p.Pos = map.Pads[i];
                int exit = map.GateExit( i );
                bool reachedExit = false, reachedHub = false;
                // Dash away from the center, then keep holding forward until the
                // next landing or ring-out. The camera and held disc must stay inside.
                for ( int tick = 0; tick < 120 && p.Respawn == 0; ++tick )
                {
                    game.Submit( p.Owner, new( 1, 0, Heading( map.Pads[i] ), 0, tick == 0 ? Buttons.Dash : 0 ) );
                    game.Advance();
                    if ( exit >= 0 )
                    {
                        int landed = map.Ground( p );
                        reachedExit |= landed == exit && p.GateWait > 0;
                        reachedHub |= reachedExit && landed >= 0 && map.Pads[landed] == V.Zero;
                    }
                    foreach ( var n in map.Walls )
                        Check( V.Dot( n, p.Pos ) <= map.Rim - 32 + 0.001f, $"{id} dash from {i} clipped the wall" );
                }
                // Through a gate, holding forward reaches the far deck and the
                // central hub, then starts another jump before tick 120.
                if ( exit >= 0 ) Check( reachedHub && p.Respawn == 0 );
                else Check( p.Respawn > 0 || map.Ground( p ) >= 0 );
            }

            foreach ( var n in map.Walls )
            {
                // A glance preserves the player's tangential and downward motion.
                var game = Controlled( new Rules { FirstMap = id } );
                var p = game.State.Players[0];
                var tangent = V.Cross( V.UnitZ, n );
                p.Pos = n * (map.Rim - 34) + V.UnitZ * 40;
                p.Velocity = n * 720 + tangent * 130 - V.UnitZ * 90;
                p.Stun = 0.1f;
                p.CreditTime = 2;
                p.LastHit = 1;
                game.Advance();
                Check( MathF.Abs( V.Dot( p.Velocity, n ) ) < 0.001f );
                Check( MathF.Abs( V.Dot( p.Velocity, tangent ) - 130 ) < 0.001f );
                Check( p.Velocity.Z < -90 );
                Tick( game, 50 );
                Check( p.Respawn > 0 && game.State.Players[1].Score == 1 );
            }
        }
    }

    // Replay the maximum extrapolation window without mutating a host snapshot.
    static void ClientMotion()
    {
        const float age = 0.05f;
        foreach ( var id in new[] { ArenaId.Solstice, ArenaId.Crucible, ArenaId.Parallax } )
        {
            var map = Courses.Get( id );
            foreach ( var n in map.Walls )
            {
                var edge = n * map.Rim + V.UnitZ * 290;
                var shot = new Disc { Pos = edge - n * 8, Velocity = n * 3500 };
                Check( V.Distance( Flight.DisplayPosition( shot, map, age ), edge ) < 0.001f );
                Check( shot.Banks == 0 && shot.Pos == edge - n * 8 && shot.Velocity == n * 3500 );
                var speed = n * 760;
                var body = map.MovePilot( edge - n * 38, ref speed, age, out _ );
                Check( V.Dot( body, n ) <= map.Rim - 31.999f );
            }
            foreach ( var top in map.Pads )
            {
                var falling = new Disc { Pos = top + V.UnitZ * 157, Velocity = -V.UnitZ * 3500 };
                Check( V.Distance( Flight.DisplayPosition( falling, map, age ), top ) < 0.001f );
                Check( Flight.DisplayPosition( falling, map, 0 ) == falling.Pos );
                var speed = -V.UnitZ * 300;
                Check( map.MovePilot( top + V.UnitZ * 2, ref speed, age, out bool landed ) == top && landed );
            }
            foreach ( var stack in map.Drums )
            {
                var contact = stack.Center + V.UnitX * stack.Radius + V.UnitZ * 100;
                var shot = new Disc { Pos = contact + V.UnitX * 54, Velocity = -V.UnitX * 1500 };
                Check( V.Distance( Flight.DisplayPosition( shot, map, age ), contact ) < 0.001f );
                var speed = -V.UnitX * 760;
                var body = map.MovePilot( contact + V.UnitX * 18, ref speed, age, out _ );
                Check( body.X >= contact.X + 16 );
            }
        }
    }
}
