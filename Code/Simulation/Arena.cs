using V = System.Numerics.Vector3;

namespace ReRicochet;

// Units are inches, angles are degrees, time is in seconds. Shared by the host,
// the renderer and the dependency-free tests. No physics bodies are replicated.
internal sealed class Rules
{
    public IDiscModifier[] Modifiers = Array.Empty<IDiscModifier>();
    public ArenaId FirstMap = ArenaId.Switchyard;
    public bool Cycle = false;
    public int Target = 12;
    public float DiscSpeed = 1160;
    public float Impulse = 585;
    public int Banks = 3;
    public bool Objective = true;
    public float BotPrecision = 0.62f;
}

internal static class Arena
{
    public const int Seats = 4;
    public const int MaxCharge = 3;
    public const float RespawnTime = 2f;
    public const float GuardDuration = 0.22f;
    public const float Step = 1f / 60f;
    public const float Spacing = 420;
    public const float HalfPad = 150;
    public const float Boundary = 645;
    public const float Gravity = 1060;
    public const float Eye = 56;
    public const float Rad = MathF.PI / 180;
    public static readonly int[] Home = { 0, 8, 2, 6 };
    public static readonly int[] Rotation = { 4, 1, 7, 3, 5 };
    public static V Pad( int i ) => new( (i / 3 - 1) * Spacing, (i % 3 - 1) * Spacing, 0 );

    public static V Flat( V v ) => new( v.X, v.Y, 0 );
    public static V Unit( V v ) => v.LengthSquared() > 0.00001f ? V.Normalize( v ) : V.Zero;
    public static float Heading( V v ) => MathF.Atan2( v.Y, v.X ) / Rad;
    public static V Direction( float yaw, float pitch = 0 )
    {
        var xy = MathF.Cos( pitch * Rad );
        return new( xy * MathF.Cos( yaw * Rad ), xy * MathF.Sin( yaw * Rad ), -MathF.Sin( pitch * Rad ) );
    }

    // Painted lanes near the platform edges launch runners only on deliberate,
    // outward movement. Knockback never engages a lane.
    public static IEnumerable<V> Lanes( int id )
    {
        if ( id < 6 ) yield return V.UnitX;
        if ( id >= 3 ) yield return -V.UnitX;
        if ( id % 3 < 2 ) yield return V.UnitY;
        if ( id % 3 > 0 ) yield return -V.UnitY;
    }
}

[Flags]
internal enum Buttons { None = 0, Fire = 1, Guard = 2, Jump = 4, Dash = 8, Decap = 32 }

internal readonly record struct Command( float Forward, float Left, float Yaw, float Pitch, Buttons Held )
{
    // World-space displacement from the simulated eye, never a client position.
    // Desktop pilots and bots leave it at zero.
    public V ReleaseOffset { get; init; }

    public Command Sanitize()
    {
        if ( !float.IsFinite( Forward ) || !float.IsFinite( Left ) || !float.IsFinite( Yaw ) || !float.IsFinite( Pitch ) )
            return default;
        return new( Math.Clamp( Forward, -1, 1 ), Math.Clamp( Left, -1, 1 ), Yaw % 360,
            Math.Clamp( Pitch, -78, 78 ), Held & (Buttons.Fire | Buttons.Guard | Buttons.Jump | Buttons.Dash | Buttons.Decap) )
        {
            ReleaseOffset = Flight.LimitReach( ReleaseOffset )
        };
    }
}

internal sealed class Runner
{
    public Guid Owner;
    public string Name;
    public int Score;
    public V Pos, Velocity;
    public float Yaw, Pitch, Respawn, Shield, Stun, HitFlash, Capture;
    public float DashWait, Guard, GuardWait, Cooldown, GateWait;
    public int Charge = Arena.MaxCharge;
    public Power Power;
    public int PowerShots;
    public float AimTime, Frozen;
    public bool Vertical => AimTime > 0;
    public float AimPitch => Vertical ? Pitch : 0;
    public bool Decapitated, Shattered;
    public V DeathDirection;

    public void Die()
    {
        Respawn = Arena.RespawnTime;
        Capture = AimTime = Frozen = Guard = 0;
        Power = Power.None;
        PowerShots = 0;
    }

    public int Life;

    // Host only.
    public float Recharge, CreditTime, LaunchTime;
    public int Relay = -1, RelayTicks;
    public int LastHit = -1;
    public bool Banked;
}

internal sealed class Disc
{
    public int Id, Owner, Banks;
    public Power Power;
    public bool Lethal;
    public V Pos, Velocity;
    public float Lifetime = 3.6f;
    public float PushMultiplier = 1;
}

// Seat colors survive pilot replacements, respawns and arena changes.
internal readonly record struct UniformRgb( byte R, byte G, byte B )
{
    public static UniformRgb[] Defaults() =>
        [new( 54, 255, 201 ), new( 255, 107, 28 ), new( 255, 69, 148 ), new( 143, 135, 255 )];

    public static UniformRgb? FromChannels( float r, float g, float b )
    {
        if ( !float.IsFinite( r ) || !float.IsFinite( g ) || !float.IsFinite( b ) ) return null;
        static byte Channel( float value ) => (byte)MathF.Round( Math.Clamp( value, 0, 1 ) * 255 );
        return new UniformRgb( Channel( r ), Channel( g ), Channel( b ) );
    }
}

internal sealed class Frame
{
    public ArenaId Map;
    public Course Course => Courses.Get( Map );
    public bool Cycle;
    public readonly Power[] Powers = new Power[2];
    public readonly float[] CellWait = new float[2];
    public int Tick, Target, Winner = -1, HotPad = 4;
    public float Countdown, Restart;
    public string Feed = "", WinnerName = "";
    public Guid WinnerOwner;
    public readonly UniformRgb[] Uniforms = UniformRgb.Defaults();
    public readonly Runner[] Players = new Runner[Arena.Seats];
    public readonly List<Disc> Discs = new();
}

internal enum Cue { Throw, Bank, Guard, Impact, Point, Jump, Dash, Drop }
