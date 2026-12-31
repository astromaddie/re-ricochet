namespace ReRicochet;

internal static class Palette
{
    public static readonly Color Ink = new( 0.052f, 0.073f, 0.15f );
    public static readonly Color Steel = new( 0.25f, 0.32f, 0.48f );
    public static readonly Color Ice = new( 0.5f, 0.9f, 1f );
    public static readonly Color Gold = new( 1f, 0.7f, 0.16f );
    public static readonly Color Ivory = new( 1f, 0.96f, 0.87f );
    static readonly UniformRgb[] defaults = UniformRgb.Defaults();

    public static Color Opaque( UniformRgb color ) => new( color.R / 255f, color.G / 255f, color.B / 255f );
    public static Color Seat( int index ) => Opaque( defaults[index] );
    public static Color Seat( Frame f, int index ) => Opaque( f.Uniforms[index] );
}
