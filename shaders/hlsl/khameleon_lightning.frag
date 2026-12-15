cbuffer Params : register(b0, space3)
{
    // x = elapsed seconds, y = frame width, z = frame height, w = seconds since last input.
    float4 u_params;
};

Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

struct PSInput
{
    float4 Position : SV_POSITION;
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
    float root = 0.30 + (Hash11(seed + 2.0) * 0.48);
    float lean = (Hash11(seed + 8.0) - 0.5) * 0.24;
    float coarse = (ValueNoise1((y * 7.0) + (seed * 13.0)) - 0.5) * 0.20;
    float fine = (ValueNoise1((y * 19.0) + (seed * 5.0)) - 0.5) * 0.08;
    return root + (lean * y) + coarse + fine;
}

float BoltLine(float2 uv, float seed, float offset, float widthScale)
{
    float y = saturate(uv.y);
    float x = BoltCenterX(y, seed) + (offset * y);
    float thickness = lerp(0.010, 0.0035, y) * widthScale;
    float distanceToBolt = abs(uv.x - x);
    return 1.0 - smoothstep(thickness, thickness * 3.8, distanceToBolt);
}

float BoltGlow(float2 uv, float seed)
{
    float y = saturate(uv.y);
    float x = BoltCenterX(y, seed);
    float distanceToBolt = abs(uv.x - x);
    return 1.0 - smoothstep(0.018, 0.095, distanceToBolt);
}

static const float OpeningEndSeconds = 2.0;

// Fast attack, hold for duration, short fade.
float StrikeEnvelope(float t, float start, float duration)
{
    return smoothstep(start, start + 0.08, t) *
        (1.0 - smoothstep(start + duration, start + duration + 0.16, t));
}

float4 main(PSInput input) : SV_Target0
{
    float2 frameSize = max(u_params.yz, float2(1.0, 1.0));
    float2 rawUv = input.TexCoord;
    float uvValid =
        step(-0.001, rawUv.x) *
        step(-0.001, rawUv.y) *
        step(rawUv.x, 1.001) *
        step(rawUv.y, 1.001);
    float2 sampleUv = clamp(rawUv, 0.0, 1.0);
    // Tint by the vertex colour like the default pipeline does. This shader is the skin's frame-wide
    // shader, so glyphs (white textures tinted per draw) and colour-modulated images pass through it too;
    // using the raw texture colour drew every game-list entry white regardless of its skin colours.
    float4 source = Texture.Sample(Sampler, sampleUv) * float4(input.Color.rgb, 1.0);
    float2 effectUv = sampleUv;

    // x is the time since the skin started, so the opening strikes replay on every skin load.
    float timeSeconds = u_params.x;
    float idleSeconds = u_params.w;
    float strike;
    float seed;

    if (timeSeconds < OpeningEndSeconds)
    {
        // Opening: two strikes inside the first two seconds, whatever the input state.
        float firstStrike = StrikeEnvelope(timeSeconds, 0.55, 0.38);
        float secondStrike = StrikeEnvelope(timeSeconds, 1.30, 0.44);
        float openingIndex = step(1.20, timeSeconds);
        float flickerBucket = floor(timeSeconds * 44.0);
        float flicker = 0.64 + (0.36 * step(0.38, Hash11(flickerBucket + 7.0 + (openingIndex * 29.0))));
        strike = uvValid * max(firstStrike, secondStrike) * flicker;
        seed = 3.7 + (openingIndex * 6.1);
    }
    else
    {
        float idleGate = smoothstep(3.0, 5.5, idleSeconds);

        float periodSeconds = 6.0;
        float bucket = floor(timeSeconds / periodSeconds);
        float localSeconds = frac(timeSeconds / periodSeconds) * periodSeconds;
        float strikeSeed = Hash11((bucket * 31.13) + 19.7);
        float strikeEnabled = step(0.35, strikeSeed);
        float strikeDuration = 0.58 + (Hash11(bucket + 5.0) * 0.26);

        float strikeEnvelope = StrikeEnvelope(localSeconds, 0.0, strikeDuration);
        float flickerBucket = floor(localSeconds * 44.0);
        float flicker = 0.64 + (0.36 * step(0.38, Hash11(flickerBucket + (strikeSeed * 73.0))));
        strike = uvValid * idleGate * strikeEnabled * strikeEnvelope * flicker;
        seed = bucket + (strikeSeed * 10.0);
    }

    if (strike <= 0.001)
    {
        return float4(source.rgb, source.a * input.Color.a);
    }

    float mainBolt = BoltLine(effectUv, seed, 0.0, 1.0);

    float bolt = saturate(mainBolt);
    float glow = BoltGlow(effectUv, seed);
    float3 coolGlow = float3(0.23, 0.55, 1.0);
    float3 hotCore = float3(1.0, 1.0, 1.0);
    float3 boltColor = lerp(coolGlow, hotCore, saturate(bolt * 1.6));
    float3 result = source.rgb;
    result += boltColor * bolt * strike * 1.85;
    result += coolGlow * glow * strike * 0.46;

    return float4(saturate(result), source.a * input.Color.a);
}
