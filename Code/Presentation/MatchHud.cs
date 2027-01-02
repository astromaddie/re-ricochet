namespace ReRicochet;

internal static class MatchHud
{
    static readonly Color Ink = new( 0.026f, 0.047f, 0.10f, 0.93f );
    static readonly Color Paper = new( 0.99f, 0.98f, 0.92f );
    static readonly Color Muted = new( 0.71f, 0.78f, 0.86f );
    static readonly Color Gold = new( 1, 0.79f, 0.29f );
    static readonly Color Gate = new( 0.84f, 0.48f, 1 );
    static readonly Color Ready = new( 0.31f, 0.97f, 0.83f );

    public static void Draw( CameraComponent camera, Frame frame, int local, bool scoreboard )
    {
        if ( !camera.IsValid() || local < 0 || local >= frame.Players.Length ) return;
        using var p = camera.BeginHud();
        var size = p.Bounds.Size;
        float scale = MathF.Min( size.x / 960f, size.y / 840f );
        if ( scale <= 0 ) return;

        // Keep the origin on the aim ray, even with a split or ultrawide viewport.
        p.Translate( size * 0.5f );
        p.Scale( scale );
        float halfHeight = size.y / ( 2 * scale );
        var self = frame.Players[local];
        bool finished = frame.Winner >= 0;
        if ( scoreboard || finished )
        {
            Standings( p, frame, local );
            return;
        }

        if ( frame.Countdown > 0 || self.Respawn > 0 )
        {
            bool start = frame.Countdown > 0;
            float y = start ? 0 : halfHeight * 0.68f;
            float time = start ? frame.Countdown : self.Respawn;
            p.Fill = Ink.WithAlpha( 0.68f );
            p.Circle( new Vector2( 0, y ), 29 );
            p.Fill = Palette.Seat( frame, local );
            p.Ring( new Vector2( 0, y ), 26, 29, -90, 360 * (time - MathF.Floor( time )) );
            Label( p, $"{MathF.Ceiling( time )}", -26, y, 52, 29, Paper );
            return;
        }

        // Project the actual throw direction. Free look can put the horizon
        // off-screen, in which case show a direction cue instead of a false dot.
        var facing = camera.WorldRotation.Forward;
        var flat = new Vector3( facing.x, facing.y, 0 ).Normal;
        float horizon = self.Vertical ? 0 : camera.PointToScreenNormal( camera.WorldPosition + flat * 1000 ).y - 0.5f;
        float offset = 2 * halfHeight * horizon;
        if ( MathF.Abs( offset ) < halfHeight - 84 )
        {
            using var scope = p.Scope();
            p.Translate( 0, offset );
            Crosshair( p, self );
        }
        else
        {
            float y = MathF.CopySign( halfHeight - 84, offset );
            float tip = MathF.CopySign( 9, offset );
            p.Fill = Paper;
            p.Triangle( new( 0, y + tip ), new( -8, y ), new( 8, y ) );
        }

        float baseline = halfHeight - 42;
        Discs( p, self, baseline, Palette.Seat( frame, local ) );
        if ( self.Capture > 0 )
        {
            Box( p, -40, baseline - 26, 80, 4, Ink, 2 );
            Box( p, -40, baseline - 26, 80 * self.Capture / 3, 4, Gold, 2 );
        }
    }

