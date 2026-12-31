using V = System.Numerics.Vector3;
using static ReRicochet.Arena;

namespace ReRicochet;

internal sealed class Match
{
    public readonly Frame State = new();
    readonly Rules rules;
    Course Field => State.Course;
    readonly Command[] input = new Command[Seats];
    readonly int[] received = new int[Seats];
    int serial, objective;
    float feedTime, rotateTime;
    public Action<Cue, V> Sound { get; set; }
    public Action<Disc, V> Banked { get; set; }
    static readonly string[] Bots = { "Kite", "Rook", "Mica", "Echo" };

    public Match( Rules rules )
    {
        this.rules = rules;
        State.Target = rules.Target;
        State.Map = rules.FirstMap;
        State.Cycle = rules.Cycle;
        for ( int i = 0; i < Seats; ++i ) Seat( i, Guid.Empty, Bots[i] );
        BeginRound();
    }

    public int Find( Guid id ) => id == Guid.Empty ? -1 : Array.FindIndex( State.Players, p => p.Owner == id );

    public int Join( Guid id, string name )
    {
        if ( id == Guid.Empty ) return -1;
        int index = Find( id );
        if ( index >= 0 ) return index;
        index = Array.FindIndex( State.Players, p => p.Owner == Guid.Empty );
        if ( index >= 0 )
        {
            name = new string( (name ?? "").Where( c => char.IsLetterOrDigit( c ) || c == ' ' || c == '_' ).Take( 16 ).ToArray() ).Trim();
            Seat( index, id, name.Length == 0 ? $"Pilot {index + 1}" : name );
        }
        return index;
    }

    public void Leave( Guid id )
    {
        int index = Find( id );
        if ( index >= 0 ) Seat( index, Guid.Empty, Bots[index] );
    }

    void Seat( int index, Guid owner, string name )
    {
        var old = State.Players[index];
        State.Discs.RemoveAll( d => d.Owner == index );
        foreach ( var other in State.Players )
            if ( other?.LastHit == index ) other.LastHit = -1;
        State.Players[index] = new Runner { Owner = owner, Name = name, Life = old?.Life ?? 0 };
        Spawn( index );
    }

    void Spawn( int index )
    {
        var p = State.Players[index];
        var position = Field.Pads[Field.Spawns[index]];
        float yaw = Field.SpawnYaw( index );
        State.Players[index] = new Runner {
            Name = p.Name, Owner = p.Owner, Score = p.Score, Pos = position,
            Yaw = yaw, Shield = 1.5f, Life = p.Life + 1
        };
        input[index] = new( 0, 0, yaw, 0, Buttons.None );
    }

    public void ChangeMap( ArenaId id )
    {
        State.Map = id;
        BeginRound();
    }

    void BeginRound()
    {
        State.Winner = -1;
        State.WinnerName = "";
        State.WinnerOwner = Guid.Empty;
        State.Restart = 0;
        State.Countdown = 3;
        State.Feed = "";
        State.Discs.Clear();
        Array.Clear( State.CellWait, 0, State.CellWait.Length );
        State.Powers[0] = Power.Vertical;
        State.Powers[1] = Power.Fast;
        objective = 0;
        Rotate();
        for ( int i = 0; i < Seats; ++i )
        {
            State.Players[i].Score = 0;
            Spawn( i );
        }
    }

    void Rotate()
    {
        State.HotPad = rules.Objective ? Field.Beacons[objective++ % Field.Beacons.Length] : -1;
        rotateTime = 18;
        foreach ( var p in State.Players ) p.Capture = 0;
    }

    public void Submit( Guid owner, Command value )
    {
        int index = Find( owner );
        if ( index < 0 ) return;
        var edges = received[index] == State.Tick ? input[index].Held & ~Buttons.Fire : Buttons.None;
        var clean = value.Sanitize();
        // A later movement-only packet must not move an already queued VR throw to the eye.
        if ( (edges & Buttons.Decap) != 0 && (clean.Held & Buttons.Decap) == 0 )
            clean = clean with { ReleaseOffset = input[index].ReleaseOffset };
        input[index] = clean with { Held = clean.Held | edges };
        received[index] = State.Tick;
    }

