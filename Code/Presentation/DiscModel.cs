namespace ReRicochet;

// The supplied disc.mdl and p_disc.mdl share a sixteen-sided annulus and
// eight moving points. Rebuild their profile with a machined bevel and a
// narrow luminous insert. UV.x selects a finish, UV.y follows the spin.
internal static class DiscModel
{
    public const float Radius = 6.68f;

    public static Model Create( Material metal, float open )
    {
        var buffer = new VertexBuffer();
        buffer.Init( true );
        Vector3 Polar( float radius, float degrees, float z ) =>
            Rotation.FromYaw( degrees ).Forward * radius + Vector3.Up * z;

        void Face( Vector3 a, Vector3 b, Vector3 c, Vector3 d, float finish, float angle )
        {
            var normal = Vector3.Cross( b - a, c - a ).Normal;
            var tangent = (b - a).Normal;
            Vertex Point( Vector3 v )
            {
                float yaw = MathF.Atan2( v.y, v.x );
                if ( yaw < angle - MathF.PI ) yaw += 2 * MathF.PI;
                return new Vertex( v, normal, tangent, new Vector4( finish, yaw, 0, 0 ) );
            }
            if ( a == d ) buffer.AddTriangle( Point( a ), Point( b ), Point( c ) );
            else buffer.AddQuad( Point( a ), Point( b ), Point( c ), Point( d ) );
        }

        // Revolve the section around the open grip. The slightly thicker
        // edge keeps a level shot visible at eye height across a full court.
        (float Radius, float Height, float Finish)[] profile = [
            (4.03f, -0.15f, 0.28f), (4.03f, 0.15f, 0.96f), (4.18f, 0.26f, 0.12f),
            (4.36f, 0.26f, 1.84f), (4.48f, 0.26f, 0.03f), (4.63f, 0.26f, 0.9f),
            (4.76f, 0.31f, 0.69f), (5.58f, 0.31f, 0.95f), (5.74f, 0.23f, 0.02f),
            (5.9f, 0.23f, 2), (6.36f, 0.23f, 0.06f), (6.49f, 0.23f, 1),
            (Radius, 0.1f, 1.82f), (Radius, -0.1f, 1), (6.49f, -0.23f, 0.06f),
            (6.36f, -0.23f, 2), (5.9f, -0.23f, 0.02f), (5.74f, -0.23f, 0.96f),
            (5.58f, -0.3f, 0.6f), (4.63f, -0.3f, 0.04f), (4.48f, -0.25f, 1.84f),
            (4.36f, -0.25f, 0.09f), (4.18f, -0.25f, 0.84f)
        ];
        for ( int i = 0; i < 16; ++i )
        {
            float start = i * 22.5f;
            float end = start + 22.5f;
            float angle = start * Arena.Rad;
            for ( int j = 0; j < profile.Length; ++j )
            {
                var a = profile[j];
                var b = profile[(j + 1) % profile.Length];
                Face( Polar( a.Radius, start, a.Height ), Polar( b.Radius, start, b.Height ),
                    Polar( b.Radius, end, b.Height ), Polar( a.Radius, end, a.Height ), a.Finish, angle );
            }
            if ( open <= 0 || i % 2 != 0 ) continue;
            var left = Polar( 6.56f, start, 0 );
            var right = Polar( 6.56f, end, 0 );
            var tip = Polar( 7.65f + 4.18f * open, start + 5.3f + 1.1f * open, 0 );
            var ridge = (left + right) * 0.5f;
            foreach ( int sign in new[] { 1, -1 } )
            {
                var spine = ridge + Vector3.Up * (0.19f * sign);
                var a = sign > 0 ? left : right;
                var b = sign > 0 ? right : left;
                Face( a, tip, spine, a, sign > 0 ? 1.74f : 0.55f, angle );
                Face( spine, tip, b, spine, sign > 0 ? 0.55f : 1.74f, angle );
            }
        }
        var mesh = new Mesh( metal );
        mesh.CreateBuffers( buffer );
        return Model.Builder.AddMesh( mesh ).Create();
    }
}