    // Keep the player's facing up. Height changes pad brightness, and each
    // bidirectional connection is drawn just once beneath the landing pads.
    static void Locator( Painter p, Frame frame, Runner self, float x, float y )
    {
        using var scope = p.Scope();
        p.Translate( x, y );
        p.Scale( 1.36f );
        p.Fill = Ink;
        p.Circle( Vector2.Zero, 68 );
        p.Rotate( self.Yaw );
        var course = frame.Course;
        float unit = (frame.Map == ArenaId.Switchyard ? 48 : 63) / course.Rim;
        float radius = course.Radius * unit;
        Vector2 Point( System.Numerics.Vector3 pos ) => new( -pos.Y * unit, -pos.X * unit );
        p.Stroke = new Stroke( Muted.WithAlpha( 0.4f ), 1.4f );
        for ( int i = 0; i < course.Pads.Length; i++ )
        {
            foreach ( var lane in course.Exits[i] )
                if ( i < lane.To ) p.Line( Point( course.Pads[i] ), Point( course.Pads[lane.To] ) );
        }
        p.Stroke = Stroke.None;
        foreach ( var drum in course.Drums )
        {
            p.Fill = new Color( 1, 0.41f, 0.12f );
            p.Ring( Point( drum.Center ), 2, drum.Radius * unit );
        }
        for ( int i = 0; i < course.Pads.Length; i++ )
        {
            var pos = course.Pads[i];
            var center = Point( pos );
            Color pad = frame.HotPad == i ? Gold : Muted.WithAlpha( Math.Clamp( 0.86f - MathF.Abs( self.Pos.Z - pos.Z ) / 500, 0.18f, 0.86f ) );
            if ( frame.Map == ArenaId.Switchyard )
                Box( p, center.x - radius, center.y - radius, 2 * radius, 2 * radius, pad, 3 );
            else
            {
                p.Fill = pad;
                p.Circle( center, course.Classic != null && course.Exits[i].Length == 0 ? radius * 0.32f : radius );
            }
            if ( course.GateExit( i ) >= 0 )
            {
                p.Fill = Gate;
                p.Ring( center, radius - 3, radius );
            }
        }
        for ( int i = 0; i < course.Cells.Length; i++ )
        {
            if ( frame.CellWait[i] > 0 ) continue;
            var point = Point( course.Classic?.Pickups[i] ?? course.Pads[course.Cells[i]] );
            p.Fill = Ink;
            p.Circle( point, 6 );
            p.Fill = PowerStyle.Tint( frame.Powers[i] );
            p.Circle( point, 4.5f );
        }
        if ( self.Respawn > 0 ) return;
        var marker = Point( self.Pos );
        if ( marker.Length > 57 ) marker = marker.Normal * 57;
        p.Translate( marker );
        p.Rotate( -self.Yaw );
        p.Fill = Ink;
        p.Triangle( new Vector2( 0, -11 ), new Vector2( 9, 8 ), new Vector2( -9, 8 ) );
        p.Fill = Paper;
        p.Triangle( new Vector2( 0, -7 ), new Vector2( 6, 6 ), new Vector2( -6, 6 ) );
    }

    static void Crosshair( Painter p, Runner self )
    {
        var tint = self.Guard > 0 ? Gold : self.Stun > 0 ? PowerStyle.Tint( Power.Hard ) :
            self.Shield > 0 ? Palette.Ice : self.Charge > 0 && self.Cooldown <= 0 ? Paper : Muted;
        p.Fill = Ink;
        p.Circle( Vector2.Zero, 3.5f );
        p.Ring( Vector2.Zero, 8, 12 );
        p.Fill = tint;
        p.Circle( Vector2.Zero, 2 );
        p.Ring( Vector2.Zero, 9, 11 );
        if ( self.Cooldown > 0 )
        {
            p.Fill = Paper;
            p.Ring( Vector2.Zero, 9, 11, -90, 360 * ( 1 - self.Cooldown / 0.32f ) );
        }
        if ( self.HitFlash > 0 )
        {
            using var scope = p.Scope();
            p.Rotate( 45 );
            for ( int i = 0; i < 4; i++ )
            {
                Box( p, 14, -1.5f, 10, 3, Gold.WithAlpha( MathF.Min( 1, self.HitFlash * 10 ) ) );
                p.Rotate( 90 );
            }
        }
    }

    // One ring per disc. The side arcs only appear while parry or dash recovers.
    static void Discs( Painter p, Runner self, float y, Color color )
    {
        for ( int i = 0; i < Arena.MaxCharge; i++ )
        {
            var center = new Vector2( (i - 1) * 29, y );
            // HUD shapes draw after bloom. Echo the full-charge glow of
            // Ricochet's three centred disc icons with a soft outer rim.
            if ( self.Charge == Arena.MaxCharge )
            {
                p.Fill = color.WithAlpha( 0.09f );
                p.Circle( center, 15 );
                p.Fill = color.WithAlpha( 0.20f );
                p.Circle( center, 13 );
            }
            p.Fill = Ink.WithAlpha( 0.84f );
            p.Circle( center, 12 );
            p.Fill = i < self.Charge ? color : Muted.WithAlpha( 0.36f );
            p.Ring( center, 5, 10 );
        }
        static void Recovery( Painter p, float x, float y, float wait, float duration, float start )
        {
            if ( wait <= 0 ) return;
            var center = new Vector2( x, y );
            p.Fill = Ink;
            p.Ring( center, 14, 19, start, 140 );
            p.Fill = Paper;
            p.Ring( center, 15, 18, start, 140 * wait / duration );
        }
        Recovery( p, -29, y, self.GuardWait, 1.4f, 110 );
        Recovery( p, 29, y, self.DashWait, 1.7f, -70 );
        if ( self.Power != Power.None )
            Badge( p, -90, y, self.Power, self.PowerShots.ToString() );
        if ( self.Vertical )
            Badge( p, 90, y, Power.Vertical, $"{MathF.Ceiling( self.AimTime )}s" );
        if ( self.Frozen > 0 )
            Badge( p, self.Vertical ? 172 : 90, y, Power.Freeze, $"{MathF.Ceiling( self.Frozen )}s" );
    }

