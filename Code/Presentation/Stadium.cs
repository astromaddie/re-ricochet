using V = System.Numerics.Vector3;

namespace ReRicochet;

// Locally constructed scenery and moving models never become network entities.
internal sealed partial class Stadium : IDisposable
{
    readonly GameObject root = new( "Re:Ricochet view" ) { NetworkMode = NetworkMode.Never };
    readonly Material ceramic = Material.Load( "materials/default/white.vmat" );
    readonly Material luminous = Material.Load( "materials/signal.vmat" );
    readonly GameObject[] pilots = new GameObject[Arena.Seats];
    readonly ModelRenderer[] suits = new ModelRenderer[Arena.Seats];
    readonly ModelRenderer[] grips = new ModelRenderer[Arena.Seats];
    readonly ModelRenderer[] barriers = new ModelRenderer[Arena.Seats];
    readonly Dictionary<int, ModelRenderer> discs = new();
    readonly ModelRenderer held, marker, nebula, gatePlasma;
    readonly ClassicWorld classic;
    readonly List<(ModelRenderer Renderer, Material[] Frames)> animated = new();
    int arrowFrame = -1;
    readonly Model[] plates;
    readonly PointLight handLight;
    readonly PointLight[] gripLights = new PointLight[Arena.Seats];
    GameObject vrRoot;
    VrHud vrHud;
    ModelRenderer pointer;
    readonly ModelRenderer[] cells;
    readonly PointLight[] cellLights;
    readonly PointLight beaconLight;
    public ArenaId Map { get; }
    public CameraComponent Camera { get; }
    public static Vector3 World( V v ) => new( v.X, v.Y, v.Z );

    public Stadium( Material deck, float fov, Course course, bool previousSkies, Model pilotModel )
    {
        Map = course.Id;
        Camera = Node( "Pilot camera" ).AddComponent<CameraComponent>();
        Camera.IsMainCamera = true;
        Camera.ZNear = 5;
        Camera.ZFar = 28000;
        Camera.FieldOfView = fov;
        Lighting( course, previousSkies );
        beaconLight = Lamp( "Beacon light", Vector3.Zero, new Color( 1.6f, 0.85f, 0.17f ), 211 );

        Material frame = null;
        if ( course.Classic is {} layout )
            classic = new ClassicWorld( root, layout.Name, World( layout.Offset ) );
        else if ( Map != ArenaId.Switchyard )
        {
            frame = Material.Load( "materials/arenas/frame.vmat" );
            if ( deck == null ) LightDecks( course );
        }
        var glow = Material.Load( "materials/arena_glow.vmat" );
        var parts = classic == null ? Coursescapes.Stage( course, course.Beacons[0] ) : ClassicMarkers( course );
        foreach ( var part in parts )
        {
            var material = part.Name == "Deck" ? deck : part.Name == "Frame" ? frame : null;
            string name = part.ClassicMaterial;
            if ( name != null )
                material = name.StartsWith( "disc_" ) && deck != null ? deck : Material.Load( $"classic/materials/{name}.vmat" );
            // Limit HDR to world markings. HUD geometry, suits and backdrops
            // also use the ordinary unlit material and retain their own tint.
            if ( part.Unlit )
                material = part.Name == "Gate plasma" ? Material.Load( "materials/gate_plasma.vmat" ) : glow;
            var renderer = Surface( part, material );
            if ( material != null && !part.Unlit ) renderer.Tint = Color.White;
            if ( part.Name == "Gate plasma" ) gatePlasma = renderer;
            if ( name != null && name.StartsWith( "anim_0" ) )
            {
                var frames = Enumerable.Range( 0, 8 )
                    .Select( n => Material.Load( $"classic/materials/anim_{n}{name[6..]}.vmat" ) ).ToArray();
                animated.Add( (renderer, frames) );
            }
            if ( !previousSkies )
            {
                renderer.Tint = part.Name switch {
                    "Frame" => new Color( 0.21f, 0.23f, 0.32f ),
                    "Trim" => new Color( 0.17f, 0.20f, 0.26f ),
                    "Recess" => new Color( 0.012f, 0.016f, 0.044f ),
                    "Launch" => new Color( 0.06f, 0.93f, 1 ),
                    _ => renderer.Tint
                };
            }
            if ( part.Name == "Beacon" ) marker = renderer;
        }
        if ( classic == null && previousSkies )
        {
            foreach ( var part in Backdrops.Build( Map ) )
                Surface( part ).RenderType = ModelRenderer.ShadowRenderType.Off;
        }
        else if ( classic == null )
        {
            nebula = Place( Nebula.Create(), "Nebula", castShadows: false );
            // Each arena opens on a different region of the same starfield.
            nebula.WorldRotation = Rotation.FromYaw( Map switch
            {
                ArenaId.Solstice => 55, ArenaId.Crucible => -58, ArenaId.Parallax => 117, _ => 180
            } );
        }
        var metal = Material.Load( "materials/plasma.vmat" );
        var discMetal = Material.Load( "materials/disc.vmat" );
        plates = Enumerable.Range( 0, 9 ).Select( i => DiscModel.Create( discMetal, i / 8f ) ).ToArray();
        cells = new ModelRenderer[course.Cells.Length];
        cellLights = new PointLight[cells.Length];
        BuildPickups( course, metal );
        BuildEffects( metal, glow );
        BuildPilots( pilotModel );
        held = Place( plates[0], "Throw", castShadows: false );
        handLight = HeldLight( held, 85 );
    }

