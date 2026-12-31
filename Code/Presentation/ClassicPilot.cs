namespace ReRicochet;

// The source OBJ is a static T-pose. The bind positions and two-weight skin
// use the same joint order as tools/player/convert.py.
internal sealed class ClassicPilot
{
    public Surface[] Surfaces { get; set; }

    public sealed class Surface
    {
        public string Material { get; set; }
        public float[] Vertices { get; set; }
        public int[] Indices { get; set; }
    }

    struct SkinVertex
    {
        [VertexLayout.Position] public Vector3 Position;
        [VertexLayout.Normal] public Vector3 Normal;
        [VertexLayout.Tangent] public Vector4 Tangent;
        [VertexLayout.TexCoord] public Vector2 UV;
        [VertexLayout.Color] public Color32 Color;
        [VertexLayout.BlendIndices] public Color32 Bones;
        [VertexLayout.BlendWeight] public Color32 Weights;
    }

    // Imported joint coordinates in the original Y-up reference frame.
    static Vector3 Joint( float x, float y, float z ) =>
        new Vector3( z - 2, x, y + 0.41f ) * (74f / 78.92f);

    static readonly Vector3 Shoulder = Joint( 8.6f, 63.1f, 0.85f );
    static readonly Vector3 Elbow = Joint( 19.7f, 62.3f, -0.65f );
    static readonly Vector3 Hip = Joint( 4.8f, 37, 2.45f );
    static readonly Vector3 Knee = Joint( 5.6f, 22.7f, 3.25f );
    static readonly Vector3 Head = Joint( 0, 67.6f, 1.6f );
    public static readonly Vector3 HeadCenter = Joint( 0, 73, 3 );
    static Vector3 Side( Vector3 p, int sign ) => new( p.x, p.y * sign, p.z );

    const int Stride = 11;
    static Vector3 Tangent( Vector3 normal ) =>
        Vector3.Cross( MathF.Abs( normal.z ) > 0.95f ? Vector3.Forward : Vector3.Up, normal ).Normal;

    public static (Model Suit, Model Body, Model Head) Build( Material signal )
    {
        var source = FileSystem.Mounted.ReadJson<ClassicPilot>( "models/ricochet/player.json" );
        return (source.Suit( null ), source.Suit( signal ), source.DetachedHead( signal ));
    }

    // All head triangles are rigid on joint 9. Recenter them for a separate
    // tumbling model with its own culling bounds. Seal both sides of the cut
    // with the existing neck surface, facing down here and up on the suit.
    Model DetachedHead( Material signal )
    {
        var builder = Model.Builder;
        foreach ( var surface in Surfaces )
        {
            bool seal = surface.Material == "neckmeat";
            if ( !seal && surface.Material != "head" ) continue;
            var buffer = new VertexBuffer();
            buffer.Init( true );
            var data = surface.Vertices;
            for ( int j = 0; j < data.Length; j += Stride )
            {
                var pos = new Vector3( data[j], data[j+1], data[j+2] ) - HeadCenter;
                var normal = new Vector3( data[j+3], data[j+4], data[j+5] ) * (seal ? -1 : 1);
                buffer.Add( new Vertex( pos, normal, Tangent( normal ), new Vector4( data[j+6], data[j+7], 0, 0 ) ) );
            }
            var indices = surface.Indices;
            for ( int i = 0; i < indices.Length; ++i )
                buffer.AddRawIndex( indices[seal ? indices.Length - 1 - i : i] );
            var mesh = new Mesh( seal ? signal : Material.Load( "materials/players/ricochet/head.vmat" ) );
            mesh.CreateBuffers( buffer );
            builder.AddMesh( mesh );
        }
        return builder.Create();
    }

    Model Suit( Material seal )
    {
        var builder = Model.Builder;
        // Explicit local bounds keep raised arms and the head in the frustum.
        var limb = BBox.FromPositionAndSize( Vector3.Zero, 42 );
        builder.AddBone( "root", Vector3.Zero, Rotation.Identity,
            new BBox( new Vector3( -12, -14, 0 ), new Vector3( 12, 14, 74 ) ) );
        void Pair( string first, string second, Vector3 a, Vector3 b, int sign )
        {
            builder.AddBone( first, Side( a, sign ), Rotation.Identity, limb, "root" );
            // Poses already solve the second joint in model space. Keep both
            // pivots relative to the root for the runtime skinning palette.
            builder.AddBone( second, Side( b, sign ), Rotation.Identity, limb, "root" );
        }
        Pair( "arm_r", "forearm_r", Shoulder, Elbow, -1 );
        Pair( "arm_l", "forearm_l", Shoulder, Elbow, 1 );
        Pair( "thigh_r", "shin_r", Hip, Knee, -1 );
        Pair( "thigh_l", "shin_l", Hip, Knee, 1 );
        builder.AddBone( "head", Head, Rotation.Identity, limb, "root" );

        foreach ( var surface in Surfaces )
        {
            if ( seal != null && surface.Material == "head" ) continue;
            var data = surface.Vertices;
            var vertices = new SkinVertex[data.Length / Stride];
            for ( int i = 0; i < vertices.Length; i++ )
            {
                int j = i * Stride;
                var normal = new Vector3( data[j+3], data[j+4], data[j+5] );
                var tangent = Tangent( normal );
                byte weight = (byte)MathF.Round( data[j+10] * 255 );
                vertices[i] = new SkinVertex
                {
                    Position = new( data[j], data[j+1], data[j+2] ),
                    Normal = normal,
                    Tangent = new( tangent.x, tangent.y, tangent.z, -1 ),
                    UV = new( data[j+6], data[j+7] ),
                    Color = Color32.White,
                    Bones = new( (byte)data[j+8], (byte)data[j+9], 0, 0 ),
                    Weights = new( (byte)(255 - weight), weight, 0, 0 )
                };
            }
            var mesh = new Mesh( seal != null && surface.Material == "neckmeat" ? seal
                : Material.Load( $"materials/players/ricochet/{surface.Material}.vmat" ) );
            mesh.CreateVertexBuffer( vertices.Length, vertices );
            mesh.CreateIndexBuffer( surface.Indices.Length, surface.Indices );
            mesh.Bounds = new BBox( new Vector3( -12, -38, 0 ), new Vector3( 12, 38, 75 ) );
            builder.AddMesh( mesh );
        }
        return builder.Create();
    }

