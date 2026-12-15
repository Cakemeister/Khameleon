cbuffer Params : register(b0, space3)
{
    // x = elapsed seconds, y = frame width, z = frame height.
    float4 u_params;
    // The element's rectangle as fractions of the frame: xy = min, zw = max.
    float4 u_region;
};

Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

struct PSInput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

float3 Hue(float h)
{
    return saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
}

// Animated colour for text: a band of hues sweeps across the whole element (not per glyph, so it reads as
// one flowing gradient) with a gentle vertical wave and a travelling shimmer. The glyph texture supplies
// the shape, and the draw colour's brightness scales the result so a black drop shadow stays black.
float4 main(PSInput input) : SV_Target0
{
    float4 glyph = Texture.Sample(Sampler, input.TexCoord);
    float2 frameSize = max(u_params.yz, float2(1.0, 1.0));
    float2 screenUv = input.Position.xy / frameSize;
    float2 regionSpan = max(u_region.zw - u_region.xy, float2(0.0001, 0.0001));
    float2 local = (screenUv - u_region.xy) / regionSpan;
    float time = u_params.x;

    float sweep = (local.x * 1.4) - (time * 0.35) + (sin((local.y * 6.0) + (time * 2.0)) * 0.05);
    float shimmer = 0.82 + (0.18 * sin((local.x * 22.0) - (time * 5.0)));
    float3 color = Hue(frac(sweep)) * shimmer;
    float brightness = max(input.Color.r, max(input.Color.g, input.Color.b));
    return float4(saturate(color * brightness * glyph.rgb), glyph.a * input.Color.a);
}
