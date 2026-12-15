cbuffer Params : register(b0, space3)
{
    float4 u_params;
    float4 u_region;
    float4 u_shader0;
    float4 u_shader1;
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
    float3 normal = normalize(float3(p.x, -p.y, sqrt(saturate(1.0 - dot(p, p)))));
    float3 light = normalize(float3(0.35 + sin(u_params.x * 0.7) * 0.25, -0.55, 0.85));
    float ndl = dot(normal, light) * 0.5 + 0.5;
    float rim = pow(1.0 - saturate(normal.z), 2.0);
    float3 cool = u_shader0.rgb;
    float3 warm = u_shader1.rgb;
    float3 color = lerp(cool, warm, smoothstep(0.12, 0.95, ndl));
    color += rim * float3(0.36, 0.55, 0.72);
    color *= smoothstep(1.08, 0.72, length(p));
    return float4(saturate(color), input.Color.a);
}
