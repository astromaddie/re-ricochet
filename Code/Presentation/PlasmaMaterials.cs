namespace ReRicochet;

// Alpha profiles for additive camera-facing strips. The line shader maps U
// across the strip and V along it. Share a single copy per effect per arena.
internal sealed class PlasmaMaterials : IDisposable
{
    readonly List<(Texture Texture, Material Material)> resources = new();
    public readonly Material Core, Vapor, Flare, Spark;

    public PlasmaMaterials()
    {
        static float Bell( float x ) => MathF.Exp( -x * x );
        Core = Make( (x, t) => Bell( x * 3.7f ) * (1 - Bell( 14 * (1 - t) )) );
        Spark = Make( (x, t) => Bell( x * 3 ) * MathF.Pow( MathF.Sin( MathF.PI * t ), 0.7f ) );
        Vapor = Make( (x, t) =>
        {
            float f = MathF.Sin( t * 23 ) * 0.09f + MathF.Sin( t * 43 ) * 0.035f;
            float mist = 0.5f * Bell( x * 2.6f ) + 0.23f * Bell( (x - f) * 6 );
            float thread = 0.34f * Bell( (MathF.Abs( x ) - 0.36f + f) * 18 );
            return (mist + thread) * (1 - Bell( 9 * (1 - t) ));
        } );
        Flare = Make( (x, t) =>
        {
            float y = 2 * t - 1;
            float r = MathF.Sqrt( x * x + y * y );
            float a = MathF.Atan2( y, x );
            float noise = MathF.Sin( a * 7 ) * 0.03f + MathF.Sin( a * 19 ) * 0.016f;
            float rim = Bell( (r - 0.41f - noise) * 35 ) * (0.31f + 0.22f * MathF.Cos( a * 5 ) );
            return Bell( r * 6 ) + 0.48f * Bell( r * 2.6f ) + rim + 0.55f * Bell( y * 32 ) * Bell( x * 2.6f );
        } );
    }

    Material Make( Func<float, float, float> opacity )
    {
        const int size = 128;
        var data = new byte[size * size * 4];
        for ( int y = 0; y < size; y++ )
        for ( int x = 0; x < size; x++ )
        {
            int i = 4 * (y * size + x);
            data[i] = data[i + 1] = data[i + 2] = 255;
            float alpha = opacity( (x + 0.5f) * 2 / size - 1, (y + 0.5f) / size );
            float edge = Math.Min( Math.Min( x, size - 1 - x ), Math.Min( y, size - 1 - y ) );
            data[i + 3] = (byte)(255 * Math.Clamp( alpha, 0, 1 ) * Math.Clamp( edge / 3, 0, 1 ));
        }
        var texture = Texture.Create( size, size ).WithData( data ).Finish();
        var material = Material.Load( "materials/default/default_line.vmat" ).CreateCopy();
        material.Set( "g_tColor", texture );
        resources.Add( (texture, material) );
        return material;
    }

    public void Dispose()
    {
        foreach ( var resource in resources )
        {
            resource.Material.ReleaseCopy();
            resource.Texture.Dispose();
        }
    }
}
