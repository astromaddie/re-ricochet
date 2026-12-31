import sbox.surface.v1;

// The mesh encodes the polished finish and the light strip independently.
// Keep reflections on the blade visible even at full power.
[Features( FeatureSet.Sbox ), VertexLayout( VertexLayout.Standard ), ShaderFlag( "NeedsLightProbe" )]
public struct DiscMetal : ISurface
{
    public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
    {
        float3 dye = i.VertexTint.rgb;
        float polish = saturate( i.Uv.x );
        float lamp = saturate( i.Uv.x - 1.0 );
        float edge = 1.0 - saturate( abs( dot( i.FaceNormal, i.View ) ) );
        float sweep = cos( i.Uv.y * 2.0 + 1.2 );
        float glint = pow( saturate( sweep ), 12.0 );
        float3 alloy = lerp( float3( 0.025, 0.032, 0.052 ), float3( 0.64, 0.76, 0.9 ), polish );
        o.Albedo = lerp( alloy * (0.66 + 0.34 * dye), dye * 0.14, lamp );
        o.Roughness = lerp( 0.5, 0.21, polish );
        o.Metalness = 0.86 * (1.0 - lamp);
        o.Emission = alloy * (0.09 + 0.19 * edge + 0.33 * glint) * (1.0 - lamp)
            + dye * (lamp * 1.95 + 0.065 * polish);
        o.Opacity = 1.0;
    }
}
