using V = System.Numerics.Vector3;

namespace ReRicochet;

internal sealed partial class Stadium
{
    readonly Dictionary<Power, Model> icons = new();
    readonly ModelRenderer[] frost = new ModelRenderer[Arena.Seats];
    readonly Loss[] losses = new Loss[Arena.Seats];
    Model edge, ice, crystal;

    // Pickup colours are authored for display. The icon material adds nearly
    // 2x linear emission, so compensate before the bright channels clip.
    static Color PlasmaTint( Power power )
    {
        var tint = PowerStyle.Tint( power );
        return (tint * tint * 0.54f).WithAlpha( 1 );
    }

    static Color DiscTint( Frame frame, int seat )
    {
        var p = frame.Players[seat];
        if ( p.Guard > 0 ) return Palette.Gold;
        if ( p.Frozen > 0 ) return PowerStyle.Tint( Power.Freeze );
        return p.Power == Power.None ? Palette.Seat( frame, seat ) : PowerStyle.Tint( p.Power );
    }

    void BuildPickups( Course course, Material metal )
    {
        if ( cells.Length == 0 ) return;
        foreach ( var power in new[] { Power.Triple, Power.Fast, Power.Hard, Power.Freeze, Power.Vertical } )
            icons[power] = PowerModels.Pickup( metal, power );
        for ( int i = 0; i < cells.Length; ++i )
        {
            var center = course.Classic != null ? World( course.Classic.Pickups[i] )
                : World( course.Pads[course.Cells[i]] ) + Vector3.Up * 52;
            cells[i] = Place( icons[Power.Triple], $"Cell {i}", castShadows: false );
            cellLights[i] = Lamp( "Cell light", center, Color.White, 155 );
        }
    }

    void DrawPickups( Frame frame, Vector3 viewer, float clock )
    {
        for ( int i = 0; i < cells.Length; ++i )
        {
            var power = frame.Powers[i];
            var model = cells[i];
            var lamp = cellLights[i];
            model.Enabled = lamp.Enabled = power != Power.None && frame.CellWait[i] <= 0;
            if ( !model.Enabled ) continue;
            if ( model.Model != icons[power] ) model.Model = icons[power];
            model.Tint = PlasmaTint( power );
            lamp.LightColor = PowerStyle.Tint( power );
            float pulse = MathF.Sin( clock * 3 + i );
            lamp.Intensity = 1.55f + 0.32f * pulse;
            model.WorldPosition = lamp.WorldPosition + Vector3.Up * (pulse * 3);
            // Keep thin icons readable across a deck, even at eye level.
            var eye = viewer - model.WorldPosition;
            var facing = Rotation.FromYaw( MathF.Atan2( eye.y, eye.x ) / Arena.Rad );
            model.WorldRotation = power switch {
                Power.Hard => facing * Rotation.FromPitch( 76 ) * Rotation.FromYaw( clock * 156 ),
                Power.Vertical => facing * Rotation.FromYaw( 27 * pulse ),
                Power.Fast => facing * Rotation.FromPitch( 27 + pulse * 7 ) * Rotation.FromYaw( clock * 180 ),
                _ => Rotation.FromYaw( clock * 74 + i * 61 )
            };
        }
    }

    void BuildEffects( Material metal, Material glow )
    {
        var blade = new Part( "Cutting edge", Color.White, true );
        blade.Ring( Vector3.Zero, 11.3f, 1.1f, 1.35f, 32, 0.84f );
        edge = Bake( blade, glow );
        ice = PowerModels.Frost( metal, false );
        crystal = PowerModels.Frost( metal, true );
    }

    // Separate from the live pilot so the local player also sees the hit.
    sealed class Loss
    {
        public SkinnedModelRenderer Body;
        public ModelRenderer Head;
        public PointLight Flash;
        public ModelRenderer[] Shards;
    }

    void BuildLoss( int i, GameObject pilot, Model suit, Model head )
    {
        frost[i] = Place( ice, "Frost", pilot, false );
        frost[i].Tint = PlasmaTint( Power.Freeze );
        var body = Node( "Headless suit" ).AddComponent<SkinnedModelRenderer>();
        body.UseAnimGraph = false;
        body.Model = suit;
        losses[i] = new Loss {
            Body = body,
            Head = Place( head, "Detached head" ),
            Flash = Lamp( "Split flash", Vector3.Zero, Color.White, 132 )
        };
    }

    static V Knockback( Runner p )
    {
        var dir = Arena.Unit( Arena.Flat( p.DeathDirection ) );
        return dir == V.Zero ? Arena.Direction( p.Yaw ) : dir;
    }

