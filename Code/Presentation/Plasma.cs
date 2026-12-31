namespace ReRicochet;

// The flight path is sampled in world space. A bank adds its exact contact
// between samples, so the afterglow follows both legs of the rebound.
internal sealed partial class Stadium
{
    readonly PlasmaMaterials plasma = new();
    readonly Dictionary<int, Wake> trails = new();
    readonly List<Burst> sparks = new();
    LineRenderer Strip( string name, GameObject parent, Material material, List<Vector3> points )
    {
        var line = Node( name, parent ).AddComponent<LineRenderer>();
        line.UseVectorPoints = true;
        line.VectorPoints = points;
        line.Face = SceneLineObject.FaceMode.Camera;
        line.SplineInterpolation = 1;
        line.Opaque = false;
        line.Additive = true;
        line.CastShadows = false;
        // Wrap would sample the bright start of a strip at its fading tip.
        line.Texturing = TrailTextureConfig.Default with {
            WorldSpace = false, Material = material,
            TextureAddressMode = Sandbox.Rendering.TextureAddressMode.Clamp
        };
        return line;
    }

    sealed class Wake
    {
        public readonly GameObject Root;
        readonly List<Vector3> points = new( 32 );
        readonly List<float> times = new( 32 );
        readonly LineRenderer core, halo;
        readonly PointLight glow;
        const float Life = 0.21f;
        Color tint;
        float opacity;

        public readonly float Birth;

        public Wake( Stadium view, float clock )
        {
            Birth = clock;
            Root = view.Node( "Plasma wake" );
            core = view.Strip( "Ion core", Root, view.plasma.Core, points );
            halo = view.Strip( "Ion halo", Root, view.plasma.Vapor, points );
            core.Width = new Curve( new Curve.Frame( 0, 0.35f ), new Curve.Frame( 1, 4.4f ) );
            halo.Width = new Curve( new Curve.Frame( 0, 4 ), new Curve.Frame( 1, 13 ) );
            glow = view.Lamp( "Disc light", Vector3.Zero, Color.White, 170 );
            glow.GameObject.Parent = Root;
        }

        public void Add( Vector3 point, float clock )
        {
            if ( points.Count > 0 )
            {
                float gap = (point - points[^1]).Length;
                // Never paint a line across the void when passing a portal.
                if ( gap > 225 ) { points.Clear(); times.Clear(); }
                else if ( gap < 0.2f ) return;
                else clock = MathF.Max( times[^1], clock );
            }
            points.Add( point );
            times.Add( clock );
        }

        static Gradient Fade( Color color, float strength )
        {
            var gradient = new Gradient();
            gradient.AddColor( 0, color * 0.2f );
            gradient.AddColor( 1, color );
            gradient.AddAlpha( 0, 0 );
            gradient.AddAlpha( 0.52f, strength * 0.34f );
            gradient.AddAlpha( 1, strength );
            return gradient;
        }

        public bool Draw( float clock, ModelRenderer disc, Color color )
        {
            while ( times.Count > 0 && (times.Count > 32 || clock - times[0] > Life) )
            {
                times.RemoveAt( 0 );
                points.RemoveAt( 0 );
            }
            glow.Enabled = disc != null && disc.Enabled;
            if ( glow.Enabled )
            {
                glow.WorldPosition = disc.WorldPosition;
                glow.LightColor = disc.Tint;
                glow.Intensity = 2;
            }
            if ( disc == null && times.Count < 2 ) return false;
            float intensity = disc != null ? 1 : Math.Clamp( 1 - (clock - times[^1]) / Life, 0, 1 );
            if ( disc == null ) color = tint;
            if ( tint != color || opacity != intensity )
            {
                tint = color;
                opacity = intensity;
                core.Color = Fade( color, 0.94f * intensity );
                halo.Color = Fade( color, 0.52f * intensity );
            }
            return true;
        }
    }

    sealed class Burst
    {
        public GameObject Root;
        public LineRenderer Shock;
        public readonly LineRenderer[] Streaks = new LineRenderer[10];
        public readonly Vector3[] Velocities = new Vector3[10];
        public PointLight Glow;
        public Vector3 Origin, Normal;
        public Color Color;
        public float Age;
    }

