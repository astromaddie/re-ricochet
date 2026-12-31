namespace ReRicochet;

// The scenery is batched by finish, never collidable. Keep the central airspace
// empty and leave the southwest sightline open for the spectator camera.
internal static class Backdrops
{
    static Vector3 Z( float height ) => Vector3.Up * height;
    static Vector3 Polar( float yaw, float radius, float z = 0 ) =>
        Rotation.FromYaw( yaw ).Forward * radius + Z( z );

    static void Quad( Part part, Vector3 a, Vector3 b, Vector3 c, Vector3 d ) =>
        part.Faces.Add( new( a, b, c, d, new( 0, 0 ), new( 1, 0 ), new( 1, 1 ), new( 0, 1 ) ) );

    public static IEnumerable<Part> Build( ArenaId id ) => id switch
    {
        ArenaId.Solstice => Solstice(),
        ArenaId.Crucible => Crucible(),
        ArenaId.Parallax => Parallax(),
        _ => Blueprints.Skyline()
    };

    static Part[] Solstice()
    {
        var sea = new Part( "Lagoon", new Color( 0.075f, 0.525f, 0.62f ), true );
        var shoal = new Part( "Shoals", new Color( 0.105f, 0.63f, 0.69f ), true );
        var glint = new Part( "Wavelets", new Color( 0.35f, 0.78f, 0.8f ), true );
        var mist = new Part( "Sea spray", new Color( 0.84f, 0.95f, 0.96f ), true );
        var sun = new Part( "Sun", new Color( 1, 0.89f, 0.61f ), true );
        var shell = new Part( "Porcelain", new Color( 0.99f, 0.97f, 0.88f ) );
        var silk = new Part( "Sailcloth", new Color( 0.99f, 0.93f, 0.76f ), true );
        var brace = new Part( "Marine steel", new Color( 0.12f, 0.28f, 0.38f ) );
        var trim = new Part( "Vermilion", new Color( 0.97f, 0.39f, 0.18f ) );
        var panels = new Part( "Photovoltaics", new Color( 0.115f, 0.32f, 0.53f ) );
        var rng = new System.Random( 175 );
        const float water = -586;

        // Long broken strokes run across the wind. A narrower band of golden
        // highlights leads from the arena to the low sun.
        sea.Box( Z( water - 20 ), new( 52000, 52000, 40 ) );
        for ( int row = -32; row <= 32; row++ )
        {
            var wind = Rotation.FromYaw( 26 );
            for ( int j = 0; j < 11; j++ )
            {
                float lateral = rng.Next( -3900, 3900 );
                var point = wind * new Vector3( row * 110 + rng.Next( -40, 40 ), lateral, water );
                shoal.Box( point + Z( 1 ), new( rng.Next( 9, 43 ), rng.Next( 110, 590 ), 1 ), 26 );
                glint.Box( point + Z( 3 ), new( rng.Next( 3, 9 ), rng.Next( 30, 174 ), 1 ), 26 );
                if ( j < 2 && row > -8 )
                    (j == 0 ? sun : mist).Box( wind * new Vector3( row * 110 + rng.Next( -40, 40 ),
                        rng.Next( -225, 225 ), water + 6 + j * 2 ), new( 7, rng.Next( 38, 225 ), 1 ), 26 );
            }
        }

        var sunrise = Polar( 26, 3550, 660 );
        for ( int line = -18; line <= 18; line++ )
            sun.Box( sunrise + Z( line * 16 ), new( 14, 32 * MathF.Sqrt( 342 - line * line ), 16.1f ), 26 );
        sun.Ring3D( sunrise, 340, 5, 3, Rotation.From( 90, 26, 0 ), 72 );
        for ( int i = 0; i < 22; i++ )
        {
            float yaw = i * 360f / 22;
            var cloud = Polar( yaw, rng.Next( 2960, 3500 ), rng.Next( 175, 950 ) );
            for ( int k = 0; k < 5; k++ )
                mist.Box( cloud + Rotation.FromYaw( yaw ) * new Vector3( 0, rng.Next( -255, 255 ), k * 29 ),
                    new( 22, rng.Next( 145, 750 ) - k * 18, 30 ), yaw );
        }

        // Three curved, tapering blades share one rotor plane. The spindle
        // extends toward the playing field to keep the blades clear of the mast.
        void Turbine( float yaw, float distance, float height, float radius, float roll )
        {
            var basePoint = Polar( yaw, distance, water );
            float mast = height - water;
            var hub = basePoint + Z( mast ) - Polar( yaw, 84 );
            brace.Box( basePoint + Z( 65 ), new( 94, 94, 130 ), yaw );
            shell.Box( basePoint + Z( mast / 2 + 59 ), new( 37, 37, mast - 118 ), yaw );
            trim.Box( basePoint + Z( 134 ), new( 45, 45, 27 ), yaw );
            shell.Box( hub + Polar( yaw, 75 ), new( 147, 69, 67 ), yaw );
            shell.Ring3D( hub, 32, 26, 52, Rotation.From( 90, yaw, 0 ), 16 );
            trim.Box( hub - Polar( yaw, 30 ), new( 16, 37, 37 ), yaw );
            glint.Ring( basePoint + Z( 8 ), 91, 9, 2, 20, 0.81f );
            for ( int blade = 0; blade < 3; blade++ )
            {
                var plane = Rotation.From( 0, yaw, roll + blade * 120 );
                for ( int strip = 0; strip < 14; strip++ )
                {
                    float t = (strip + 0.5f) / 14;
                    float width = radius * (0.17f - 0.135f * t);
                    (strip == 12 ? trim : shell).Blocks.Add( new(
                        hub + plane * new Vector3( 0, radius * 0.13f * t * t, radius * t ),
                        new( 13, width, radius / 13.5f ), plane * Rotation.FromRoll( -15 * t ) ) );
                }
            }
        }
        Turbine( -21, 2040, 385, 397, 43 );
        Turbine( 10, 2600, 285, 266, 86 );
        Turbine( 63, 2150, 425, 355, 23 );
        Turbine( 121, 2480, 340, 404, 57 );
        Turbine( 175, 2530, 263, 370, 15 );
        Turbine( 259, 2420, 345, 330, 72 );

        // Ribbed awnings curve down to meet the canopy of solar collectors.
        void Marina( float yaw, float distance, float height )
        {
            var rot = Rotation.FromYaw( yaw );
            Vector3 At( float x, float y, float z ) => rot * new Vector3( distance + x, y, z );
            brace.Box( At( 0, 0, -347 ), new( 346, 742, 480 ), yaw );
            shell.Box( At( 0, 0, -111 ), new( 387, 786, 43 ), yaw );
            trim.Box( At( -176, 0, -197 ), new( 13, 745, 21 ), yaw );
            for ( int i = -4; i <= 4; i++ )
            {
                int y = i * 80;
                panels.Blocks.Add( new( At( -111, y, -68 ), new( 144, 74, 5 ), Rotation.From( -19, yaw, 0 ) ) );
                glint.Box( At( -175, y, -149 ), new( 10, 59, 7 ), yaw );
            }
            shell.Box( At( 110, 0, height / 2 - 39 ), new( 17, 19, height + 125 ), yaw );
            trim.Box( At( 110, 0, height + 28 ), new( 21, 22, 42 ), yaw );
            foreach ( int sign in new[] { -1, 1 } )
            {
                Vector3 Edge( float t ) => At( 110 - 206 * t, sign * t * 382, height * (1 - t) * (1 - t) + 42 * t );
                Vector3 Foot( float t ) => At( 137, t * sign * 382, -58 );
                for ( int i = 0; i < 24; i++ )
                {
                    float a = i / 24f, b = (i + 1) / 24f;
                    var fabric = i == 4 || i == 5 || i == 21 ? sun : silk;
                    Quad( fabric, Foot( a ), Edge( a ), Edge( b ), Foot( b ) );
                    Quad( fabric, Foot( a ), Foot( b ), Edge( b ), Edge( a ) );
                    if ( i % 4 == 0 ) shell.Beam( Foot( a ), Edge( a ), 5, 6 );
                    shell.Beam( Edge( a ), Edge( b ), 8, 9 );
                }
                brace.Beam( Edge( 1 ), At( -96, sign * 382, -100 ), 13, 13 );
                brace.Beam( At( 110, 0, height + 22 ), Edge( 1 ), 4, 4 );
            }
        }
        Marina( 85, 1470, 505 );
        Marina( 7, 1550, 343 );
        Marina( 155, 2210, 422 );
        Marina( 288, 2210, 371 );
        return new[] { sea, shoal, glint, mist, sun, shell, silk, brace, trim, panels };
    }

