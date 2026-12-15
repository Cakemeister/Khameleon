cbuffer Params : register(b0, space3)
{
    float4 u_params;
    float4 u_region;
    float4 u_shader0; // Motion: speed, drift, flow warp, phase
    float4 u_shader1; // Field: blob radius, falloff, detail scale, detail amount
    float4 u_shader2; // Output: intensity, contrast, floor, hot boost
    float4 u_shader3; // Cold color; alpha is the palette stop
    float4 u_shader4; // Cool color; alpha is the palette stop
    float4 u_shader5; // Warm color; alpha is the palette stop
    float4 u_shader6; // Hot color; alpha is the palette stop
    float4 u_shader7; // Blobs: active count, minimum size, maximum size, variation
};

struct PSInput
{
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

float Hash21(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
}

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 local = frac(p);
    float2 blend = local * local * (3.0 - (2.0 * local));

    return lerp(
        lerp(Hash21(cell), Hash21(cell + float2(1.0, 0.0)), blend.x),
        lerp(Hash21(cell + float2(0.0, 1.0)), Hash21(cell + 1.0), blend.x),
        blend.y);
}

float FlowNoise(float2 p, float time)
{
    float broad = Noise(p + float2(time * 0.071, -time * 0.053));
    float medium = Noise((p * 2.07) + float2(-time * 0.109, time * 0.083));
    float fine = Noise((p * 4.13) + float2(time * 0.157, time * 0.127));
    return (broad * 0.57) + (medium * 0.29) + (fine * 0.14);
}

float HeatBlob(float2 p, float2 center, float radius, float falloff, float2 shape)
{
    float2 delta = (p - center) / max(radius * shape, float2(0.001, 0.001));
    return exp2(-dot(delta, delta) * falloff);
}

float3 HeatPalette(float heat)
{
    float coldStop = saturate(u_shader3.a);
    float coolStop = max(coldStop + 0.001, saturate(u_shader4.a));
    float warmStop = max(coolStop + 0.001, saturate(u_shader5.a));
    float hotStop = max(warmStop + 0.001, saturate(u_shader6.a));

    float3 color = u_shader3.rgb;
    color = lerp(color, u_shader4.rgb, smoothstep(coldStop, coolStop, heat));
    color = lerp(color, u_shader5.rgb, smoothstep(coolStop, warmStop, heat));
    color = lerp(color, u_shader6.rgb, smoothstep(warmStop, hotStop, heat));

    float3 whiteHot = saturate(lerp(u_shader6.rgb, float3(1.0, 0.94, 0.38), 0.72));
    color = lerp(color, whiteHot, smoothstep(hotStop, 1.0, heat) * max(0.0, u_shader2.w));
    return saturate(color);
}

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float2 regionSpan = max(u_region.zw - u_region.xy, float2(0.0001, 0.0001));
    float regionWidth = max(regionSpan.x * u_params.y, 1.0);
    float regionHeight = max(regionSpan.y * u_params.z, 1.0);
    float aspect = regionWidth / regionHeight;

    float speed = max(0.0, u_shader0.x);
    float drift = max(0.0, u_shader0.y);
    float flowWarp = max(0.0, u_shader0.z);
    float phase = u_shader0.w;
    float time = u_params.x * speed;

    float radius = max(0.025, u_shader1.x);
    float falloff = max(0.05, u_shader1.y);
    float detailScale = max(0.1, u_shader1.z);
    float detailAmount = saturate(u_shader1.w);

    // Work in aspect-correct coordinates so the hot spots keep their shape on
    // wide and tall elements. The flowing domain warp is continuous in time.
    float2 p = (uv * 2.0) - 1.0;
    p.x *= aspect;
    float2 detailUv = p * detailScale;
    float flowX = FlowNoise(detailUv + float2(8.3, 2.1), time + phase) - 0.5;
    float flowY = FlowNoise(detailUv + float2(-3.7, 9.2), (-time * 0.83) + phase) - 0.5;
    float2 warped = p + (float2(flowX, flowY) * flowWarp);

    float blobCount = clamp(floor(u_shader7.x + 0.5), 1.0, 8.0);
    float minimumSize = max(0.10, u_shader7.y);
    float maximumSize = max(minimumSize, u_shader7.z);
    float variation = saturate(u_shader7.w);
    float heat = 0.0;
    [unroll]
    for (int blobIndex = 0; blobIndex < 8; blobIndex++)
    {
        float index = (float)blobIndex;
        float enabled = step(index + 0.5, blobCount);
        float seed = index + 1.0;
        float ordinal = index / max(blobCount - 1.0, 1.0);
        float anchorAngle = (seed * 2.39996323) + (phase * 0.17);
        float anchorRadius = 0.32 + (0.19 * Hash21(float2(seed, 4.7)));
        float2 anchor = float2(
            cos(anchorAngle) * aspect * anchorRadius,
            sin(anchorAngle) * (0.31 + (0.16 * Hash21(float2(seed, 7.3)))));

        float horizontalFrequency = 0.29 + (0.24 * Hash21(float2(seed, 11.9)));
        float verticalFrequency = 0.31 + (0.27 * Hash21(float2(seed, 15.1)));
        float2 center = anchor + float2(
            aspect * drift * (0.10 + (0.10 * Hash21(float2(seed, 18.7)))) *
                sin((time * horizontalFrequency) + phase + (seed * 1.31)),
            drift * (0.11 + (0.11 * Hash21(float2(seed, 22.3)))) *
                cos((time * verticalFrequency) + phase + (seed * 1.73)));

        float sizeScale = lerp(maximumSize, minimumSize, ordinal);
        sizeScale *= lerp(1.0 - variation, 1.0 + variation, Hash21(float2(seed, 26.9)));
        float2 shape = float2(
            1.08 + (0.32 * Hash21(float2(seed, 31.7))),
            0.80 + (0.16 * Hash21(float2(seed, 37.1))));
        float amplitude = lerp(0.96, 0.56, ordinal);
        amplitude *= lerp(1.0 - variation, 1.0 + variation, Hash21(float2(seed, 41.3)));
        amplitude *= 0.94 + (0.06 * sin((time * (0.34 + (seed * 0.025))) + phase + seed));

        heat += HeatBlob(warped, center, radius * sizeScale, falloff, shape) * amplitude * enabled;
    }

    float flowingDetail = FlowNoise(detailUv + float2(time * 0.025, -time * 0.018), time + phase);
    heat *= lerp(1.0, 0.72 + (flowingDetail * 0.56), detailAmount);
    heat += flowingDetail * detailAmount * 0.065;
    heat = 1.0 - exp2(-heat * 1.65);

    float intensity = max(0.0, u_shader2.x);
    float contrast = max(0.01, u_shader2.y);
    float heatFloor = saturate(u_shader2.z);
    heat = saturate((heat - heatFloor) * contrast * intensity);

    float edge = max(abs((uv.x * 2.0) - 1.0), abs((uv.y * 2.0) - 1.0));
    float vignette = 1.0 - (0.22 * smoothstep(0.55, 1.0, edge));
    float3 color = HeatPalette(heat) * vignette;
    return float4(saturate(color), input.Color.a);
}
