cbuffer Params : register(b0, space3)
{
    float4 u_params;
    float4 u_region;
    float4 u_shader0;
};

struct PSInput
{
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float2 cells = max(u_shader0.xy, float2(1.0, 1.0));
    float2 gridUv = uv * cells + float2(sin(u_params.x * 0.35), cos(u_params.x * 0.28)) * 0.15;
    float checker = fmod(floor(gridUv.x) + floor(gridUv.y), 2.0);
    float2 f = frac(gridUv);
    float edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
    float gridLine = 1.0 - smoothstep(0.00, max(0.001, u_shader0.z), edge);
    float3 a = float3(0.08, 0.10, 0.14);
    float3 b = float3(0.70, 0.78, 0.82);
    float3 color = lerp(a, b, checker);
    color = lerp(color, float3(1.0, 0.78, 0.24), gridLine * 0.75);
    return float4(saturate(color), input.Color.a);
}
