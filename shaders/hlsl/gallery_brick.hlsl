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

float Hash21(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float2 bricks = max(u_shader0.xy, float2(1.0, 1.0));
    float mortar = saturate(u_shader0.z);
    float2 cellUv = uv * bricks;
    float row = floor(cellUv.y);
    cellUv.x += frac(row * 0.5);
    float2 f = frac(cellUv);
    float2 brickId = floor(cellUv);
    float edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
    float brickMask = smoothstep(mortar, mortar + 0.025, edge);
    float shade = 0.78 + Hash21(brickId) * 0.24;
    float3 brick = u_shader1.rgb * shade;
    brick += sin((uv.x + uv.y + u_params.x * 0.1) * 40.0) * 0.025;
    float3 color = lerp(u_shader2.rgb, brick, brickMask);
    return float4(saturate(color), input.Color.a);
}
