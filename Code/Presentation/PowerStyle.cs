namespace ReRicochet;

internal static class PowerStyle
{
    public static Color Tint( Power power ) => power switch
    {
        Power.Hard => new Color( 1, 0.24f, 0.18f ),
        Power.Triple => new Color( 0.78f, 0.43f, 1 ),
        Power.Fast => new Color( 0.36f, 1, 0.38f ),
        Power.Freeze => new Color( 0.26f, 0.84f, 1 ),
        Power.Vertical => new Color( 1, 0.76f, 0.12f ),
        _ => Color.White
    };
}
