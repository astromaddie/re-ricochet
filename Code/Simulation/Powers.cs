namespace ReRicochet;

internal enum Power : byte { None, Triple, Fast, Hard, Freeze, Vertical }

internal static class Powers
{
    public const float AimDuration = 12;
    public const float FreezeDuration = 7;
    public const float PickupDelay = 10;

    public static string Name( Power power ) => power switch
    {
        Power.Triple => "Triple Shot",
        Power.Fast => "Fast Shot",
        Power.Hard => "Power Shot",
        Power.Freeze => "Freeze Shot",
        Power.Vertical => "Vertical Aim",
        _ => ""
    };

    // Every spawn can supply all five powers, including maps with just one pickup.
    public static Power Next( Power power ) => power switch
    {
        Power.Vertical => Power.Triple,
        Power.Triple => Power.Fast,
        Power.Fast => Power.Hard,
        Power.Hard => Power.Freeze,
        _ => Power.Vertical
    };

    public static void Collect( Runner pilot, Power power )
    {
        pilot.Charge = Arena.MaxCharge;
        pilot.DashWait = pilot.GuardWait = pilot.Recharge = 0;
        if ( power == Power.Vertical )
            pilot.AimTime = AimDuration;
        else
        {
            pilot.Power = power;
            pilot.PowerShots = power == Power.Fast ? 9 : 3;
        }
    }

    public static int DecapCost( Runner p ) => p.Power == Power.Fast ? 1 : Arena.MaxCharge;
}
