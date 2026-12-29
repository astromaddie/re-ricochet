using V = System.Numerics.Vector3;

namespace Bankshift;

// Locally constructed scenery and moving models never become network entities.
internal sealed class Stadium : IDisposable
{
    readonly GameObject root = new( "Switchyard view" ) { NetworkMode = NetworkMode.Never };
    readonly Material ceramic = Material.Load( "materials/default/white.vmat" );
    readonly Material luminous = Material.Load( "materials/signal.vmat" );
    readonly GameObject[] pilots = new GameObject[Arena.Seats];
    readonly ModelRenderer[] barriers = new ModelRenderer[Arena.Seats];
    readonly Dictionary<int, ModelRenderer> discs = new();
    readonly Dictionary<int, ModelRenderer> trails = new();
    readonly ModelRenderer held, marker;
    readonly Model plate, ribbon;
    public CameraComponent Camera { get; }
    public static Vector3 World( V v ) => new( v.X, v.Y, v.Z );

    public Stadium( Material deck, float fov )
    {
        Camera = Node( "Pilot camera" ).AddComponent<CameraComponent>();
        Camera.IsMainCamera = true;
        Camera.BackgroundColor = new Color( 0.06f, 0.08f, 0.17f );
        Camera.ZNear = 1.1f;
        Camera.ZFar = 6000;
        Camera.FieldOfView = fov;

        foreach ( var part in Blueprints.Stage( 4 ).Concat( Blueprints.Skyline() ) )
        {
            bool useDeck = deck != null && part.Name == "Deck";
            var renderer = Surface( part, useDeck ? deck : null );
            if ( useDeck ) renderer.Tint = Color.White;
            if ( part.Name == "Beacon" ) marker = renderer;
        }
        BuildPilots();
        var disc = new Part( "Disc", Color.White, true );
        disc.Ring( Vector3.Zero, 10, 3.5f, 2.75f, 24 );
        disc.Ring( Vector3.Zero, 5.7f, 1.4f, 2, 12, 0.75f );
        disc.Box( Vector3.Forward * 8, new( 6, 3, 3 ) );
        plate = Bake( disc, luminous );
        held = Place( plate, "Throw" );
        var line = new Part( "Wake", Color.White, true );
        for ( int i = 0; i < 5; ++i )
            line.Box( Vector3.Backward * (12 + i * 10), new( 8, 9 - i * 1.6f, 1.2f ) );
        ribbon = Bake( line, luminous );
    }

    GameObject Node( string name, GameObject parent = null ) =>
        new( parent ?? root, true, name ) { NetworkMode = NetworkMode.Never };

    static Model Bake( Part part, Material material )
    {
        var vertices = new VertexBuffer();
        vertices.Init( true );
        foreach ( var b in part.Blocks )
            vertices.AddCube( b.Center, b.Size, b.Turn, Color32.White );
        var mesh = new Mesh( material );
        mesh.CreateBuffers( vertices );
        return Model.Builder.AddMesh( mesh ).Create();
    }

    ModelRenderer Place( Model model, string name, GameObject parent = null )
    {
        var r = Node( name, parent ).AddComponent<ModelRenderer>();
        r.Model = model;
        return r;
    }

    ModelRenderer Surface( Part part, Material material = null )
    {
        var r = Place( Bake( part, material ?? (part.Unlit ? luminous : ceramic) ), part.Name );
        r.Tint = part.Tint;
        return r;
    }

    void BuildPilots()
    {
        // Faceted hover suits. The lower jets leave the floor visible around
        // each pilot. Their face strip and shoulder fins indicate facing.
        var shell = new Part( "Suit", Color.White );
        var joint = new Part( "Undersuit", Palette.Ink );
        var light = new Part( "Optics", Color.White );
        var guard = new Part( "Field", Color.White );
        joint.Box( new( 0, 0, 37 ), new( 16, 22, 32 ) );
        joint.Box( new( 0, 0, 61 ), new( 20, 22, 18 ) );
        shell.Box( new( 2, 0, 43 ), new( 19, 26, 17 ) );
        shell.Box( new( -2, 0, 69 ), new( 21, 24, 6 ) );
        shell.Box( new( -7, 0, 58 ), new( 11, 24, 16 ) );
        light.Box( new( 10.5f, 0, 62 ), new( 2, 16, 3 ) );
        light.Box( new( -12.5f, 0, 45 ), new( 3, 7, 18 ) );
        joint.Box( new( -9, 0, 44 ), new( 7, 16, 22 ) );
        foreach ( int s in new[] { -1, 1 } )
        {
            shell.Box( new( 0, s * 16, 46 ), new( 13, 8, 10 ) );
            joint.Box( new( 4, s * 16, 37 ), new( 10, 7, 15 ) );
            shell.Box( new( 11, s * 15, 33 ), new( 13, 8, 8 ) );
            shell.Box( new( -1, s * 7, 20 ), new( 12, 10, 18 ) );
            joint.Box( new( -1, s * 7, 10 ), new( 13, 11, 5 ) );
            light.Box( new( -1, s * 7, 6 ), new( 9, 7, 3 ) );
            light.Box( new( -1, s * 16, 52 ), new( 9, 6, 1 ) );
        }
        guard.Ring( Vector3.Up * 15, 27, 2, 2, 16, 0.74f );
        guard.Ring( Vector3.Up * 59, 27, 2, 2, 16, 0.74f );
        var chassis = Bake( shell, ceramic );
        var black = Bake( joint, ceramic );
        var visor = Bake( light, luminous );
        var halo = Bake( guard, luminous );
        for ( int i = 0; i < Arena.Seats; ++i )
        {
            var suit = pilots[i] = Node( $"Pilot {i + 1}" );
            Place( chassis, "Shell", suit ).Tint = Palette.Seat( i );
            Place( black, "Frame", suit ).Tint = Palette.Ink;
            Place( visor, "Optics", suit ).Tint = Palette.Ivory;
            barriers[i] = Place( halo, "Barrier", suit );
        }
    }

