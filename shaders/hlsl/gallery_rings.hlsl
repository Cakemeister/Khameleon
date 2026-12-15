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
    float2 p = uv - float2(0.48 + sin(u_params.x * 0.18) * 0.08, 0.52);
    p.x *= max(u_params.y / max(u_params.z, 1.0), 0.2);
    float radius = length(p);
    float rings = sin((radius * u_shader0.x) + sin(uv.x * 13.0) * 0.9 + u_params.x * u_shader0.y);
    float grain = sin((uv.x * 45.0) + (uv.y * 9.0) + u_params.x * 0.22) * 0.06;
    float mixValue = 0.5 + 0.5 * rings + grain;
    float3 lightWood = float3(0.74, 0.48, 0.22);
    float3 darkWood = float3(0.23, 0.12, 0.045);
    float3 color = lerp(darkWood, lightWood, smoothstep(0.28, 0.82, mixValue));
    return float4(saturate(color), input.Color.a);
}
