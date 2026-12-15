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

float3 Palette(float value, float time)
{
    float3 a = float3(0.48, 0.48, 0.52);
    float3 b = float3(0.50, 0.42, 0.36);
    float3 c = float3(1.00, 0.86, 0.72);
    float3 d = float3(0.08 + 0.04 * sin(time * 0.17), 0.33, 0.67);
    return saturate(a + b * cos(6.2831853 * ((c * value) + d + (time * 0.025))));
}

float EscapeValue(float2 c, out float orbit)
{
    float2 z = float2(0.0, 0.0);
    float escapedRadius = 0.0;
    float escapedIteration = 0.0;
    orbit = 256.0;

    [loop]
    for (int i = 0; i < 112; i++)
    {
        z = float2((z.x * z.x) - (z.y * z.y), 2.0 * z.x * z.y) + c;
        float radiusSquared = dot(z, z);
        orbit = min(orbit, radiusSquared);
        if (radiusSquared > 256.0)
        {
            escapedRadius = radiusSquared;
            escapedIteration = (float)i;
            break;
        }
    }

    if (escapedRadius <= 0.0)
    {
        return -1.0;
    }

    float smoothIteration = escapedIteration + 1.0 - log2(log2(max(sqrt(escapedRadius), 1.0001)));
    return saturate(smoothIteration / 112.0);
}

float4 main(PSInput input) : SV_Target0
{
    float2 localUv = saturate(input.TexCoord);
    float2 regionMin = u_region.xy;
    float2 regionMax = max(u_region.zw, u_region.xy + float2(0.0001, 0.0001));
    float2 regionSpan = regionMax - regionMin;
    float time = u_params.x * 2.8;
    float regionAspect = max(regionSpan.x * u_params.y, 1.0) / max(regionSpan.y * u_params.z, 1.0);
    float2 p = (localUv * 2.0) - 1.0;
    p.x *= regionAspect;

    float zoom = 0.012 + (0.018 * (0.5 + 0.5 * sin(time * 0.19)));
    float2 center = float2(-0.7436439, 0.1318259) +
        float2(0.010 * sin(time * 0.11), 0.008 * cos(time * 0.13));
    float2 c = center + (p * zoom);

    float orbit;
    float escape = EscapeValue(c, orbit);
    float3 fractalColor;
    if (escape < 0.0)
    {
        float interiorPulse = 0.12 + (0.10 * sin(time + orbit * 10.0));
        fractalColor = float3(0.02, 0.025 + interiorPulse, 0.05 + interiorPulse);
    }
    else
    {
        float edgeGlow = pow(saturate(1.0 - abs((escape * 2.0) - 1.0)), 2.0);
        fractalColor = Palette(escape + (0.035 * sin(time * 0.7)), time);
        fractalColor += edgeGlow * float3(0.16, 0.24, 0.30);
    }

    float vignette = 1.0 - smoothstep(0.10, 1.35, length(p));
    float3 finalColor = saturate(fractalColor * (0.64 + 0.36 * vignette));
    return float4(finalColor, input.Color.a);
}