    public void Advance()
    {
        ++State.Tick;
        if ( State.Winner >= 0 )
        {
            State.Restart -= Step;
            if ( State.Restart <= 0 ) ChangeMap( State.Cycle ? Courses.Next( State.Map ) : State.Map );
            return;
        }
        if ( State.Countdown > 0 )
        {
            State.Countdown = Down( State.Countdown );
            return;
        }
        if ( (feedTime -= Step) <= 0 ) State.Feed = "";
        for ( int i = 0; i < Field.Cells.Length; i++ )
            State.CellWait[i] = Down( State.CellWait[i] );

        for ( int i = 0; i < Seats; ++i )
        {
            var p = State.Players[i];
            if ( p.Respawn > 0 )
            {
                if ( (p.Respawn = Down( p.Respawn )) == 0 ) Spawn( i );
                continue;
            }
            if ( p.Owner == Guid.Empty )
                input[i] = Pilot.Think( State, i, rules );
            else if ( State.Tick - received[i] > 15 )
                input[i] = new( 0, 0, p.Yaw, p.Pitch, Buttons.None );
            Move( i, p, input[i] );
            // Button edges last one simulation step even if the client stops sending.
            input[i] = input[i] with { Held = input[i].Held & Buttons.Fire };
            if ( State.Winner >= 0 ) return;
        }

        for ( int i = State.Discs.Count - 1; i >= 0; --i )
        {
            var d = State.Discs[i];
            if ( !Flight.Advance( d, State.Players, rules, Sound, Field, Banked, Decapitate ) ) State.Discs.RemoveAt( i );
            if ( State.Winner >= 0 ) return;
        }
        if ( rules.Objective ) Capture();
    }

    static float Down( float timer ) => MathF.Max( 0, timer - Step );

