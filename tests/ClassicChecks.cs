using ReRicochet;
using static ReRicochet.Arena;
using V = System.Numerics.Vector3;

static partial class SimulationChecks
{
    static void ClassicLaunches()
    {
        var misses = new List<string>();
        foreach ( var (id, routes) in new[] {
            (ArenaId.RcArena, 16), (ArenaId.RcDeathmatch, 20), (ArenaId.RcDeathmatch2, 44) } )
        {
            var map = Courses.Get( id );
            var jumps = map.Classic.Jumps;
            var covered = new HashSet<int>();
            var collected = new int[map.Classic.Pickups.Length];
            for ( int from = 0; from < map.Pads.Length; ++from )
            {
                foreach ( var lane in map.Exits[from] )
                {
                    if ( lane.Brush < 0 ) continue;
                    var jump = jumps[lane.Brush];
                    Check( jump.From == from && covered.Add( lane.Brush ) );
                    // A corner launcher can send the pilot into a second, airborne brush.
                    Check( lane.To == (jump.Next >= 0 ? jumps[jump.Next].To : jump.To) );
                    var match = Controlled( new Rules { FirstMap = id, Objective = false } );
                    var pilot = match.State.Players[0];
                    pilot.Pos = map.Pads[from];
                    var aim = new Command( 1, 0, Heading( lane.Axis ), 0, Buttons.None );
                    for ( int i = 0; i < 55 && pilot.LaunchTime == 0; ++i )
                    {
                        match.Submit( pilot.Owner, aim );
                        match.Advance();
                    }
                    string route = $"{id} brush {lane.Brush} from {from} to {lane.To}";
                    if ( pilot.LaunchTime <= 0 )
                    {
                        misses.Add( $"{route} failed to launch at {pilot.Pos}" );
                        continue;
                    }

                    match.Submit( pilot.Owner, aim with { Forward = 0 } );
                    pilot.Charge = 0;
                    pilot.Recharge = 0.9f;
                    int landing = -1;
                    for ( int i = 0; i < 145 && landing < 0 && pilot.Respawn == 0; ++i )
                    {
                        match.Advance();
                        landing = map.Ground( pilot );
                        for ( int cell = 0; cell < collected.Length; ++cell )
                        {
                            if ( match.State.CellWait[cell] != 10 ) continue;
                            Check( landing < 0 && pilot.Charge == MaxCharge, $"{route} failed to recharge in flight" );
                            ++collected[cell];
                        }
                    }
                    if ( landing != lane.To || pilot.Pos.Z != map.Pads[lane.To].Z )
                        misses.Add( $"{route} landed on {landing} at {pilot.Pos}" );
                }
            }
            Check( covered.Count == routes && jumps.Count( j => j.From >= 0 ) == routes );
            // Each crossing has four approaches. The higher DM2 cell sits off
            // center, where the two ascending paths pass just above it.
            if ( id != ArenaId.RcArena )
                Check( collected[0] >= 4, $"{id} collected the first cell on {collected[0]} paths" );
            if ( id == ArenaId.RcDeathmatch2 )
                Check( collected[1] >= 2, $"DM2 collected the upper cell on {collected[1]} paths" );
        }
        Check( misses.Count == 0, string.Join( Environment.NewLine, misses ) );
    }

    // Cross a long rail face or the arena-facing edge of a trigger halfway through one tick.
    static Disc BrushShot( ClassicBrush brush, bool trigger = false )
    {
        var p = brush.Poly;
        var edges = p.Select( (point, i) => (A: Flat( point ), B: Flat( p[(i + 1) % p.Length] )) );
        var (a, b) = trigger ? edges.MinBy( e => (e.A + e.B).LengthSquared() )
                             : edges.MaxBy( e => (e.B - e.A).LengthSquared() );
        var outward = Unit( V.Cross( b - a, V.UnitZ ) );
        var contact = (a + b) * 0.5f + V.UnitZ * ((brush.Bottom + brush.Top) * 0.5f);
        return new Disc { Pos = contact + outward * 10, Velocity = -outward * 1200 };
    }

