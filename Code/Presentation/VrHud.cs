namespace ReRicochet;

// Both eyes see the same physical surfaces. All dimensions are in arena inches.
internal sealed class VrHud
{
    readonly GameObject wrist, board;
    readonly TextRenderer charges, actions, status, heading, message;
    readonly TextRenderer[] pilots = new TextRenderer[Arena.Seats];

    public VrHud( GameObject root )
    {
        var material = Material.Load( "materials/signal.vmat" );
        wrist = Panel( root, material, "Left wrist", 9.6f, 3.55f );
        charges = Line( wrist, 0, 1.03f, 0.74f, Palette.Ivory );
        actions = Line( wrist, 0, 0, 0.58f, Palette.Ice );
        status = Line( wrist, 0, -1.03f, 0.61f, Palette.Gold );

        board = Panel( root, material, "Match board", 59, 33 );
        heading = Line( board, 0, 12.6f, 2.65f, Palette.Gold );
        for ( int i = 0; i < pilots.Length; i++ )
            pilots[i] = Line( board, i % 2 == 0 ? 14 : -14, 7.9f - 3.6f * (i / 2), 2.1f, Palette.Seat( i ) );
        message = Line( board, 0, 0, 1.9f, Palette.Ivory );
        Set( Line( board, 0, -4.7f, 1.82f, Palette.Ice ), "Right trigger   THROW     /     Left trigger   PARRY" );
        Set( Line( board, 0, -7.75f, 1.82f, Palette.Ice ), "Left stick   WALK     /     Right stick   SNAP TURN" );
        Set( Line( board, 0, -10.8f, 1.82f, Palette.Ice ), "A   JUMP      B   DASH      X   GATE      Hold Y   SCORES" );
        Set( Line( board, 0, -13.85f, 1.82f, Palette.Ice ), "Click left stick to recenter" );
    }

    static GameObject Panel( GameObject root, Material material, string name, float width, float height )
    {
        var panel = new GameObject( root, false, name ) { NetworkMode = NetworkMode.Never };
        var part = new Part( name, Palette.Ink, true );
        part.Box( Vector3.Zero, new( 0.12f, width, height ) );
        var mesh = new Mesh( material );
        mesh.CreateBuffers( part.BuildVertices() );
        var back = panel.AddComponent<ModelRenderer>();
        back.Model = Model.Builder.AddMesh( mesh ).Create();
        back.Tint = new Color( 0.008f, 0.012f, 0.027f );
        back.RenderType = ModelRenderer.ShadowRenderType.Off;
        return panel;
    }

    static TextRenderer Line( GameObject panel, float left, float up, float size, Color color )
    {
        var line = new GameObject( panel, true, "Label" ) { NetworkMode = NetworkMode.Never };
        line.LocalPosition = new Vector3( -0.12f, left, up );
        var label = line.AddComponent<TextRenderer>();
        label.TextScope = new TextRendering.Scope( "", color, 48, "Roboto", 700 );
        label.Scale = size / 48;
        label.FogStrength = 0;
        return label;
    }

    static void Set( TextRenderer label, string text )
    {
        if ( label.Text != text ) label.Text = text;
    }

    static string Ready( float wait ) => wait > 0 ? $"{wait:0.0}s" : "OK";
    static string Short( string text, int limit ) => text.Length <= limit ? text : text[..limit];

    public void Draw( Frame f, int local, bool scores, Transform head, Transform offHand, bool tracked )
    {
        var self = f.Players[local];
        var center = offHand.Position - offHand.Forward * 2.5f + offHand.Up * 2.2f;
        var offset = center - head.Position;
        // Roll the left grip toward the eyes to read it. Hide the display at
        // arm's rest, behind the viewer or inside the near comfort limit.
        bool show = scores || f.Winner >= 0 || f.Countdown > 0 || self.Respawn > 0;
        wrist.Enabled = !show && tracked && offset.Length > 11 && Vector3.Dot( head.Forward, offset.Normal ) > 0.64f
            && Vector3.Dot( offHand.Up, -offset.Normal ) > 0.18f;
        if ( wrist.Enabled )
        {
            wrist.WorldTransform = new Transform( center, Rotation.LookAt( offset.Normal ) );
            Set( charges, $"DISCS  {self.Charge} / 2     SCORE  {self.Score}" );
            Set( actions, $"PARRY  {Ready( self.GuardWait )}     DASH  {Ready( self.DashWait )}" );
            Set( status, self.Stun > 0 ? "STUNNED" : self.HitFlash > 0 ? "HIT" :
                self.Guard > 0 ? "PARRY ACTIVE" : self.Shield > 0 ? "SHIELDED" :
                f.Course.GateExit( f.Course.Ground( self ) ) >= 0 ? self.GateWait > 0
                    ? $"GATE  {Ready( self.GateWait )}" : "X   CROSS GATE" :
                self.Capture > 0 ? $"HOLD  {3 - self.Capture:0.0}s" : "Y   SCORES" );
        }

        if ( !show )
        {
            board.Enabled = false;
            return;
        }

        // Anchor once per opening so small head movements can scan the board.
        // Follow the player's translation without inheriting head roll.
        if ( !board.Enabled || Vector3.Dot( board.WorldRotation.Forward, head.Forward ) < 0.5f )
            board.WorldRotation = Rotation.LookAt( head.Forward );
        board.WorldPosition = head.Position + board.WorldRotation.Forward * 68;
        Set( heading, f.Winner >= 0 ? $"{Short( f.WinnerName, 14 )} WINS" :
            self.Respawn > 0 ? $"RESPAWN IN  {self.Respawn:0.0}s" :
            f.Countdown > 0 ? $"{Courses.FileName( f.Map ).ToUpperInvariant()}    /    START IN  {MathF.Ceiling( f.Countdown )}" :
            $"{Courses.FileName( f.Map ).ToUpperInvariant()}    /    FIRST TO {f.Target}" );
        for ( int i = 0; i < pilots.Length; i++ )
        {
            var p = f.Players[i];
            var color = Palette.Seat( f, i );
            if ( pilots[i].Color != color ) pilots[i].Color = color;
            Set( pilots[i], $"{(i == local ? "YOU" : Short( p.Name, 10 ))}    {p.Score}" );
        }
        Set( message, f.Winner >= 0 ? $"Next round in {MathF.Ceiling( f.Restart )}s" :
            !string.IsNullOrEmpty( f.Feed ) ? Short( f.Feed, 38 ) :
            f.HotPad >= 0 ? "Hold the gold pad for 3 seconds to score" : "Knock rivals off the decks to score" );
        board.Enabled = true;
    }
}
