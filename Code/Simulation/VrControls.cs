using V = System.Numerics.Vector3;

namespace ReRicochet;

// Controller samples are frame based. Only normal pilot commands reach the host.
internal sealed class VrControls
{
    bool turned, trigger, parry;

    public float Snap( float x )
    {
        if ( MathF.Abs( x ) < 0.35f ) turned = false;
        if ( turned || !float.IsFinite( x ) || MathF.Abs( x ) < 0.75f ) return 0;
        turned = true;
        return x > 0 ? -30 : 30;
    }

    public Buttons Triggers( float right, float left )
    {
        // Hysteresis avoids repeated taps when the trigger rests near its threshold.
        trigger = right >= (trigger ? 0.35f : 0.65f);
        var buttons = trigger ? Buttons.Fire : Buttons.None;
        if ( !parry && left >= 0.65f ) buttons |= Buttons.Guard;
        parry = left >= (parry ? 0.35f : 0.65f);
        return buttons;
    }

    public static Command Move( float stickX, float stickY, float headYaw, float aimYaw,
        float pitch, Buttons buttons, V offset )
    {
        // OpenXR reports right/forward. Rotate the desired head-relative walk
        // into the aim-relative axes used by the shared desktop simulation.
        float radius = MathF.Sqrt( stickX * stickX + stickY * stickY );
        V wish = V.Zero;
        if ( float.IsFinite( radius ) && radius > 0.17f )
        {
            var forward = Arena.Direction( headYaw - aimYaw );
            var left = new V( -forward.Y, forward.X, 0 );
            float speed = Math.Clamp( (radius - 0.17f) / 0.83f, 0, 1 );
            wish = (forward * stickY - left * stickX) * (speed / radius);
        }
        return new Command( wish.X, wish.Y, aimYaw, pitch, buttons ) { ReleaseOffset = offset }.Sanitize();
    }
}