    public static void Pose( SkinnedModelRenderer skin, ModelRenderer disc, Runner p, float clock )
    {
        // The engine applies scene-model bone overrides before the world transform.
        void Set( string bone, Vector3 point, Rotation rotation ) =>
            skin.TrySetBoneTransform( bone, new Transform( point, rotation ) );

        bool fallen = disc == null;
        float stride = fallen || p.Frozen > 0 ? 0 :
            Math.Clamp( MathF.Sqrt( p.Velocity.X * p.Velocity.X + p.Velocity.Y * p.Velocity.Y ) / 270, 0, 1 );
        bool air = MathF.Abs( p.Velocity.Z ) > 1;
        float step = air ? 0.76f : MathF.Sin( clock * 13 ) * stride;
        float pitch = Math.Clamp( p.Pitch, -50, 55 );
        Set( "head", Head, Rotation.FromPitch( pitch * 0.7f ) );

        // Bend each forearm in the upper arm's frame to keep the wrist roll
        // continuous through release. Only the throwing arm follows aim.
        for ( int sign = -1; sign <= 1; sign += 2 )
        {
            bool right = sign < 0;
            float extend = right && !fallen ? Math.Clamp( (p.Cooldown - 0.09f) / 0.15f, 0, 1 ) : 0;
            float guard = !fallen && p.Guard > 0 ? 1 : 0;
            var axis = Vector3.Left * sign;
            var upper = new Vector3( 0.08f - sign * step * 0.28f + guard * 0.47f, sign * 0.43f, -0.9f );
            var lower = new Vector3( 1, -sign * (0.22f + guard * 0.48f), (right ? 0.11f : -0.46f) + guard * 0.87f );
            if ( fallen )
            {
                upper = new Vector3( 0, sign * 0.64f, -0.7f );
                lower = new Vector3( 0.27f, sign * 0.1f, -0.92f );
            }
            var aim = Rotation.FromPitch( p.Vertical ? pitch : 0 ).Forward;
            upper = Vector3.Lerp( upper, aim + axis * 0.14f, extend );
            lower = Vector3.Lerp( lower, aim - axis * 0.09f, extend );
            var arm = Rotation.FromToRotation( axis, upper.Normal );
            var forearm = Rotation.FromToRotation( upper.Normal, lower.Normal ) * arm;
            var shoulder = Side( Shoulder, sign );
            var elbow = shoulder + arm * Side( Elbow - Shoulder, sign );
            Set( right ? "arm_r" : "arm_l", shoulder, arm );
            Set( right ? "forearm_r" : "forearm_l", elbow, forearm );

            var hip = Side( Hip, sign );
            float swing = sign * (6 + 23 * step);
            var thigh = Rotation.From( -11 - swing, 0, sign * 6 );
            var shin = Rotation.From( 7 - swing * 0.68f + (air ? 16 : 0), 0, sign * 3 );
            Set( right ? "thigh_r" : "thigh_l", hip, thigh );
            Set( right ? "shin_r" : "shin_l", hip + thigh * Side( Knee - Hip, sign ), shin );

            if ( !right || fallen ) continue;
            // Rest the inside rim on the fingers. Tilt the face towards the
            // opponent and spin about the disc's local axis, keeping the tilt.
            disc.GameObject.Enabled = p.Charge > 0 && extend == 0;
            var hand = elbow + forearm * (Joint( -34, 61, -0.9f ) - Side( Elbow, sign ));
            var tilt = Rotation.From( guard > 0 ? 78 : 49, -16, 0 );
            disc.LocalPosition = hand + tilt.Right * 5.7f + Vector3.Up * 1.1f;
            disc.LocalRotation = tilt * Rotation.FromYaw( clock * 90 );
            disc.Tint = guard > 0 ? Palette.Gold : skin.Tint;
        }
    }
}