    static IEnumerable<Part> ClassicMarkers( Course course )
    {
        var beacon = new Part( "Beacon", Palette.Gold, true );
        var at = World( course.Pads[course.Beacons[0]] );
        beacon.Ring( at + Vector3.Up * 2, 44, 5, 1.5f, 24 );
        beacon.Ring( at + Vector3.Up * 101, 40, 4, 3, 24, 0.92f );
        yield return beacon;
    }

    PointLight HeldLight( ModelRenderer disc, float radius )
    {
        var lamp = Lamp( "Held disc light", Vector3.Zero, Color.White, radius );
        lamp.GameObject.Parent = disc.GameObject;
        lamp.LocalPosition = Vector3.Zero;
        lamp.Intensity = 0.52f;
        return lamp;
    }

    GameObject Node( string name, GameObject parent = null ) =>
        new( parent ?? root, true, name ) { NetworkMode = NetworkMode.Never };

    PointLight Lamp( string name, Vector3 location, Color color, float radius )
    {
        var light = Node( name ).AddComponent<PointLight>();
        light.WorldPosition = location;
        light.LightColor = color;
        light.Radius = radius;
        light.Shadows = false;
        return light;
    }

    void LightDecks( Course course )
    {
        for ( int i = 0; i < course.Pads.Length; i++ )
        {
            var name = NeonDecks.Pattern( course, i );
            var at = World( course.Pads[i] );
            void Spill( bool red ) => Lamp( "Deck spill", at + NeonDecks.Stroke( red, course.CornerRadius ),
                NeonDecks.Spill( red ), course.Radius * 1.17f );
            if ( name == "disc_dual1" || name.StartsWith( "disc_red" ) ) Spill( true );
            if ( name == "disc_dual1" || name.StartsWith( "disc_blue" ) ) Spill( false );
        }
    }

