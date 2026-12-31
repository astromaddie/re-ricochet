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

    public void Deck( Course course, int index, Part casing, Part climb )
    {
        var p = Stadium.World( course.Pads[index] );
        string name = Pattern( course, index );
        var deck = Patch( name );
        float r = course.Radius;
        int sides = course.Normals.Length;
        var up = Vector3.Up;
        var down = Vector3.Down * 48;
        // The hexagons have longer corners than the original circular pads.
        // Fit the complete pattern inside the apothem and wrap only black texels.
        float scale = course.Id == ArenaId.Crucible ? 0.93f : 1f;
        Vector2 Uv( Vector3 v ) => new( 0.5f + v.x * scale / (2 * r), 0.5f - v.y * scale / (2 * r) );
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
            void Stripe( float z, float depth )
            {
                var top = p - up * z;
                var low = top - up * depth;
                rim.Faces.Add( new( top + a, low + a, low + b, top + b,
                    new( 0, 0 ), new( 0, 1 ), new( u, 1 ), new( u, 0 ) ) );
            }
            Stripe( 0, 15 );
            Stripe( 39, 9 );
        }
        casing.Prism( p - up * 15, r, 24, sides );
        foreach ( var tab in course.Tabs[index] )
            Launcher( p, tab, course.Pads[tab.Lane.To].Z - p.z, casing, climb );
    }

    void Launcher( Vector3 center, LaunchTab tab, float rise, Part casing, Part climb )
    {
        var lane = tab.Lane;
        var axis = Stadium.World( lane.Axis );
        var side = Vector3.Cross( Vector3.Up, axis );
        Vector3 Local( float x, float y, float z ) => center + axis * x + side * y + Vector3.Up * z;
        var left = Local( tab.Root, LaunchTab.HalfBase, -0.25f );
        var right = Local( tab.Root, -LaunchTab.HalfBase, -0.25f );
        var tip = Local( lane.End, 0, -0.25f );
        var down = Vector3.Down * (LaunchTab.Depth - 0.25f);
        // A small overlap under the deck closes the gap at angled edges.
        casing.Faces.Add( new( left, right, tip, left, new(0,1), new(1,1), new(0.5f,0), new(0,1) ) );
        casing.Faces.Add( new( right + down, left + down, tip + down, right + down,
            new(1,1), new(0,1), new(0.5f,0), new(1,1) ) );
        void Side( Vector3 a, Vector3 b )
        {
            Patch( "anim_0square1" ).Faces.Add( new( a, a + down, b + down, b,
                new(0,0), new(0,1), new(1,1), new(1,0) ) );
        }
        Side( right, tip );
        Side( tip, left );

        // The yellow arrow begins beyond the last deck vertex in the lane.
        float start = lane.Trigger - 5;
        float half = LaunchTab.HalfBase * (lane.End - start) / (lane.End - tab.Root);
        var a = Local( start, half, 0.18f );
        var b = Local( start, -half, 0.18f );
        var c = Local( lane.End, 0, 0.18f );
        Patch( "anim_0arrow1" ).Faces.Add( new( a, b, c, a, new(0,1), new(1,1), new(0.5f,0), new(0,1) ) );

        if ( rise <= 40 ) return;
        // One climb light or a pair for a steep ascent. Both sit on the tab.
        int count = rise >= 200 ? 2 : 1;
        for ( int j = 0; j < count; ++j )
        {
            float at = count == 2 ? (j == 0 ? -5 : 5) : 0;
            climb.Beam( Local( start + 4, at - 3.7f, 0.7f ), Local( start + 4, at + 3.7f, 0.7f ), 2.6f, 0.7f );
        }
    }
}
