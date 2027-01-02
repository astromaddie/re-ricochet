using Sandbox.Network;

namespace ReRicochet;

[Title( "Re:Ricochet Arena" )]
public sealed class Switchyard : Component, Component.INetworkListener
{
    [ConVar( "rr_showdisc", Saved = true, Help = "Show the held disc on desktop. VR always uses the tracked hand." )]
    public static bool ShowDisc { get; set; } = true;

    [Property] public ArenaId StartingArena { get; set; } = ArenaId.Solstice;
    [Property] public bool RotateArenas { get; set; } = true;
    [Property] public bool HostLobby { get; set; } = false;
    [Property, Range( 1, 100 )] public int TargetScore { get; set; } = 12;
    [Property] public bool EnableBeacon { get; set; } = true;
    [Property, Range( 400, 3500 )] public float DiscSpeed { get; set; } = 1160;
    [Property, Range( 150, 1500 )] public float Knockback { get; set; } = 585;
    [Property, Range( 0, 12 )] public int MaxBanks { get; set; } = 3;
    [Property, Range( 0, 1 )] public float BotPrecision { get; set; } = 0.62f;
    [Property, Range( 60, 115 )] public float FieldOfView { get; set; } = 93;
    [Property, Range( 0, 1 )] public float EffectsVolume { get; set; } = 0.65f;
    [Property] public bool UsePreviousSkyboxes { get; set; }
    [Property] public Model PilotModel { get; set; }
    [Property] public Material DeckMaterial { get; set; }

    [Property, Group( "Uniforms" )] public Color Uniform1 { get => Uniform( 0 ); set => SetUniformColor( 0, value ); }
    [Property, Group( "Uniforms" )] public Color Uniform2 { get => Uniform( 1 ); set => SetUniformColor( 1, value ); }
    [Property, Group( "Uniforms" )] public Color Uniform3 { get => Uniform( 2 ); set => SetUniformColor( 2, value ); }
    [Property, Group( "Uniforms" )] public Color Uniform4 { get => Uniform( 3 ); set => SetUniformColor( 3, value ); }

    readonly UniformRgb[] uniforms = UniformRgb.Defaults();
    Match host;
    Frame remote;
    Stadium view;
    VrRig vr;
    Transform previousAnchor;
    float yaw, pitch, age;
    int life, sequence;
    Command pending;
    bool firePressed;
    readonly Dictionary<Guid, int> sequences = new();

    Color Uniform( int seat ) => remote == null ? Palette.Opaque( uniforms[seat] ) : Palette.Seat( remote, seat );

    /// <summary>
    /// Set the opaque uniform for a zero-based seat (0–3). Only the host can change it.
    /// RGB channels are clamped to [0, 1]. Invalid seats and non-finite RGB values are rejected.
    /// </summary>
    public bool SetUniformColor( int seat, Color color )
    {
        if ( !Networking.IsHost || seat < 0 || seat >= Arena.Seats ) return false;
        if ( UniformRgb.FromChannels( color.r, color.g, color.b ) is not { } rgb ) return false;
        uniforms[seat] = rgb;
        if ( host != null ) host.State.Uniforms[seat] = rgb;
        return true;
    }

    protected override void DrawGizmos()
    {
        if ( Scene.IsEditor ) CoursePreview.Draw( Courses.Get( StartingArena ), EnableBeacon );
    }

