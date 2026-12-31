namespace ReRicochet;

internal static class Nebula
{
    const float Radius = 16000;
    const int Slices = 128, Bands = 64, Stride = Slices + 1;

    public static Model Create()
    {
        var vertices = new VertexBuffer();
        vertices.Init( true );

        void Triangle( int a, int b, int c )
        {
            vertices.AddRawIndex( a );
            vertices.AddRawIndex( b );
            vertices.AddRawIndex( c );
        }

        // Longitude runs from +X toward +Y. Use identical positions on
        // either side of the seam, with separate U coordinates of 0 and 1.
        for ( int y = 1; y < Bands; ++y )
        {
            float v = (float)y / Bands;
            float r = MathF.Sin( MathF.PI * v );
            float z = MathF.Cos( MathF.PI * v );
            for ( int x = 0; x <= Slices; ++x )
            {
                float u = (float)x / Slices;
                float angle = x == Slices ? 0 : 2 * MathF.PI * u;
                float c = MathF.Cos( angle ), s = MathF.Sin( angle );
                var direction = new Vector3( r * c, r * s, z );
                vertices.Add( new Vertex( direction * Radius, -direction,
                    new Vector3( -s, c, 0 ), new Vector4( u, v, 0, 0 ) ) );

                if ( y == 1 || x == 0 ) continue;
                int end = (y - 1) * Stride + x;
                int start = end - Stride - 1;
                Triangle( start, start + 1, end );
                Triangle( start, end, end - 1 );
            }
        }

        // Each cap triangle has its own pole vertex at the slice's midpoint
        // longitude, keeping interpolation local even across the seam.
        const int lastRing = (Bands - 2) * Stride;
        for ( int x = 0; x < Slices; ++x )
        {
            float u = (x + 0.5f) / Slices;
            float angle = 2 * MathF.PI * u;
            var tangent = new Vector3( -MathF.Sin( angle ), MathF.Cos( angle ), 0 );
            int north = lastRing + Stride + x * 2;
            vertices.Add( new Vertex( Vector3.Up * Radius, Vector3.Down, tangent, new Vector4( u, 0, 0, 0 ) ) );
            vertices.Add( new Vertex( Vector3.Down * Radius, Vector3.Up, tangent, new Vector4( u, 1, 0, 0 ) ) );
            Triangle( north, x + 1, x );
            Triangle( lastRing + x, lastRing + x + 1, north + 1 );
        }

        var mesh = new Mesh( Material.Load( "materials/nebula.vmat" ) );
        mesh.CreateBuffers( vertices );
        return Model.Builder.AddMesh( mesh ).Create();
    }
}
