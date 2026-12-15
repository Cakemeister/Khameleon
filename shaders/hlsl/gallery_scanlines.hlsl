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
    float lines = max(8.0, u_shader0.x);
    float scanWave = sin((uv.y * lines * 6.2831853) + u_params.x * 1.2);
    float mask = 1.0 - (u_shader0.y * smoothstep(-0.15, 0.95, scanWave));
    float curve = distance(uv, 0.5);
    float vignette = 1.0 - smoothstep(0.42, 0.78, curve);
    float3 color = lerp(float3(0.02, 0.10, 0.12), float3(0.38, 0.86, 0.78), uv.x);
    color *= mask * (0.55 + vignette * 0.55);
    color += smoothstep(0.48, 0.50, abs(frac((uv.x + u_params.x * 0.08) * 3.0) - 0.5)) * u_shader0.z;
    return float4(saturate(color), input.Color.a);
}
