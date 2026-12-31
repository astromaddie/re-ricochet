import sbox.surface.v1;

// Standard vertex processing supplies the animated pose and per-renderer tint.
[Features( FeatureSet.Sbox ), VertexLayout( VertexLayout.Standard ), ShaderFlag( "NeedsLightProbe" )]
public struct RicochetCloth : ISurface
{
    [Opacity, Channel( Mask.RGB, Inputs.Color ), TextureAttribute( "RepresentativeTexture" )]
    Texture2D Color;

    public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
    {
        float3 fabric = i.Sample( Color, i.Uv ).rgb;

        // Use relative red dominance so the folds stay in the same group as
        // their highlights. Blend across filtered seams into the teal harness.
        float warmth = (fabric.r - fabric.b) / max( fabric.r, 0.006 );
        float panel = smoothstep( 0.48, 0.80, warmth );
        float3 dyed = i.VertexTint.rgb * (1.6 * fabric.r);
        o.Albedo = lerp( fabric, dyed, panel );
        o.Opacity = i.VertexTint.a;
        o.Roughness = 0.8;
        o.Metalness = 0.0;
    }
}
