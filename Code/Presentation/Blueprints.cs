namespace Bankshift;

internal readonly record struct Block( Vector3 Center, Vector3 Size, Rotation Turn );

// One material and one draw surface per part. Adjacent plates are deliberately
// separated to keep the launches, void and scoring objective legible in motion.
internal sealed class Part( string name, Color tint, bool unlit = false )
{
    public readonly string Name = name;
    public readonly Color Tint = tint;
    public readonly bool Unlit = unlit;
    public readonly List<Block> Blocks = new();

    public void Box( Vector3 center, Vector3 size, float yaw = 0 ) =>
        Blocks.Add( new( center, size, Rotation.FromYaw( yaw ) ) );

    public void Ring( Vector3 center, float radius, float width, float height, int sides = 32, float fill = 1 )
    {
        float length = MathF.Tan( MathF.PI / sides ) * radius * 2 * fill;
        for ( int i = 0; i < sides; ++i )
        {
            float yaw = 360f * i / sides;
            Box( center + Rotation.FromYaw( yaw ).Forward * radius, new( width, length, height ), yaw );
        }
    }
}

internal static class Blueprints
{
    public static IEnumerable<Part> Stage( int hotPad )
    {
        var deck = new Part( "Deck", new Color( 0.32f, 0.43f, 0.60f ) );
        var hull = new Part( "Keel", Palette.Ink );
        var trim = new Part( "Edge ceramic", new Color( 0.75f, 0.82f, 0.95f ) );
        var inlay = new Part( "Inlay", new Color( 0.115f, 0.167f, 0.3f ) );
        var lane = new Part( "Launch", Palette.Ice, true );
        var accent = new Part( "Signal", new Color( 0.27f, 0.48f, 0.91f ), true );
        var wall = new Part( "Bank panels", new Color( 0.18f, 0.19f, 0.34f ) );
        var rails = new Part( "Bank stripe", new Color( 1, 0.46f, 0.32f ), true );
        var gold = new Part( "Beacon", Palette.Gold, true );
        float edge = Arena.HalfPad;

        for ( int i = 0; i < 9; ++i )
        {
            var pad = Arena.Pad( i );
            var c = new Vector3( pad.X, pad.Y, 0 );
            deck.Box( c + new Vector3( 0, 0, -5 ), new( edge * 2, edge * 2, 10 ) );
            hull.Box( c + new Vector3( 0, 0, -20 ), new( edge * 2 - 4, edge * 2 - 4, 20 ) );
            inlay.Box( c + new Vector3( 0, 0, -35 ), new( 261, 261, 12 ) );
            hull.Ring( c + new Vector3( 0, 0, -50 ), 87, 34, 24, 12 );
            lane.Ring( c + new Vector3( 0, 0, -64 ), 87, 19, 5, 24, 0.85f );
            inlay.Ring( c + new Vector3( 0, 0, 0.15f ), 48, 3, 0.3f, 32, 0.9f );
            trim.Ring( c + new Vector3( 0, 0, 0.18f ), 37, 1, 0.32f, 20, 0.75f );

            for ( int side = 0; side < 4; ++side )
            {
                float angle = side * 90;
                var rot = Rotation.FromYaw( angle );
                Vector3 At( float x, float y, float z ) => c + rot * new Vector3( x, y, z );
                accent.Box( At( edge - 1, 0, -14 ), new( 3, 208, 6 ), angle );
                trim.Box( At( edge - 3, 0, 0.28f ), new( 6, 2 * edge - 6, 0.56f ), angle );
                inlay.Box( At( edge - 18, edge - 28, 0.4f ), new( 4, 48, 0.5f ), angle );
                inlay.Box( At( edge - 28, edge - 18, 0.4f ), new( 48, 4, 0.5f ), angle );
                hull.Box( At( edge - 14, edge - 14, -17 ), new( 26, 26, 32 ), angle );
                trim.Box( At( edge - 14, edge - 14, -14 ), new( 30, 30, 14 ), angle );
                for ( int j = 0; j < 4; ++j )
                    trim.Box( At( 73, 67 + j * 6, 0.28f ), new( 12, 2, 0.45f ), angle );
            }

            foreach ( var axis in Arena.Lanes( i ) )
            {
                float angle = Arena.Heading( axis );
                var rot = Rotation.FromYaw( angle );
                inlay.Box( c + rot.Forward * 111 + Vector3.Up * 0.48f, new( 65, 104, 0.84f ), angle );
                foreach ( int sign in new[] { -1, 1 } )
                {
                    lane.Box( c + rot * new Vector3( 119, sign * 49, 1 ), new( 52, 2, 0.5f ), angle );
                    for ( int mark = 0; mark < 3; ++mark )
                        lane.Box( c + rot * new Vector3( 94 + mark * 18, sign * 16, 1.2f ),
                            new( 5, 37, 0.6f ), angle + sign * 29 );
                }
            }
        }

        // The orange stripes mark all four mathematical rebound planes.
        for ( int side = 0; side < 4; ++side )
        {
            float a = side * 90;
            var rot = Rotation.FromYaw( a );
            Vector3 At( float offset, float y, float z ) => rot * new Vector3( Arena.Boundary + offset, y, z );
            for ( int i = -4; i <= 4; ++i )
            {
                int y = i * 142;
                wall.Box( At( 7, y, 49 ), new( 14, 138, 128 ), a );
                hull.Box( At( 12, y, 129 ), new( 19, 138, 27 ), a );
                rails.Box( At( -1, y, 57 ), new( 2, 137, 3.5f ), a );
                rails.Box( At( -1, y, 105 ), new( 3, 98, 2 ), a );
                accent.Box( At( -1, y, -7 ), new( 3, 116, 2 ), a );
                for ( int m = -3; m <= 3; ++m )
                    trim.Box( At( -1, y + m * 17, 46 ), new( 2, 2, m == 0 ? 12 : 5 ), a );
            }
            hull.Box( At( 1, Arena.Boundary, 65 ), new( 32, 32, 210 ), a );
            rails.Box( At( -16, Arena.Boundary - 16, 65 ), new( 6, 6, 200 ), a );
            rails.Box( At( 5, 0, 144 ), new( 8, 1280, 3 ), a );
            accent.Box( At( 5, 0, 266 ), new( 4, 1280, 2 ), a );
            for ( int i = -2; i <= 2; ++i )
                hull.Box( At( 13, i * 315, 205 ), new( 8, 7, 127 ), a );
        }

        if ( hotPad >= 0 )
        {
            var home = Arena.Pad( hotPad );
            var c = new Vector3( home.X, home.Y, 0 );
            gold.Ring( c + Vector3.Up * 1.3f, 58, 11, 2, 32, 0.94f );
            gold.Ring( c + Vector3.Up * 1.3f, 23, 6, 2, 20 );
            gold.Ring( c + Vector3.Up * 128, 45, 4, 4, 20, 0.83f );
            for ( int side = 0; side < 4; ++side )
            {
                var r = Rotation.FromYaw( side * 90 );
                gold.Box( c + r.Forward * (edge - 3) + Vector3.Up * 1.6f, new( 7, edge * 2, 2 ), side * 90 );
                gold.Box( c + r.Forward * edge - Vector3.Up * 14, new( 4, 212, 9 ), side * 90 );
                gold.Box( c + r * new Vector3( 114, 114, 12 ), new( 7, 7, 24 ) );
            }
        }

        return new[] { deck, hull, trim, inlay, lane, accent, wall, rails, gold };
    }

