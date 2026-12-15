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

float Hash21(float2 p)
{
    return frac(sin(dot(p, float2(41.0, 289.0))) * 43758.5453);
}

float Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), u.x),
        lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + 1.0), u.x),
        u.y);
}

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float time = u_params.x * u_shader0.x;
    float height = 1.0 - uv.y;
    float sway = (Noise(float2(height * 3.2, time * 0.32)) - 0.5) * (0.10 + (height * 0.22));
    float2 flameUv = float2((uv.x + sway) * u_shader0.y, (height * u_shader0.y * 1.35) - time);
    float broad = Noise(flameUv);
    float detail = Noise((flameUv * float2(2.1, 2.8)) + float2(-time * 0.35, time * 0.18));
    float sparks = Noise((flameUv * float2(4.4, 5.8)) + float2(time * 0.22, -time * 0.45));
    float turbulence = (broad * 0.58) + (detail * 0.29) + (sparks * 0.13);
    float body = saturate((uv.y * 1.18) + ((turbulence - 0.47) * 1.55));
    float flame = smoothstep(0.18, 0.90, body);
    float core = smoothstep(0.58, 1.0, body);
    float hotCore = smoothstep(0.82, 1.0, body);
    float3 color = lerp(float3(0.08, 0.005, 0.0), float3(0.86, 0.08, 0.005), flame);
    color = lerp(color, float3(1.0, 0.48, 0.02), core);
    color = lerp(color, float3(1.0, 0.92, 0.35), hotCore);
    return float4(saturate(color), input.Color.a * smoothstep(0.05, 0.42, flame));
}
