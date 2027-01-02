using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    static void ArenaSpawns()
    {
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            var map = Courses.Get( id );
            Check( map.Spawns.Length == Seats && map.Spawns.Distinct().Count() == Seats );
            for ( int seat = 0; seat < Seats; seat++ )
            {
                var game = Controlled( new Rules { FirstMap = id } );
                var f = game.State;
                Check( map.Id == id && f.Map == id && f.HotPad == map.Beacons[0] );
                var p = f.Players[seat];
                Check( map.Ground( p ) == map.Spawns[seat] );
                Check( p.Pos == map.Pads[map.Spawns[seat]] && p.Shield > 0 );
                CheckSpawnRoute( game, seat );
                p.Pos = -V.UnitZ * 250;
                Tick( game, 123 );
                Check( map.Ground( f.Players[seat] ) == map.Spawns[seat] && f.Players[seat].Owner == Id( seat ) );
                CheckSpawnRoute( game, seat );
            }
        }
    }

    static void CheckSpawnRoute( Match game, int seat )
    {
        var map = game.State.Course;
        var p = game.State.Players[seat];
        int from = map.Spawns[seat];
        var inward = Unit( -Flat( p.Pos ) );
        var facing = Direction( p.Yaw );
        if ( map.Id == ArenaId.Switchyard )
        {
            Check( V.Dot( facing, inward ) > 0.999f );
            return;
        }

        // Hold forward without turning, jumping or steering in flight.
        var forward = new Command( 1, 0, p.Yaw, 0, Buttons.None );
        int landing = from;
        int limit = map.Classic == null ? 100 : 200;
        for ( int tick = 0; tick < limit && p.Respawn == 0; ++tick )
        {
            game.Submit( p.Owner, forward );
            game.Advance();
            landing = map.Ground( p );
            if ( landing >= 0 && landing != from ) break;
        }
        Check( map.Exits[from].Any( lane => lane.To == landing && V.Dot( lane.Axis, facing ) > 0.999f ),
            $"{map.Id} spawn {from} facing {p.Yaw} landed on {landing} at {p.Pos}" );
        Check( map.Exits[from].All( lane => V.Dot( lane.Axis, inward ) <= V.Dot( facing, inward ) + 0.001f ) );
    }

    static void ArenaLaunches()
    {
        var missed = new List<string>();
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            var map = Courses.Get( id );
            for ( int from = 0; from < map.Pads.Length; ++from )
            {
                var exits = map.Exits[from];
                Check( exits.Select( lane => lane.To ).Distinct().Count() == exits.Length );
                // Every path handed to a bot must consist of playable links and terminate.
                for ( int goal = 0; goal < map.Pads.Length; ++goal )
                {
                    // Arena has two four-pad loops. Anywhere outside two hops
                    // is unreachable, including the isolated pickup tiles.
                    if ( id == ArenaId.RcArena && from != goal &&
                         !exits.Any( lane => lane.To == goal || map.Exits[lane.To].Any( second => second.To == goal ) ) )
                    {
                        Check( map.Next( from, goal ) == from );
                        continue;
                    }
                    int at = from;
                    for ( int hop = 0; hop < map.Pads.Length && at != goal; ++hop )
                    {
                        int next = map.Next( at, goal );
                        Check( map.Exits[at].Any( lane => lane.To == next ) );
                        at = next;
                    }
                    Check( at == goal );
                }
                foreach ( var lane in exits )
                {
                    Check( map.Next( from, lane.To ) == lane.To );
                    // ClassicLaunches covers the directed brushes and airborne relays.
                    if ( map.Classic != null ) continue;
                    Check( map.Exits[lane.To].Any( back => back.To == from ) );
                    foreach ( float shift in new[] { 0, -0.95f, 0.95f } )
                    {
                        try { Traverse( map, from, lane, shift ); }
                        catch ( InvalidOperationException e ) { missed.Add( e.Message ); }
                    }
                }
            }
        }
        Check( missed.Count == 0, string.Join( Environment.NewLine, missed ) );
    }

    static void Traverse( Course map, int from, Lane lane, float shift )
    {
        var game = Controlled( new Rules { FirstMap = map.Id } );
        var p = game.State.Players[0];
        var aim = new Command( 1, 0, Heading( lane.Axis ), 0, Buttons.None );
        p.Pos = map.Pads[from] + V.Cross( V.UnitZ, lane.Axis ) * (shift * lane.Width);
        for ( int i = 0; i < 40 && p.LaunchTime == 0; ++i )
        {
            game.Submit( p.Owner, aim );
            game.Advance();
        }
        Check( p.LaunchTime > 0, $"{map.Id} {from} to {lane.To} failed to launch (shift {shift})" );
        Tick( game, lane.Ticks );
        Check( map.Ground( p ) == lane.To && V.Distance( p.Pos, map.Pads[lane.To] ) < 24,
            $"{map.Id} {from} to {lane.To} (shift {shift}) landed on {map.Ground( p )} at {p.Pos}" );
    }

    static void RaisedPlatforms()
    {
        foreach ( var id in new[] { ArenaId.Crucible, ArenaId.Parallax } )
        {
            var game = Controlled( new Rules { FirstMap = id } );
            var map = game.State.Course;
            var p = game.State.Players[0];
            var top = map.Pads.MaxBy( v => v.Z );
            // Probe a clear rim face, away from the wedges tested in LauncherChecks.
            var side = map.Normals.First( n => !map.Tabs[Array.IndexOf( map.Pads, top )]
                .Any( tab => tab.Supports( n * map.Radius ) ) );
            // A descending player lands from above but cannot snap up from below.
            p.Pos = top + V.UnitZ * 2;
            p.Velocity = -V.UnitZ * 300;
            game.Advance();
            Check( p.Pos == top && p.Velocity == V.Zero );
            p.Pos = top - V.UnitZ;
            game.Advance();
            Check( map.Ground( p ) == -1 && p.Pos.Z < top.Z );

            // Projectiles rebound from the near face, the top and the underside.
            foreach ( var (contact, outward) in new[] {
                (top + side * map.Radius - V.UnitZ * (Course.DeckDepth / 2), side),
                (top, V.UnitZ),
                (top - V.UnitZ * Course.DeckDepth, -V.UnitZ)
            } )
            {
                var d = new Disc { Pos = contact + outward * 10, Velocity = -outward * 1200 };
                Check( Flight.Advance( d, [], new Rules(), null, map ) );
                Check( d.Banks == 1 && V.Dot( outward, d.Velocity ) > 1199 );
                Check( V.Distance( d.Pos, contact + outward * 10 ) < 0.01f );
            }
        }
    }

    static void ArenaRims()
    {
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            var map = Courses.Get( id );
            if ( map.Classic != null ) continue;
            foreach ( var normal in map.Walls )
            {
                // Use a high shot so that only the rim can intercept it.
                var start = normal * (map.Rim - 5) + V.UnitZ * 290;
                var d = new Disc { Pos = start, Velocity = normal * 900 };
                Check( Flight.Advance( d, [], new Rules(), null, map ) );
                Check( d.Banks == 1 && V.Distance( d.Pos, start - normal * 5 ) < 0.01f );
                Check( V.Distance( d.Velocity, -normal * 900 ) < 0.01f );
            }
        }
    }

    static void FurnaceCover()
    {
        var rules = new Rules { FirstMap = ArenaId.Crucible };
        var map = Courses.Get( rules.FirstMap );
        Check( map.Drums.Length == 2 );
        foreach ( var stack in map.Drums )
        {
            var start = stack.Center - V.UnitX * 71;
            Runner[] players = [new(), new() { Pos = stack.Center + V.UnitX * 98 }];
            var d = new Disc { Pos = start + V.UnitZ * Eye, Velocity = V.UnitX * 1200 };
            Check( Flight.Advance( d, players, rules, null ) && d.Banks == 1 && d.Velocity.X < 0 );
            for ( int i = 0; i < 7; ++i ) Check( Flight.Advance( d, players, rules, null ) && d.Banks == 1 );
            Check( players[1].LastHit == -1 );

            // A higher shot clears the same structure.
            d = new Disc { Pos = start + V.UnitZ * (stack.Top + 12), Velocity = V.UnitX * 1200 };
            for ( int i = 0; i < 8; ++i ) Check( Flight.Advance( d, [], rules, null ) );
            Check( d.Banks == 0 && d.Pos.X > stack.Center.X + stack.Radius );
        }
    }

    static void FurnacePilots()
    {
        var game = Controlled( new Rules { FirstMap = ArenaId.Crucible } );
        var p = game.State.Players[0];
        foreach ( var stack in game.State.Course.Drums )
        {
            // A dash-speed pilot should stop outside the stack, even with no pad beneath them.
            float limit = stack.Radius + 16;
            var start = stack.Center - V.UnitX * (limit + 4);
            p.Pos = start + V.UnitZ * 110;
            p.Velocity = V.UnitX * 760;
            game.Advance();
            Check( p.Pos.X <= stack.Center.X - limit + 0.01f && p.Velocity.X <= 0.01f );

            // A glancing hit should retain the tangential speed and gravity.
            p.Pos = start + V.UnitZ * 110;
            p.Velocity = new V( 540, 300, -100 );
            game.Advance();
            var offset = Flat( p.Pos - stack.Center );
            Check( MathF.Abs( offset.Length() - limit ) < 0.01f );
            Check( V.Dot( p.Velocity, Unit( offset ) ) >= -0.01f && p.Velocity.Y > 250 && p.Velocity.Z < -100 );

            // The same approach above the rim can pass over the stack.
            p.Pos = start + V.UnitZ * (stack.Top + 5);
            p.Velocity = V.UnitX * 760;
            game.Advance();
            Check( p.Pos.X > stack.Center.X - limit && p.Velocity.X > 700 );
        }
    }

    static void ModifierMap()
    {
        var mod = new ExampleMod();
        var game = Controlled( new Rules { Modifiers = [mod] } );
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            // The modifier needs the current arena, even after a change from the configured first map.
            game.ChangeMap( id );
            var f = game.State;
            f.Countdown = 0;
            f.Players[1].Pos = f.Course.Pads[f.HotPad];
            game.Submit( Id( 1 ), new( 0, 0, 0, 0, Buttons.Fire ) );
            game.Advance();
            Check( mod.Last.Map == id && mod.Last.Seat == 1 && mod.Last.Pad == f.HotPad && mod.Last.OnBeacon );
        }
    }

    static void SolsticeGates()
    {
        var game = Controlled( new Rules { FirstMap = ArenaId.Solstice } );
        var map = game.State.Course;
        Check( map.Gates.Length == 2 );
        int east = map.Gates[0], west = map.Gates[1];
        var p = game.State.Players[0];
        p.Pos = map.Pads[east];
        // A legacy Use packet and simply standing on the marker do nothing.
        game.Submit( p.Owner, new( 0, 0, 0, 0, (Buttons)16 ) );
        Tick( game, 12 );
        Check( p.Pos == map.Pads[east] && p.GateWait == 0 );

        void Walk( Command command )
        {
            for ( int step = 0; step < 40 && p.GateWait == 0; step++ )
            {
                game.Submit( p.Owner, command );
                game.Advance();
            }
            Check( p.GateWait > 2 && p.Yaw == command.Yaw && p.Pitch == command.Pitch );
        }
        p.Pos += V.UnitY * 18;
        Walk( new( 1, 0, 0, -12, Buttons.None ) );
        Check( map.Ground( p ) == west && p.Velocity.X > 300 && p.Pos.Y == 18 );
        Check( V.Dot( p.Pos - map.GateCenter( west ), V.UnitX ) >= 32 );
        // Turning back during cooldown cannot retrigger the same portal.
        for ( int i = 0; i < 21; i++ )
        {
            game.Submit( p.Owner, new( 1, 0, 180, 0, Buttons.None ) );
            game.Advance();
        }
        Check( p.Pos.X < map.GateCenter( west ).X && p.GateWait > 0, $"west {p.Pos} wait {p.GateWait}" );
        p.Pos = map.Pads[west];
        p.Velocity = V.Zero;
        game.Submit( p.Owner, default );
        Tick( game, 133 );
        Check( p.Pos == map.Pads[west] && p.GateWait == 0 );
        // VR walk direction follows the head while the throwing hand aims sideways.
        Walk( VrControls.Move( 0, 1, 180, 90, -10, Buttons.None, V.Zero ) );
        Check( map.Ground( p ) == east && p.Velocity.X < -300 );
    }

    static void GateOpening()
    {
        var rules = new Rules { FirstMap = ArenaId.Solstice };
        var game = Controlled( rules );
        var map = game.State.Course;
        foreach ( int entry in map.Gates )
        {
            var normal = map.GateOut( entry );
            var foot = map.GateCenter( entry ) - V.UnitZ * 65;
            bool Cross( V offset ) => map.CrossGate( foot + offset - normal * 9, foot + offset + normal * 3, out _ );
            Check( Cross( V.Zero ) && Cross( V.UnitY * 36 ) && Cross( V.UnitZ * 47 ) );
            Check( !Cross( V.UnitY * 44 ) && !Cross( V.UnitZ * 76 ) && !Cross( -V.UnitZ * 5 ) );
            Check( !map.CrossGate( foot + normal, foot - normal, out _ ) );
            Check( !map.CrossGate( foot, foot, out _ ) );
            var p = game.State.Players[0];
            p.GateWait = p.DashWait = 0;
            p.Pos = foot - normal * 8;
            p.Velocity = V.Zero;
            game.Submit( p.Owner, new( 1, 0, Heading( normal ), 0, Buttons.Dash ) );
            game.Advance();
            Check( p.GateWait > 2 && p.Pos.Z > 0 && V.Dot( p.Velocity, normal ) > 700 );
            Check( map.NearestPad( p.Pos ) == map.GateExit( entry ) );
        }

        var bot = game.State.Players[1];
        bot.Pos = map.Pads[map.Gates[0]];
        game.State.HotPad = map.Gates[1];
        for ( int tick = 0; tick < 45 && bot.GateWait == 0; tick++ )
        {
            game.Submit( bot.Owner, Pilot.Think( game.State, 1, rules ) );
            game.Advance();
        }
        Check( bot.GateWait > 2 && map.Ground( bot ) == map.Gates[1] );
    }

    static void ParallaxCells()
    {
        var game = Controlled( new Rules { FirstMap = ArenaId.Parallax } );
        var f = game.State;
        var map = f.Course;
        Check( map.Cells.Length == 2 );
        var p = f.Players[0];
        var center = map.Pads[map.Cells[0]];
        p.Pos = center + V.UnitX * 60;
        p.DashWait = p.GuardWait = p.Recharge = 1;
        p.Charge = 0;
        game.Advance();
        Check( p.Charge == 0 && f.CellWait[0] == 0 );
        p.Pos = center;
        game.Advance();
        Check( p.Charge == MaxCharge && p.DashWait == 0 && p.GuardWait == 0 && p.Recharge == 0 );
        Check( f.CellWait[0] == 10 && f.CellWait[1] == 0 );

        // A second player cannot collect the same cell, but the other station stays live.
        var rival = f.Players[1];
        rival.Pos = center;
        rival.DashWait = 1;
        game.Advance();
        Check( rival.DashWait > 0 );
        rival.Pos = map.Pads[map.Cells[1]];
        game.Advance();
        Check( rival.DashWait == 0 && f.CellWait[1] == 10 );
        p.Pos = f.Course.Pads[f.Course.Spawns[0]];
        Tick( game, 596 );
        Check( f.CellWait[0] > 0 );
        Tick( game, 4 );
        Check( f.CellWait[0] == 0 );
        // A fresh pickup is useful even if the collector has full charge and ready abilities.
        p.Pos = center;
        game.Advance();
        Check( f.CellWait[0] == 10 && p.GuardWait == 0 );
    }

    static void ArenaSnapshots()
    {
        var game = Controlled( new Rules { Cycle = true } );
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            game.ChangeMap( id );
            var f = game.State;
            if ( f.Course.Gates.Length > 0 ) f.Players[2].GateWait = 1.75f;
            for ( int i = 0; i < f.Course.Cells.Length; ++i ) f.CellWait[i] = i + 2.5f;
            var copy = FrameWire.Read( FrameWire.Write( f ) );
            Check( copy.Map == id && copy.Course.Id == id && copy.Cycle && copy.HotPad == f.Course.Beacons[0] );
            Check( copy.Players[2].GateWait == f.Players[2].GateWait );
            Check( copy.CellWait.SequenceEqual( f.CellWait ) && copy.CellWait != f.CellWait );
            Check( copy.Powers.SequenceEqual( f.Powers ) && copy.Powers != f.Powers );
            for ( int i = 0; i < Seats; ++i )
                Check( copy.Players[i].Pos == f.Course.Pads[f.Course.Spawns[i]] );
        }
    }

    static void ArenaRotation()
    {
        var game = Controlled( new Rules { Cycle = true, FirstMap = ArenaId.Solstice, Target = 1 } );
        var f = game.State;
        foreach ( var next in new[] { ArenaId.Crucible, ArenaId.Parallax, ArenaId.Solstice } )
        {
            var before = f.Map;
            var p = f.Players[0];
            p.Pos = f.Course.Pads[f.HotPad];
            Tick( game, 180 );
            Check( f.Winner == 0 && f.Map == before );
            f.Discs.Add( Shot( 5, 500 ) );
            f.CellWait[0] = 2;
            Tick( game, 299 );
            Check( f.Map == before && f.Winner == 0 );
            Tick( game, 3 );
            Check( f.Map == next && f.Countdown > 0 && f.Winner == -1 && f.HotPad == f.Course.Beacons[0] );
            Check( f.Discs.Count == 0 && f.CellWait.All( t => t == 0 ) );
            for ( int seat = 0; seat < Seats; ++seat )
            {
                var runner = f.Players[seat];
                Check( runner.Owner == Id( seat ) && runner.Score == 0 && f.Course.Ground( runner ) == f.Course.Spawns[seat] );
            }
            // Skip the remaining countdown before playing the next round.
            f.Countdown = 0;
        }
    }
}
