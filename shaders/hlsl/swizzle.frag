// HLSL port of shaders/glsl/swizzle.frag: shows the texture with its colour channels rotated (green, blue, red).
Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

struct PSInput
{
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

float4 main(PSInput input) : SV_Target0
{
    float4 sampled = Texture.Sample(Sampler, input.TexCoord);
    return sampled.gbra;
}
