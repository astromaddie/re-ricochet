using Sandbox.VR;
using V = System.Numerics.Vector3;

namespace ReRicochet;

// Capture tracking-space transforms once. The SDK already applies the current
// anchor to its poses, so remove that transform before moving the pilot.
internal readonly record struct VrSample(
    Transform Head, Transform Left, Transform Right, Transform Aim,
    bool LeftTracked, bool RightTracked, Vector2 Walk, float Turn, float Fire,
    float Parry, Buttons Edges, bool Scores, bool Recenter )
{
    public static VrSample Read( VRInput input )
    {
        var anchor = input.Anchor;
        var left = input.LeftHand;
        var right = input.RightHand;
        bool l = left.Active && left.Transform.IsValid;
        bool r = right.Active && right.Transform.IsValid && right.AimTransform.IsValid;
        static bool Tap( DigitalInput b ) => b.IsPressed && !b.WasPressed;
        var edges = Buttons.None;
        if ( r && Tap( right.ButtonA ) ) edges |= Buttons.Jump;
        if ( r && Tap( right.ButtonB ) ) edges |= Buttons.Dash;
        if ( r && Tap( right.JoystickPress ) ) edges |= Buttons.Decap;
        if ( l && Tap( left.ButtonA ) ) edges |= Buttons.Use;
        return new( anchor.ToLocal( input.Head ), l ? anchor.ToLocal( left.Transform ) : Transform.Zero,
            r ? anchor.ToLocal( right.Transform ) : Transform.Zero, r ? anchor.ToLocal( right.AimTransform ) : Transform.Zero,
            l, r, l ? left.Joystick.Value : Vector2.Zero, r ? right.Joystick.Value.x : 0,
            r ? right.Trigger.Value : 0, l ? left.Trigger.Value : 0, edges,
            l && left.ButtonB.IsPressed, l && Tap( left.JoystickPress ) );
    }
}

internal sealed class VrRig
{
    readonly VrControls controls = new();
    VrSample sample;
    Vector3 center;
    float yaw;
    int life = -1;
    bool calibrated;

    public Transform Head { get; private set; }
    public Transform Right { get; private set; }
    public Transform Left { get; private set; }
    public Transform Anchor { get; private set; }
    public bool RightTracked => sample.RightTracked;
    public bool LeftTracked => sample.LeftTracked;
    public bool Scores => sample.Scores;
    public Command Command { get; private set; }

    public Command Update( VrSample next, Runner pilot )
    {
        if ( !next.Head.IsValid )
        {
            sample = new VrSample { Head = calibrated ? sample.Head : Transform.Zero };
            return Command = new( 0, 0, pilot.Yaw, 0, Buttons.None );
        }

        sample = next;
        if ( !calibrated || life != pilot.Life || sample.Recenter )
        {
            center = sample.Head.Position;
            yaw = pilot.Yaw - sample.Head.Rotation.Yaw();
            calibrated = true;
            life = pilot.Life;
        }
        float turn = controls.Snap( sample.Turn );
        if ( turn != 0 )
        {
            // Pivot around the user's real head, even after a physical sidestep.
            center = sample.Head.Position - Rotation.FromYaw( -turn ) * (sample.Head.Position - center);
            yaw = (yaw + turn) % 360;
        }
        Place( Vector3.Zero );
        var aim = RightTracked ? Anchor.ToWorld( sample.Aim ) : Head;
        var offset = RightTracked ? Right.Position : Vector3.Zero;
        var buttons = sample.Edges | controls.Triggers( sample.Fire, sample.Parry );
        return Command = VrControls.Move( sample.Walk.x, sample.Walk.y, Head.Rotation.Yaw(),
            aim.Rotation.Yaw(), aim.Rotation.Pitch(), buttons, new V( offset.x, offset.y, offset.z ) );
    }

    // Translate the same poses by the rendered pilot's eye position. Account
    // for seated play and limit room-scale displacement near the arena rails.
    public void Place( Vector3 eye )
    {
        var rotation = Rotation.FromYaw( yaw );
        var delta = sample.Head.Position - center;
        var lean = new Vector3( delta.x, delta.y, 0 ).ClampLength( 20 );
        var offset = lean + Vector3.Up * Math.Clamp( delta.z, -32, 24 );
        Anchor = new Transform( eye + rotation * (offset - sample.Head.Position), rotation );
        Head = Anchor.ToWorld( sample.Head );
        Right = Anchor.ToWorld( sample.Right );
        Left = Anchor.ToWorld( sample.Left );
    }
}
