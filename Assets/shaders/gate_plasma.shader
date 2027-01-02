import sbox.surface.v1;

// Continuous flow in gate-local UVs. Both faces of the opening and both
// eyes in VR see the same field. Only the fine filaments reach bloom.
[Features( FeatureSet.Sbox ), VertexLayout( VertexLayout.Standard )]
public struct GatePlasma : ISurface
{
    float Current( float2 p, float t )
    {
        return sin( p.x * 4.2 + sin( p.y * 5.0 + t ) - t )
            + 0.5 * sin( p.y * 8.0 + p.x * 3.0 + 1.4 * t )
            + 0.23 * sin( 16.0 * p.x - p.y * 11.0 - t );
    }

    public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
    {
        float2 p = i.Uv * 2.0 - 1.0;
        float r = saturate( length( p ) );
        float t = i.Time * 1.45;
        float angle = 3.4 * r - 0.42 * t;
        float2 q = p * cos( angle ) + float2( -p.y, p.x ) * sin( angle );
        float cloud = Current( q, t );
        float stream = Current( q.yx * 1.4 + 0.18 * cloud, -0.73 * t );
        float wave = 12.0 * r - 2.1 * t + cloud * 1.9 + stream * 0.58;
        float filament = 1.0 - abs( sin( wave ) );
        float edge = smoothstep( 0.72, 1.0, r );
        float energy = smoothstep( -1.2, 1.1, stream + cloud * 0.6 );
        float3 mist = lerp( float3( 0.012, 0.002, 0.074 ), float3( 0.21, 0.021, 0.78 ), energy );
        float3 arc = lerp( float3( 0.17, 0.28, 1.0 ), float3( 0.78, 0.09, 1.0 ), energy );
        float3 plasma = mist * (0.27 + 0.9 * r) + arc * (
            (0.34 * pow( filament, 2.0 ) + 2.2 * pow( filament, 10.0 )) * (0.09 + r * energy)
            + edge * edge * 1.65 );
        o.Emission = plasma * i.VertexTint.rgb;
        o.Albedo = float3( 0, 0, 0 );
        o.Opacity = 1.0;
        o.Unlit = true;
        o.Fog = false;
    }
}
