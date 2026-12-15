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

float4 main(PSInput input) : SV_Target0
{
    float2 uv = input.TexCoord;
    const float tau = 6.28318530718;
    float theta = uv.x * tau;
    float axial = uv.y * tau;
    float repeatedTheta = theta * 36.0;
    float flow = repeatedTheta + (sin(axial * 2.0) * 0.72) + (sin(axial * 5.0) * 0.20);
    float broadGrain = sin(flow * u_shader0.x) * 0.13;
    float fineGrain = sin((flow * u_shader0.y) + (sin(axial * 3.0) * 0.70)) * 0.045;
    float threadGrain = sin((flow * 17.0) + (sin(axial * 7.0) * 0.45)) * 0.020;
    float knot = sin((axial * 1.5) + (sin(repeatedTheta) * 0.75)) * 0.030;
    float mixValue = saturate(0.50 + broadGrain + fineGrain + threadGrain + knot);
    float3 lightWood = float3(0.76, 0.48, 0.22);
    float3 darkWood = float3(0.22, 0.105, 0.035);
    float3 color = lerp(darkWood, lightWood, smoothstep(0.20, 0.86, mixValue));
    return float4(saturate(color), input.Color.a);
}
