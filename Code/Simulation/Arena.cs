using V = System.Numerics.Vector3;

namespace Bankshift;

// Units are inches, angles are degrees, time is in seconds. Shared by the host,
// the renderer and the dependency-free tests. No physics bodies are replicated.
internal sealed class Rules
{
    public IDiscModifier[] Modifiers = Array.Empty<IDiscModifier>();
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
    public static int Nearest( V p ) => 4 + Grid( p.X ) * 3 + Grid( p.Y );
    static int Grid( float v ) => Math.Clamp( (int)MathF.Round( v / Spacing ), -1, 1 );

    public static int Floor( V p )
    {
        var index = Nearest( p );
        var d = p - Pad( index );
        return MathF.Abs( d.X ) <= HalfPad && MathF.Abs( d.Y ) <= HalfPad ? index : -1;
    }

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
internal enum Buttons { None = 0, Fire = 1, Guard = 2, Jump = 4, Dash = 8 }

internal readonly record struct Command( float Forward, float Left, float Yaw, float Pitch, Buttons Held )
{
    public Command Sanitize()
    {
        if ( !float.IsFinite( Forward ) || !float.IsFinite( Left ) || !float.IsFinite( Yaw ) || !float.IsFinite( Pitch ) )
            return default;
        return new( Math.Clamp( Forward, -1, 1 ), Math.Clamp( Left, -1, 1 ), Yaw % 360,
            Math.Clamp( Pitch, -78, 78 ), Held & (Buttons)15 );
    }
}

internal sealed class Runner
{
    public Guid Owner;
    public string Name;
    public int Score;
    public V Pos, Velocity;
    public float Yaw, Pitch, Respawn, Shield, Stun, HitFlash, Capture;
    public float DashWait, Guard, GuardWait, Cooldown;
    public int Charge = 2;
    public int Life;

    // Host only.
    public float Recharge, CreditTime, LaunchTime;
    public int LastHit = -1;
    public bool Banked;
    public bool Grounded => Pos.Z == 0 && Velocity.Z == 0 && Arena.Floor( Pos ) >= 0;
}

internal sealed class Disc
{
    public int Id, Owner, Banks;
    public V Pos, Velocity;
    public float Lifetime = 3.6f;
    public float PushMultiplier = 1;
}

internal sealed class Frame
{
    public int Tick, Target, Winner = -1, HotPad = 4;
    public float Countdown, Restart;
    public string Feed = "", WinnerName = "";
    public Guid WinnerOwner;
    public readonly Runner[] Players = new Runner[Arena.Seats];
    public readonly List<Disc> Discs = new();
}

internal enum Cue { Throw, Bank, Guard, Impact, Point, Jump, Dash, Drop }
