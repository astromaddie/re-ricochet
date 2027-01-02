namespace ReRicochet;

// Static BSP render geometry and the moving visual effects attached to it.
// The host owns its separate collision and trigger data.
internal sealed class ClassicWorld
{
    public sealed class WorldData
    {
        public Surface[] Surfaces { get; set; }
        public Beam[] Beams { get; set; }
        public float[][] Lights { get; set; }
    }

    public sealed class Surface
    {
        public string[] Frames { get; set; }
        public float[] Vertices { get; set; }
        public int[] Indices { get; set; }
    }

    public sealed class Beam
    {
        public float[] Start { get; set; }
        public float[] End { get; set; }
        public float[] Color { get; set; }
        public float Brightness { get; set; }
        public float Width { get; set; }
        public float Noise { get; set; }
        public float Scroll { get; set; }
    }

    readonly List<(ModelRenderer Renderer, Material[] Frames)> animated = new();
    readonly List<(LineRenderer Line, Vector3 Start, Vector3 Span, Vector3 Wave, float Rate)> beams = new();
    readonly GameObject sky;
    int lastFrame = -1;

    static Material Load( string name ) => Material.Load( $"classic/materials/{name}.vmat" );
    static Vector3 Point( float[] v, int i = 0 ) => new( v[i], v[i+1], v[i+2] );

    public ClassicWorld( GameObject parent, string map, Vector3 offset )
    {
        var data = FileSystem.Mounted.ReadJson<WorldData>( $"classic/{map}.json" );
        GameObject Node( string name ) => new( parent, true, name ) { NetworkMode = NetworkMode.Never };
        foreach ( var surface in data.Surfaces )
        {
            var frames = surface.Frames.Select( Load ).ToArray();
            var buffer = new VertexBuffer();
            buffer.Init( true );
            var v = surface.Vertices;
            for ( int i = 0; i < v.Length; i += 12 )
            {
                var tangent = Point( v, i + 6 );
                buffer.Add( new Vertex( Point( v, i ) - offset, Point( v, i + 3 ), tangent,
                    new Vector4( v[i+10], v[i+11], 0, 0 ) ) { Tangent = new Vector4( tangent, v[i+9] ) } );
            }
            foreach ( int index in surface.Indices ) buffer.AddRawIndex( index );
            var mesh = new Mesh( frames[0] );
            mesh.CreateBuffers( buffer );
            var renderer = Node( surface.Frames[0] ).AddComponent<ModelRenderer>();
            renderer.Model = Model.Builder.AddMesh( mesh ).Create();
            if ( frames.Length > 1 ) animated.Add( (renderer, frames) );
        }

        foreach ( var source in data.Lights )
        {
            var light = Node( "Deck spill" ).AddComponent<PointLight>();
            light.LocalPosition = Point( source ) - offset;
            light.Shadows = false;
            light.Radius = 150;
            light.LightColor = NeonDecks.Spill( source[3] > 0 );
        }
        foreach ( var source in data.Beams )
        {
            // The original beam sprite lives outside the Ricochet archive.
            // Use additive camera-facing ribbons at the BSP's actual endpoints.
            var line = Node( "Arena beam" ).AddComponent<LineRenderer>();
            line.UseVectorPoints = true;
            line.Face = SceneLineObject.FaceMode.Camera;
            line.VectorPoints = new List<Vector3>( 13 );
            line.CastShadows = false;
            line.Opaque = false;
            line.Additive = true;
            line.Width = source.Width;
            var rgb = source.Color;
            // The additive line shader linearises vertex RGB before blending.
            // Lift the coloured beams above bloom while keeping the BSP alpha.
            const float beam = 2.55f / 255;
            line.Color = new Color( rgb[0] * beam, rgb[1] * beam, rgb[2] * beam, source.Brightness / 255 );
            var span = Point( source.End ) - Point( source.Start );
            var wave = Rotation.LookAt( span ).Right * source.Noise;
            beams.Add( (line, Point( source.Start ) - offset, span, wave, source.Scroll * 0.35f) );
        }

        sky = Node( "Disc sky" );
        var backdrop = sky.AddComponent<ModelRenderer>();
        backdrop.RenderType = ModelRenderer.ShadowRenderType.Off;
        backdrop.Model = SkyModel();
    }

    static Model SkyModel()
    {
        var model = Model.Builder;
        // GoldSrc's six faces, with U pointing right and V pointing down
        // in each image. Sample the centers of the edge texels at the seams.
        void Face( string name, Vector3 outward, Vector3 right, Vector3 down )
        {
            const float inset = 0.5f / 256;
            Vertex Corner( int x, int y ) => new( (outward + right * x + down * y) * 10000,
                -outward, right, new Vector4( x < 0 ? inset : 1 - inset, y < 0 ? inset : 1 - inset, 0, 0 ) );
            var buffer = new VertexBuffer();
            buffer.Init( true );
            buffer.AddQuad( Corner( -1, -1 ), Corner( -1, 1 ), Corner( 1, 1 ), Corner( 1, -1 ) );
            var mesh = new Mesh( Load( name ) );
            mesh.CreateBuffers( buffer );
            model.AddMesh( mesh );
        }
        Face( "discrt", Vector3.Forward, Vector3.Right, Vector3.Down );
        Face( "disclf", Vector3.Backward, Vector3.Left, Vector3.Down );
        Face( "discbk", Vector3.Left, Vector3.Forward, Vector3.Down );
        Face( "discft", Vector3.Right, Vector3.Backward, Vector3.Down );
        Face( "discup", Vector3.Up, Vector3.Right, Vector3.Forward );
        Face( "discdn", Vector3.Down, Vector3.Right, Vector3.Backward );
        return model.Create();
    }

    public void Draw( Vector3 viewer, float clock )
    {
        sky.WorldPosition = viewer;
        int frame = Math.Max( 0, (int)(clock * 5) );
        if ( frame != lastFrame )
        {
            lastFrame = frame;
            foreach ( var (renderer, frames) in animated )
                renderer.MaterialOverride = frames[frame % frames.Length];
        }
        foreach ( var (line, start, span, wave, rate) in beams )
        {
            var points = line.VectorPoints;
            points.Clear();
            points.Add( start );
            for ( int i = 1; i < 12; ++i )
            {
                float t = i / 12f;
                float jitter = MathF.Sin( rate * clock + 27 * t + start.x );
                points.Add( start + span * t + wave * jitter );
            }
            points.Add( start + span );
        }
    }
}
