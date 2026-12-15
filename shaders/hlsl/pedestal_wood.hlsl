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

// Wood for a small display pedestal (models.skn). Same idea as showcasewheel_wood, but sized for an
// object a few hundred pixels around: that shader repeats its grain 36 x 4 times around the wheel,
// which on a pedestal is ~3px per stripe and aliases into a corrugated zig-zag.
// u_shader0.x = grain bands around the circumference, u_shader0.y = fine-grain multiplier,
// u_shader0.z = waviness along the height.
float4 main(PSInput input) : SV_Target0
{
    float2 uv = input.TexCoord;
    const float tau = 6.28318530718;
    float theta = uv.x * tau;
    float axial = uv.y * tau;
    float bands = max(1.0, u_shader0.x);
    float waviness = u_shader0.z;
    float flow = (theta * bands) + (sin(axial * 1.3) * waviness) + (sin(axial * 3.1) * waviness * 0.28);
    float broadGrain = sin(flow) * 0.17;
    float fineGrain = sin((flow * u_shader0.y) + (sin(axial * 2.0) * 0.6)) * 0.07;
    float threadGrain = sin((flow * u_shader0.y * 3.0) + (sin(axial * 5.0) * 0.4)) * 0.025;
    float mixValue = saturate(0.52 + broadGrain + fineGrain + threadGrain);
    float3 lightWood = float3(0.70, 0.43, 0.20);
    float3 darkWood = float3(0.30, 0.15, 0.06);
    float3 color = lerp(darkWood, lightWood, smoothstep(0.18, 0.88, mixValue));
    return float4(saturate(color), input.Color.a);
}
