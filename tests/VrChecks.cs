using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    static void VrTriggerEdges()
    {
        var pad = new VrControls();
        Check( pad.Triggers( 0.64f, 0.64f ) == Buttons.None );
        Check( pad.Triggers( 0.65f, 0.65f ) == (Buttons.Fire | Buttons.Guard) );
        Check( pad.Triggers( 1, 1 ) == Buttons.Fire );
        Check( pad.Triggers( 0.35f, 0.35f ) == Buttons.Fire );
        Check( pad.Triggers( 0.34f, 1 ) == Buttons.None );
        Check( pad.Triggers( 0.6f, 0 ) == Buttons.None );
        Check( pad.Triggers( 0.6f, 1 ) == Buttons.Guard );

        // A held parry cannot fire again when its cooldown expires.
        var game = Controlled();
        var p = game.State.Players[0];
        void Sample( float right, float left )
        {
            // Aim between spawns so the first shot survives until the third launch.
            game.Submit( p.Owner, VrControls.Move( 0, 0, 0, 22, 0, pad.Triggers( right, left ), V.Zero ) );
            game.Advance();
        }
        Sample( 0, 0 );
        Sample( 0, 1 );
        Check( p.Guard > 0 );
        for ( int i = 0; i < 90; ++i ) Sample( 0, 1 );
        Check( p.Guard == 0 && p.GuardWait == 0 );
        // The throw trigger is continuous and can spend all three charges.
        for ( int i = 0; i < 45; ++i ) Sample( 1, 1 );
        Check( p.Charge == 0 && game.State.Discs.Count == 3 );
        Sample( 0, 0 );
        Sample( 0, 1 );
        Check( p.Guard > 0 );
    }

    static void VrSnapTurns()
    {
        var pad = new VrControls();
        Check( pad.Snap( float.NaN ) == 0 && pad.Snap( float.PositiveInfinity ) == 0 );
        Check( pad.Snap( 0.74f ) == 0 && pad.Snap( 0.75f ) == -30 );
        Check( pad.Snap( 1 ) == 0 && pad.Snap( 0.35f ) == 0 && pad.Snap( -1 ) == 0 );
        Check( pad.Snap( 0.34f ) == 0 && pad.Snap( -1 ) == 30 );
        Check( pad.Snap( -1 ) == 0 && pad.Snap( 0 ) == 0 && pad.Snap( -1 ) == 30 );
    }

    static void VrWalkAndAim()
    {
        var idle = VrControls.Move( 0.1f, -0.1f, 40, 80, 0, Buttons.None, V.Zero );
        Check( idle.Forward == 0 && idle.Left == 0 );
        var diagonal = VrControls.Move( 1, 1, 0, 0, 90, Buttons.Jump | Buttons.Guard, V.Zero );
        Check( V.Distance( new( diagonal.Forward, diagonal.Left, 0 ), Unit( V.UnitX - V.UnitY ) ) < 0.001f );
        Check( diagonal.Pitch == 78 && diagonal.Held == (Buttons.Jump | Buttons.Guard) );

        foreach ( float aim in new[] { 0f, 125f, -179f } )
        {
            // Face north. Forward travels north and right travels east even
            // when the throwing hand points across or behind the pilot.
            foreach ( bool vertical in new[] { false, true } )
            foreach ( bool strafe in new[] { false, true } )
            {
                var game = Controlled();
                var p = game.State.Players[0];
                p.AimTime = vertical ? 1 : 0;
                var cmd = VrControls.Move( strafe ? 1 : 0, strafe ? 0 : 1, 90, aim, -18, Buttons.Fire, V.Zero );
                game.Submit( p.Owner, cmd );
                game.Advance();
                Check( V.Distance( Unit( p.Velocity ), strafe ? V.UnitX : V.UnitY ) < 0.001f );
                Check( p.Pitch == -18 && p.Vertical == vertical );
                var direction = Unit( game.State.Discs.Single().Velocity );
                Check( V.Distance( direction, Direction( aim, vertical ? -18 : 0 ) ) < 0.001f );
            }
        }
    }

    static void VrReleaseBounds()
    {
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            var map = Courses.Get( id );
            void StopAt( V contact, V outward )
            {
                var eye = contact + outward * 12;
                var release = Flight.ReleasePoint( eye, -outward * 32, map );
                Check( V.Distance( release, contact + outward ) < 0.001f,
                    $"{id} hand crossed the surface at {contact}, released at {release}" );
                // Short movements in open space retain their full reach.
                Check( V.Distance( Flight.ReleasePoint( eye, -outward * 6, map ), eye - outward * 6 ) < 0.001f );
            }
            if ( map.Classic != null )
            {
                foreach ( var pad in map.Classic.Pads )
                {
                    StopAt( pad.Center - V.UnitZ * (pad.Top - pad.Bottom), -V.UnitZ );
                    var side = (pad.Poly[0] + pad.Poly[1]) * 0.5f - V.UnitZ * 8;
                    StopAt( side, pad.Normals[0] );
                }
                continue;
            }
            foreach ( var wall in map.Walls )
                StopAt( wall * map.Rim + V.UnitZ * 300, -wall );
            if ( id == ArenaId.Switchyard ) continue;
            var deck = map.Pads.MaxBy( point => point.Z );
            StopAt( deck, V.UnitZ );
            StopAt( deck - V.UnitZ * Course.DeckDepth, -V.UnitZ );
            StopAt( deck + V.UnitX * map.Radius - V.UnitZ * 14, V.UnitX );
            foreach ( var stack in map.Drums )
            {
                StopAt( stack.Center + V.UnitX * stack.Radius + V.UnitZ * 200, V.UnitX );
                StopAt( stack.Center + V.UnitZ * stack.Top, V.UnitZ );
            }
        }
    }

    static void VrThrowOrigins()
    {
        // The first host tick already moves the disc. Undo that one step to
        // compare its release point to the pilot's simulated eye.
        static void Throw( Command command, V expected )
        {
            var game = Controlled( new Rules { FirstMap = ArenaId.Solstice } );
            var p = game.State.Players[0];
            game.Submit( p.Owner, command );
            bool decap = command.Held == Buttons.Decap;
            // A second packet in this tick updates movement without erasing the hand release.
            if ( decap ) game.Submit( p.Owner, command with { Held = Buttons.None, ReleaseOffset = V.Zero } );
            game.Advance();
            var d = game.State.Discs.Single();
            var origin = d.Pos - d.Velocity * Step;
            Check( d.Owner == 0 && d.Banks == 0 && d.Lethal == decap );
            Check( p.Charge == (decap ? 0 : MaxCharge - 1) && d.Velocity.Z == 0 );
            Check( V.Distance( origin, p.Pos + V.UnitZ * Eye + expected ) < 0.001f );
        }
        var desktop = new Command( 0, 0, 60, 0, Buttons.Fire );
        Check( desktop.ReleaseOffset == V.Zero );
        Throw( desktop, V.Zero );
        var hand = new V( 15, -9, -12 );
        Throw( VrControls.Move( 0, 0, 12, 60, 0, Buttons.Fire, hand ), hand );
        Throw( VrControls.Move( 0, 0, 12, 60, -42, Buttons.Decap, hand ), hand );

        // Bypass the controller to exercise host validation of incoming offsets.
        var far = new V( 300, -400, 0 );
        Throw( desktop with { ReleaseOffset = far }, Unit( far ) * 32 );
        foreach ( var invalid in new[] {
            new V( float.NaN, 1, 2 ), new V( 0, float.PositiveInfinity, 0 ),
            new V( 2, -1, float.NegativeInfinity ), new V( float.MaxValue )
        } )
        {
            var command = desktop with { ReleaseOffset = invalid };
            Check( command.Sanitize() == desktop );
            Throw( command, V.Zero );
        }
    }
}