    protected override void OnStart()
    {
        if ( HostLobby && !Networking.IsActive && !Networking.IsConnecting )
            Networking.CreateLobby( new LobbyConfig {
                MaxPlayers = Arena.Seats, Hidden = true, Privacy = LobbyPrivacy.Private,
                DestroyWhenHostLeaves = true
            } );

        if ( Networking.IsHost )
        {
            host = new Match( new Rules {
                FirstMap = StartingArena,
                Cycle = RotateArenas,
                Modifiers = GetComponents<IDiscModifier>().ToArray(),
                Target = Math.Clamp( TargetScore, 1, 100 ),
                Objective = EnableBeacon,
                DiscSpeed = Math.Clamp( DiscSpeed, 400, 3500 ),
                Impulse = Math.Clamp( Knockback, 150, 1500 ),
                Banks = Math.Clamp( MaxBanks, 0, 12 ),
                BotPrecision = Math.Clamp( BotPrecision, 0, 1 )
            } );
            uniforms.CopyTo( host.State.Uniforms, 0 );
            host.Sound = ( cue, position ) => PlayCue( (int)cue, Stadium.World( position ) );
            host.Banked = ( disc, normal ) => BankEffect( (int)host.State.Map, host.State.Tick,
                disc.Id, disc.Owner, Stadium.World( disc.Pos ), Stadium.World( normal ) );
            if ( !Application.IsHeadless ) OnActive( Connection.Local );
            foreach ( var c in Connection.All ) OnActive( c );
        }
    }

    public void OnActive( Connection channel )
    {
        if ( host == null || channel.IsDedicatedServer ) return;
        host.Join( channel.Id, channel.DisplayName );
    }

    public void OnDisconnected( Connection channel )
    {
        host?.Leave( channel.Id );
        sequences.Remove( channel.Id );
    }

    [Rpc.Host( NetFlags.Unreliable )]
    void MoveInput( int serial, float forward, float left, float aim, float tilt, bool fire, Vector3 hand )
    {
        var id = Rpc.Caller.Id;
        if ( host == null || host.Find( id ) < 0 ) return;
        if ( sequences.TryGetValue( id, out int last ) && serial <= last ) return;
        sequences[id] = serial;
        host.Submit( id, new( forward, left, aim, tilt, fire ? Buttons.Fire : Buttons.None )
        {
            ReleaseOffset = new( hand.x, hand.y, hand.z )
        } );
    }

    // Send short-lived actions reliably, independently from the analog stream.
    [Rpc.Host]
    void Tap( float forward, float left, float aim, float tilt, int edges, bool fire, Vector3 hand )
    {
        var buttons = ((Buttons)edges & ~Buttons.Fire) | (fire ? Buttons.Fire : Buttons.None);
        host?.Submit( Rpc.Caller.Id, new( forward, left, aim, tilt, buttons )
        {
            ReleaseOffset = new( hand.x, hand.y, hand.z )
        } );
    }

