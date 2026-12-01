// WPF pixel shader 2.0. Coordinates are normalized to the portrait.
// A fixed belt, a narrow grounded leg and free outer panels give the hem separate weight.
sampler2D portrait : register(s0);
float2 sway : register(c0);
float4 main(float2 uv : TEXCOORD0) : COLOR0
{
    float fall = smoothstep(0.49, 0.91, uv.y);
    float edge = smoothstep(0.045, 0.29, abs(uv.x - 0.47));
    float fabric = fall * (0.12 + 0.88 * edge);
    float bend = sway.x * fabric;
    float lift = (sway.y - abs(sway.x) * 0.19) * fabric;
    return tex2D(portrait, uv - float2(bend, lift));
}
