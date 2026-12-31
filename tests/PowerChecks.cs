using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    // Collect through the normal host path, controlling only the available pickup.
    static void Collect( Match game, Power power )
    {
        var f = game.State;
        var p = f.Players[0];
        f.Powers[0] = power;
        f.CellWait[0] = 0;
        p.Pos = f.Course.Pads[f.Course.Cells[0]];
        game.Advance();
        Check( f.CellWait[0] == 10 && p.Charge == MaxCharge );
        p.Pos = Pad( 4 );
    }

    static void PowerStations()
    {
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            var game = Controlled( new Rules { FirstMap = id, Objective = false } );
            var f = game.State;
            var map = f.Course;
            Check( map.Cells.Length is > 0 and <= 2 );
            Check( f.Players.All( p => p.Charge == 3 && p.Power == Power.None && !p.Vertical ) );
            for ( int i = 0; i < map.Cells.Length; i++ )
            {
                var power = f.Powers[i];
                Check( power != Power.None );
                var p = f.Players[0];
                p.Pos = map.Classic == null ? map.Pads[map.Cells[i]] : map.Classic.Pickups[i];
                game.Advance();
                Check( f.CellWait[i] == 10, $"{id} pickup {i} unavailable" );
                Check( power == Power.Vertical ? p.AimTime == 12 :
                    p.Power == power && p.PowerShots == (power == Power.Fast ? 9 : 3) );
            }
        }

        var cycle = Controlled( new Rules { Objective = false } );
        var state = cycle.State;
        var seen = new HashSet<Power>();
        for ( int i = 0; i < 5; ++i )
        {
            Check( state.CellWait[0] == 0 && seen.Add( state.Powers[0] ) );
            state.Players[0].Pos = Pad( state.Course.Cells[0] );
            cycle.Advance();
            state.Players[0].Pos = Pad( 4 );
            Tick( cycle, 602 );
        }
        Check( seen.SetEquals( [Power.Triple, Power.Fast, Power.Hard, Power.Freeze, Power.Vertical] ) );
    }

    static void DecapInput()
    {
        var game = Controlled();
        var p = game.State.Players[0];
        var button = new Command( 0, 0, 0, -30, Buttons.Decap );
        game.Submit( p.Owner, button with { Held = Buttons.Decap | Buttons.Guard } );
        game.Advance();
        Check( p.Guard > 0 && p.Charge == 3 && game.State.Discs.Count == 0 );
        Tick( game, 15 );

        // A rejected edge must not queue a throw for when the third charge arrives.
        p.Charge = 2;
        p.Recharge = Step * 2;
        game.Submit( p.Owner, button );
        Tick( game, 3 );
        Check( p.Charge == 3 && game.State.Discs.Count == 0 );
        game.Submit( p.Owner, button );
        game.Submit( p.Owner, button with { Held = Buttons.None, Yaw = 90 } );
        game.Advance();
        var disc = game.State.Discs.Single();
        Check( disc.Lethal && disc.Power == Power.None && p.Charge == 0 && p.Cooldown > 0 );
        Check( V.Distance( Unit( disc.Velocity ), V.UnitY ) < 0.001f );
        Tick( game, 60 );
        Check( p.Charge == 1 );
        Tick( game, 120 );
        Check( p.Charge == 3 );
    }

    static void DecapScoring()
    {
        foreach ( bool bank in new[] { false, true } )
        {
            var game = Controlled( new Rules { Objective = false } );
            var f = game.State;
            var victim = f.Players[1];
            victim.Pos = V.Zero;
            victim.Shield = 0;
            victim.Power = Power.Triple;
            victim.PowerShots = 2;
            victim.AimTime = 6;
            var d = bank ? Shot( -Boundary + 1, -1160 ) : Shot( -40, 1160 );
            d.Lethal = true;
            f.Discs.Add( d );
            for ( int i = 0; i < (bank ? 36 : 1) && victim.Respawn == 0; i++ ) game.Advance();
            Check( victim.Decapitated && !victim.Shattered && victim.Respawn == 2 );
            Check( victim.DeathDirection.X > 0 && f.Discs.Count == 0 && f.Feed.Contains( victim.Name ) );
            Check( victim.Power == Power.None && victim.PowerShots == 0 && !victim.Vertical );
            Check( f.Players[0].Score == (bank ? 2 : 1) );
            Tick( game, 122 );
            var fresh = f.Players[1];
            Check( fresh.Life == victim.Life + 1 && !fresh.Decapitated && !fresh.Shattered && fresh.Shield > 0 );
            Check( f.Players[0].Score == (bank ? 2 : 1) );
        }
    }

    static void DecapAtBeacon()
    {
        // A triple volley must not score three times against one target, or let
        // a player who died on the beacon win on the same tick.
        var game = Controlled( new Rules { Target = 1 } );
        var f = game.State;
        var victim = f.Players[1];
        victim.Pos = Pad( f.HotPad );
        Tick( game, 179 );
        Check( victim.Capture > 2.9f && victim.Shield == 0 );
        var owner = f.Players[0];
        owner.Pos = -V.UnitX * 40;
        Powers.Collect( owner, Power.Triple );
        game.Submit( owner.Owner, new( 0, 0, 0, 0, Buttons.Decap ) );
        game.Advance();
        Check( victim.Decapitated && victim.Capture == 0 && victim.Score == 0 );
        Check( owner.Score == 1 && f.Winner == 0 && f.WinnerOwner == owner.Owner );
    }

    static void LethalParry()
    {
        foreach ( bool vertical in new[] { false, true } )
        {
            var game = Controlled( new Rules { Objective = false } );
            var f = game.State;
            var guard = f.Players[1];
            guard.Pos = V.Zero;
            guard.AimTime = vertical ? 1 : 0;
            game.Submit( guard.Owner, new( 0, 0, 180, -30, Buttons.Guard ) );
            var owner = f.Players[0];
            owner.Pos = -V.UnitX * 95;
            owner.Shield = 0;
            var d = Shot( -40, 1740 );
            d.Lethal = true;
            d.Power = Power.Fast;
            d.PushMultiplier = 1.25f;
            f.Discs.Add( d );
            game.Advance();
            Check( guard.Guard == 0 && guard.Respawn == 0 && d.Owner == 1 );
            Check( d.Lethal && d.Power == Power.Fast && d.PushMultiplier == 1.25f );
            Check( V.Distance( d.Velocity, Direction( 180, vertical ? -30 : 0 ) * 1740 ) < 0.01f );
            if ( vertical ) continue;
            Tick( game, 3 );
            Check( owner.Decapitated && guard.Score == 1 && owner.Score == 0 );
        }
    }

    static void PoweredThrows()
    {
        foreach ( var power in new[] { Power.Triple, Power.Fast, Power.Hard, Power.Freeze } )
        {
            var rules = new Rules { Objective = false };
            var game = Controlled( rules );
            var f = game.State;
            var p = f.Players[0];
            Collect( game, power );
            int shots = power == Power.Fast ? 9 : 3;
            Check( p.Power == power && p.PowerShots == shots );
            for ( int i = 1; i <= shots; ++i )
            {
                game.Submit( p.Owner, new( 0, 0, 0, -30, Buttons.Fire ) );
                game.Advance();
                Check( f.Discs.Count == (power == Power.Triple ? 3 : 1) );
                Check( f.Discs.All( d => d.Power == power && d.Lethal == (power == Power.Hard) && d.Velocity.Z == 0 ) );
                Check( p.PowerShots == shots - i && p.Power == (i == shots ? Power.None : power) );
                if ( power == Power.Triple )
                {
                    Check( f.Discs.Select( d => d.Id ).Distinct().Count() == 3 );
                    foreach ( int yaw in new[] { -7, 0, 7 } )
                        Check( f.Discs.Any( d => V.Distance( Unit( d.Velocity ), Direction( yaw ) ) < 0.001f ) );
                }
                if ( power == Power.Fast )
                {
                    Check( MathF.Abs( f.Discs.Single().Velocity.Length() - rules.DiscSpeed * 1.5f ) < 0.01f );
                    Check( p.Cooldown == 0.2f );
                    if ( i == 3 ) Check( p.Charge == 2 );
                }
                f.Discs.Clear();
                game.Submit( p.Owner, default );
                Tick( game, power == Power.Fast ? 13 : 20 );
            }
            Tick( game, 60 );
            game.Submit( p.Owner, new( 0, 0, 0, 0, Buttons.Fire ) );
            game.Advance();
            Check( f.Discs.Single() is { Power: Power.None, Lethal: false } );
        }
    }

    static void PoweredDecapCosts()
    {
        foreach ( var power in new[] { Power.Triple, Power.Fast, Power.Hard, Power.Freeze } )
        {
            var game = Controlled();
            var p = game.State.Players[0];
            Collect( game, power );
            game.Submit( p.Owner, new( 0, 0, 0, 0, Buttons.Decap ) );
            game.Advance();
            Check( game.State.Discs.Count == (power == Power.Triple ? 3 : 1) );
            Check( game.State.Discs.All( d => d.Power == power && d.Lethal ) );
            Check( p.Charge == (power == Power.Fast ? 2 : 0) );
            Check( p.PowerShots == (power == Power.Fast ? 6 : 2) );
        }
    }

    static void VerticalExpiry()
    {
        var game = Controlled( new Rules { Objective = false } );
        var p = game.State.Players[0];
        Collect( game, Power.Triple );
        Collect( game, Power.Vertical );
        Check( p.AimTime == 12 && p.Vertical && p.Power == Power.Triple && p.PowerShots == 3 );
        Collect( game, Power.Hard );
        Check( p.Vertical && p.Power == Power.Hard );
        var up = new Command( 0, 0, 20, -30, Buttons.Fire );
        game.Submit( p.Owner, up );
        game.Advance();
        var d = game.State.Discs.Single();
        Check( d.Lethal && V.Distance( Unit( d.Velocity ), Direction( 20, -30 ) ) < 0.001f );
        Tick( game, 716 );
        Check( p.Vertical );
        Tick( game, 4 );
        Check( !p.Vertical && p.AimTime == 0 && p.Pitch == -30 );
        game.Submit( p.Owner, up );
        game.Advance();
        Check( game.State.Discs.Single().Velocity.Z == 0 );
    }

    static void FreezeAndShatter()
    {
        var game = Controlled( new Rules { Objective = false } );
        var f = game.State;
        var victim = f.Players[1];
        victim.Pos = V.Zero;
        victim.Shield = 0;
        var ice = Shot( -40, 1160 );
        ice.Power = Power.Freeze;
        f.Discs.Add( ice );
        game.Advance();
        Check( victim.Frozen == 7 && victim.Velocity == V.Zero && victim.Respawn == 0 );
        game.Submit( victim.Owner, new( 1, 0, 0, 0, Buttons.Dash ) );
        Tick( game, 10 );
        Check( victim.Velocity.X is > 0 and < 325 && victim.DashWait == 0 );
        var d = Shot( victim.Pos.X - 35, 1160 );
        d.Lethal = true;
        f.Discs.Add( d );
        game.Advance();
        Check( victim.Shattered && victim.Frozen == 0 && victim.Respawn == 2 && f.Players[0].Score == 1 );

        // A surviving runner can dash again as soon as the seven-second slow wears off.
        var survivor = f.Players[2];
        survivor.Frozen = Powers.FreezeDuration;
        Tick( game, 418 );
        Check( survivor.Frozen > 0 );
        Tick( game, 4 );
        game.Submit( survivor.Owner, new( 1, 0, 0, 0, Buttons.Dash ) );
        game.Advance();
        Check( survivor.Frozen == 0 && survivor.DashWait > 0 && survivor.Velocity.X > 700 );

        var rules = new Rules();
        Runner[] players = [new(), new() { Pos = new V( 160, 32, 0 ) }];
        var guided = Shot( 0, rules.DiscSpeed );
        guided.Power = Power.Freeze;
        Check( Flight.Advance( guided, players, rules, null ) && guided.Velocity.Y > 0 && guided.Velocity.Z == 0 );
        Check( MathF.Abs( guided.Velocity.Length() - rules.DiscSpeed ) < 0.01f );
        guided.Banks = 1;
        var straight = guided.Velocity;
        Check( Flight.Advance( guided, players, rules, null ) && guided.Velocity == straight );
    }

    static void PowerSnapshots()
    {
        var f = Controlled().State;
        f.Powers[0] = Power.Vertical;
        f.Powers[1] = Power.Fast;
        var p = f.Players[0];
        p.Power = Power.Hard;
        p.PowerShots = 2;
        p.AimTime = 7.5f;
        p.Frozen = 4.25f;
        f.Players[1].Decapitated = true;
        f.Players[1].Respawn = 1.25f;
        f.Players[1].DeathDirection = V.UnitY;
        f.Players[2].Shattered = true;
        f.Players[2].Respawn = 1.5f;
        f.Discs.Add( new Disc { Id = 1, Power = Power.Freeze, Lethal = true } );
        f.Discs.Add( new Disc { Id = 2, Power = Power.Triple } );
        var bytes = FrameWire.Write( f );
        var copy = FrameWire.Read( bytes );
        var pilot = copy.Players[0];
        Check( pilot.Power == Power.Hard && pilot.PowerShots == 2 && pilot.AimTime == 7.5f && pilot.Frozen == 4.25f );
        Check( copy.Players[1].Decapitated && !copy.Players[1].Shattered && copy.Players[1].DeathDirection == V.UnitY );
        Check( copy.Players[2].Shattered && copy.Powers.SequenceEqual( f.Powers ) );
        Check( copy.Discs[0].Lethal && copy.Discs[0].Power == Power.Freeze );
        Check( !copy.Discs[1].Lethal && copy.Discs[1].Power == Power.Triple );
        Check( bytes.SequenceEqual( FrameWire.Write( copy ) ) );

        // The old format used 36 bytes per disc before its optional colors.
        const int legacy = 468 + 2 * 36;
        foreach ( int length in new[] { legacy, legacy + Seats * 3 } )
        {
            var old = FrameWire.Read( bytes[..length] );
            Check( old.Discs.Count == 2 && old.Discs.All( d => !d.Lethal && d.Power == Power.None ) );
            Check( old.Players.All( r => r.Power == Power.None && !r.Vertical && r.Frozen == 0 ) );
        }
    }
}
