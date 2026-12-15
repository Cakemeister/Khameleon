// SimpleVertexShader.hlsl
cbuffer MatrixBuffer : register(b0, space1)
{
    float4x4 modelViewProjection; // Combined transformation matrix
};

struct VSInput
{
    float3 position : POSITION; // Vertex position
    float4 color    : COLOR0;   // Vertex color
    float2 texCoord : TEXCOORD0;
};

struct VSOutput
{
    float4 position : SV_POSITION; // Clip-space position
    float4 color    : COLOR0;      // Pass color to pixel shader
    float2 texCoord : TEXCOORD0;
};

VSOutput main(VSInput input)
{
    VSOutput output;

    // Transform position to clip space
    output.position = mul(float4(input.position, 1.0f), modelViewProjection);

    // Pass through vertex color
    output.color = input.color;
    output.texCoord = input.texCoord;

    return output;
}