    static (Vector3 Eye, Vector3 Focus) LossCamera( Runner p )
    {
        var axis = World( Knockback( p ) );
        var side = Vector3.Cross( axis, Vector3.Up );
        var target = World( p.Pos ) + axis * 34 + Vector3.Up * 56;
        if ( Vector3.Dot( side, target ) > 0 ) side = -side;
        return (target + side * 184 + Vector3.Up * 49 - axis * 26, target);
    }

    void DrawLoss( int seat, Frame f, float age )
    {
        var p = f.Players[seat];
        var loss = losses[seat];
        float t = Math.Clamp( Arena.RespawnTime - p.Respawn + age, 0, Arena.RespawnTime );
        bool split = p.Respawn > 0 && p.Decapitated;
        bool shatter = p.Respawn > 0 && p.Shattered;
        loss.Head.Enabled = loss.Body.Enabled = split;
        loss.Flash.Enabled = (split || shatter) && t < 0.33f;
        if ( loss.Flash.Enabled )
        {
            loss.Flash.WorldPosition = World( p.Pos ) + Vector3.Up * (shatter ? 39 : 64);
            loss.Flash.LightColor = shatter ? Palette.Ice : Palette.Seat( f, seat );
            loss.Flash.Intensity = 6 * (1 - t / 0.33f);
        }
        if ( shatter && t < 1.1f ) Shatter( loss, p, t );
        else if ( loss.Shards != null && loss.Shards[0].Enabled )
            foreach ( var shard in loss.Shards ) shard.Enabled = false;
        if ( !split ) return;

        // Position from replicated time rather than frame deltas. The normal
        // movement sweep keeps the head and body on a deck or lets them fall
        // away into the void when struck in the air.
        var dir = Knockback( p );
        var facing = Rotation.FromYaw( p.Yaw );
        float drop = Math.Clamp( t / 0.58f, 0, 1 );
        float turn = drop * drop * (3 - 2 * drop) * 1.52f;
        var lean = Rotation.FromToRotation( Vector3.Up, World( dir ) * MathF.Sin( turn ) + Vector3.Up * MathF.Cos( turn ) );
        var drift = dir * (14 * drop) - V.UnitZ * (0.5f * Arena.Gravity * t * t);
        var floor = f.Course.MovePilot( p.Pos, ref drift, 1, out _ );
        float fade = Math.Clamp( (Arena.RespawnTime - t) / 0.46f, 0.01f, 1 );
        var suit = loss.Body;
        suit.Tint = loss.Head.Tint = Palette.Seat( f, seat );
        suit.WorldRotation = lean * facing;
        suit.WorldPosition = World( floor ) + Vector3.Up * (1 + 11 * MathF.Sin( turn ))
            + suit.WorldRotation.Up * (32 * (1 - fade));
        suit.WorldScale = Vector3.One * fade;
        ClassicPilot.Pose( suit, null, p, t );

        var joint = facing * ClassicPilot.HeadCenter;
        var start = p.Pos + new V( joint.x, joint.y, joint.z - 5 );
        var velocity = dir * 134 + V.UnitZ * (275 + 62 * p.DeathDirection.Z - 0.5f * Arena.Gravity * t);
        var point = f.Course.MovePilot( start, ref velocity, t, out _ );
        loss.Head.WorldPosition = World( point ) + Vector3.Up * 5;
        loss.Head.WorldRotation = facing * Rotation.From( t * 458, t * 262, t * 137 );
        loss.Head.WorldScale = Vector3.One * fade;
    }

    void Shatter( Loss loss, Runner p, float t )
    {
        // Allocate only on a frozen kill. Reuse these renderers on later lives.
        loss.Shards ??= Enumerable.Range( 0, 16 ).Select( _ => Place( crystal, "Ice shard", castShadows: false ) ).ToArray();
        for ( int i = 0; i < loss.Shards.Length; ++i )
        {
            var shard = loss.Shards[i];
            shard.Enabled = true;
            shard.Tint = PlasmaTint( Power.Freeze );
            var axis = Rotation.FromYaw( p.Yaw + 137.5f * i ).Forward;
            float height = 9 + i % 4 * 15 + t * (135 + i % 7 * 44 - Arena.Gravity * t * 0.5f);
            shard.WorldPosition = World( p.Pos ) + axis * (10 + t * (60 + i % 5 * 37)) +
                World( p.DeathDirection ) * (73 * t) + Vector3.Up * height;
            shard.WorldRotation = Rotation.From( 23 + t * (327 + i * 13), 137.5f * i, 439 * t );
            shard.WorldScale = Vector3.One * ((6 + i % 5 * 2) * Math.Clamp( 1 - t / 1.1f, 0.01f, 1 ));
        }
    }
}
