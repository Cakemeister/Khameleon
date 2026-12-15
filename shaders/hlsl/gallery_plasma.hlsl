cbuffer Params : register(b0, space3)
{
    float4 u_params;
    float4 u_region;
};

struct PSInput
{
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float2 p = (uv * 2.0) - 1.0;
    float time = u_params.x;
    float v = sin((p.x * 6.0) + time);
    v += sin((p.y * 8.0) - time * 0.8);
    v += sin((p.x + p.y) * 7.0 + time * 0.6);
    v += sin(length(p + float2(sin(time * 0.31), cos(time * 0.27))) * 12.0);
    v *= 0.25;
    float3 color = 0.5 + 0.5 * cos(6.2831853 * (float3(0.00, 0.33, 0.67) + v + time * 0.035));
    return float4(saturate(color), input.Color.a);
}
