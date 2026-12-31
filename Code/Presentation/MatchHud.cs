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
        float halfWidth = MathF.Min( size.x / ( 2 * scale ), 830 );
        var self = frame.Players[local];
        bool finished = frame.Winner >= 0;
        if ( scoreboard || finished )
        {
            Standings( p, frame, local );
            return;
        }

        Scores( p, frame, local, 24 - halfHeight );
        Locator( p, frame, self, 90 - halfWidth, 90 - halfHeight );
        Box( p, 22 - halfWidth, 164 - halfHeight, 136, 25, Ink, 5 );
        Label( p, Courses.FileName( frame.Map ).ToUpperInvariant(), 26 - halfWidth, 177 - halfHeight, 128, 14, Paper );
        if ( frame.Countdown > 0 )
        {
            Box( p, -304, -135, 608, 270, Ink, 12 );
            Label( p, $"Re:Ricochet    /    {Courses.FileName( frame.Map ).ToUpperInvariant()}", -275, -101, 550, 22, Ready );
            Label( p, frame.Course.Hint, -278, -67, 556, 18, Paper, weight: 500 );
            Label( p, $"{MathF.Ceiling( frame.Countdown )}", -150, -10, 300, 62, Paper );
            Help( p, 47, frame.HotPad >= 0 );
            return;
        }

        if ( self.Respawn > 0 )
        {
            Box( p, -116, -27, 232, 54, Ink, 8 );
            Label( p, $"RESPAWN IN  {self.Respawn:0.0} s", -114, 0, 228, 18, Paper );
            return;
        }

        Crosshair( p, self );
        Actions( p, self, halfHeight - 56, Palette.Seat( frame, local ) );
        if ( frame.Course.GateExit( frame.Course.Ground( self ) ) >= 0 )
        {
            string hint = self.GateWait > 0 ? $"GATE READY IN  {self.GateWait:0.0} s" : "E    CROSS THE GATE";
            Box( p, -108, halfHeight - 134, 216, 32, Ink, 5 );
            Label( p, hint, -104, halfHeight - 118, 208, 16, Gate );
        }
        if ( self.Capture > 0 )
        {
            Box( p, -103, 112, 206, 40, Ink, 6 );
            Label( p, "HOLD THE GOLD PAD", -98, 130, 196, 15, Gold );
            Meter( p, -97, 145, 194, self.Capture / 3, Gold );
        }
    }

    static void Scores( Painter p, Frame frame, int local, float top )
    {
        Box( p, -288, top, 576, 46, Ink, 7 );
        Label( p, $"FIRST TO {frame.Target}", -56, top + 23, 112, 15, Paper );
        for ( int i = 0; i < frame.Players.Length; i++ )
        {
            var pilot = frame.Players[i];
            float x = -286 + i * 114 + ( i >= 2 ? 116 : 0 );
            var color = Palette.Seat( frame, i );
            Box( p, x + 5, top + 43, 104, 3, color );
            Label( p, i == local ? "YOU" : pilot.Name, x + 6, top + 23, 66, 15, color );
            Label( p, pilot.Score.ToString(), x + 72, top + 23, 36, 24, Paper );
        }
        if ( string.IsNullOrWhiteSpace( frame.Feed ) ) return;
        Box( p, -222, top + 54, 444, 31, Ink.WithAlpha( 0.83f ), 5 );
        Label( p, frame.Feed, -212, top + 69, 424, 16, Paper, weight: 500 );
    }

    // Keep the player's facing up. Height changes pad brightness, and each
    // bidirectional connection is drawn just once beneath the landing pads.
    static void Locator( Painter p, Frame frame, Runner self, float x, float y )
    {
        using var scope = p.Scope();
        p.Translate( x, y );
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
            p.Fill = Ready;
            p.Circle( Point( course.Classic?.Pickups[i] ?? course.Pads[course.Cells[i]] ), 5 );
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
        var tint = self.Guard > 0 ? Ready : self.Charge > 0 && self.Cooldown <= 0 ? Paper : Muted;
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
        string status = self.Stun > 0 ? "STUNNED" : self.Guard > 0 ? "PARRY" : self.Shield > 0 ? "SHIELDED" : "";
        if ( status.Length == 0 ) return;
        Box( p, -53, 34, 106, 26, Ink, 4 );
        Label( p, status, -50, 47, 100, 14, self.Stun > 0 ? Gold : Ready );
    }

    static void Actions( Painter p, Runner self, float y, Color color )
    {
        Box( p, -218, y - 32, 436, 64, Ink, 9 );
        Ability( p, -197, y, "M2", "PARRY", self.GuardWait, 1.4f );
        Ability( p, 67, y, "SHIFT", "DASH", self.DashWait, 1.7f );
        for ( int i = 0; i < 2; i++ )
        {
            var center = new Vector2( i * 38 - 19, y );
            p.Fill = i < self.Charge ? color : Muted.WithAlpha( 0.32f );
            p.Ring( center, 8, 14 );
            if ( i < self.Charge && self.Cooldown <= 0 ) p.Circle( center, 4 );
        }
    }

    static void Ability( Painter p, float x, float y, string key, string action, float wait, float duration )
    {
        Label( p, key, x, y - 5, 48, 13, Muted, TextFlag.LeftCenter );
        Label( p, wait > 0 ? $"{wait:0.0} s" : action, x + 51, y - 5, 79, 16, Paper, TextFlag.RightCenter );
        Meter( p, x, y + 12, 130, 1 - wait / duration, wait > 0 ? Muted : Ready );
    }

    static void Standings( Painter p, Frame frame, int local )
    {
        bool finished = frame.Winner >= 0;
        Box( p, -314, -245, 628, 490, Ink.WithAlpha( 0.97f ), 12 );
        string map = Courses.FileName( frame.Map ).ToUpperInvariant();
        if ( frame.Cycle ) map += $"     /     NEXT   {Courses.FileName( Courses.Next( frame.Map ) ).ToUpperInvariant()}";
        Label( p, map, -280, -211, 560, 16, Ready, TextFlag.LeftCenter );
        string title = !finished ? "Re:Ricochet" :
            frame.WinnerOwner == frame.Players[local].Owner ? "YOU WIN" : $"{frame.WinnerName} wins";
        Label( p, title, -280, -164, 384, 32, finished ? Gold : Paper, TextFlag.LeftCenter );
        string target = finished ? $"NEXT ROUND IN {MathF.Ceiling( frame.Restart )}" : $"FIRST TO {frame.Target}";
        Label( p, target, 110, -164, 170, 16, Muted, TextFlag.RightCenter );
        int row = 0;
        foreach ( int i in Enumerable.Range( 0, frame.Players.Length ).OrderByDescending( i => frame.Players[i].Score ) )
        {
            var pilot = frame.Players[i];
            float y = -100 + 53 * row++;
            var color = Palette.Seat( frame, i );
            Box( p, -280, y - 24, 560, 48, color.WithAlpha( i == local ? 0.17f : 0.06f ), 4 );
            Box( p, -280, y - 19, 4, 38, color );
            Label( p, pilot.Name, -255, y, 288, 21, color, TextFlag.LeftCenter );
            string tag = i == local ? "YOU" : pilot.Owner == Guid.Empty ? "BOT" : "";
            Label( p, tag, 50, y, 80, 14, i == local ? Paper : Muted );
            Label( p, pilot.Score.ToString(), 165, y, 90, 24, Paper, TextFlag.RightCenter );
        }
        Help( p, 124, frame.HotPad >= 0 );
        Label( p, "Host   TAB + 1–3  Circuit     4  Switchyard     5–7  Classic",
            -290, 215, 580, 15, Ready );
    }

    static void Help( Painter p, float y, bool objective )
    {
        string rules = objective
            ? "KO +1     /     Bank shot KO +2     /     Hold gold alone for 3s +1"
            : "KO +1     /     Bank shot KO +2";
        Label( p, rules, -290, y, 580, 17, Gold );
        Label( p, "WASD move    /    Arrows launch    /    SPACE jump    /    SHIFT dash", -290, y + 30, 580, 16, Paper, weight: 500 );
        Label( p, "M1  throw      M2  parry      TAB  scores", -290, y + 54, 580, 16, Paper, weight: 500 );
    }

    static void Meter( Painter p, float x, float y, float width, float value, Color color )
    {
        Box( p, x, y, width, 4, Muted.WithAlpha( 0.23f ), 2 );
        if ( value > 0 ) Box( p, x, y, width * MathF.Min( 1, value ), 4, color, 2 );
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
