namespace ReRicochet;

/// <summary>Optional example mod. Reward timed aerial throws with faster, stronger discs.</summary>
[Title( "Vault Boost" )]
public sealed class VaultBoost : Component, IDiscModifier
{
    [Property, Range( 1, 2 )] public float SpeedScale { get; set; } = 1.15f;
    [Property, Range( 1, 2 )] public float PushScale { get; set; } = 1.20f;

    public void OnThrow( ThrowContext context, ref DiscTuning tuning )
    {
        if ( !context.Airborne ) return;
        tuning.Speed *= SpeedScale;
        tuning.PushMultiplier *= PushScale;
    }
}
