using System.Runtime.CompilerServices;
using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    public static int Main()
    {
        Action[] tests =
        [
            SeatsAndDisconnects, Countdown, InputValidation, InputEdgesAndExpiry,
            MovementAndCooldowns, LaunchLanes, DiscCharges, Modifiers, WallReflections,
            SweptCollisions, GuardAndReturn, RingOutCredit, UncreditedFalls,
            PowerStations, DecapInput, DecapScoring, DecapAtBeacon, LethalParry, PoweredThrows, PoweredDecapCosts,
            VerticalExpiry, FreezeAndShatter, PowerSnapshots,
            BeaconControl, RoundRestart, BotMatch, FullCircuits, SnapshotRoundTrip, SnapshotIsolation,
            UniformChannels, UniformSnapshots,
            ArenaSpawns, ArenaLaunches, ModernLaunchers, RaisedPlatforms, ArenaRims, FurnaceCover, FurnacePilots,
            SolsticeGates, ParallaxCells, ArenaSnapshots, ArenaRotation, ClassicLaunches, ClassicPhysics,
            ModifierMap, SceneCatalog,
            DiscPhysics, PerimeterMovement, ClientMotion,
            VrTriggerEdges, VrSnapTurns, VrWalkAndAim, VrReleaseBounds, VrThrowOrigins
        ];

        var failures = 0;
        foreach ( var test in tests )
        {
            try
            {
                test();
                Console.WriteLine( $"PASS  {test.Method.Name}" );
            }
            catch ( Exception e )
            {
                ++failures;
                Console.Error.WriteLine( $"FAIL  {test.Method.Name}: {e}" );
            }
        }
        Console.WriteLine( $"{tests.Length - failures}/{tests.Length} simulation checks passed." );
        return failures == 0 ? 0 : 1;
    }

    static void Check( bool ok, [CallerArgumentExpression( nameof( ok ) )] string expression = "" )
    {
        if ( !ok ) throw new InvalidOperationException( expression );
    }

    static Guid Id( int seat ) => new( seat + 1, 0, 0, new byte[8] );

    // Occupy every seat so no bot can move or fire during a controlled scenario.
    static Match Controlled( Rules rules = null )
    {
        var game = new Match( rules ?? new Rules() );
        for ( int i = 0; i < Seats; i++ ) Check( game.Join( Id( i ), $"P{i}" ) == i );
        game.State.Countdown = 0;
        return game;
    }

    static void Tick( Match game, int count )
    {
        for ( int i = 0; i < count; ++i ) game.Advance();
    }

    static Disc Shot( float x, float speed, float z = Eye ) =>
        new() { Owner = 0, Pos = new( x, 0, z ), Velocity = V.UnitX * speed };

    static void SeatsAndDisconnects()
    {
        var game = new Match( new Rules() );
        var players = game.State.Players;
        Check( game.Join( Guid.Empty, "bot" ) == -1 );
        Check( game.Join( Id( 0 ), "  A_1!<> \n" ) == 0 && players[0].Name == "A_1" );
        Check( game.Join( Id( 0 ), "Duplicate" ) == 0 && players[0].Name == "A_1" );
        Check( game.Join( Id( 1 ), null ) == 1 && players[1].Name == "Pilot 2" );
        game.Join( Id( 2 ), new string( 'x', 128 ) );
        Check( players[2].Name.Length == 16 );
        game.Join( Id( 3 ), "Last" );
        Check( game.Join( Id( 4 ), "Extra" ) == -1 );

        players[0].Score = 7;
        players[1].LastHit = 0;
        players[2].LastHit = 1;
        game.State.Discs.AddRange( [new Disc { Owner = 0 }, new Disc { Owner = 1 }] );
        int previousLife = players[0].Life;
        game.Submit( Id( 0 ), new( 1, 0, 0, 0, Buttons.Fire ) );
        game.Leave( Id( 0 ) );
        Check( game.Find( Id( 0 ) ) == -1 && players[0].Owner == Guid.Empty );
        Check( players[0].Score == 0 && players[0].Life > previousLife );
        Check( players[1].LastHit == -1 && players[2].LastHit == 1 );
        Check( game.State.Discs.Single().Owner == 1 );
        Check( game.Join( Id( 4 ), "Replacement" ) == 0 );
        game.State.Countdown = 0;
        game.Advance();
        Check( players[0].Charge == MaxCharge && players[0].Velocity == V.Zero );
    }

    static void Countdown()
    {
        var game = Controlled();
        game.State.Countdown = 3;
        var p = game.State.Players[0];
        var shield = p.Shield;
        game.Submit( p.Owner, new( 1, 0, 0, 0, Buttons.Fire ) );
        Tick( game, 179 );
        Check( game.State.Countdown > 0 && p.Shield == shield && p.Pos == Pad( Home[0] ) );
        Tick( game, 3 );
        Check( game.State.Countdown == 0 && p.Shield < shield && game.State.Discs.Count == 0 );
    }

    static void InputValidation()
    {
        var game = Controlled();
        var p = game.State.Players[0];
        var raw = new Command( 5, -6, 725, -180, (Buttons)255 );
        Check( raw.Sanitize() == new Command( 1, -1, 5, -78, Buttons.Fire | Buttons.Guard | Buttons.Jump | Buttons.Dash | Buttons.Use | Buttons.Decap ) );
        foreach ( float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity } )
        {
            Check( (raw with { Forward = bad }).Sanitize() == default );
            Check( (raw with { Left = bad }).Sanitize() == default );
            Check( (raw with { Yaw = bad }).Sanitize() == default );
            Check( (raw with { Pitch = bad }).Sanitize() == default );
        }
        game.Submit( Guid.Empty, raw );
        game.Submit( Id( 9 ), raw );
        game.Submit( p.Owner, raw with { Yaw = float.NaN } );
        game.Advance();
        Check( p.Velocity == V.Zero && p.Charge == MaxCharge && p.Guard == 0 && p.DashWait == 0 );
    }

    static void InputEdgesAndExpiry()
    {
        var game = Controlled();
        var p = game.State.Players[0];
        // Two network deliveries in one host tick. Edges survive, continuous inputs use the latest sample.
        game.Submit( p.Owner, new( 0, 0, 0, 0, Buttons.Jump | Buttons.Fire ) );
        game.Submit( p.Owner, new( 0, 0, 95, 90, Buttons.None ) );
        game.Advance();
        Check( p.Pos.Z > 0 && p.Charge == MaxCharge && p.Yaw == 95 && p.Pitch == 78 );
        Tick( game, 45 );
        Check( game.State.Course.Ground( p ) >= 0 );
        game.Submit( p.Owner, new( 1, 0, 90, 27, Buttons.Fire ) );
        Tick( game, 30 );
        Check( p.Velocity == V.Zero && p.Charge == MaxCharge - 1 && p.Yaw == 90 && p.Pitch == 27 );
    }

    static void MovementAndCooldowns()
    {
        var game = Controlled();
        var p = game.State.Players[0];
        game.Submit( p.Owner, new( 1, 1, 0, 0, Buttons.None ) );
        Tick( game, 8 );
        Check( MathF.Abs( p.Velocity.Length() - 325 ) < 0.01f );
        game.Submit( p.Owner, new( 0, 0, 90, 0, Buttons.Dash ) );
        game.Advance();
        Check( p.Velocity.Y > 700 && p.Pos.Z > 0 && p.DashWait > 0 );
        var remaining = p.DashWait;
        game.Submit( p.Owner, new( 0, 0, -90, 0, Buttons.Dash ) );
        game.Advance();
        Check( p.DashWait < remaining && p.Velocity.Y > 700 );
    }

    static void LaunchLanes()
    {
        var yard = Courses.Get( ArenaId.Switchyard );
        int routes = 0;
        for ( int tile = 0; tile < 9; tile++ )
        {
            Check( yard.Below( Pad( tile ) + V.UnitX * HalfPad ) == tile );
            Check( yard.Below( Pad( tile ) + V.UnitX * (HalfPad + 1) ) == -1 );
            foreach ( var lane in Lanes( tile ) )
            {
                var game = Controlled();
                var p = game.State.Players[0];
                p.Pos = Pad( tile ) + lane * 96;
                game.Submit( p.Owner, new( 1, 0, Heading( lane ), 0, Buttons.None ) );
                game.Advance();
                Check( p.LaunchTime > 0 && p.Pos.Z > 0 );
                Tick( game, 41 );
                Check( game.State.Course.Ground( p ) >= 0 && V.Distance( p.Pos, Pad( tile ) + lane * Spacing ) < 16 );
                ++routes;
            }
        }
        Check( routes == 24 );
        var knockback = Controlled();
        var victim = knockback.State.Players[0];
        victim.Pos = Pad( 4 ) + V.UnitX * 110;
        victim.Velocity = V.UnitX * 500;
        victim.Stun = 0.1f;
        knockback.Submit( victim.Owner, new( 1, 0, 0, 0, Buttons.Jump | Buttons.Dash ) );
        knockback.Advance();
        Check( knockback.State.Course.Ground( victim ) >= 0 && victim.LaunchTime == 0 );
    }

    static void DiscCharges()
    {
        var game = Controlled( new Rules { DiscSpeed = 900 } );
        var p = game.State.Players[0];
        var fire = new Command( 0, 0, 0, -15, Buttons.Fire );
        game.Submit( p.Owner, fire with { Held = Buttons.Guard | Buttons.Fire } );
        game.Advance();
        Check( p.Guard > 0 && p.Charge == MaxCharge && p.Shield == 0 );
        game.Submit( p.Owner, default );
        Tick( game, 15 );
        game.Submit( p.Owner, fire );
        game.Advance();
        var first = game.State.Discs.Single();
        Check( p.Charge == 2 && first.Velocity.Z == 0 && MathF.Abs( first.Velocity.Length() - 900 ) < 0.01f );
        Tick( game, 12 );
        Check( p.Charge == 2 );
        game.Submit( p.Owner, fire );
        Tick( game, 18 );
        Check( p.Charge == 1 );
        game.Submit( p.Owner, fire );
        Tick( game, 12 );
        Check( p.Charge == 0 && game.State.Discs.Select( d => d.Id ).Distinct().Count() == 3 );
        Tick( game, 35 );
        Check( p.Charge == 1 );
        Tick( game, 60 );
        Check( p.Charge == 2 );
        Tick( game, 60 );
        Check( p.Charge == MaxCharge );
    }

    sealed class ExampleMod : IDiscModifier
    {
        public ThrowContext Last;

        public void OnThrow( ThrowContext context, ref DiscTuning tuning )
        {
            Last = context;
            if ( context.Airborne )
            {
                tuning.Speed = float.NaN;
                tuning.PushMultiplier = 100;
                return;
            }
            tuning.Speed *= 1.5f;
            tuning.PushMultiplier = 1.25f;
        }
    }

    static void Modifiers()
    {
        var mod = new ExampleMod();
        var rules = new Rules { Modifiers = [mod] };
        var game = Controlled( rules );
        var p = game.State.Players[0];
        p.Pos = Pad( 4 );
        game.Submit( p.Owner, new( 0, 0, 0, 0, Buttons.Fire ) );
        game.Advance();
        Check( mod.Last == new ThrowContext( 0, 4, false, true ) );
        var d = game.State.Discs.Single();
        Check( d.Velocity.X == rules.DiscSpeed * 1.5f && d.PushMultiplier == 1.25f );
        var target = game.State.Players[1];
        target.Pos = V.UnitX * 80;
        target.Shield = 0;
        game.Advance();
        Check( target.Velocity.X == rules.Impulse * 1.25f );
        Tick( game, 20 );
        game.Submit( p.Owner, new( 0, 0, 0, 0, Buttons.Jump | Buttons.Fire ) );
        game.Advance();
        Check( mod.Last == new ThrowContext( 0, -1, true, false ) );
        d = game.State.Discs.Single();
        Check( d.Velocity.X == rules.DiscSpeed && d.PushMultiplier == 3 );
    }

    static void WallReflections()
    {
        var rules = new Rules { Banks = 1 };
        var d = new Disc { Pos = new V( Boundary - 5, Boundary - 5, Eye ), Velocity = new V( 900, 900, 0 ) };
        Check( Flight.Advance( d, [], rules, null ) );
        Check( d.Banks == 1 && d.Velocity == new V( -900, -900, 0 ) );
        Check( V.Distance( d.Pos, new V( Boundary - 10, Boundary - 10, Eye ) ) < 0.01f );
        d.Pos = new V( -Boundary + 1, 0, Eye );
        Check( !Flight.Advance( d, [], rules, null ) );
        Check( !Flight.Advance( Shot( Boundary + 1, -100 ), [], rules, null ) );
        Check( !Flight.Advance( new Disc { Lifetime = Step / 2 }, [], rules, null ) );
    }

    static void SweptCollisions()
    {
        Runner[] players = [new(), new() { Pos = V.UnitX * 90 }, new(),
            new() { Pos = -V.UnitX * 90, Shield = 1 }, new() { Pos = -V.UnitX * 50, Respawn = 1 }];
        var rules = new Rules { Impulse = 460 };
        // The projectile crosses several players in one step. Only the first eligible target takes a hit.
        Check( Flight.Advance( Shot( -140, 18000, 90 ), players, rules, null ) );
        var d = Shot( -140, 18000 );
        Check( !Flight.Advance( d, players, rules, null ) );
        Check( MathF.Abs( d.Pos.X + 29 ) < 0.01f && players[2].LastHit == 0 );
        Check( players[2].Velocity.X == 460 && players[2].Stun > 0 && players[0].HitFlash > 0 );
        Check( players.Count( p => p.LastHit >= 0 ) == 1 );
        var down = new Disc { Pos = V.UnitZ * 90, Velocity = -V.UnitZ * 1200 };
        Check( !Flight.Advance( down, players, rules, null ) && MathF.Abs( down.Pos.Z - 80 ) < 0.01f );
    }

    static void GuardAndReturn()
    {
        var rules = new Rules();
        Runner[] players = [new() { Pos = -V.UnitX * 100 }, new() { Guard = 0.2f, Yaw = 180 }];
        var disc = Shot( -34, rules.DiscSpeed );
        Check( Flight.Advance( disc, players, rules, null ) );
        Check( disc.Owner == 1 && disc.Velocity.X < 0 && players[1].Guard == 0 );
        for ( int i = 0; i < 3 && players[0].LastHit < 0; ++i ) Flight.Advance( disc, players, rules, null );
        Check( players[0].LastHit == 1 && players[1].LastHit == -1 );
        players[1].Yaw = 0;
        players[1].Guard = 0.2f;
        Check( !Flight.Advance( Shot( -34, rules.DiscSpeed ), players, rules, null ) );
        Check( players[1].LastHit == 0 );
    }

    static void RingOutCredit()
    {
        foreach ( bool banked in new[] { false, true } )
        {
            var game = Controlled( new Rules { Objective = false } );
            var f = game.State;
            var victim = f.Players[1];
            victim.Pos = V.Zero;
            victim.Shield = 0;
            f.Discs.Add( banked ? Shot( -Boundary + 1, -1160 ) : Shot( -40, 1160 ) );
            for ( int i = 0; i < 150 && victim.Respawn == 0; ++i ) game.Advance();
            Check( victim.Respawn > 0 && victim.Banked == banked );
            Check( f.Players[0].Score == (banked ? 2 : 1) && f.Feed.Contains( victim.Name ) );
            Tick( game, 122 );
            var fresh = f.Players[1];
            Check( fresh.Life == victim.Life + 1 && fresh.Owner == victim.Owner && fresh.Pos == Pad( Home[1] ) );
            Check( fresh.Shield > 0 && fresh.LastHit == -1 && fresh.Charge == MaxCharge );
            Check( f.Players[0].Score == (banked ? 2 : 1) );
        }
    }

    static void UncreditedFalls()
    {
        var game = Controlled();
        var victim = game.State.Players[1];
        victim.Pos = -V.UnitZ * 250;
        victim.LastHit = 0;
        victim.CreditTime = Step / 2;
        Powers.Collect( victim, Power.Freeze );
        Powers.Collect( victim, Power.Vertical );
        game.Advance();
        Check( victim.Respawn > 0 && game.State.Players.All( p => p.Score == 0 ) );
        Check( victim.Power == Power.None && victim.PowerShots == 0 && !victim.Vertical && !victim.Decapitated );
        Tick( game, 185 );
        Check( game.State.Feed == "" );
    }

    static void BeaconControl()
    {
        var game = Controlled();
        var f = game.State;
        var p = f.Players[0];
        p.Pos = Pad( f.HotPad );
        Tick( game, 120 );
        Check( p.Capture > 1.9f );
        f.Players[1].Pos = p.Pos;
        game.Advance();
        Check( p.Capture == 0 && f.Players[1].Capture == 0 );
        f.Players[1].Pos = Pad( Home[1] );
        Tick( game, 179 );
        Check( p.Score == 0 );
        game.Advance();
        Check( p.Score == 1 && p.Capture == 0 && f.HotPad == Arena.Rotation[1] );
        Tick( game, 18 * 60 + 2 );
        Check( f.HotPad == Arena.Rotation[2] && p.Score == 1 );

        var disabled = Controlled( new Rules { Objective = false } );
        disabled.State.Players[0].Pos = V.Zero;
        Tick( disabled, 200 );
        Check( disabled.State.HotPad == -1 && disabled.State.Players[0].Score == 0 );
    }

    static void RoundRestart()
    {
        var game = Controlled( new Rules { Target = 1 } );
        var f = game.State;
        f.Players[0].Pos = Pad( f.HotPad );
        Tick( game, 180 );
        Check( f.Winner == 0 && f.Restart > 0 && f.Players[0].Score == 1 );
        game.Leave( Id( 0 ) );
        game.Join( Id( 4 ), "New player" );
        Check( f.WinnerOwner == Id( 0 ) && f.WinnerName == "P0" );
        game.Submit( Id( 4 ), new( 1, 0, 0, 0, Buttons.Fire ) );
        Tick( game, 299 );
        Check( f.Winner == 0 && f.Discs.Count == 0 );
        Tick( game, 3 );
        Check( f.Winner == -1 && f.WinnerOwner == Guid.Empty && string.IsNullOrEmpty( f.WinnerName ) );
        Check( f.Countdown > 0 && f.HotPad == Arena.Rotation[0] && f.Feed == "" );
        Check( f.Players[0].Owner == Id( 4 ) && f.Players.All( p => p.Score == 0 && p.Shield > 0 ) );
    }

    static void BotMatch()
    {
        foreach ( var id in Enum.GetValues<ArenaId>() ) RunBots( id );
    }

    static void FullCircuits()
    {
        // Catch unplayable rotations, including classic rounds with no
        // control-point awards. Every point comes from ordinary bot play.
        foreach ( var start in new[] { ArenaId.Solstice, ArenaId.RcArena } )
        {
            var game = new Match( new Rules { FirstMap = start, Objective = start == ArenaId.Solstice, Cycle = true } );
            var f = game.State;
            var visited = new HashSet<ArenaId>();
            for ( int round = 0; round < 3; round++ )
            {
                var current = f.Map;
                Check( visited.Add( current ) );
                int until = f.Tick + 60 * 60 * 10;
                while ( f.Winner < 0 && f.Tick < until ) game.Advance();
                Check( f.Winner >= 0 && f.Players[f.Winner].Score >= 12, $"{current} stalled" );
                for ( int i = 0; i < 305 && f.Winner >= 0; ++i ) game.Advance();
                Check( f.Map == Courses.Next( current ) && f.Countdown > 0 && f.Players.All( p => p.Score == 0 ) );
            }
            Check( f.Map == start );
        }
    }

    static void RunBots( ArenaId id )
    {
        var game = new Match( new Rules { Target = 3, FirstMap = id } );
        var heard = new HashSet<Cue>();
        game.Sound = ( cue, position ) =>
        {
            Check( float.IsFinite( position.LengthSquared() ) );
            heard.Add( cue );
        };
        var f = game.State;
        bool won = false;
        for ( int i = 0; i < 60 * 60; ++i )
        {
            game.Advance();
            won |= f.Winner >= 0;
            foreach ( var p in f.Players )
            {
                Check( float.IsFinite( p.Pos.LengthSquared() ) && float.IsFinite( p.Velocity.LengthSquared() ) );
                Check( p.Charge is >= 0 and <= MaxCharge && p.Respawn >= 0 && p.Score >= 0 );
            }
            foreach ( var d in f.Discs )
                Check( d.Owner is >= 0 and < Seats && float.IsFinite( d.Pos.LengthSquared() ) && d.Lifetime > 0 );
        }
        Check( won && heard.IsSupersetOf( [Cue.Jump, Cue.Throw, Cue.Impact, Cue.Drop, Cue.Point] ),
            $"{id} bot match, won={won}, events={string.Join( ", ", heard )}" );
    }

    static void SnapshotRoundTrip()
    {
        var game = Controlled( new Rules { Target = 1 } );
        var f = game.State;
        var p = f.Players[2];
        p.Name = "Zoë_北";
        p.Pos = Pad( f.HotPad );
        Tick( game, 179 );
        game.Submit( p.Owner, new( 0, 0, -125, 30, Buttons.Fire ) );
        game.Advance();
        var bytes = FrameWire.Write( f );
        var copy = FrameWire.Read( bytes );
        Check( copy.Tick == 180 && copy.Target == 1 && copy.Winner == 2 && copy.Restart > 0 );
        Check( copy.WinnerOwner == p.Owner && copy.WinnerName == p.Name && copy.Feed == f.Feed );
        Check( copy.HotPad == f.HotPad && copy.Countdown == f.Countdown );
        var runner = copy.Players[2];
        Check( runner.Owner == p.Owner && runner.Name == p.Name && runner.Score == 1 && runner.Life == p.Life );
        Check( runner.Yaw == -125 && runner.Pitch == 30 && runner.Cooldown > 0 && runner.Charge == MaxCharge - 1 );
        var disc = copy.Discs.Single();
        Check( disc.Owner == 2 && disc.Id == f.Discs[0].Id && disc.Pos == f.Discs[0].Pos && disc.Velocity == f.Discs[0].Velocity );
        Check( bytes.SequenceEqual( FrameWire.Write( copy ) ) );
    }

    static void SnapshotIsolation()
    {
        var f = Controlled().State;
        var runner = f.Players[0];
        runner.LastHit = 2;
        runner.Banked = true;
        runner.CreditTime = 2;
        f.Discs.Add( Shot( 12, 600 ) );
        var bytes = FrameWire.Write( f );
        var client = FrameWire.Read( bytes );
        Check( client.Players[0].LastHit == -1 && !client.Players[0].Banked && client.Players[0].CreditTime == 0 );
        client.Players[0].Score = 99;
        client.Discs[0].Owner = 3;
        client.Discs.Clear();
        Check( runner.Score == 0 && f.Discs.Single().Owner == 0 );
        Check( FrameWire.Read( bytes ).Discs.Single().Owner == 0 );
        f.Discs.Clear();
        Check( FrameWire.Read( FrameWire.Write( f ) ).Discs.Count == 0 );
    }

    static void UniformChannels()
    {
        Check( UniformRgb.FromChannels( -1, 0.5f, 2 ) == new UniformRgb( 0, 128, 255 ) );
        Check( UniformRgb.FromChannels( float.NaN, 1, 1 ) == null );
        Check( UniformRgb.FromChannels( 1, float.PositiveInfinity, 1 ) == null );
        Check( UniformRgb.FromChannels( 1, 1, float.NegativeInfinity ) == null );
        foreach ( var color in UniformRgb.Defaults() )
            Check( UniformRgb.FromChannels( color.R / 255f, color.G / 255f, color.B / 255f ) == color );
    }

    static void UniformSnapshots()
    {
        var match = Controlled();
        var f = match.State;
        Check( f.Uniforms.Length == Seats && f.Uniforms.Distinct().Count() == Seats );
        UniformRgb[] custom = [new( 0, 0, 0 ), new( 255, 255, 255 ), new( 23, 89, 145 ), new( 175, 4, 65 )];
        custom.CopyTo( f.Uniforms, 0 );
        var packet = FrameWire.Write( f );
        // The original four two-character names and no discs occupy 468 bytes.
        const int original = 468, withUniforms = original + Seats * 3;
        Check( packet.Length > withUniforms );
        Check( FrameWire.Read( packet[..original] ).Uniforms.SequenceEqual( UniformRgb.Defaults() ) );
        var legacy = FrameWire.Read( packet[..withUniforms] );
        Check( legacy.Uniforms.SequenceEqual( custom ) );
        Check( legacy.Players.All( p => p.Power == Power.None && !p.Vertical && p.Frozen == 0 && !p.Decapitated ) );
        var first = FrameWire.Read( packet );
        Check( first.Uniforms.SequenceEqual( custom ) && FrameWire.Write( first ).SequenceEqual( packet ) );

        // A late join gets the latest colors from a single full snapshot.
        match.Leave( Id( 2 ) );
        match.ChangeMap( ArenaId.Parallax );
        Check( match.Join( Id( 8 ), "Late" ) == 2 && f.Uniforms.SequenceEqual( custom ) );
        f.Uniforms[2] = new( 254, 120, 15 );
        match.Advance();
        var late = FrameWire.Read( FrameWire.Write( f ) );
        Check( late.Uniforms.SequenceEqual( f.Uniforms ) && first.Uniforms.SequenceEqual( custom ) );
        late.Uniforms[0] = new( 255, 0, 0 );
        Check( f.Uniforms[0] == custom[0] );

        foreach ( var pilot in f.Players ) pilot.Name = new string( 'a', 16 );
        for ( int i = 0; i < 12; ++i ) f.Discs.Add( new Disc { Id = i, Owner = i % Seats } );
        packet = FrameWire.Write( f );
        Check( packet.Length <= 1200 && FrameWire.Read( packet ).Uniforms.SequenceEqual( f.Uniforms ) );
    }
}
