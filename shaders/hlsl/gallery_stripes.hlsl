cbuffer Params : register(b0, space3)
{
    float4 u_params;
    float4 u_region;
    float4 u_shader0;
    float4 u_shader1;
    float4 u_shader2;
};

struct PSInput
{
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float bands = max(1.0, u_shader0.x);
    float tilt = u_shader0.y;
    float softness = max(0.001, u_shader0.z);
    float coord = (uv.x + uv.y * tilt) * bands - (u_params.x * 0.45);
    float stripe = smoothstep(0.5 - softness, 0.5 + softness, frac(coord));
    float3 color = lerp(u_shader1.rgb, u_shader2.rgb, stripe);
    float highlight = smoothstep(0.98, 0.40, abs(uv.y - 0.5));
    color += highlight * 0.08;
    return float4(saturate(color), input.Color.a);
}
