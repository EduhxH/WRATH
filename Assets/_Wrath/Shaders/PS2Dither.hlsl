// Epílogo em estilo PS2 (referência: o gist de shaders PS2 do gsimone): o framebuffer de 16 bits do PS2 guardava
// 5 bits por canal e o pontilhado ordenado (Bayer 4×4) escondia as faixas do degradê.
// Aqui isso é feito no fim do fragmento de cada shader do vale (sem passe de render extra), no espaço de exibição
// (sRGB): os degraus ficam iguais para o olho, como na TV. HLSL puro: serve para HLSLPROGRAM e CGPROGRAM (o céu).
#ifndef WRATH_PS2_DITHER_INCLUDED
#define WRATH_PS2_DITHER_INCLUDED

// Limiar Bayer 4×4 em [-0.5, 0.5). O índice da matriz sai dos bits do pixel (sem tabela):
// bits (x^y)₀, y₀, (x^y)₁, y₁ do mais alto para o mais baixo = 0 8 2 10 / 12 4 14 6 / 3 11 1 9 / 15 7 13 5.
float PS2BayerThreshold(float2 pixel)
{
    uint2 p = uint2(pixel) & 3u;
    uint x = p.x ^ p.y;
    uint index = ((x & 1u) << 3) | ((p.y & 1u) << 2) | (((x >> 1) & 1u) << 1) | ((p.y >> 1) & 1u);
    return ((float)index + 0.5) / 16.0 - 0.5;
}

float3 PS2LinearToSRGB(float3 c)
{
    c = max(c, 0.0);
    float3 lo = c * 12.92;
    float3 hi = 1.055 * pow(c, 1.0 / 2.4) - 0.055;
    return lerp(lo, hi, step(0.0031308, c));
}

float3 PS2SRGBToLinear(float3 c)
{
    c = max(c, 0.0);
    float3 lo = c / 12.92;
    float3 hi = pow((c + 0.055) / 1.055, 2.4);
    return lerp(lo, hi, step(0.04045, c));
}

// Pontilha e quantiza a cor final do fragmento (linear, pode passar de 1 no HDR) para 5 bits por canal.
// pixel = SV_POSITION.xy do fragmento.
float3 PS2Quantize(float3 c, float2 pixel)
{
    float t = PS2BayerThreshold(pixel);
#if defined(UNITY_COLORSPACE_GAMMA)
    float3 g = max(c, 0.0);
#else
    float3 g = PS2LinearToSRGB(c);
#endif
    g = floor(g * 31.0 + 0.5 + t) / 31.0;
#if defined(UNITY_COLORSPACE_GAMMA)
    return g;
#else
    return PS2SRGBToLinear(g);
#endif
}

#endif