    public void Bank( int id, Vector3 point, Vector3 normal, Color tint, float clock )
    {
        if ( trails.TryGetValue( id, out var wake ) ) wake.Add( point, clock );
        var burst = sparks.FirstOrDefault( b => !b.Root.Enabled );
        if ( burst == null && sparks.Count < 8 )
        {
            var node = Node( "Plasma burst" );
            burst = new Burst {
                Root = node,
                Shock = Strip( "Shock", node, plasma.Flare, new( 2 ) ),
                Glow = Lamp( "Bank flash", point, tint, 206 )
            };
            for ( int i = 0; i < burst.Streaks.Length; i++ )
                burst.Streaks[i] = Strip( "Filaments", node, plasma.Spark, new( 3 ) );
            burst.Glow.GameObject.Parent = node;
            sparks.Add( burst );
        }
        burst ??= sparks.MaxBy( b => b.Age );
        burst.Root.Enabled = true;
        burst.Origin = point + normal * 2;
        burst.Normal = normal;
        burst.Glow.WorldPosition = point + normal * 25;
        burst.Glow.LightColor = burst.Color = tint;
        burst.Age = 0;

        // Scatter short-lived fragments into the free half-space. Impact
        // time and disc ID vary the grouping without using gameplay RNG.
        var basis = MathF.Abs( normal.z ) > 0.999f
            ? Rotation.FromPitch( normal.z > 0 ? 0 : 180 )
            : Rotation.FromToRotation( Vector3.Up, normal );
        float seed = id * 39.8f + clock * 121;
        for ( int i = 0; i < burst.Streaks.Length; ++i )
        {
            float spin = seed + i * 127.2f + MathF.Sin( seed + i ) * 37;
            var tangent = basis * Rotation.FromYaw( spin ).Forward;
            burst.Velocities[i] = tangent * (80 + (i * 63 % 155)) + normal * (33 + (i * 53 % 122));
        }
    }

    void DrawBursts( Vector3 viewer )
    {
        foreach ( var burst in sparks )
        {
            if ( !burst.Root.Enabled ) continue;
            float age = burst.Age;
            float t = age / 0.3f;
            if ( t >= 1 ) { burst.Root.Enabled = false; continue; }
            float fade = (1 - t) * (1 - t);
            var at = burst.Origin;
            var right = Vector3.Cross( viewer - at, Vector3.Up );
            var axis = right.Length > 0.01f ? right.Normal : Vector3.Right;
            var points = burst.Shock.VectorPoints;
            points.Clear();
            float radius = 18 + 51 * (1 - fade);
            // Keep the bright centre clear of the rail at grazing angles.
            var flare = at + burst.Normal * (radius * 0.18f);
            points.Add( flare - axis * radius );
            points.Add( flare + axis * radius );
            burst.Shock.Width = radius;
            burst.Shock.Color = burst.Color.WithAlpha( fade * fade );
            burst.Glow.Intensity = fade * fade * 4;
            for ( int i = 0; i < burst.Streaks.Length; i++ )
            {
                var line = burst.Streaks[i];
                float life = Math.Clamp( 1 - t * (1 + (i * 3 % 7) * 0.14f), 0, 1 );
                line.Enabled = life > 0;
                if ( !line.Enabled ) continue;
                float head = age + 0.023f;
                float length = (0.012f + 0.047f * life) * (0.7f + i % 3 * 0.14f);
                line.VectorPoints.Clear();
                for ( int j = 0; j < 3; ++j )
                {
                    float dt = MathF.Max( head * 0.32f, head - length * (1 - j * 0.5f) );
                    line.VectorPoints.Add( at + burst.Velocities[i] * dt + Vector3.Down * (240 * dt * dt) );
                }
                line.Width = 0.28f + 1.65f * life;
                line.Color = Color.Lerp( burst.Color, Color.White, 0.3f * life ).WithAlpha( life );
            }
            burst.Age += Time.Delta;
        }
    }
}
