cbuffer Params : register(b0, space3)
{
    float4 u_params;
};

Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

struct PSInput
{
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float4 sampled = Texture.Sample(Sampler, clamp(uv, 0.0, 1.0));
    float sweep = 0.5 + (0.5 * sin((uv.x * 6.2831853) + (u_params.x * 0.65)));
    float3 tint = lerp(float3(0.82, 0.28, 0.17), float3(0.08, 0.62, 0.86), uv.y);
    float3 color = lerp(sampled.rgb, saturate(sampled.rgb + (tint * 0.45)), sweep * 0.55);
    return float4(color, sampled.a * input.Color.a);
}
