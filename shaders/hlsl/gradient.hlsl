cbuffer Params : register(b0, space3)
{
    float4 u_params;
    float4 u_region;
    float4 u_shader0;
    float4 u_shader1;
    float4 u_shader2;
    float4 u_shader3;
    float4 u_shader4;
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
    float animationEnabled = step(0.5, u_shader0.x);
    float animationSpeed = max(0.0, u_shader0.y);
    float shimmerAmount = max(0.0, u_shader0.z);
    float gradientType = u_shader0.w;
    float time = u_params.x * animationSpeed * animationEnabled;
    float2 gradientDrift = animationEnabled * shimmerAmount * 0.35 * float2(
        sin((uv.y * 6.28318) + (time * 0.37)),
        cos((uv.x * 6.28318) - (time * 0.29)));
    localUv = saturate(uv + gradientDrift);

    float3 topLeft = u_shader1.rgb;
    float3 topRight = u_shader2.rgb;
    float3 bottomLeft = u_shader3.rgb;
    float3 bottomRight = u_shader4.rgb;
    float pulse = sin(time * 0.55) * 0.06;
    topLeft += float3(0.04, 0.02, 0.10) * pulse;
    topRight -= float3(0.10, 0.02, 0.02) * pulse;
    bottomLeft -= float3(0.02, 0.10, 0.07) * pulse;
    bottomRight += float3(0.10, 0.08, 0.02) * pulse;

    float3 top = lerp(topLeft, topRight, localUv.x);
    float3 bottom = lerp(bottomLeft, bottomRight, localUv.x);
    float linearMix = localUv.y;
    float radialMix = saturate(length(localUv - 0.5) * 1.55);
    float colorMix = lerp(linearMix, radialMix, step(1.5, gradientType));
    float3 color = lerp(top, bottom, colorMix);
    float shimmer = shimmerAmount * sin((localUv.x * 9.0) + (localUv.y * 6.0) + (time * 0.9));
    float diagonal = smoothstep(0.04, 0.92, 1.0 - abs((localUv.x + localUv.y) - 1.0));
    color = saturate(color + shimmer + (diagonal * float3(0.05, 0.06, 0.08)));
    return float4(color, input.Color.a);
}
