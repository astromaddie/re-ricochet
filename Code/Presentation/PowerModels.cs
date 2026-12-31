namespace ReRicochet;

// Reuse the disc shader's machined metal and luminous insets. Each icon
// bakes into one draw surface, shared by all pickup sites in the arena.
internal sealed class PowerModels
{
    readonly VertexBuffer buffer = new();

    PowerModels() => buffer.Init( true );

    Model Finish( Material metal )
    {
        var mesh = new Mesh( metal );
        mesh.CreateBuffers( buffer );
        return Model.Builder.AddMesh( mesh ).Create();
    }

    void Face( float finish, Vector3 a, Vector3 b, Vector3 c, Vector3 d )
    {
        var n = Vector3.Cross( b - a, c - a ).Normal;
        var t = (b - a).Normal;
        Vertex At( Vector3 v ) => new( v, n, t, new Vector4( finish, MathF.Atan2( v.y, v.x ), 0, 0 ) );
        if ( a == d ) buffer.AddTriangle( At( a ), At( b ), At( c ) );
        else buffer.AddQuad( At( a ), At( b ), At( c ), At( d ) );
    }

    // A glowing belt with a polished lip. Spiral arms taper as they wind in.
    void Band( Vector3 center, Rotation turn, float radius, float width, float thickness, bool spiral = false )
    {
        const int steps = 28;
        Vector3 Point( int i, float across, float height )
        {
            float t = (float)i / steps;
            float r = spiral ? radius * (1 - t * 0.87f) : radius;
            float scale = spiral ? 1 - t * 0.86f : 1;
            var axis = Rotation.FromYaw( t * (spiral ? 216 : 360) ).Forward;
            return center + turn * (axis * (r - across * width * scale) + Vector3.Up * (height * thickness * scale));
        }
        for ( int i = 0; i < steps; ++i )
        {
            int j = i + 1;
            for ( int sign = -1; sign <= 1; sign += 2 )
            {
                int k = sign > 0 ? i : j, l = sign > 0 ? j : i;
                var a = Point( k, 0, sign );
                var b = Point( l, 0, sign );
                var c = Point( l, 0.26f, sign );
                var d = Point( k, 0.26f, sign );
                Face( 0.92f, a, b, c, d );
                Face( 1.92f, d, c, Point( l, 1, sign ), Point( k, 1, sign ) );
            }
            Face( 1.88f, Point( i, 0, -1 ), Point( j, 0, -1 ), Point( j, 0, 1 ), Point( i, 0, 1 ) );
            Face( 0.74f, Point( i, 1, 1 ), Point( j, 1, 1 ), Point( j, 1, -1 ), Point( i, 1, -1 ) );
        }
        if ( !spiral ) return;
        Face( 1.8f, Point( 0, 0, 1 ), Point( 0, 1, 1 ), Point( 0, 1, -1 ), Point( 0, 0, -1 ) );
        Face( 1.8f, Point( steps, 0, -1 ), Point( steps, 1, -1 ), Point( steps, 1, 1 ), Point( steps, 0, 1 ) );
    }

    // This same two-ended crystal makes the Freeze pickup, frost growing
    // around a trapped runner, and the fragments when the shell breaks.
    void Crystal( Vector3 center, Rotation turn, float size )
    {
        var top = center + turn.Up * size;
        var bottom = center - turn.Up * (size * 0.63f);
        Vector3 Edge( int i ) => center + (turn * Rotation.FromYaw( i * 60 )).Forward * (size * 0.38f);
        for ( int i = 0; i < 6; ++i )
        {
            var a = Edge( i );
            var b = Edge( i + 1 );
            Face( i % 2 == 0 ? 1.9f : 1.27f, a, b, top, a );
            Face( i % 2 == 0 ? 1.19f : 1.7f, b, a, bottom, b );
        }
    }

    // A pair of faceted arrowheads, back to back along the vertical axis.
    void Arrow( Rotation turn )
    {
        var top = turn.Up * 24;
        var left = turn.Up * 8 + turn.Left * 13;
        var right = turn.Up * 8 + turn.Right * 13;
        var inner = turn.Up * 14;
        var front = inner + turn.Forward * 7;
        var back = inner - turn.Forward * 7;
        Face( 2, front, left, top, front );
        Face( 1.46f, front, top, right, front );
        Face( 1.46f, back, top, left, back );
        Face( 2, back, right, top, back );
        Face( 0.95f, inner, left, front, inner );
        Face( 0.95f, inner, back, left, inner );
        Face( 0.95f, inner, right, back, inner );
        Face( 0.95f, inner, front, right, inner );
    }

    public static Model Pickup( Material metal, Power power )
    {
        var icon = new PowerModels();
        switch ( power )
        {
            case Power.Triple:
                for ( int i = -1; i <= 1; ++i )
                    icon.Band( Vector3.Up * (i * 12), Rotation.FromPitch( 11 + i * 8 ), 17, 6, 1.9f );
                break;
            case Power.Fast:
                for ( int i = 0; i < 4; ++i )
                    icon.Band( Vector3.Up * (10 - i * 7), Rotation.Identity, 21 - i * 4, 3, 1.4f );
                break;
            case Power.Hard:
                for ( int i = 0; i < 3; ++i )
                    icon.Band( Vector3.Zero, Rotation.FromYaw( i * 120 ), 22, 6, 1.6f, true );
                break;
            case Power.Freeze:
                icon.Crystal( Vector3.Zero, Rotation.Identity, 22 );
                for ( int i = 0; i < 5; ++i )
                {
                    var turn = Rotation.FromYaw( i * 72 );
                    icon.Crystal( turn.Forward * 14 - Vector3.Up * 6, turn * Rotation.FromPitch( 31 ), 12 );
                }
                break;
            case Power.Vertical:
                icon.Arrow( Rotation.Identity );
                icon.Arrow( Rotation.FromRoll( 180 ) );
                icon.Band( Vector3.Zero, Rotation.Identity, 9, 3, 1.5f );
                break;
        }
        return icon.Finish( metal );
    }

    public static Model Frost( Material metal, bool single )
    {
        var ice = new PowerModels();
        if ( single ) ice.Crystal( Vector3.Zero, Rotation.Identity, 1 );
        else
        {
            for ( int i = 0; i < 12; ++i )
            {
                var turn = Rotation.FromYaw( i * 137.5f );
                float z = 8 + i % 3 * 18;
                var at = turn.Forward * (z > 30 ? 15 : 10) + Vector3.Up * z;
                ice.Crystal( at, turn * Rotation.FromPitch( 16 + i % 4 * 5 ), 11 + i % 5 );
            }
        }
        return ice.Finish( metal );
    }
}