    static Part[] Crucible()
    {
        var shadow = new Part( "Black iron", new Color( 0.09f, 0.08f, 0.117f ), true );
        var iron = new Part( "Gunmetal", new Color( 0.23f, 0.235f, 0.29f ) );
        var bronze = new Part( "Oxide", new Color( 0.53f, 0.283f, 0.235f ) );
        var haze = new Part( "Smog", new Color( 0.36f, 0.129f, 0.105f ), true );
        var brick = new Part( "Firebrick", new Color( 0.245f, 0.102f, 0.117f ), true );
        var crust = new Part( "Slag", new Color( 0.545f, 0.092f, 0.062f ), true );
        var red = new Part( "Melt", new Color( 0.86f, 0.164f, 0.05f ), true );
        var fire = new Part( "Fire", new Color( 1, 0.385f, 0.08f ), true );
        var flare = new Part( "Sparks", new Color( 1, 0.747f, 0.257f ), true );
        var core = new Part( "White heat", new Color( 1, 0.94f, 0.58f ), true );
        var rng = new System.Random( 293 );

        // A central stream and slower bands of cooling material. The retaining
        // walls and pipe runs follow the same heading as the steelworks.
        const float yaw = 29;
        var axis = Rotation.FromYaw( yaw );
        Vector3 At( float x, float y, float z ) => axis * new Vector3( x, y, z );
        shadow.Box( Z( -886 ), new( 18000, 18000, 188 ) );
        crust.Box( Z( -700 ), new( 10600, 2510, 215 ), yaw );
        red.Box( Z( -586 ), new( 10500, 1770, 17 ), yaw );
        fire.Box( Z( -575 ), new( 10500, 968, 11 ), yaw );
        for ( int i = 0; i < 380; i++ )
        {
            int x = rng.Next( -2840, 2890 ), y = rng.Next( -1070, 1070 );
            var hot = Math.Abs( y ) < 470;
            var vein = hot ? flare : fire;
            vein.Box( At( x, y, -566 + i % 7 ), new( rng.Next( 40, 310 ), rng.Next( 5, 32 ), 3 ),
                yaw + rng.Next( -8, 9 ) );
            if ( i % 3 == 0 )
                (hot ? red : brick).Box( At( x + 66, y + 24, -553 ), new( rng.Next( 18, 104 ), 22, 6 ), yaw + 13 );
        }
        foreach ( int side in new[] { -1, 1 } )
        {
            for ( int i = -16; i <= 16; i++ )
            {
                int x = i * 190;
                int edge = rng.Next( 1050, 1270 );
                iron.Box( At( x, side * (edge + 270), -649 ), new( 186, 540, 346 ), yaw );
                bronze.Box( At( x, side * edge, -512 ), new( 185, 49, 22 ), yaw );
                if ( i % 2 == 0 ) shadow.Box( At( x, side * 1490, -456 ), new( 89, 370, 46 ), yaw );
                fire.Box( At( x, side * (edge + 48), -475 ), new( 123, 7, 5 ), yaw );
            }
            for ( int pipe = 0; pipe < 3; pipe++ )
            {
                int y = side * (1430 + 90 * pipe);
                (pipe == 1 ? bronze : iron).Box( At( 0, y, -432 ), new( 6200, 68, 67 ), yaw );
                for ( int i = -7; i <= 7; i++ )
                    shadow.Box( At( i * 415, y, -432 ), new( 28, 79, 78 ), yaw );
            }
        }

        // Layered silhouettes behind the furnaces, catwalks and hoist.
        haze.Ring( Z( -1040 ), 3840, 180, 2280, 60 );
        for ( int i = 0; i < 70; i++ )
        {
            float angle = i * 360f / 70;
            float h = rng.Next( 120, 680 );
            var top = Polar( angle, rng.Next( 2640, 3390 ), h );
            brick.Box( top - Z( 782 ), new( 375, 420, 1564 ), angle );
            if ( i % 3 == 0 ) continue;
            shadow.Box( top - Z( 254 ), new( 445, 136, 980 ), angle );
            for ( int k = 0; k < 3; k++ )
                crust.Box( top - Z( 23 + k * 48 ), new( 451, 139, 14 ), angle );
            fire.Box( top + Z( 231 ), new( 449, 139, 10 ), angle );
        }

        void Stack( float angle, float distance, float height )
        {
            var p = Polar( angle, distance );
            iron.Prism( p + Z( height ), 128, 830 + height, 12 );
            shadow.Prism( p + Z( 50 ), 179, 850, 12 );
            for ( int i = 0; i < 7; i++ )
            {
                var collar = p + Z( height - i * 117 );
                bronze.Ring( collar, 130, 25, 32, 12 );
                (i % 2 == 0 ? fire : red).Ring( collar - Z( 31 ), 130, 11, 9, 12 );
            }
            fire.Prism( p + Z( height + 15 ), 123, 14, 12 );
            for ( int j = 0; j < 3; j++ )
            {
                var tube = p - Polar( angle, 187 ) + Polar( angle + 90, (j - 1) * 64 );
                float z = 115 + 54 * j;
                bronze.Box( tube + Z( z / 2 - 290 ), new( 44, 44, 580 + z ), angle );
                bronze.Box( tube + Polar( angle, 39, z ), new( 120, 44, 44 ), angle );
                for ( int h = -340; h < z; h += 146 )
                    iron.Box( tube + Z( h ), new( 53, 54, 16 ), angle );
            }
        }
        Stack( -27, 1820, 606 );
        Stack( -13, 2200, 403 );
        Stack( 87, 1780, 420 );
        Stack( 108, 2010, 792 );
        Stack( 158, 2330, 565 );
        Stack( 266, 2280, 396 );

        // Alternating chain links suspend the ladle. Its internal lining is
        // visible through gaps in the jacket, and a cascade feeds the river.
        const int x0 = 1850;
        var ladle = At( x0, 0, 0 );
        foreach ( int side in new[] { -1, 1 } )
        {
            var post = At( x0, side * 763, 0 );
            shadow.Box( post + Z( 187 ), new( 166, 137, 1810 ), yaw );
            bronze.Box( post + Z( 187 ), new( 171, 55, 1810 ), yaw );
            for ( int j = 0; j < 8; j++ )
                iron.Box( post + Z( j * 160 - 231 ), new( 188, 166, 42 ), yaw );
            iron.Beam( post + Z( 532 ), At( x0, side * 381, 1000 ), 58, 62 );
            for ( int j = 0; j < 13; j++ )
            {
                var point = At( x0, side * (198 + 9 * j), 223 + j * 61 );
                var turn = Rotation.From( 90, yaw + 36 + 90 * (j % 2), 0 );
                (j % 2 == 0 ? bronze : iron).Ring3D( point, 39, 17, 17, turn, 10 );
            }
        }
        iron.Box( ladle + Z( 1000 ), new( 202, 1864, 115 ), yaw );
        fire.Box( ladle + Z( 1000 ), new( 208, 1810, 9 ), yaw );
        bronze.Box( ladle + Z( 1075 ), new( 239, 882, 66 ), yaw );
        fire.Prism( ladle + Z( 214 ), 206, 339, 24 );
        iron.Ring( ladle + Z( 42 ), 225, 45, 348, 24, 0.81f );
        for ( int i = 0; i < 4; i++ )
        {
            var band = ladle + Z( 203 - 108 * i );
            shadow.Ring( band, 238, 44, 52, 24 );
            bronze.Ring( band, 263, 15, 23, 24 );
            flare.Ring( band, 272, 8, 6, 24, 0.55f );
        }
        bronze.Prism( ladle - Z( 129 ), 183, 58, 16 );
        flare.Prism( ladle - Z( 186 ), 75, 392, 12 );
        for ( int j = 0; j < 17; j++ )
        {
            var strand = ladle + Polar( j * 360f / 17, 73, -383 );
            (j % 3 == 0 ? core : fire).Box( strand, new( 13, 13, 391 ) );
        }
        core.Ring( ladle - Z( 534 ), 113, 81, 46, 20 );
        flare.Ring( ladle - Z( 539 ), 217, 34, 11, 32, 0.84f );
        for ( int i = 0; i < 480; i++ )
        {
            Vector3 p = i < 162 ? ladle + Polar( rng.Next( 360 ), rng.Next( 86, 393 ), rng.Next( -548, -181 ) )
                : Polar( rng.Next( 360 ), rng.Next( 1910, 2700 ), rng.Next( -486, 978 ) );
            (i % 3 == 0 ? flare : fire).Beam( p, p + new Vector3( 4, 1, rng.Next( 5, 26 ) ), 3, 3 );
        }
        return new[] { shadow, iron, bronze, haze, brick, crust, red, fire, flare, core };
    }