    void Lighting( Course course, bool previousSkies )
    {
        var key = Node( "Key" ).AddComponent<DirectionalLight>();
        var fill = Node( "Skylight" ).AddComponent<AmbientLight>();
        key.Shadows = true;
        // Standard's metallic response needs a reflection source. Use the
        // engine's filtered environment map and keep the authored diffuse fill.
        var reflections = Node( "Arena reflections" ).AddComponent<EnvmapProbe>();
        reflections.Mode = EnvmapProbe.EnvmapProbeMode.CustomTexture;
        reflections.Bounds = BBox.FromPositionAndSize( Vector3.Zero, 6000 );
        reflections.Texture = Texture.Load( "textures/cubemaps/default2.vtex" );
        reflections.TintColor = Map switch
        {
            ArenaId.Solstice => new Color( 0.64f, 0.79f, 0.88f ),
            ArenaId.Crucible => new Color( 0.55f, 0.36f, 0.29f ),
            ArenaId.Parallax => new Color( 0.36f, 0.38f, 0.63f ),
            _ => new Color( 0.44f, 0.47f, 0.61f )
        };
        var bloom = Camera.GameObject.AddComponent<Bloom>();
        if ( Map == ArenaId.Switchyard )
        {
            bloom.Threshold = 0.88f;
            bloom.Strength = previousSkies ? 0.28f : 0.29f;
            bloom.Scatter = 0.46f;
        }
        else
        {
            // Keep the halo close to the HDR strokes and the sky below threshold.
            bloom.Threshold = 1.34f;
            bloom.SoftKnee = 0.32f;
            bloom.Strength = 0.86f;
            bloom.Scatter = 0.51f;
        }
        if ( course.Classic != null )
        {
            Camera.BackgroundColor = new Color( 0.008f, 0.01f, 0.035f );
            key.WorldRotation = Rotation.From( 53, 225, 0 );
            key.LightColor = new Color( 0.65f, 0.73f, 0.94f );
            fill.Color = new Color( 0.27f, 0.32f, 0.5f );
            return;
        }
        switch ( Map )
        {
            case ArenaId.Solstice:
                Camera.BackgroundColor = new Color( 0.39f, 0.73f, 0.92f );
                key.WorldRotation = Rotation.From( 35, 206, 0 );
                key.LightColor = new Color( 1.10f, 1.00f, 0.85f );
                fill.Color = new Color( 0.46f, 0.62f, 0.74f );
                foreach ( int gate in course.Gates )
                {
                    var center = World( course.GateCenter( gate ) );
                    Lamp( "Portal light", center, new Color( 1.26f, 0.18f, 2.65f ), 190 );
                }
                break;
            case ArenaId.Crucible:
                Camera.BackgroundColor = new Color( 0.24f, 0.085f, 0.093f );
                key.WorldRotation = Rotation.From( 51, -48, 0 );
                key.LightColor = new Color( 1.65f, 1.13f, 0.79f );
                fill.Color = new Color( 0.35f, 0.31f, 0.41f );
                foreach ( var drum in course.Drums )
                {
                    var p = World( drum.Center );
                    Lamp( "Furnace", p + Vector3.Up * (drum.Top + 30), new Color( 3.5f, 0.63f, 0.09f ), 401 );
                    Lamp( "Reflected heat", p * 1.65f - Vector3.Up * 68, new Color( 3.2f, 0.46f, 0.08f ), 520 );
                }
                break;
            case ArenaId.Parallax:
                Camera.BackgroundColor = new Color( 0.054f, 0.039f, 0.125f );
                key.WorldRotation = Rotation.From( 39, 137, 0 );
                key.LightColor = new Color( 0.89f, 1.24f, 1.84f );
                fill.Color = new Color( 0.37f, 0.32f, 0.58f );
                foreach ( int side in new[] { -1, 1 } )
                    Lamp( "Orbital spill", new Vector3( 416 * side, 0, 212 ), new Color( 1.2f, 0.38f, 2.6f ), 366 );
                break;
            default:
                Camera.BackgroundColor = new Color( 0.06f, 0.08f, 0.17f );
                key.WorldRotation = Rotation.From( 60, 45, 0 );
                key.LightColor = new Color( 1.3f, 1.12f, 1.04f );
                fill.Color = new Color( 0.24f, 0.31f, 0.55f );
                break;
        }
        if ( previousSkies ) return;
        Camera.BackgroundColor = new Color( 0.015f, 0.018f, 0.065f );
        key.LightColor = Map == ArenaId.Crucible
            ? new Color( 1.35f, 0.94f, 1.10f ) : new Color( 0.94f, 1.10f, 1.38f );
        fill.Color = new Color( 0.32f, 0.33f, 0.58f );
        reflections.TintColor = new Color( 0.32f, 0.35f, 0.60f );
    }

    static Model Bake( Part part, Material material )
    {
        var vertices = part.BuildVertices();
        var mesh = new Mesh( material );
        mesh.CreateBuffers( vertices );
        return Model.Builder.AddMesh( mesh ).Create();
    }

    ModelRenderer Place( Model model, string name, GameObject parent = null, bool castShadows = true )
    {
        var r = Node( name, parent ).AddComponent<ModelRenderer>();
        if ( !castShadows ) r.RenderType = ModelRenderer.ShadowRenderType.Off;
        r.Model = model;
        return r;
    }