    [Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Unreliable )]
    void Snapshot( byte[] packet )
    {
        if ( Networking.IsHost ) return;
        var next = FrameWire.Read( packet );
        if ( remote != null && next.Tick <= remote.Tick ) return;
        remote = next;
        age = 0;
    }

    [Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Unreliable )]
    void PlayCue( int cue, Vector3 position )
    {
        if ( view != null ) Effects.Play( (Cue)cue, position, EffectsVolume );
    }

    [Rpc.Broadcast( NetFlags.HostOnly )]
    void BankEffect( int map, int tick, int disc, int owner, Vector3 point, Vector3 normal )
    {
        var frame = host?.State ?? remote;
        if ( frame == null || view == null || (int)view.Map != map || frame.Tick - tick > 15 ) return;
        view.Bank( disc, point, normal, Palette.Seat( frame, owner ), tick * Arena.Step );
        Effects.Play( Cue.Bank, point, EffectsVolume );
    }

    protected override void OnFixedUpdate()
    {
        if ( view != null && life > 0 )
        {
            if ( host != null )
                host.Submit( Connection.Local.Id, pending );
            else
            {
                bool fire = (pending.Held & Buttons.Fire) != 0;
                var hand = fire || (pending.Held & Buttons.Decap) != 0
                    ? Stadium.World( pending.ReleaseOffset ) : Vector3.Zero;
                MoveInput( ++sequence, pending.Forward, pending.Left, pending.Yaw, pending.Pitch, fire, hand );
                var edges = pending.Held & ~Buttons.Fire;
                if ( edges != 0 ) Tap( pending.Forward, pending.Left, pending.Yaw, pending.Pitch, (int)edges, fire, hand );
            }
            pending = pending with { Held = pending.Held & Buttons.Fire };
            firePressed = false;
        }
        if ( host == null ) return;
        host.Advance();
        if ( Networking.IsActive && host.State.Tick % 2 == 0 && Connection.All.Count > (Networking.IsDedicatedServer ? 0 : 1) )
            Snapshot( FrameWire.Write( host.State ) );
    }

    protected override void OnUpdate()
    {
        var f = host?.State ?? remote;
        if ( f == null || Application.IsHeadless ) return;
        bool scores = Input.Down( "Score" );
        if ( host != null && scores )
        {
            var selected = Input.Pressed( "Slot1" ) ? ArenaId.Solstice :
                Input.Pressed( "Slot2" ) ? ArenaId.Crucible :
                Input.Pressed( "Slot3" ) ? ArenaId.Parallax :
                Input.Pressed( "Slot4" ) ? ArenaId.Switchyard :
                Input.Pressed( "Slot5" ) ? ArenaId.RcArena :
                Input.Pressed( "Slot6" ) ? ArenaId.RcDeathmatch :
                Input.Pressed( "Slot7" ) ? ArenaId.RcDeathmatch2 : f.Map;
            if ( selected != f.Map ) host.ChangeMap( selected );
        }
        // Late joiners wait for the host's map choice before building any meshes.
        if ( view == null || view.Map != f.Map )
        {
            view?.Dispose();
            view = new Stadium( DeckMaterial, FieldOfView, f.Course, UsePreviousSkyboxes, PilotModel );
        }
        int seat = Array.FindIndex( f.Players, p => p.Owner == Connection.Local.Id );
        if ( seat < 0 ) return;
        VrSample? tracking = Game.IsRunningInVR && Input.VR is { } input ? VrSample.Read( input ) : null;
        Drive( f, seat, scores, tracking );
        if ( vr != null && Input.VR != null ) Input.VR.Anchor = vr.Anchor;
    }

    void Drive( Frame f, int seat, bool scores, VrSample? tracking )
    {
        var p = f.Players[seat];
        if ( life != p.Life || tracking.HasValue != (vr != null) )
        {
            life = p.Life;
            yaw = p.Yaw;
            pitch = p.Pitch;
            pending = default;
            firePressed = false;
        }
        if ( tracking is VrSample sample )
        {
            if ( vr == null )
            {
                previousAnchor = Input.VR?.Anchor ?? new Transform( Vector3.Zero );
                vr = new VrRig();
            }
            var command = vr.Update( sample, p );
            var edges = pending.Held & ~Buttons.Fire;
            firePressed |= (command.Held & Buttons.Fire) != 0;
            pending = command with { Held = command.Held | edges | (firePressed ? Buttons.Fire : Buttons.None) };
        }
        else
        {
            EndVr();
            DesktopInput();
        }

        view.Draw( f, seat, yaw, pitch, host == null ? MathF.Min( age, 0.05f ) : 0, vr );
        if ( vr == null ) MatchHud.Draw( view.Camera, f, seat, scores );
        age += Time.Delta;
    }

    void DesktopInput()
    {
        var look = Input.AnalogLook;
        yaw = (yaw + look.yaw) % 360;
        pitch = Math.Clamp( pitch + look.pitch, -78, 78 );
        var held = pending.Held & ~Buttons.Fire;
        firePressed |= Input.Pressed( "Attack1" );
        if ( firePressed || Input.Down( "Attack1" ) ) held |= Buttons.Fire;
        if ( Input.Pressed( "Attack2" ) ) held |= Buttons.Guard;
        if ( Input.Pressed( "Reload" ) ) held |= Buttons.Decap;
        if ( Input.Pressed( "Jump" ) ) held |= Buttons.Jump;
        if ( Input.Pressed( "Run" ) ) held |= Buttons.Dash;
        var move = Input.AnalogMove;
        pending = new( move.x, move.y, yaw, pitch, held );
    }

    void EndVr()
    {
        if ( vr == null ) return;
        if ( Input.VR != null ) Input.VR.Anchor = previousAnchor;
        vr = null;
    }

    protected override void OnDestroy()
    {
        EndVr();
        view?.Dispose();
    }
}
