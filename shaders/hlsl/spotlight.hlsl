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

float DistanceToSegment(float2 p, float2 a, float2 b, out float t)
{
    float2 ab = b - a;
    float denominator = max(dot(ab, ab), 0.00001);
    t = saturate(dot(p - a, ab) / denominator);
    float2 closest = a + (ab * t);
    return length(p - closest);
}

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float time = u_params.x;
    float sweep = sin(time * 0.75);
    float secondarySweep = sin((time * 0.52) + 1.7);
    float2 lightTop = u_shader0.xy;
    float2 lightTarget = u_shader0.zw + float2((secondarySweep * 0.12) - (sweep * 0.05), 0.0);
    lightTop.y = 0.0;
    lightTarget.y = 1.0;
    float coneWidth = max(0.01, u_shader1.x);
    float lightStrength = max(0.0, u_shader1.y);
    float poolStrength = saturate(u_shader1.z);
    float shadowStrength = saturate(u_shader1.w);
    float3 lightColor = saturate(u_shader2.rgb);

    float coneT;
    float coneDistance = DistanceToSegment(uv, lightTop, lightTarget, coneT);
    float widening = lerp(coneWidth * 0.25, coneWidth, coneT);
    float cone = smoothstep(widening, widening * 0.20, coneDistance);
    cone *= smoothstep(0.0, 0.08, coneT);

    float2 poolUv = (uv - lightTarget) / float2(coneWidth * 1.45, coneWidth * 0.42);
    float pool = smoothstep(1.15, 0.10, dot(poolUv, poolUv)) * poolStrength;

    float2 shadowCenter = lightTarget + float2(0.16, 0.16);
    float2 shadowUv = (uv - shadowCenter) / float2(coneWidth * 1.10, coneWidth * 0.30);
    float shadow = smoothstep(1.0, 0.15, dot(shadowUv, shadowUv)) * shadowStrength;

    float edgeFeather = smoothstep(0.0, 0.04, uv.x) *
        smoothstep(0.0, 0.04, uv.y) *
        smoothstep(0.0, 0.04, 1.0 - uv.x);

    float lightAlpha = saturate((cone * 0.22 + pool * 0.18) * lightStrength) * edgeFeather;
    float shadowAlpha = shadow * 0.20 * edgeFeather;
    float useShadow = step(0.001, shadowAlpha) * step(lightAlpha, shadowAlpha);
    float3 color = lerp(lightColor, float3(0.0, 0.0, 0.0), useShadow);
    float alpha = max(lightAlpha, shadowAlpha * useShadow) * input.Color.a * u_shader2.a;

    return float4(color, saturate(alpha));
}
