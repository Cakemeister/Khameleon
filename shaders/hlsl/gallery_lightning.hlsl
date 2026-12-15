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

float Hash11(float n)
{
    return frac(sin(n) * 43758.5453123);
}

float ValueNoise1(float n)
{
    float i = floor(n);
    float f = frac(n);
    float u = f * f * (3.0 - (2.0 * f));
    return lerp(Hash11(i), Hash11(i + 1.0), u);
}

float BoltCenterX(float y, float seed)
{
    float root = 0.22 + (Hash11(seed + 2.0) * 0.56);
    float lean = (Hash11(seed + 8.0) - 0.5) * 0.30;
    float coarse = (ValueNoise1((y * 7.0) + (seed * 13.0)) - 0.5) * 0.22;
    float fine = (ValueNoise1((y * 21.0) + (seed * 5.0)) - 0.5) * 0.08;
    return root + (lean * y) + coarse + fine;
}

float BoltLine(float2 uv, float seed, float offset, float widthScale)
{
    float y = saturate(uv.y);
    float x = BoltCenterX(y, seed) + (offset * y);
    float thickness = lerp(0.012, 0.004, y) * widthScale;
    float distanceToBolt = abs(uv.x - x);
    return 1.0 - smoothstep(thickness, thickness * 3.8, distanceToBolt);
}

float BoltGlow(float2 uv, float seed)
{
    float y = saturate(uv.y);
    float x = BoltCenterX(y, seed);
    return 1.0 - smoothstep(0.020, 0.120, abs(uv.x - x));
}

float4 main(PSInput input) : SV_Target0
{
    float2 uv = saturate(input.TexCoord);
    float timeSeconds = u_params.x;
    float periodSeconds = 2.8;
    float bucket = floor(timeSeconds / periodSeconds);
    float localSeconds = frac(timeSeconds / periodSeconds) * periodSeconds;
    float seed = bucket + 11.37;

    float strikeEnvelope = smoothstep(0.0, 0.08, localSeconds) *
        (1.0 - smoothstep(0.58, 0.86, localSeconds));
    float flickerBucket = floor(localSeconds * 48.0);
    float flicker = 0.58 + (0.42 * step(0.35, Hash11(flickerBucket + seed * 19.0)));
    float strike = strikeEnvelope * flicker;

    float mainBolt = BoltLine(uv, seed, 0.0, 1.0);
    float branchA = BoltLine(uv, seed + 2.1, -0.18, 0.58) * smoothstep(0.18, 0.60, uv.y);
    float branchB = BoltLine(uv, seed + 4.7, 0.16, 0.50) * smoothstep(0.35, 0.78, uv.y);
    float bolt = saturate(mainBolt + (branchA * 0.45) + (branchB * 0.35));
    float glow = BoltGlow(uv, seed);

    float vignette = 1.0 - smoothstep(0.44, 0.88, distance(uv, 0.5));
    float3 color = lerp(float3(0.018, 0.030, 0.060), float3(0.055, 0.095, 0.160), uv.y);
    color += float3(0.05, 0.10, 0.18) * vignette;
    color += float3(0.20, 0.48, 1.00) * glow * strike * 0.75;
    color += float3(1.00, 1.00, 1.00) * bolt * strike * 1.85;

    return float4(saturate(color), input.Color.a);
}