    static Part[] Parallax()
    {
        var dusk = new Part( "Umbra", new Color( 0.108f, 0.075f, 0.233f ), true );
        var indigo = new Part( "Indigo", new Color( 0.202f, 0.14f, 0.406f ), true );
        var violet = new Part( "Amethyst", new Color( 0.412f, 0.302f, 0.72f ), true );
        var iris = new Part( "Iris", new Color( 0.637f, 0.521f, 0.929f ), true );
        var rose = new Part( "Dawn", new Color( 0.99f, 0.69f, 0.83f ), true );
        var ice = new Part( "Starlight", new Color( 0.85f, 0.924f, 1 ), true );
        var gold = new Part( "Calibration", new Color( 1, 0.773f, 0.435f ), true );
        var brass = new Part( "Gilt", new Color( 0.789f, 0.474f, 0.243f ) );
        var glass = new Part( "Mirror coating", new Color( 0.655f, 0.698f, 0.96f ) );
        var metal = new Part( "Optics housing", new Color( 0.164f, 0.135f, 0.306f ) );
        var rng = new System.Random( 5017 );
        for ( int i = 0; i < 1480; i++ )
        {
            var r = Rotation.From( rng.Next( -54, 88 ), rng.Next( 360 ), 0 );
            var p = r.Forward * rng.Next( 3580, 4150 );
            float size = rng.Next( 3, 10 );
            var glow = i % 4 == 0 ? ice : i % 3 == 0 ? iris : violet;
            glow.Box( p, new( size, size, size ) );
            if ( i % 36 != 0 ) continue;
            ice.Box( p, new( 4, 4, 53 ) );
            ice.Box( p, new( 4, 32, 4 ), r.Yaw() );
        }

        // A faceted gas giant. Select a shade per patch, with streaks in the
        // cloud bands and a sharp terminator across the tilted axis.
        var world = Polar( 17, 3190, 195 );
        var tilt = Rotation.From( -22, 17, -27 );
        const int meridians = 44, rows = 22;
        Vector3 Globe( int lon, int lat ) =>
            tilt * Rotation.From( 90 - lat * 180f / rows, lon * 360f / meridians, 0 ).Forward;
        var tones = new[] { dusk, indigo, violet, iris, rose, ice };
        var light = new Vector3( -0.38f, -0.84f, 0.43f );
        for ( int lat = 0; lat < rows; lat++ )
        {
            for ( int lon = 0; lon < meridians; lon++ )
            {
                var a = Globe( lon, lat );
                var b = Globe( lon + 1, lat );
                var c = Globe( lon + 1, lat + 1 );
                var d = Globe( lon, lat + 1 );
                float sun = Vector3.Dot( light, (a + b + c + d) * 0.25f );
                int shade = (int)(sun * 4 + 1.4f);
                if ( lat is 7 or 13 or 14 or 19 ) shade--;
                if ( lat is 9 or 16 && lon % 15 > 3 ) shade++;
                var tint = tones[Math.Clamp( shade, 0, tones.Length - 1 )];
                var v0 = world + a * 948;
                var v1 = world + b * 948;
                var v2 = world + c * 948;
                var v3 = world + d * 948;
                if ( lat == 0 ) Quad( tint, v0, v2, v3, v0 );
                else if ( lat == rows - 1 ) Quad( tint, v0, v1, v2, v0 );
                else Quad( tint, v0, v1, v2, v3 );
            }
        }
        indigo.Ring3D( world, 1220, 213, 11, tilt, 112 );
        iris.Ring3D( world, 1360, 33, 9, tilt, 112 );
        rose.Ring3D( world, 1394, 9, 8, tilt, 112 );
        violet.Ring3D( world, 1453, 94, 7, tilt, 112, 0.982f );
        iris.Ring3D( world, 1587, 7, 7, tilt, 112 );

        // The barrel, yoke and calibration hoops all turn about the same pivot.
        var pivot = Polar( 78, 2030, 261 );
        var aim = Rotation.From( 63, -159, 0 );
        Vector3 Axial( float t ) => pivot + aim.Up * t;
        var gimbal = Rotation.From( 84, 64, 0 );
        var dial = Rotation.From( 30, -43, 0 );
        brass.Ring3D( pivot, 574, 42, 74, gimbal, 64 );
        gold.Ring3D( pivot, 598, 9, 19, gimbal, 64 );
        glass.Ring3D( pivot, 492, 22, 52, dial, 64 );
        iris.Ring3D( pivot, 510, 9, 11, dial, 64 );
        gold.Ring3D( pivot, 457, 24, 16, dial, 120, 0.12f );
        brass.Ring3D( pivot, 427, 32, 24, aim, 52 );
        rose.Ring3D( pivot, 388, 5, 7, aim, 52 );
        for ( int i = 0; i < 8; i++ )
        {
            var axis = aim * Rotation.FromYaw( i * 45 );
            brass.Beam( pivot + axis.Forward * 131, pivot + axis.Forward * 420, 12, 16 );
        }
        metal.Ring3D( Axial( -80 ), 110, 49, 695, aim, 32 );
        glass.Ring3D( Axial( 113 ), 137, 12, 260, aim, 32, 0.96f );
        brass.Ring3D( Axial( 289 ), 143, 53, 96, aim, 32 );
        gold.Ring3D( Axial( 319 ), 172, 7, 12, aim, 32 );
        for ( int i = 0; i < 6; i++ )
        {
            brass.Ring3D( Axial( -383 + 71 * i ), 136, 22, 17, aim, 32 );
            (i == 1 ? ice : iris).Ring3D( Axial( 307 - 3 * i ), 12 + i * 19, 22, 11, aim, 32 );
        }
        metal.Ring3D( Axial( -443 ), 71, 62, 102, aim, 24 );
        brass.Ring3D( Axial( -482 ), 44, 29, 110, aim, 24 );
        var foot = pivot - Z( 602 );
        metal.Prism( foot, 303, 302, 16 );
        brass.Ring( foot, 298, 45, 63, 16 );
        iris.Ring( foot - Z( 73 ), 306, 10, 23, 16 );
        for ( int i = 0; i < 12; i++ )
            glass.Beam( foot + Polar( i * 30, 163, 104 ), foot + Polar( i * 30, 286 ), 26, 38 );

        // Broken, concentric measuring scales frame the void below the arena.
        // An outer train of mirrored collectors follows a shallower orbit.
        var nadir = Z( -812 );
        var plane = Rotation.From( 7, 117, 0 );
        dusk.Ring3D( nadir, 1060, 565, 94, plane, 96, 0.98f );
        indigo.Ring3D( nadir + Z( 52 ), 985, 307, 12, plane, 96, 0.93f );
        violet.Ring3D( nadir + Z( 62 ), 893, 4, 9, plane, 96 );
        iris.Ring3D( nadir + Z( 67 ), 825, 11, 12, plane, 96, 0.65f );
        violet.Ring3D( nadir + Z( 73 ), 1104, 64, 8, plane, 240, 0.16f );
        iris.Ring3D( nadir + Z( 78 ), 1089, 87, 11, plane, 24, 0.05f );
        rose.Ring3D( nadir + Z( 70 ), 1297, 9, 7, plane, 96 );
        violet.Ring3D( nadir - Z( 260 ), 1535, 6, 8, plane, 96 );
        indigo.Ring3D( nadir - Z( 100 ), 2402, 67, 98, plane, 96 );
        iris.Ring3D( nadir - Z( 40 ), 2418, 18, 14, plane, 96, 0.87f );
        for ( int i = 0; i < 16; i++ )
        {
            if ( i is >= 10 and <= 14 ) continue; // Clear the sightline from the telescope to the planet.
            var rot = plane * Rotation.FromYaw( i * 22.5f );
            var anchor = nadir - Z( 100 ) + rot.Forward * 2402;
            bool distant = i is >= 5 and <= 9;
            float height = distant ? 1080 : 450;
            metal.Beam( anchor, anchor + Z( height ), 62, 62 );
            var head = anchor + Z( height );
            var vane = Rotation.From( -35, i * 22.5f, 0 );
            brass.Box( head, new( 93, 75, 140 ), i * 22.5f );
            gold.Box( head + Z( 98 ), new( 9, 9, 65 ) );
            for ( int wing = -4; wing <= 4; wing++ )
            {
                if ( wing == 0 ) continue;
                var cell = head + vane * new Vector3( 0, 65 * wing, 0 );
                glass.Blocks.Add( new( cell, new( 190, 61, 12 ), vane ) );
                indigo.Blocks.Add( new( cell + vane.Up * 7, new( 179, 55, 5 ), vane ) );
            }
        }
        return new[] { dusk, indigo, violet, iris, rose, ice, gold, brass, glass, metal };
    }

}