    public void Draw( Frame f, int local, float yaw, float pitch, float age )
    {
        float clock = f.Tick * Arena.Step + age;
        if ( f.Winner >= 0 ) age = 0;
        marker.Enabled = f.HotPad >= 0;
        if ( marker.Enabled )
        {
            marker.WorldPosition = World( Arena.Pad( f.HotPad ) );
            marker.Tint = Palette.Gold * (1.05f + MathF.Sin( clock * 5 ) * 0.18f);
        }
        for ( int i = 0; i < Arena.Seats; ++i )
        {
            var p = f.Players[i];
            var body = pilots[i];
            body.Enabled = i != local && p.Respawn <= 0;
            if ( !body.Enabled ) continue;
            body.WorldPosition = World( p.Pos + p.Velocity * age ) + Vector3.Up * (1 + MathF.Sin( clock * 5 + i ));
            body.WorldRotation = Rotation.From( p.Stun > 0 ? -13 : 0, p.Yaw, 0 );
            barriers[i].Enabled = p.Guard > 0 || p.Shield > 0;
            barriers[i].Tint = p.Guard > 0 ? Palette.Gold : Palette.Ice;
            barriers[i].LocalRotation = Rotation.FromYaw( clock * 155 );
        }
        foreach ( int id in discs.Keys.ToArray() )
        {
            if ( f.Discs.Any( d => d.Id == id ) ) continue;
            discs[id].GameObject.Destroy();
            trails[id].GameObject.Destroy();
            discs.Remove( id );
            trails.Remove( id );
        }
        foreach ( var d in f.Discs )
        {
            if ( !discs.TryGetValue( d.Id, out var model ) )
            {
                discs[d.Id] = model = Place( plate, "Flight" );
                trails[d.Id] = Place( ribbon, "Wake" );
            }
            var trail = trails[d.Id];
            model.WorldPosition = trail.WorldPosition = World( d.Pos + d.Velocity * age );
            trail.WorldRotation = Rotation.LookAt( World( d.Velocity ) );
            model.WorldRotation = trail.WorldRotation * Rotation.FromYaw( clock * 600 );
            model.Tint = d.Banks > 0 ? Palette.Gold : Palette.Ivory;
            trail.Tint = Palette.Seat( d.Owner );
        }

        var self = f.Players[local];
        if ( self.Respawn > 0 || f.Winner >= 0 )
        {
            Camera.WorldPosition = new Vector3( -680, -720, 850 );
            Camera.WorldRotation = Rotation.LookAt( -Camera.WorldPosition );
            held.Enabled = false;
            return;
        }

        Camera.WorldPosition = World( self.Pos + self.Velocity * age ) + Vector3.Up * Arena.Eye;
        var look = Rotation.From( pitch, yaw, 0 );
        Camera.WorldRotation = look;
        held.Enabled = self.Charge > 0;
        held.Tint = self.Guard > 0 ? Palette.Gold : Palette.Seat( local );
        held.WorldPosition = Camera.WorldPosition + look * new Vector3( 23, -13, -8 + MathF.Sin( clock * 4 ) * 0.3f - 12 * self.Cooldown );
        held.WorldRotation = look * Rotation.FromRoll( self.Guard > 0 ? 65 : 12 ) * Rotation.FromYaw( clock * 175 );
        held.WorldScale = Vector3.One * 0.47f;
    }

    public void Dispose()
    {
        if ( root.IsValid() ) root.Destroy();
    }
}
