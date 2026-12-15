// Underwater look for the vector reef background (vectorimages.skn): a slow wobble, rippling caustic light
// and light shafts from the surface, and now and then the shadow of a shark gliding past.
cbuffer Params : register(b0, space3)
{
    // x = seconds since the skin started, y = frame width, z = frame height, w = seconds since last input.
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

static const float FirstSharkSeconds = 3.0;
static const float SharkPeriodSeconds = 26.0;
static const float SharkCrossingSeconds = 12.0;

float Hash11(float n)
{
    return frac(sin(n * 127.1) * 43758.5453123);
}

// Signed distance to an ellipse (approximate, good enough for soft shadows).
float EllipseDistance(float2 p, float2 radii)
{
    float k = length(p / radii);
    return (k - 1.0) * min(radii.x, radii.y);
}

// Signed distance to a triangle.
float TriangleDistance(float2 p, float2 a, float2 b, float2 c)
{
    float2 e0 = b - a;
    float2 e1 = c - b;
    float2 e2 = a - c;
    float2 v0 = p - a;
    float2 v1 = p - b;
    float2 v2 = p - c;
    float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
    float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
    float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
    float s = sign((e0.x * e2.y) - (e0.y * e2.x));
    float2 d = min(min(
        float2(dot(pq0, pq0), s * ((v0.x * e0.y) - (v0.y * e0.x))),
        float2(dot(pq1, pq1), s * ((v1.x * e1.y) - (v1.y * e1.x)))),
        float2(dot(pq2, pq2), s * ((v2.x * e2.y) - (v2.y * e2.x))));
    return -sqrt(d.x) * sign(d.y);
}

float2 Rotate(float2 p, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return float2((c * p.x) - (s * p.y), (s * p.x) + (c * p.y));
}

// A side-on shark silhouette, nose towards +x, about one unit long, y up.
float SharkDistance(float2 p, float swim)
{
    // The tail half sways; the sway grows towards the tail.
    float bend = smoothstep(0.1, -0.5, p.x);
    p.y += sin(swim - (p.x * 4.0)) * 0.035 * bend;

    float body = EllipseDistance(p - float2(0.06, 0.0), float2(0.44, 0.085));
    float stalk = EllipseDistance(p - float2(-0.34, 0.005), float2(0.2, 0.032));
    float dorsal = TriangleDistance(p, float2(-0.04, 0.06), float2(0.13, 0.06), float2(-0.09, 0.22));
    float pectoral = TriangleDistance(p, float2(0.08, -0.05), float2(0.2, -0.04), float2(-0.02, -0.19));
    float pelvic = TriangleDistance(p, float2(-0.22, -0.03), float2(-0.16, -0.03), float2(-0.25, -0.08));

    float2 tailPoint = Rotate(p - float2(-0.5, 0.0), sin(swim) * 0.22);
    float upperLobe = TriangleDistance(tailPoint, float2(0.04, 0.01), float2(-0.04, 0.0), float2(-0.15, 0.2));
    float lowerLobe = TriangleDistance(tailPoint, float2(0.04, -0.01), float2(-0.04, 0.0), float2(-0.11, -0.13));

    return min(min(min(body, stalk), min(dorsal, pectoral)), min(pelvic, min(upperLobe, lowerLobe)));
}

// 0 = no shadow, 1 = full shadow, for a point in aspect-corrected units (x across 0..aspect, y down 0..1).
float SharkShadow(float2 p, float aspect, float timeSeconds)
{
    float since = timeSeconds - FirstSharkSeconds;
    if (since < 0.0)
    {
        return 0.0;
    }

    float pass = floor(since / SharkPeriodSeconds);
    float local = since - (pass * SharkPeriodSeconds);
    if (local > SharkCrossingSeconds)
    {
        return 0.0;
    }

    float leftToRight = step(0.5, frac(pass * 0.5));
    float size = 0.55 + (Hash11(pass + 3.0) * 0.25);
    float travel = local / SharkCrossingSeconds;
    float margin = size * 0.75;
    float x = lerp(-margin, aspect + margin, travel);
    x = leftToRight > 0.5 ? x : aspect - x;
    float y = 0.32 + (Hash11(pass + 11.0) * 0.36) + (sin(timeSeconds * 0.7) * 0.02);

    float2 local2 = (p - float2(x, y)) / size;
    local2.y = -local2.y;
    local2.x = leftToRight > 0.5 ? local2.x : -local2.x;
    float d = SharkDistance(local2, timeSeconds * 3.2) * size;

    // Soft edged: a shadow cast from well above the reef.
    return 1.0 - smoothstep(-0.006, 0.014, d);
}

float Caustics(float2 p, float timeSeconds)
{
    float2 q = p * 5.5;
    float light = 0.0;
    for (int i = 0; i < 3; i++)
    {
        float fi = (float)i;
        q += float2(
            sin((q.y * 1.3) + (timeSeconds * 0.55) + (fi * 2.1)),
            cos((q.x * 1.1) - (timeSeconds * 0.48) + (fi * 1.4))) * 0.45;
        light += 1.0 - smoothstep(0.0, 0.22, abs(sin(q.x) + sin(q.y)));
    }

    return light / 3.0;
}

float4 main(PSInput input) : SV_Target0
{
    float timeSeconds = u_params.x;
    float2 frameSize = max(u_params.yz, float2(1.0, 1.0));
    float aspect = frameSize.x / frameSize.y;
    float2 uv = clamp(input.TexCoord, 0.0, 1.0);

    // Slow refraction wobble.
    float2 wobble = float2(
        sin((uv.y * 18.0) + (timeSeconds * 1.1)),
        cos((uv.x * 14.0) + (timeSeconds * 0.9))) * 0.0022;
    float2 sampleUv = clamp(uv + wobble, 0.0, 1.0);
    float4 source = Texture.Sample(Sampler, sampleUv) * float4(input.Color.rgb, 1.0);

    float2 p = float2(uv.x * aspect, uv.y);
    float depthFade = lerp(1.0, 0.35, uv.y);

    float caustic = Caustics(p + wobble * 8.0, timeSeconds) * depthFade;
    float shafts = pow(saturate(0.5 + 0.5 * sin((p.x * 7.0) + (p.y * 2.6) - (timeSeconds * 0.25))), 6.0) *
        saturate(1.0 - (uv.y * 1.2)) * (0.6 + 0.4 * sin(timeSeconds * 0.4 + p.x * 3.0));

    float shadow = SharkShadow(p + wobble * 4.0, aspect, timeSeconds);

    float3 lightColor = float3(0.55, 0.9, 1.0);
    float3 result = source.rgb * (1.0 + (caustic * 0.55) + (shafts * 0.18));
    result += lightColor * ((caustic * 0.075) + (shafts * 0.04));
    // The shark blocks the light from above: its shadow also takes out the caustics under it.
    result *= 1.0 - (shadow * 0.58);

    return float4(saturate(result), source.a * input.Color.a);
}
