// Low hands and face are part of one registered portrait. Bend the lower body
// about the waist; let the wing membranes fold in and the outer panels billow.
sampler2D portrait : register(s0);
float2 torsoWing : register(c0);
float2 hairHem   : register(c1);
float2 tuckDrop  : register(c2);
float4 main(float2 uv : TEXCOORD0) : COLOR0
{
    float side = uv.x - .5;
    float outer = abs(side);
    float y = uv.y;
    float skirt = smoothstep(.46, .93, y);
    float train = smoothstep(.023, .23, outer) * skirt;
    float tip = smoothstep(.15, .335, outer) *
                saturate((y-.21)*7.7) * saturate((.53-y)*10.5);
    float lock = smoothstep(.048, .134, outer) *
                 saturate((y-.15)*9.5) * saturate((.47-y)*6.67);

    // Arms move with the upper body. The strongest response is at the knees,
    // wing tips and outer hem; the grip point and eyes stay registered.
    float bend = torsoWing.x * (.012 * saturate((y-.28)*2.27) + .009 * skirt);
    float dx = bend + .049 * hairHem.y * train + .019 * hairHem.x * lock;
    dx += tip * (.037 * torsoWing.y - side * .122 * tuckDrop.x);
    float dy = tip * (.038 * tuckDrop.x - .019 * side * torsoWing.y);
    dy += skirt * (tuckDrop.y * (.12 + .61 * train) - .009 * tuckDrop.x);
    dy -= train * .027 * abs(hairHem.y);
    return tex2D(portrait,uv-float2(dx,dy));
}