    ModelRenderer Surface( Part part, Material material = null )
    {
        var r = Place( Bake( part, material ?? (part.Unlit ? luminous : ceramic) ), part.Name, castShadows: !part.Unlit );
        r.Tint = part.Tint;
        return r;
    }

    void BuildPilots( Model pilotModel )
    {
        var guard = new Part( "Field", Color.White );
        var rig = ClassicPilot.Build( luminous );
        guard.Ring( Vector3.Up * 15, 27, 2, 2, 16, 0.74f );
        guard.Ring( Vector3.Up * 59, 27, 2, 2, 16, 0.74f );
        var halo = Bake( guard, luminous );
        for ( int i = 0; i < Arena.Seats; ++i )
        {
            var suit = pilots[i] = Node( $"Pilot {i + 1}" );
            if ( pilotModel == null )
            {
                var skin = Node( "Shell", suit ).AddComponent<SkinnedModelRenderer>();
                skin.UseAnimGraph = false;
                skin.Model = rig.Suit;
                suits[i] = skin;
                grips[i] = Place( plates[0], "Charge", suit, false );
                gripLights[i] = HeldLight( grips[i], 119 );
            }
            else suits[i] = Place( pilotModel, "Shell", suit );
            barriers[i] = Place( halo, "Barrier", suit, castShadows: false );
            BuildLoss( i, suit, rig.Body, rig.Head );
        }
    }