    static void Badge( Painter p, float x, float y, Power power, string count )
    {
        using var scope = p.Scope();
        p.Translate( x, y );
        Box( p, -36, -16, 72, 32, Ink.WithAlpha( 0.79f ), 16 );
        var color = PowerStyle.Tint( power );
        Label( p, count, -1, 0, 32, 17, Paper );
        p.Translate( -16, 0 );
        p.Fill = color;
        switch ( power )
        {
            case Power.Triple:
                for ( int i = -1; i <= 1; ++i )
                    Box( p, -9, i * 6 - 2, 18, 4, color, 2 );
                break;
            case Power.Fast:
                for ( int i = 0; i < 3; ++i )
                    Box( p, -11 + i * 3, -8 + i * 6, 22 - i * 6, 4, color, 2 );
                break;
            case Power.Hard:
                for ( int i = 0; i < 3; ++i )
                {
                    p.Ring( new Vector2( 2.6f, 0 ), 4, 8, -90, 115 );
                    p.Rotate( 120 );
                }
                break;
            case Power.Freeze:
                for ( int i = 0; i < 3; ++i )
                {
                    Box( p, -1.6f, -10, 3.2f, 20, color, 1 );
                    p.Rotate( 60 );
                }
                break;
            case Power.Vertical:
                p.Triangle( new( 0, -11 ), new( 8, -3 ), new( -8, -3 ) );
                p.Triangle( new( 0, 11 ), new( -8, 3 ), new( 8, 3 ) );
                break;
        }
    }

    static void Standings( Painter p, Frame frame, int local )
    {
        bool finished = frame.Winner >= 0;
        Box( p, -302, -182, 604, 364, Ink, 12 );
        string title = finished ? frame.WinnerOwner == frame.Players[local].Owner ? "YOU WIN" : $"{frame.WinnerName} wins"
            : Courses.FileName( frame.Map ).ToUpperInvariant();
        Label( p, title, -274, -141, 350, 25, finished ? Gold : Paper, TextFlag.LeftCenter );
        string target = finished ? $"{MathF.Ceiling( frame.Restart )}s" : $"FIRST TO {frame.Target}";
        Label( p, target, 94, -141, 180, 16, Muted, TextFlag.RightCenter );
        int row = 0;
        foreach ( int i in Enumerable.Range( 0, frame.Players.Length ).OrderByDescending( i => frame.Players[i].Score ) )
        {
            var pilot = frame.Players[i];
            float y = -78 + 47 * row++;
            var color = Palette.Seat( frame, i );
            if ( i == local ) Box( p, -274, y - 20, 313, 40, color.WithAlpha( 0.14f ), 4 );
            Box( p, -274, y - 13, 4, 26, color );
            Label( p, i == local ? "YOU" : pilot.Name, -255, y, 228, 20, color, TextFlag.LeftCenter );
            Label( p, pilot.Score.ToString(), -28, y, 56, 23, Paper, TextFlag.RightCenter );
        }
        Locator( p, frame, frame.Players[local], 166, -8 );
        if ( finished )
        {
            if ( frame.Cycle ) Label( p, $"NEXT   {Courses.FileName( Courses.Next( frame.Map ) ).ToUpperInvariant()}", -272, 132, 544, 17, Ready );
            return;
        }
        Label( p, "M1  Throw        M2  Parry        R  Decap        Shift  Dash        Space  Jump", -280, 119, 560, 16, Paper );
        Label( p, frame.HotPad >= 0 ? "KO  +1       Bank  +2       Gold  3s  +1" : "KO  +1       Bank  +2", -280, 151, 560, 16, Gold );
    }

    static void Box( Painter p, float x, float y, float w, float h, Color color, float radius = 0 )
    {
        p.Fill = color;
        p.Rect( new Rect( x, y, w, h ), radius );
    }

    static void Label( Painter p, string text, float x, float centerY, float w, float size, Color color,
        TextFlag align = TextFlag.Center, int weight = 700 )
    {
        if ( string.IsNullOrEmpty( text ) ) return;
        p.TextStyle = new TextStyle { FontSize = size, FontWeight = weight, Color = color, Alignment = align | TextFlag.SingleLine };
        var bounds = new Rect( x, centerY - size, w, size * 2 );
        using var scope = p.Scope();
        p.Clip( bounds );
        float width = p.MeasureText( text ).x;
        if ( width > w ) p.TextStyle = p.TextStyle.WithSize( MathF.Max( 12, size * w / width ) );
        p.Text( text, bounds );
    }
}