    void Move( int seat, Runner p, Command cmd )
    {
        p.Yaw = cmd.Yaw;
        p.Pitch = cmd.Pitch;
        p.Shield = Down( p.Shield );
        p.Stun = Down( p.Stun );
        p.Guard = Down( p.Guard );
        p.Cooldown = Down( p.Cooldown );
        p.GuardWait = Down( p.GuardWait );
        p.DashWait = Down( p.DashWait );
        p.HitFlash = Down( p.HitFlash );
        p.CreditTime = Down( p.CreditTime );
        p.LaunchTime = Down( p.LaunchTime );
        p.AimTime = Down( p.AimTime );
        p.Frozen = Down( p.Frozen );
        if ( p.Charge < MaxCharge && (p.Recharge = Down( p.Recharge )) == 0 )
        {
            p.Charge++;
            p.Recharge = 0.9f;
        }

        var forward = Direction( cmd.Yaw );
        var wish = forward * cmd.Forward + new V( -forward.Y, forward.X, 0 ) * cmd.Left;
        if ( wish.LengthSquared() > 1 ) wish = Unit( wish );
        var actions = p.Stun > 0 ? Buttons.None : cmd.Held;
        p.GateWait = Down( p.GateWait );
        int start = Field.Ground( p );
        bool ground = start >= 0;
        int exit = Field.GateExit( start );
        if ( (actions & Buttons.Use) != 0 && exit >= 0 && p.GateWait <= 0 )
        {
            Sound?.Invoke( Cue.Dash, p.Pos );
            p.Pos = Field.Pads[exit];
            p.Velocity = V.Zero;
            p.GateWait = 2.2f;
            p.Capture = 0;
            start = exit;
            Sound?.Invoke( Cue.Guard, p.Pos );
        }
        var lateral = Flat( p.Velocity );
        float z = p.Velocity.Z;
        if ( p.Stun == 0 && p.LaunchTime == 0 )
        {
            var delta = wish * (p.Frozen > 0 ? 50 : 325) - lateral;
            float limit = (ground ? 2850 : 640) * Step;
            lateral += Unit( delta ) * MathF.Min( delta.Length(), limit );
        }
        if ( (actions & Buttons.Dash) != 0 && p.DashWait <= 0 && p.Frozen == 0 )
        {
            lateral = (wish.LengthSquared() < 0.01f ? forward : Unit( wish )) * 760;
            z = MathF.Max( z, 145 );
            p.Relay = -1;
            p.LaunchTime = 0.16f;
            p.DashWait = 1.7f;
            Sound?.Invoke( Cue.Dash, p.Pos );
        }
        else if ( p.Relay >= 0 && p.RelayTicks <= 0 && p.Stun <= 0 )
        {
            Field.Classic.Jump( p.Relay, p, ref lateral, ref z );
            Sound?.Invoke( Cue.Jump, p.Pos );
        }
        else if ( ground && p.Stun <= 0 )
        {
            if ( (actions & Buttons.Jump) != 0 )
            {
                z = 335;
                Sound?.Invoke( Cue.Jump, p.Pos );
            }
            else if ( Field.Launch( start, p.Pos, wish ) is Lane lane )
            {
                if ( Field.Classic != null )
                    Field.Classic.Jump( lane.Brush, p, ref lateral, ref z );
                else
                {
                    // Aim at the landing point, including the fixed-step gravity error.
                    float duration = lane.Ticks * Step;
                    var delta = Field.Pads[lane.To] - p.Pos;
                    lateral = Flat( delta ) / duration;
                    z = delta.Z / duration + Gravity * (duration + Step) / 2;
                    p.LaunchTime = duration - 0.04f;
                }
                Sound?.Invoke( Cue.Jump, p.Pos );
            }
        }

        p.Velocity = lateral + V.UnitZ * (z - Gravity * Step);
        p.Pos = Field.MovePilot( p.Pos, ref p.Velocity, Step, out bool landed );
        if ( p.Relay >= 0 ) p.RelayTicks--;
        if ( landed )
        {
            p.LaunchTime = 0;
            p.Relay = -1;
        }
        if ( Field.Classic is {} classic && p.LaunchTime <= 0 )
        {
            // A push brush supplies a base displacement only while overlapping the pilot.
            foreach ( var push in classic.Pushes )
                if ( p.Pos.Z <= push.Top && p.Pos.Z + 72 >= push.Bottom && push.Covers( p.Pos, 16 ) )
                    p.Pos += Direction( push.Yaw ) * (Step * push.Speed);
            foreach ( var portal in classic.Teleports )
            {
                if ( p.GateWait > 0 || !portal.Contains( p.Pos + V.UnitZ * 36 ) ) continue;
                Sound?.Invoke( Cue.Dash, p.Pos );
                p.Pos = portal.Target + V.UnitZ;
                p.Velocity = Direction( portal.Yaw ) * MathF.Max( 325, Flat( p.Velocity ).Length() );
                p.GateWait = 0.5f;
                Sound?.Invoke( Cue.Guard, p.Pos );
                break;
            }
        }
        if ( p.Pos.Z < (Field.Classic?.FallZ ?? -215) )
        {
            p.Die();
            Sound?.Invoke( Cue.Drop, p.Pos );
            if ( p.CreditTime > 0 && p.LastHit >= 0 )
                Award( p.LastHit, p.Banked ? 2 : 1, (p.Banked ? "banked " : "ejected ") + p.Name );
            else
                Message( p.Name + " fell" );
            return;
        }

        int tile = Field.Ground( p );
        if ( tile >= 0 || Field.Classic != null )
        {
            for ( int i = 0; i < Field.Cells.Length; ++i )
            {
                if ( State.CellWait[i] > 0 ) continue;
                if ( Field.Classic != null )
                {
                    var delta = Field.Classic.Pickups[i] - p.Pos;
                    // Some launch arcs pass just above the floating cell at their apex.
                    if ( delta.Z < -40 || delta.Z > 88 || Flat( delta ).LengthSquared() > 54 * 54 ) continue;
                }
                else if ( Field.Cells[i] != tile ||
                    Flat( p.Pos - Field.Pads[tile] ).LengthSquared() > 54 * 54 ) continue;
                var power = State.Powers[i];
                Powers.Collect( p, power );
                State.CellWait[i] = Powers.PickupDelay;
                State.Powers[i] = Powers.Next( power );
                Message( $"{p.Name} picked up {Powers.Name( power )}" );
                Sound?.Invoke( Cue.Guard, p.Pos );
            }
        }

        if ( (actions & Buttons.Guard) != 0 && p.GuardWait == 0 )
        {
            p.Guard = 0.22f;
            p.GuardWait = 1.4f;
            p.Shield = 0;
            Sound?.Invoke( Cue.Guard, p.Pos );
        }
        if ( (actions & (Buttons.Fire | Buttons.Decap)) != 0 && p.Charge > 0 &&
            p.Cooldown == 0 && p.Guard == 0 && p.Pos.Z >= 0 )
            Throw( seat, p, cmd, tile, (actions & Buttons.Decap) != 0 );
    }