    public void Draw( Frame f, int local, float yaw, float pitch, float age, VrRig vr )
    {
        float clock = f.Tick * Arena.Step + age;
        if ( f.Winner >= 0 ) age = 0;
        var course = f.Course;
        Vector3 PilotPosition( Runner pilot )
        {
            if ( age <= 0 ) return World( pilot.Pos );
            var velocity = pilot.Velocity;
            return World( course.MovePilot( pilot.Pos, ref velocity, age, out _ ) );
        }

        marker.Enabled = beaconLight.Enabled = f.HotPad >= 0;
        if ( marker.Enabled )
        {
            var target = course.Pads[f.HotPad];
            marker.WorldPosition = World( target - course.Pads[course.Beacons[0]] );
            beaconLight.WorldPosition = World( target ) + Vector3.Up * 97;
            // Model tint is normalized above 1, so drive the HDR pulse via the light.
            float pulse = MathF.Sin( clock * 5 );
            marker.Tint = (Palette.Gold * (0.91f + 0.09f * pulse)).WithAlpha( 1 );
            // Leave headroom for the sunlit porcelain and the raised orbital decks.
            float strength = Map == ArenaId.Solstice ? 0.26f : Map == ArenaId.Parallax ? 0.55f : 1;
            beaconLight.Intensity = strength * (1 + 0.18f * pulse);
        }
        for ( int i = 0; i < Arena.Seats; ++i )
        {
            var p = f.Players[i];
            var body = pilots[i];
            body.Enabled = i != local && p.Respawn <= 0;
            DrawLoss( i, f, age );
            if ( !body.Enabled ) continue;
            body.WorldPosition = PilotPosition( p ) + Vector3.Up * (p.Frozen > 0 ? 1 : 1 + MathF.Sin( clock * 5 + i ));
            body.WorldRotation = Rotation.From( p.Stun > 0 ? -13 : 0, p.Yaw, 0 );
            suits[i].Tint = Palette.Seat( f, i );
            frost[i].Enabled = p.Frozen > 0;
            if ( suits[i] is SkinnedModelRenderer skin )
            {
                ClassicPilot.Pose( skin, grips[i], p, clock );
                grips[i].Tint = DiscTint( f, i );
                gripLights[i].LightColor = grips[i].Tint;
            }
            barriers[i].Enabled = p.Guard > 0 || p.Shield > 0;
            barriers[i].Tint = p.Guard > 0 ? Palette.Gold : Palette.Ice;
            barriers[i].LocalRotation = Rotation.FromYaw( clock * 155 );
        }
        foreach ( int id in discs.Keys.ToArray() )
        {
            if ( f.Discs.Any( d => d.Id == id ) ) continue;
            discs[id].GameObject.Destroy();
            discs.Remove( id );
        }
        var self = f.Players[local];
        // The lockout is personal. Show it on the portal instead of the HUD.
        if ( gatePlasma != null )
            gatePlasma.Tint = self.GateWait > 0 ? new Color( 0.055f, 0.055f, 0.055f ) : Color.White;
        var eye = PilotPosition( self ) + Vector3.Up * Arena.Eye;
        bool spectating = self.Respawn > 0 || f.Winner >= 0;
        if ( vr != null )
        {
            // Keep the horizon and head tracking intact during a ring-out.
            if ( spectating ) eye = World( course.Pads[course.Spawns[local]] ) + Vector3.Up * Arena.Eye;
            vr.Place( eye );
        }
        var viewer = vr?.Head.Position ?? eye;
        var overview = new Vector3( -1.36f, -1.43f, 1.83f ) * course.Rim;
        var focus = Vector3.Up * 60;
        if ( vr == null && self.Respawn > 0 && f.Winner < 0 && (self.Decapitated || self.Shattered) )
            (overview, focus) = LossCamera( self );
        // Move the sphere with the viewer but never rotate it with their gaze.
        var skyCenter = spectating && vr == null ? overview : viewer;
        DrawPickups( f, skyCenter, clock );
        if ( nebula != null ) nebula.WorldPosition = skyCenter;
        classic?.Draw( skyCenter, clock );
        int frame = (int)(clock * 5) % 8;
        if ( frame != arrowFrame )
        {
            arrowFrame = frame;
            foreach ( var (renderer, frames) in animated ) renderer.MaterialOverride = frames[frame];
        }
        foreach ( var d in f.Discs )
        {
            if ( !discs.TryGetValue( d.Id, out var model ) )
            {
                discs[d.Id] = model = Place( plates[0], "Flight", castShadows: false );
                if ( d.Lethal )
                    Place( edge, "Cutting edge", model.GameObject, false ).Tint = PowerStyle.Tint( Power.Hard );
                trails[d.Id] = new Wake( this, clock );
            }
            var trail = trails[d.Id];
            int phase = d.Lethal ? plates.Length - 1 : Math.Clamp( (int)((clock - trail.Birth) * 40), 0, plates.Length - 1 );
            if ( model.Model != plates[phase] ) model.Model = plates[phase];
            model.WorldPosition = World( Flight.DisplayPosition( d, course, age ) );
            // Hide the wake before it clears the camera. VR throws leave the hand.
            var distance = (model.WorldPosition - viewer).Length;
            model.GameObject.Enabled = model.Enabled = d.Owner != local || d.Banks > 0 || distance > (vr == null ? 50 : 12);
            model.WorldRotation = Rotation.LookAt( World( d.Velocity ) ) * Rotation.FromYaw( clock * 505 ) * Rotation.FromRoll( d.Lethal ? 23 : 9 );
            var color = Palette.Seat( f, d.Owner );
            model.Tint = d.Lethal ? PowerStyle.Tint( Power.Hard ) :
                d.Banks > 0 ? Palette.Gold : d.Power == Power.None ? color : PowerStyle.Tint( d.Power );
            if ( distance > (vr == null ? 78 : 25) ) trail.Add( model.WorldPosition, clock );
            trail.Draw( clock, model, color );
        }
        foreach ( int id in trails.Keys.ToArray() )
        {
            if ( discs.ContainsKey( id ) || trails[id].Draw( clock, null, default ) ) continue;
            trails[id].Root.Destroy();
            trails.Remove( id );
        }
        DrawBursts( skyCenter );

        if ( vr != null )
        {
            DrawVr( vr, f, local, spectating, eye, clock );
            return;
        }
        if ( vrRoot != null && vrRoot.Enabled )
        {
            vrRoot.Enabled = false;
            Camera.TargetEye = StereoTargetEye.None;
            Camera.ZNear = 5;
        }
        if ( spectating )
        {
            Camera.WorldPosition = overview;
            Camera.WorldRotation = Rotation.LookAt( focus - Camera.WorldPosition );
            held.GameObject.Enabled = false;
            return;
        }

        Camera.WorldPosition = eye;
        var look = Rotation.From( pitch, yaw, 0 );
        Camera.WorldRotation = look;
        held.GameObject.Enabled = Switchyard.ShowDisc && self.Charge > 0 && f.Countdown <= 0;
        if ( !held.GameObject.Enabled ) return;
        held.Tint = DiscTint( f, local );
        handLight.LightColor = held.Tint;
        PoseDesktopDisc( eye, look, self, clock );
    }

