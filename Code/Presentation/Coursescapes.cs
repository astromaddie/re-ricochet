namespace ReRicochet;

// The game and preview exporter use this same geometry. Group by surface so a
// full court needs only a few renderers, regardless of the number of markings.
internal static class Coursescapes
{
    static Vector3 At( System.Numerics.Vector3 v ) => new( v.X, v.Y, v.Z );
    static readonly Color Mint = new( 0.23f, 1.0f, 0.67f );
    static readonly Color Violet = new( 0.84f, 0.35f, 1.0f );

    public static IEnumerable<Part> Stage( Course c, int hotPad )
    {
        if ( c.Id == ArenaId.Switchyard ) return Blueprints.Stage( hotPad );
        bool sun = c.Id == ArenaId.Solstice, forge = c.Id == ArenaId.Crucible;
        int sides = c.Normals.Length;
        var deck = new Part( "Deck", Color.White );
        var body = new Part( "Frame", Color.White );
        var inset = new Part( "Recess", new Color( 0.035f, 0.067f, 0.12f ) );
        var casing = new Part( "Casing", sun ? new Color( 0.08f, 0.46f, 0.49f ) :
            forge ? new Color( 0.64f, 0.21f, 0.074f ) : new Color( 0.22f, 0.16f, 0.44f ) );
        var trim = new Part( "Trim", forge ? new Color( 0.86f, 0.54f, 0.24f ) : Palette.Ivory );
        var glow = new Part( "Skirt light", sun ? new Color( 0.06f, 0.92f, 0.87f ) :
            forge ? new Color( 1, 0.22f, 0.055f ) : new Color( 0.55f, 0.37f, 1 ), true );
        var orange = new Part( "Bank stripe", new Color( 1f, 0.41f, 0.12f ), true );
        var lane = new Part( "Launch", new Color( 0.36f, 0.97f, 1 ), true );
        var white = new Part( "Floodlights", Palette.Ivory, true );
        var gate = new Part( "Gates", Violet, true );
        var gold = new Part( "Beacon", Palette.Gold, true );
        var parts = new List<Part> { deck, body, inset, casing, trim, glow, orange, lane, white };
        float r = c.Radius;
        float highest = c.Pads.Max( pad => pad.Z );
        var up = Vector3.Up;

        for ( int i = 0; i < c.Pads.Length; i++ )
        {
            var p = At( c.Pads[i] );
            deck.Prism( p, r, 8, sides );
            body.Prism( p - up * 8, r - 1, 31, sides );
            casing.Prism( p - up * 39, r - 14, 9, sides );
            inset.Prism( p - up * 48, r * 0.58f, 12, sides );
            glow.Ring( p - up * 15, r - 0.5f, 3, 5, sides, 0.89f );
            trim.Ring( p - up * 36, r, 3, 4, sides, 0.96f );
            glow.Ring( p - up * 60, r * 0.46f, 6, 4, 24, 0.8f );
            if ( p.z > 200 )
            {
                // The overhead routes are seen from below as often as from above.
                // A second ring and radial ribs mark the high decks from the floor.
                glow.Ring( p - up * 49, r * 0.81f, 4, 3, sides, 0.76f );
                int ribs = sun ? 8 : sides;
                for ( int j = 0; j < ribs; ++j )
                {
                    float yaw = j * 360f / ribs;
                    var axis = Rotation.FromYaw( yaw ).Forward;
                    trim.Box( p + axis * (r * 0.69f) - up * 50, new( r * 0.21f, 7, 6 ), yaw );
                }
            }
            inset.Ring( p + up * 0.14f, r - 5, 8, 0.28f, sides );
            casing.Ring( p + up * 0.36f, r - 5, 4, 0.24f, sides, 0.93f );
            inset.Ring( p + up * 0.2f, 42, 3, 0.4f, sides, 0.93f );
            casing.Ring( p + up * 0.25f, 32, 1.5f, 0.35f, sides, 0.88f );
            // Recessed perimeter lamps and bolted supports follow the same facets as collision.
            for ( int j = 0; j < sides; j += sun ? 3 : 1 )
            {
                float a = j * 360f / sides;
                var turn = Rotation.FromYaw( a );
                Vector3 Local( float x, float y, float z ) => p + turn * new Vector3( x, y, z );
                casing.Box( Local( r, 0, -23 ), new( 9, 25, 30 ), a );
                inset.Box( Local( r + 5, 0, -19 ), new( 2, 20, 12 ), a );
                white.Box( Local( r + 6, 0, -18 ), new( 2, 15, 5 ), a );
                inset.Box( Local( r - 3, 0, -6 ), new( 9, 25, 10 ), a );
            }
            foreach ( var route in c.Exits[i] )
            {
                float a = Arena.Heading( route.Axis );
                var turn = Rotation.FromYaw( a );
                Vector3 Local( float x, float y, float z ) =>
                    p + turn * new Vector3( route.Trigger + x, y, z );
                // Taper close forks at the angle bisector so adjacent rails
                // never cross. Keep the full trigger width for forgiving input.
                float mouth = route.Width;
                foreach ( var other in c.Exits[i] )
                {
                    if ( other.To == route.To ) continue;
                    float dot = System.Numerics.Vector3.Dot( route.Axis, other.Axis );
                    if ( dot <= 0 ) continue;
                    float slope = MathF.Sqrt( (1 - dot) / (1 + dot) );
                    mouth = MathF.Min( mouth, (route.Trigger - 9) * slope - 1 );
                }
                if ( mouth < route.Width )
                    inset.Faces.Add( new( Local( -9, -mouth, 0.95f ), Local( 47, -route.Width, 0.95f ),
                        Local( 47, route.Width, 0.95f ), Local( -9, mouth, 0.95f ),
                        new( 0, 0 ), new( 0, 1 ), new( 1, 1 ), new( 1, 0 ) ) );
                else
                    inset.Box( Local( 19, 0, 0.65f ), new( 56, route.Width * 2, 0.6f ), a );
                for ( int sign = -1; sign <= 1; sign += 2 )
                {
                    Vector3 Border( float x ) => Local( x,
                        sign * (mouth + (route.Width - mouth) * ((x + 9) / 56) - 2), 1.15f );
                    lane.Beam( Border( 2.5f ), Border( 43.5f ), 2, 0.35f );
                    for ( int m = 0; m < 3; ++m )
                        lane.Box( Local( 4 + 14 * m, sign * 10, 1.25f ),
                            new( 4.8f, 23.4f, 0.5f ), a + sign * 29 );
                }
                // One bar marks a climb, two mark a rise of at least 200 units.
                float rise = c.Pads[route.To].Z - c.Pads[i].Z;
                float width = MathF.Min( 35, mouth * 2 - 4 );
                if ( rise > 40 )
                    white.Box( Local( -6, 0, 1.2f ), new( 3, width, 0.4f ), a );
                if ( rise >= 200 )
                    white.Box( Local( -12, 0, 1.2f ), new( 3, width - 5, 0.4f ), a );
            }
            if ( i == hotPad )
            {
                gold.Ring( p + up * 1.7f, r - 4, 7, 1, sides, 0.97f );
                gold.Ring( p - up * 15, r + 2, 2, 8, sides );
                gold.Ring( p + up * 1.3f, 41, 7, 1, 24, 0.93f );
                gold.Ring( p + up * 119, 46, 4, 5, 32, 0.92f );
                gold.Ring( p + up * 130, 32, 2, 3, 24, 0.75f );
                parts.Add( gold );
            }
            if ( c.GateExit( i ) >= 0 )
            {
                var outward = p.Normal;
                var center = p + outward * (r - 21) + up * 65;
                var face = Rotation.FromPitch( 90 );
                inset.Ring3D( center, 54, 12, 14, face );
                gate.Ring3D( center, 50, 6, 17, face );
                gate.Ring3D( center, 61, 3, 13, face, 24, 0.7f );
                gate.Ring( p + up * 1, 30, 7, 1.2f, 24 );
                for ( int j = 0; j < 4; ++j )
                    gate.Box( p + outward * (44 + 12 * j) + up * 1.4f, new( 4, 38 - j * 6, 1 ) );
            }
        }
        if ( c.Gates.Length > 0 ) parts.Add( gate );
        for ( int i = 0; i < c.Cells.Length; ++i )
        {
            var p = At( c.Pads[c.Cells[i]] );
            var cell = new Part( $"Cell {i}", Mint, true );
            var core = p + up * 52;
            cell.Ring3D( core, 24, 4, 5, Rotation.FromPitch( 90 ) * Rotation.FromYaw( 45 ), 4 );
            cell.Ring3D( core, 24, 4, 5, Rotation.FromRoll( 90 ) * Rotation.FromYaw( 45 ), 4 );
            cell.Box( core, new( 12, 12, 12 ), 45 );
            cell.Ring( p + up * 8, 30, 4, 2.5f, 24, 0.8f );
            parts.Add( cell );
        }

        foreach ( var stack in c.Drums )
        {
            var p = At( stack.Center );
            float h = stack.Top;
            body.Prism( p + up * h, stack.Radius, h + 325, 16 );
            inset.Prism( p + up * (h + 1), stack.Radius - 8, 3, 16 );
            orange.Prism( p + up * (h + 2), stack.Radius - 18, 2, 16 );
            for ( int j = -4; j * 57 < h - 20; j++ )
            {
                casing.Ring( p + up * (j * 57), stack.Radius, 6, 15, 16 );
                orange.Ring( p + up * (j * 57 + 11), stack.Radius + 1, 4, 5, 16 );
            }
            trim.Ring( p + up * (h - 6), stack.Radius, 8, 11, 16 );
        }

        // Bands and open guard rails keep distant landmarks visible on all floors.
        float length = 2 * MathF.Tan( MathF.PI / c.Walls.Length ) * c.Rim;
        int segments = (int)MathF.Ceiling( length / 139 );
        float spacing = length / segments;
        float height = highest + Arena.Eye;
        int bands = (int)MathF.Ceiling( highest / 180 );
        for ( int j = 0; j < c.Walls.Length; ++j )
        {
            float a = 360f * j / c.Walls.Length;
            var turn = Rotation.FromYaw( a );
            Vector3 AtWall( float x, float y, float z ) => turn * new Vector3( c.Rim + x, y, z );
            for ( int k = 0; k < segments; ++k )
            {
                float y = (k + 0.5f) * spacing - length / 2;
                body.Box( AtWall( 8, y, 26 ), new( 16, spacing - 2, 106 ), a );
                casing.Box( AtWall( 5, y, 95 ), new( 10, spacing - 2, 27 ), a );
                orange.Box( AtWall( -1, y, 56 ), new( 3, spacing - 2, 6 ), a );
                trim.Box( AtWall( -1, y, 41 ), new( 2, spacing * 0.56f, 2 ), a );
                glow.Box( AtWall( 0, y, 4 ), new( 3, spacing * 0.81f, 3 ), a );
                if ( k % 3 == 0 )
                    body.Box( AtWall( 10, y - spacing / 2, height / 2 ), new( 11, 10, height ), a );
            }
            // Keep the highest bank stripe at eye level on the uppermost deck.
            for ( int level = 1; level <= bands; level++ )
            {
                float z = Arena.Eye + highest * level / bands;
                casing.Box( AtWall( 7, 0, z ), new( 13, length, level == bands ? 16 : 10 ), a );
                orange.Box( AtWall( -1, 0, z ), new( 3, length, 4 ), a );
            }
            trim.Box( AtWall( 3, -length / 2, height * 0.5f ), new( 14, 14, height + 50 ), a );
            white.Box( AtWall( 3, -length / 2, height + 28 ), new( 14, 14, 6 ), a );
        }
        return parts;
    }
}
