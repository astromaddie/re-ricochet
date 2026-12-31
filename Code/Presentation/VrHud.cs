namespace ReRicochet;

// Both eyes see the same physical surfaces. All dimensions are in arena inches.
internal sealed class VrHud
{
    readonly GameObject wrist, powers, alert, board, timer;
    readonly ModelRenderer[] charges = new ModelRenderer[Arena.MaxCharge];
    readonly TextRenderer shot, aim, status, heading, seconds;
    readonly TextRenderer[] pilots = new TextRenderer[Arena.Seats];

    public VrHud( GameObject root )
    {
        var material = Material.Load( "materials/signal.vmat" );
        const float width = 6.4f;
        wrist = Panel( root, material, "Left wrist", width, 1.4f );
        var disc = new Part( "Charge ring", Color.White, true );
        disc.Ring3D( Vector3.Zero, 0.42f, 0.15f, 0.06f, Rotation.FromPitch( 90 ), 24, 1.04f );
        var mesh = new Mesh( material );
        mesh.CreateBuffers( disc.BuildVertices() );
        var ring = Model.Builder.AddMesh( mesh ).Create();
        for ( int i = 0; i < charges.Length; ++i )
        {
            var node = new GameObject( wrist, true, "Charge ring" ) { NetworkMode = NetworkMode.Never };
            node.LocalPosition = new Vector3( -0.12f, (1 - i) * 1.96f, 0 );
            charges[i] = node.AddComponent<ModelRenderer>();
            charges[i].Model = ring;
            charges[i].RenderType = ModelRenderer.ShadowRenderType.Off;
        }
        // Grow toward the forearm's upper edge only when there's more to show.
        powers = Panel( wrist, material, "Active powers", width, 0.9f );
        powers.LocalPosition = Vector3.Up * 1.15f;
        shot = Line( powers, 0, 0, 0.57f, Palette.Ivory );
        aim = Line( powers, 0, 0, 0.57f, Palette.Gold );
        alert = Panel( wrist, material, "Cooldown", width, 0.9f );
        status = Line( alert, 0, 0, 0.55f, Palette.Ice );

        timer = Panel( root, material, "Countdown", 4.6f, 4.6f );
        seconds = Line( timer, 0, 0, 3.1f, Palette.Ivory );
        board = Panel( root, material, "Match board", 52, 25 );
        heading = Line( board, 0, 9.1f, 2.45f, Palette.Gold );
        for ( int i = 0; i < pilots.Length; i++ )
            pilots[i] = Line( board, i % 2 == 0 ? 12 : -12, 5.1f - 3.3f * (i / 2), 2.1f, Palette.Seat( i ) );
        Set( Line( board, 0, -2.7f, 1.8f, Palette.Ivory ), "RT   Throw      LT   Parry      Right click   Decap" );
        Set( Line( board, 0, -5.9f, 1.8f, Palette.Ivory ), "A   Jump      B   Dash      X   Gate      Hold Y   Scores" );
        Set( Line( board, 0, -9.1f, 1.8f, Palette.Ivory ), "L   Move      R   Snap turn      Left click   Recenter" );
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

    static string Short( string text, int limit ) => text.Length <= limit ? text : text[..limit];

    void Wrist( Frame f, int local )
    {
        var self = f.Players[local];
        for ( int i = 0; i < charges.Length; i++ )
            charges[i].Tint = i < self.Charge ? Palette.Seat( f, local ) : Palette.Steel;

        bool powered = self.Power != Power.None;
        powers.Enabled = powered || self.Vertical;
        if ( powers.Enabled )
        {
            shot.Enabled = powered;
            aim.Enabled = self.Vertical;
            if ( powered )
            {
                shot.LocalPosition = new Vector3( -0.12f, self.Vertical ? 1.53f : 0, 0 );
                var tint = PowerStyle.Tint( self.Power );
                if ( shot.Color != tint ) shot.Color = tint;
                string name = self.Power == Power.Hard ? "POWER" : self.Power.ToString().ToUpperInvariant();
                Set( shot, $"{name} {self.PowerShots}" );
            }
            if ( self.Vertical )
            {
                aim.LocalPosition = new Vector3( -0.12f, powered ? -1.53f : 0, 0 );
                Set( aim, $"TILT {MathF.Ceiling( self.AimTime )}s" );
            }
        }

        string cue = self.Frozen > 0 ? $"FROZEN {MathF.Ceiling( self.Frozen )}s" :
            f.Course.GateExit( f.Course.Ground( self ) ) >= 0 && self.GateWait <= 0 ? "X   GATE" :
            self.GuardWait > 0 && self.DashWait > 0 ? "PARRY     DASH" :
            self.GuardWait > 0 ? "PARRY" : self.DashWait > 0 ? "DASH" : "";
        alert.Enabled = cue.Length > 0;
        if ( !alert.Enabled ) return;
        alert.LocalPosition = Vector3.Up * (powers.Enabled ? 2.05f : 1.15f);
        Set( status, cue );
    }

    static void Anchor( GameObject panel, Transform head )
    {
        // A stable bearing lets the player scan without inheriting head roll.
        if ( !panel.Enabled || Vector3.Dot( panel.WorldRotation.Forward, head.Forward ) < 0.5f )
            panel.WorldRotation = Rotation.LookAt( head.Forward );
        panel.WorldPosition = head.Position + panel.WorldRotation.Forward * 68;
        panel.Enabled = true;
    }

    public void Draw( Frame f, int local, bool scores, Transform head, Transform offHand, bool tracked )
    {
        var self = f.Players[local];
        var center = offHand.Position - offHand.Forward * 2.5f + offHand.Up * 2.2f;
        var offset = center - head.Position;
        // Roll the left grip toward the eyes to read it. Hide the display at
        // arm's rest, behind the viewer or inside the near comfort limit.
        bool show = scores || f.Winner >= 0;
        float wait = MathF.Max( f.Countdown, self.Respawn );
        wrist.Enabled = !show && wait <= 0 && tracked && offset.Length > 11 && Vector3.Dot( head.Forward, offset.Normal ) > 0.64f
            && Vector3.Dot( offHand.Up, -offset.Normal ) > 0.18f;
        if ( wrist.Enabled )
        {
            wrist.WorldTransform = new Transform( center, Rotation.LookAt( offset.Normal ) );
            Wrist( f, local );
        }

        if ( !show && wait > 0 )
        {
            Anchor( timer, head );
            Set( seconds, $"{MathF.Ceiling( wait )}" );
        }
        else timer.Enabled = false;
        if ( !show )
        {
            board.Enabled = false;
            return;
        }

        Anchor( board, head );
        Set( heading, f.Winner >= 0 ? $"{Short( f.WinnerName, 14 )} WINS" :
            $"FIRST TO {f.Target}" );
        for ( int i = 0; i < pilots.Length; i++ )
        {
            var p = f.Players[i];
            var color = Palette.Seat( f, i );
            if ( pilots[i].Color != color ) pilots[i].Color = color;
            Set( pilots[i], $"{(i == local ? "YOU" : Short( p.Name, 10 ))}    {p.Score}" );
        }
    }
}
