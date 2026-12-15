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
    float2 localUv = uv;
    float time = u_params.x;

    float3 topLeft = float3(0.02, 0.16, 0.38);
    float3 topRight = float3(0.94, 0.28, 0.16);
    float3 bottomLeft = float3(0.05, 0.68, 0.48);
    float3 bottomRight = float3(0.98, 0.82, 0.22);
    float cornerPulse = 0.06 * sin(time * 0.55);
    topLeft += float3(0.04, 0.02, 0.10) * cornerPulse;
    topRight += float3(0.10, 0.02, 0.02) * -cornerPulse;
    bottomLeft += float3(0.02, 0.10, 0.07) * -cornerPulse;
    bottomRight += float3(0.10, 0.08, 0.02) * cornerPulse;

    float3 top = lerp(topLeft, topRight, localUv.x);
    float3 bottom = lerp(bottomLeft, bottomRight, localUv.x);
    float3 gradient = lerp(top, bottom, localUv.y);
    float shimmer = 0.07 * sin((localUv.x * 9.0) + (localUv.y * 6.0) + (time * 0.9));
    float diagonal = smoothstep(0.04, 0.92, 1.0 - abs((localUv.x + localUv.y) - 1.0));
    float3 finalColor = saturate(gradient + shimmer + (diagonal * float3(0.05, 0.06, 0.08)));
    return float4(finalColor, input.Color.a);
}