    public static IEnumerable<Part> Skyline()
    {
        var towers = new Part( "Relay towers", new Color( 0.085f, 0.12f, 0.245f ), true );
        var skyline = new Part( "Horizon", new Color( 0.17f, 0.19f, 0.36f ), true );
        var lights = new Part( "Windows", new Color( 0.38f, 0.56f, 0.97f ), true );
        var sky = new Part( "Constellations", new Color( 0.91f, 0.84f, 1 ), true );
        var orbit = new Part( "Orbital", new Color( 1, 0.63f, 0.46f ), true );
        var rng = new System.Random( 81 );
        for ( int i = 0; i < 96; ++i )
        {
            float a = i * 3.75f;
            var r = Rotation.FromYaw( a );
            float height = rng.Next( 70, 540 );
            var point = r.Forward * rng.Next( 1520, 2150 );
            (i % 3 == 0 ? towers : skyline).Box( point + Vector3.Up * (height - 680), new( 125, 92, 1360 ), a );
            for ( int j = 0; j < 4; ++j )
                lights.Box( point + r * new Vector3( -63, 0, height - 22 - j * 34 ), new( 2, 53, 4 ), a );
            if ( i % 4 == 0 ) orbit.Box( point + Vector3.Up * (height + 16), new( 5, 5, 32 ) );
        }
        for ( int i = 0; i < 470; ++i )
        {
            var r = Rotation.From( rng.Next( -78, 55 ), rng.Next( 360 ), 0 );
            float size = rng.Next( 2, 8 );
            sky.Box( r.Forward * 3000, new( size, size, size ) );
        }
        orbit.Ring( Vector3.Up * 790, 2210, 7, 9, 100, 0.96f );
        lights.Ring( Vector3.Up * 745, 2200, 7, 4, 100 );
        towers.Ring( Vector3.Down * 520, 385, 270, 32, 32 );
        lights.Ring( Vector3.Down * 501, 403, 28, 9, 64, 0.89f );
        orbit.Ring( Vector3.Down * 501, 275, 9, 9, 64, 0.92f );
        return new[] { towers, skyline, lights, sky, orbit };
    }
}
