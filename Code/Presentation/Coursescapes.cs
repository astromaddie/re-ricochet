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
        var patterns = new NeonDecks();
        var body = new Part( "Frame", Color.White );
        var inset = new Part( "Recess", new Color( 0.035f, 0.067f, 0.12f ) );
        var casing = new Part( "Casing", sun ? new Color( 0.03f, 0.085f, 0.09f ) :
            forge ? new Color( 0.105f, 0.045f, 0.025f ) : new Color( 0.05f, 0.035f, 0.09f ) );
        var trim = new Part( "Trim", new Color( 0.17f, 0.20f, 0.26f ) );
        var glow = new Part( "Skirt light", sun ? new Color( 0.06f, 0.92f, 0.87f ) :
            forge ? new Color( 1, 0.22f, 0.055f ) : new Color( 0.55f, 0.37f, 1 ), true );
        var orange = new Part( "Bank stripe", new Color( 1f, 0.41f, 0.12f ), true );
        var white = new Part( "Floodlights", Palette.Ivory, true );
        var gate = new Part( "Gates", Violet, true );
        var gold = new Part( "Beacon", Palette.Gold, true );
        var parts = new List<Part> { body, inset, casing, trim, glow, orange, white };
        float r = c.Radius;
        float highest = c.Pads.Max( pad => pad.Z );
        var up = Vector3.Up;

        for ( int i = 0; i < c.Pads.Length; i++ )
        {
            var p = At( c.Pads[i] );
            patterns.Deck( c, i );
            if ( i == hotPad )
            {
                gold.Ring( p + up * 1.7f, r - 10, 4, 1, sides, 0.97f );
                gold.Ring( p - up * 12, r + 0.5f, 1.5f, 4, sides );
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
        parts.AddRange( patterns.Parts );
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
        return parts.Where( part => part.Faces.Count > 0 || part.Blocks.Count > 0 );
    }
}