    void PoseDesktopDisc( Vector3 eye, Rotation look, Runner pilot, float clock )
    {
        // Position the grip close to the bottom edge, three quarters across
        // the viewport. Keep the metal clear of the near plane and the rails.
        const float depth = 16;
        var size = Camera.ScreenRect.Size;
        float aspect = size.y > 0 ? MathF.Max( 1, size.x / size.y ) : 16f / 9;
        float halfWidth = MathF.Tan( Camera.FieldOfView * Arena.Rad * 0.5f );
        float halfHeight = halfWidth / aspect;
        float radius = MathF.Min( 0.46f * halfHeight, 0.30f * halfWidth );

        // Lift into a parry and settle back into the same right-hand grip.
        float lift = Math.Clamp( MathF.Min( pilot.Guard, Arena.GuardDuration - pilot.Guard ) / (Arena.GuardDuration * 0.25f), 0, 1 );
        float right = 0.53f - lift * 0.10f;
        float drop = 0.92f + 0.18f * pilot.Cooldown - lift * 0.26f + 0.009f * MathF.Sin( clock * 4 );

        // Off-axis perspective adds a diagonal of its own. Compensate the
        // roll and pitch so the visible rim stays near 30 degrees at rest.
        float roll = 30 - 0.39f * halfWidth / Arena.Rad;
        float pitch = (halfHeight - 0.28f * halfWidth) / Arena.Rad - 30 - 16 * lift;
        held.WorldPosition = eye + look * new Vector3( depth, -depth * halfWidth * right, -depth * halfHeight * drop );
        held.WorldRotation = look * Rotation.FromRoll( roll ) * Rotation.FromPitch( pitch );
        held.WorldScale = Vector3.One * (depth * radius / DiscModel.Radius);
    }

    void DrawVr( VrRig vr, Frame f, int local, bool spectating, Vector3 eye, float clock )
    {
        if ( vrRoot == null )
        {
            vrRoot = Node( "VR displays" );
            vrHud = new VrHud( vrRoot );
            var sight = new Part( "Aim", Palette.Ice, true );
            // A short line of dots marks the controller's actual firing axis.
            for ( int i = 0; i < 5; ++i )
                sight.Box( Vector3.Forward * (9 + i * 5), new( 1.5f, 0.25f, 0.25f ) );
            pointer = Place( Bake( sight, luminous ), "Throw direction", vrRoot, false );
        }
        vrRoot.Enabled = true;
        Camera.TargetEye = StereoTargetEye.Both;
        Camera.ZNear = 1;
        Camera.WorldTransform = vr.Head;
        vrHud.Draw( f, local, vr.Scores, vr.Head, vr.Left, vr.LeftTracked );

        var pilot = f.Players[local];
        bool show = vr.RightTracked && !spectating && !vr.Scores && f.Countdown <= 0;
        held.GameObject.Enabled = show && pilot.Charge > 0;
        pointer.Enabled = show;
        if ( !show ) return;

        var origin = new V( eye.x, eye.y, eye.z );
        var release = Flight.ReleasePoint( origin, vr.Command.ReleaseOffset, f.Course );
        pointer.WorldPosition = held.WorldPosition = World( release );
        pointer.WorldRotation = Rotation.From( pilot.Vertical ? vr.Command.Pitch : 0, vr.Command.Yaw, 0 );
        pointer.Tint = pilot.Charge > 0 ? Palette.Ice : Palette.Gold;
        held.Tint = DiscTint( f, local );
        handLight.LightColor = held.Tint;
        held.WorldRotation = vr.Right.Rotation * Rotation.FromYaw( clock * 100 );
        held.WorldScale = Vector3.One * 0.85f;
    }

    public void Dispose()
    {
        if ( !root.IsValid() ) return;
        // Destroy is deferred past PreRender. Remove the old light rig and
        // main camera now, before the next arena is constructed.
        root.Enabled = false;
        root.Destroy();
        plasma.Dispose();
    }
}
