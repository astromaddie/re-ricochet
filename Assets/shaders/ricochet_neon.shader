import sbox.surface.v1;

// The WAD mask carries both colours on a split deck. No diffuse or specular
// response on the backing, even at grazing angles under bright arena lights.
[Features( FeatureSet.Sbox ), VertexLayout( VertexLayout.Standard )]
public struct RicochetNeon : ISurface
{
    [Opacity, Channel( Mask.RGB, Inputs.Color ), TextureAttribute( "RepresentativeTexture" )] Texture2D Color;
    [Group( "Neon" ), Range( 0, 12 )] float NeonGain = 4.0;

    public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
    {
        float3 mask = i.Sample( Color, i.Uv ).rgb;

        // Subtract the shared component to keep the red and blue edges pure.
        // The low cutoff removes BC compression noise around black texels.
        float2 bands = saturate( (mask.rb - mask.br - 0.006) * 1.01 );
        // The original gradients put more green in the middle of each band.
        // Keep a narrow hot core inside the saturated outer colour.
        float2 core = smoothstep( float2( 0.017, 0.045 ), float2( 0.112, 0.2 ), mask.gg );
        core *= core;
        float3 red = float3( 1.0, 0.005, 0.009 ) + core.x * float3( 0.0, 0.115, 0.095 );
        float3 blue = float3( 0.003, 0.027, 1.0 ) + core.y * float3( 0.084, 0.164, 0.0 );

        o.Emission = (bands.x * red + bands.y * blue) * NeonGain;
        o.Albedo = float3( 0, 0, 0 );
        o.Opacity = 1.0;
        o.Unlit = true;
        o.Fog = false;
    }
}
