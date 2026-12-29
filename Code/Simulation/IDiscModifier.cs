namespace Bankshift;

/// <summary>Attach a component implementing this interface to the Switchyard object.
/// The host invokes enabled modifiers in component order when a disc leaves a hand.</summary>
public interface IDiscModifier
{
    void OnThrow( ThrowContext context, ref DiscTuning tuning );
}

public readonly record struct ThrowContext( int Seat, int Pad, bool Airborne, bool OnBeacon );
public struct DiscTuning
{
    public float Speed;
    public float PushMultiplier;
}
