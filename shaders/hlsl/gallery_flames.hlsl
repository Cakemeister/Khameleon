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
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
}

float Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - (2.0 * f));
    return lerp(
        lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), u.x),
        lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), u.x),
        u.y);
}

float FlameTongue(float2 uv, float seed, float time, float scale)
{
    float y = saturate(uv.y);
    float rise = 1.0 - y;
    float baseX = frac(seed * 0.6180339);
    float lean = (Hash21(float2(seed, 2.0)) - 0.5) * 0.20;
    float sway = (Noise(float2(seed * 3.1, time * 1.2 + rise * 1.6)) - 0.5) * (0.04 + rise * 0.07);
    float center = baseX + lean * rise + sway;
    float distanceX = min(abs(uv.x - center), 1.0 - abs(uv.x - center));

    float width = lerp(0.052, 0.006, rise) * scale;
    float body = 1.0 - smoothstep(width * 0.35, width, distanceX);
    float heightNoise = Noise(float2((uv.x + seed) * 2.7, time * 2.4 + seed));
    float reach = 0.62 + (Hash21(float2(seed, 7.0)) * 0.34) + ((heightNoise - 0.5) * 0.18);
    float heightMask = 1.0 - smoothstep(reach, reach + 0.22, rise);
    float foot = smoothstep(1.02, 0.78, y);
    return body * heightMask * foot;
}

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float time = u_params.x * max(0.05, u_shader0.y);
    float tongueCount = max(4.0, u_shader0.x);
    float intensity = max(0.0, u_shader0.z);

    float2 windUv = float2((uv.x * 3.0) + (time * 0.09), (uv.y * 2.2) - (time * 0.48));
    float wind = (Noise(windUv) - 0.5) * 0.04;
    float2 flameUv = float2(frac(uv.x + wind), uv.y);

    float flames = 0.0;
    float cores = 0.0;
    [unroll]
    for (int i = 0; i < 18; i++)
    {
        float enabled = step((float)i + 0.5, tongueCount);
        float seed = (float)i + 1.37;
        float tongue = FlameTongue(flameUv, seed, time, 1.0 + (Hash21(float2(seed, 4.0)) * 0.45));
        flames = max(flames, tongue * enabled);
        cores = max(cores, FlameTongue(flameUv + float2(0.0, 0.035), seed + 9.0, time * 1.12, 0.46) * enabled);
    }

    float cellCount = tongueCount * 1.15;
    float cell = floor(flameUv.x * cellCount);
    float localX = frac(flameUv.x * cellCount);
    float cellSeed = cell + 31.0;
    float rise = 1.0 - flameUv.y;
    float cellSway = (Noise(float2(cellSeed, time * 1.4 + rise * 1.8)) - 0.5) * (0.07 + rise * 0.08);
    float cellCenter = 0.5 + cellSway;
    float cellWidth = lerp(0.43, 0.10, rise) * (0.80 + Hash21(float2(cellSeed, 8.0)) * 0.45);
    float cellBody = 1.0 - smoothstep(cellWidth * 0.42, cellWidth, abs(localX - cellCenter));
    float cellReach = 0.46 + Hash21(float2(cellSeed, 11.0)) * 0.46;
    float cellTip = 1.0 - smoothstep(cellReach, cellReach + 0.20, rise);
    float cellBase = smoothstep(1.02, 0.72, flameUv.y);
    float cellFlame = cellBody * cellTip * cellBase;
    flames = saturate(max(flames, cellFlame));
    cores = saturate(max(cores, cellFlame * (1.0 - smoothstep(0.10, 0.36, abs(localX - cellCenter))) * smoothstep(1.02, 0.82, flameUv.y)));

    float licks = Noise(float2((flameUv.x * 18.0) + (time * 0.7), (flameUv.y * 8.0) - (time * 3.6)));
    float fine = Noise(float2((flameUv.x * 42.0) - (time * 1.9), (flameUv.y * 18.0) - (time * 5.0)));
    flames *= 0.82 + (licks * 0.42) + (fine * 0.24);
    flames = saturate(flames);

    float baseGlow = smoothstep(1.05, 0.58, uv.y) * smoothstep(0.04, 0.28, flames);
    float3 ember = float3(0.30, 0.020, 0.0);
    float3 redEdge = float3(0.95, 0.070, 0.0);
    float3 orange = float3(1.0, 0.42, 0.0);
    float3 yellow = float3(1.0, 0.86, 0.10);
    float3 whiteHot = float3(1.0, 0.96, 0.54);

    float3 color = lerp(ember, redEdge, smoothstep(0.03, 0.32, flames));
    color = lerp(color, orange, smoothstep(0.26, 0.66, flames));
    color = lerp(color, yellow, smoothstep(0.50, 0.90, cores + flames * 0.22));
    color = lerp(color, whiteHot, smoothstep(0.64, 1.0, cores) * smoothstep(1.05, 0.72, uv.y));
    color += float3(0.65, 0.14, 0.0) * baseGlow * 0.55;

    return float4(saturate(color * intensity), input.Color.a);
}
