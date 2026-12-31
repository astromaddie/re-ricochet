namespace ReRicochet;

internal static class Palette
{
    public static readonly Color Ink = new( 0.052f, 0.073f, 0.15f );
    public static readonly Color Steel = new( 0.25f, 0.32f, 0.48f );
    public static readonly Color Ice = new( 0.5f, 0.9f, 1f );
    public static readonly Color Gold = new( 1f, 0.7f, 0.16f );
    public static readonly Color Ivory = new( 1f, 0.96f, 0.87f );
    public static Color Seat( int index ) => index switch {
        0 => new Color( 0.21f, 1f, 0.79f ),
        1 => new Color( 1f, 0.42f, 0.11f ),
        2 => new Color( 1f, 0.27f, 0.58f ),
        _ => new Color( 0.56f, 0.53f, 1f )
    };
}
