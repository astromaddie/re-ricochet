import sbox.surface.v1;

// Only the thin light strips are in these meshes. Their dark housings keep
// using the arena's normal surface lighting.
[Features( FeatureSet.Sbox ), VertexLayout( VertexLayout.Standard )]
public struct ArenaGlow : ISurface
{
    [Group( "Neon" ), Range( 0, 12 )] float NeonGain = 4;

    public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
    {
        float3 colour = i.VertexTint.rgb;
        o.Emission = colour * colour * NeonGain;
        o.Albedo = float3( 0, 0, 0 );
        o.Opacity = 1.0;
        o.Unlit = true;
        o.Fog = false;
    }
}