    static void ClassicPhysics()
    {
        var match = Controlled( new Rules { FirstMap = ArenaId.RcArena, Cycle = true } );
        foreach ( var (id, next, rails) in new[] {
            (ArenaId.RcArena, ArenaId.RcDeathmatch, 24), (ArenaId.RcDeathmatch, ArenaId.RcDeathmatch2, 8),
            (ArenaId.RcDeathmatch2, ArenaId.RcArena, 10) } )
        {
            var map = match.State.Course;
            Check( map.Id == id && map.Classic.Rails.Length == rails );
            // Several pads share XY coordinates on different levels. Check both
            // descending feet and a tracked hand moving through the deck.
            for ( int i = 0; i < map.Pads.Length; ++i )
            {
                var pad = map.Pads[i];
                var velocity = -V.UnitZ * 180;
                var point = map.MovePilot( pad + V.UnitZ * 2, ref velocity, Step, out bool landed );
                Check( landed && map.Ground( new Runner { Pos = point } ) == i, $"{id} missed deck {i}" );
                var hand = Flight.ReleasePoint( pad + V.UnitZ * 12, -V.UnitZ * 32, map );
                Check( V.Distance( hand, pad + V.UnitZ ) < 0.01f, $"{id} hand crossed deck {i}" );
            }

            // Exclude the thin decorative strips framing the portal openings.
            foreach ( var rail in map.Classic.Rails.Where( r => r.Top - r.Bottom == 16 ) )
            {
                var game = Controlled( new Rules { FirstMap = id } );
                var disc = BrushShot( rail );
                var incoming = disc.Velocity;
                var point = disc.Pos + incoming * (Step / 2);
                int banks = 0;
                game.Sound = ( cue, _ ) => Check( cue != Cue.Bank, "Duplicate bank cue" );
                game.Banked = ( shot, normal ) =>
                {
                    ++banks;
                    Check( shot == disc && shot.Banks == 1 && V.Distance( shot.Pos, point ) < 0.01f );
                    Check( V.Distance( normal, -Unit( incoming ) ) < 0.001f );
                };
                game.State.Discs.Add( disc );
                game.Advance();
                Check( banks == 1 && game.State.Discs.Contains( disc ) && V.Distance( disc.Velocity, -incoming ) < 0.1f,
                    $"{id} failed to bank at {rail.Center}" );
            }
            Check( map.Classic.Returns.Length == 4 && map.Classic.FallZ == -232 );
            foreach ( var edge in map.Classic.Returns )
                Check( !Flight.Advance( BrushShot( edge, true ), [], new Rules(), null, map ) );
            Check( map.Classic.Teleports.Length == (id == ArenaId.RcArena ? 4 : 0) );
            foreach ( var portal in map.Classic.Teleports )
            {
                var disc = BrushShot( portal, true );
                Check( Flight.Advance( disc, [], new Rules(), null, map ) );
                Check( V.Distance( disc.Pos, portal.Target ) < 32 &&
                    V.Dot( Unit( disc.Velocity ), Direction( portal.Yaw ) ) > 0.999f );

                // A pilot entering at low speed must still be able to reach the exit deck.
                var game = Controlled( new Rules { FirstMap = id } );
                var pilot = game.State.Players[0];
                pilot.Pos = portal.Center - V.UnitZ * 36;
                game.Advance();
                Check( pilot.GateWait > 0 );
                for ( int i = 0; i < 30 && map.Ground( pilot ) < 0; ++i )
                {
                    game.Submit( pilot.Owner, new( 1, 0, portal.Yaw, 0, Buttons.None ) );
                    game.Advance();
                }
                Check( map.Ground( pilot ) == portal.To, $"Exit {portal.Target} missed {portal.To} at {pilot.Pos}" );
            }
            ClassicTriggers( map );

            match.State.Winner = 0;
            match.State.Restart = Step / 2;
            match.Advance();
            Check( match.State.Map == next && match.State.Winner == -1 );
        }
    }

    static void ClassicTriggers( Course map )
    {
        var layout = map.Classic;
        Check( layout.Pushes.Length == (map.Id == ArenaId.RcArena ? 0 : map.Id == ArenaId.RcDeathmatch ? 4 : 10) );
        foreach ( var push in layout.Pushes )
        {
            var game = Controlled( new Rules { FirstMap = map.Id } );
            var pilot = game.State.Players[0];
            pilot.Pos = push.Center - V.UnitZ * 36;
            game.Advance();
            var displacement = Flat( pilot.Pos - push.Center );
            Check( V.Distance( displacement, Direction( push.Yaw ) * (push.Speed * Step) ) < 0.001f );
        }
        Check( layout.Pickups.Length == (map.Id == ArenaId.RcDeathmatch2 ? 2 : 1) );
        // Arena has a low central platform reached on foot from either loop.
        if ( map.Id == ArenaId.RcArena )
        {
            foreach ( int from in new[] { 3, 4 } )
            {
                var game = Controlled( new Rules { FirstMap = map.Id } );
                var pilot = game.State.Players[0];
                pilot.Pos = map.Pads[from];
                pilot.Charge = 0;
                pilot.Recharge = 0.9f;
                var aim = Heading( layout.Pickups[0] - pilot.Pos );
                for ( int tick = 0; tick < 40; ++tick )
                {
                    game.Submit( pilot.Owner, new( 1, 0, aim, 0, Buttons.None ) );
                    game.Advance();
                }
                Check( pilot.Charge == MaxCharge && game.State.CellWait[0] > 0 && map.Ground( pilot ) >= 0 );
            }
        }
    }
}