    void Throw( int seat, Runner p, Command cmd, int tile, bool decap )
    {
        var power = p.Power;
        bool fast = power == Power.Fast;
        // Fast Shot spends one disc per three ordinary throws, or one per Decapitator.
        int cost = decap ? Powers.DecapCost( p ) : fast && p.PowerShots % 3 != 1 ? 0 : 1;
        if ( p.Charge < cost ) return;
        if ( cost > 0 && p.Charge == MaxCharge ) p.Recharge = 0.9f;
        p.Charge -= cost;
        p.Cooldown = fast ? 0.2f : 0.32f;
        p.Shield = 0;
        if ( power != Power.None )
        {
            p.PowerShots = Math.Max( 0, p.PowerShots - (fast && decap ? 3 : 1) );
            if ( p.PowerShots == 0 ) p.Power = Power.None;
        }

        var context = new ThrowContext( seat, tile, tile < 0, tile >= 0 && tile == State.HotPad ) { Map = State.Map };
        var tune = new DiscTuning { Speed = rules.DiscSpeed, PushMultiplier = 1 };
        foreach ( var mod in rules.Modifiers ) mod.OnThrow( context, ref tune );
        float speed = float.IsFinite( tune.Speed ) ? Math.Clamp( tune.Speed, 400, 3500 ) : rules.DiscSpeed;
        if ( fast ) speed *= 1.5f;
        float push = float.IsFinite( tune.PushMultiplier ) ? Math.Clamp( tune.PushMultiplier, 0.25f, 3 ) : 1;

        // Level shots pass through the centre of the classic 32–48 unit rails.
        float release = Field.Classic != null && cmd.ReleaseOffset == V.Zero ? 40 : Eye;
        var origin = Flight.ReleasePoint( p.Pos + V.UnitZ * release, cmd.ReleaseOffset, Field );
        void Emit( float yaw )
        {
            State.Discs.Add( new Disc {
                Id = ++serial, Owner = seat, Velocity = Direction( yaw, p.AimPitch ) * speed,
                Pos = origin, PushMultiplier = push, Power = power, Lethal = decap || power == Power.Hard
            } );
        }
        Emit( p.Yaw );
        if ( power == Power.Triple )
        {
            Emit( p.Yaw - 7 );
            Emit( p.Yaw + 7 );
        }
        Sound?.Invoke( Cue.Throw, p.Pos );
    }

    void Decapitate( int victim, Disc d )
    {
        var p = State.Players[victim];
        Award( d.Owner, d.Banks > 0 ? 2 : 1, (p.Shattered ? "shattered " : "decapitated ") + p.Name );
    }

    void Capture()
    {
        int alone = -1;
        for ( int i = 0; i < Seats; ++i )
        {
            var r = State.Players[i];
            if ( Field.Ground( r ) != State.HotPad ) continue;
            if ( alone >= 0 ) { alone = -1; break; }
            alone = i;
        }

        for ( int i = 0; i < Seats; ++i )
        {
            var r = State.Players[i];
            r.Capture = i == alone ? r.Capture + Step : 0;
            if ( r.Capture + 0.00001f < 3 ) continue;
            Award( i, 1, "claimed the beacon" );
            Rotate();
            return;
        }
        if ( (rotateTime -= Step) <= 0 ) Rotate();
    }

    void Message( string message )
    {
        State.Feed = message;
        feedTime = 3f;
    }

    void Award( int seat, int points, string reason )
    {
        var p = State.Players[seat];
        p.Score += points;
        Message( $"{p.Name} {reason}  +{points}" );
        Sound?.Invoke( Cue.Point, p.Pos );
        if ( p.Score < State.Target ) return;
        State.Winner = seat;
        State.WinnerName = p.Name;
        State.WinnerOwner = p.Owner;
        State.Restart = 5;
    }
}
