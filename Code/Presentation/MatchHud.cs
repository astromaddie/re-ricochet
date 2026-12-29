namespace Bankshift;

internal static class MatchHud
{
    static readonly Color Ink = new( 0.026f, 0.047f, 0.10f, 0.93f );
    static readonly Color Paper = new( 0.99f, 0.98f, 0.92f );
    static readonly Color Muted = new( 0.71f, 0.78f, 0.86f );
    static readonly Color Gold = new( 1, 0.79f, 0.29f );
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
        Locator( p, self, frame.HotPad, 90 - halfWidth, 90 - halfHeight );
        if ( frame.Countdown > 0 )
        {
            Box( p, -304, -110, 608, 220, Ink, 12 );
            Label( p, "BANKSHIFT", -275, -83, 550, 18, Ready );
            Label( p, $"{MathF.Ceiling( frame.Countdown )}", -150, -31, 300, 68, Paper );
            Help( p, 24, frame.HotPad >= 0 );
            return;
        }

        if ( self.Respawn > 0 )
        {
            Box( p, -116, -27, 232, 54, Ink, 8 );
            Label( p, $"RESPAWN IN  {self.Respawn:0.0} s", -114, 0, 228, 18, Paper );
            return;
        }

        Crosshair( p, self );
        Actions( p, self, halfHeight - 56, Palette.Seat( local ) );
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
            var color = Palette.Seat( i );
            Box( p, x + 5, top + 43, 104, 3, color );
            Label( p, i == local ? "YOU" : pilot.Name, x + 6, top + 23, 66, 15, color );
            Label( p, pilot.Score.ToString(), x + 72, top + 23, 36, 24, Paper );
        }
        if ( string.IsNullOrWhiteSpace( frame.Feed ) ) return;
        Box( p, -222, top + 54, 444, 31, Ink.WithAlpha( 0.83f ), 5 );
        Label( p, frame.Feed, -212, top + 69, 424, 16, Paper, weight: 500 );
    }

    // Show only the local pilot and objective. World +X is up, +Y is left.
    static void Locator( Painter p, Runner self, int pad, float x, float y )
    {
        using var scope = p.Scope();
        p.Translate( x, y );
        p.Fill = Ink;
        p.Circle( Vector2.Zero, 68 );
        p.Rotate( self.Yaw );
        const float unit = 30 / Arena.Spacing;
        const float side = 2 * Arena.HalfPad * unit;
        for ( int i = 0; i < 9; i++ )
        {
            var center = Arena.Pad( i ) * unit;
            Box( p, -center.Y - side / 2, -center.X - side / 2, side, side,
                i == pad ? Gold : Muted.WithAlpha( 0.3f ), 3 );
        }
        if ( self.Respawn > 0 ) return;
        var marker = new Vector2( -self.Pos.Y * unit, -self.Pos.X * unit );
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
        Box( p, -314, -211, 628, 422, Ink.WithAlpha( 0.97f ), 12 );
        string title = !finished ? "BANKSHIFT" :
            frame.WinnerOwner == frame.Players[local].Owner ? "YOU WIN" : $"{frame.WinnerName} wins";
        Label( p, title, -280, -164, 384, 32, finished ? Gold : Paper, TextFlag.LeftCenter );
        string target = finished ? $"NEXT ROUND IN {MathF.Ceiling( frame.Restart )}" : $"FIRST TO {frame.Target}";
        Label( p, target, 110, -164, 170, 16, Muted, TextFlag.RightCenter );
        int row = 0;
        foreach ( int i in Enumerable.Range( 0, frame.Players.Length ).OrderByDescending( i => frame.Players[i].Score ) )
        {
            var pilot = frame.Players[i];
            float y = -100 + 53 * row++;
            var color = Palette.Seat( i );
            Box( p, -280, y - 24, 560, 48, color.WithAlpha( i == local ? 0.17f : 0.06f ), 4 );
            Box( p, -280, y - 19, 4, 38, color );
            Label( p, pilot.Name, -255, y, 288, 21, color, TextFlag.LeftCenter );
            string tag = i == local ? "YOU" : pilot.Owner == Guid.Empty ? "BOT" : "";
            Label( p, tag, 50, y, 80, 14, i == local ? Paper : Muted );
            Label( p, pilot.Score.ToString(), 165, y, 90, 24, Paper, TextFlag.RightCenter );
        }
        Help( p, 124, frame.HotPad >= 0 );
    }

    static void Help( Painter p, float y, bool objective )
    {
        string rules = objective
            ? "KO +1     /     Bank shot KO +2     /     Hold gold alone for 3s +1"
            : "KO +1     /     Bank shot KO +2";
        Label( p, rules, -290, y, 580, 17, Gold );
        Label( p, "WASD move    /    Cyan arrows launch    /    SPACE jump    /    SHIFT dash", -290, y + 30, 580, 16, Paper, weight: 500 );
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
