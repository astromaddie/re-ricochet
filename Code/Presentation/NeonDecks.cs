namespace ReRicochet;

// Project the original WAD artwork once per polygon, preserving its black
// negative space. Group all patches of a given material into one mesh.
internal sealed class NeonDecks
{
    readonly Dictionary<string, Part> batches = new();
    public IEnumerable<Part> Parts => batches.Values;

    Part Patch( string name )
    {
        if ( !batches.TryGetValue( name, out var part ) )
            batches.Add( name, part = new Part( name, Color.White ) { ClassicMaterial = name } );
        return part;
    }

    public static string Pattern( Course course, int index )
    {
        if ( course.Pads[index] == System.Numerics.Vector3.Zero ) return "disc_dual1";
        bool red = course.Id switch {
            ArenaId.Solstice => course.Pads[index].X > 0 || (course.Pads[index].X == 0 && course.Pads[index].Y > 0),
            ArenaId.Crucible => course.Pads[index].Y > 0 || (course.Pads[index].Y == 0 && course.Pads[index].X < 0),
            _ => index % 2 == 0
        };
        int variant = course.Id == ArenaId.Solstice ? 1 : course.Id == ArenaId.Crucible ? 2 : 3;
        return $"disc_{(red ? "red" : "blue")}{variant}";
    }

    // These samples land on saturated strokes in all seven WAD masks. The
    // unlit backing ignores the spill, but pilots and nearby geometry catch it.
    public static Vector3 Stroke( bool red, float radius )
    {
        var uv = red ? new Vector2( 74, 137 ) : new Vector2( 194, 112 );
        return new Vector3( uv.x - 128, 128 - uv.y, 0 ) * (radius / 128) + Vector3.Up * 18;
    }

    public static Color Spill( bool red ) => red ? new Color( 1.3f, 0.032f, 0.019f ) : new Color( 0.019f, 0.15f, 1.5f );

    public void Deck( Course course, int index )
    {
        var p = Stadium.World( course.Pads[index] );
        string name = Pattern( course, index );
        var deck = Patch( name );
        int sides = course.Normals.Length;
        var down = Vector3.Down * Course.DeckDepth;
        // The pattern fills the same circular footprint on every course.
        Vector2 Uv( Vector3 v ) => new( 0.5f + v.x / (2 * course.CornerRadius), 0.5f - v.y / (2 * course.CornerRadius) );
        Vector3 Corner( int i ) =>
            Rotation.FromYaw( (i - 0.5f) * 360 / sides ).Forward * course.CornerRadius;
        for ( int i = 0; i < sides; ++i )
        {
            var a = Corner( i );
            var b = Corner( i + 1 );
            var zero = Uv( Vector3.Zero );
            deck.Faces.Add( new( p, p + a, p + b, p, zero, Uv( a ), Uv( b ), zero ) );
            var bottom = p + down;
            deck.Faces.Add( new( bottom, bottom + b, bottom + a, bottom, zero, Uv( b ), Uv( a ), zero ) );

            bool red = name == "disc_dual1" ? (a.x + b.x) * (a.y + b.y) <= 0 : name.StartsWith( "disc_red" );
            var rim = Patch( red ? "trim_red1" : "trim_blue1" );
            float u = (a - b).Length / 128;
            rim.Faces.Add( new( p + a, bottom + a, bottom + b, p + b,
                new( 0, 0 ), new( 0, 1 ), new( u, 1 ), new( u, 0 ) ) );
        }
        foreach ( var tab in course.Tabs[index] )
            Launcher( p, tab );
    }

    void Launcher( Vector3 center, LaunchTab tab )
    {
        var lane = tab.Lane;
        var axis = Stadium.World( lane.Axis );
        var side = Vector3.Cross( Vector3.Up, axis );
        Vector3 Local( float x, float y, float z ) => center + axis * x + side * y + Vector3.Up * z;
        // Carry the same UVs across the bend so the animated outline
        // stays continuous from the flat lip to the tip.
        var left = Local( tab.Root, tab.HalfBase, 0.25f );
        var right = Local( tab.Root, -tab.HalfBase, 0.25f );
        var tip = Local( lane.End, 0, tab.Lift + 0.25f );
        var down = Vector3.Down * (Course.DeckDepth + 0.25f);
        var arrow = Patch( "anim_0arrow1" );
        arrow.Faces.Add( new( right + down, left + down, tip, right + down,
            new(1,1), new(0,1), new(0.5f,0), new(1,1) ) );
        float half = tab.HalfWidth( lane.Trigger );
        float v = half / tab.HalfBase;
        var a = Local( lane.Trigger, half, 0.25f );
        var b = Local( lane.Trigger, -half, 0.25f );
        var uvA = new Vector2( (1 - v) / 2, v );
        var uvB = new Vector2( (1 + v) / 2, v );
        arrow.Faces.Add( new( left, right, b, a, new(0,1), new(1,1), uvB, uvA ) );
        arrow.Faces.Add( new( a, b, tip, a, uvA, uvB, new(0.5f,0), uvA ) );

        var trim = Patch( "anim_0square1" );
        var uv = new Vector2( 1 - v, 0 );
        trim.Faces.Add( new( right, right + down, b, right, new(0,0), new(0,1), uv, new(0,0) ) );
        trim.Faces.Add( new( b, right + down, tip, b, uv, new(0,1), new(1,0), uv ) );
        trim.Faces.Add( new( left + down, left, a, left + down, new(0,1), new(0,0), uv, new(0,1) ) );
        trim.Faces.Add( new( left + down, a, tip, left + down, new(0,1), uv, new(1,0), new(0,1) ) );
    }
}
