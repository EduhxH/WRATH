// Ato 4 "Up is Down" (tinta e papel, preto e branco): funções compartilhadas pelo bloco (WRATH/AbyssBlock),
// pelas malhas de tinta (WRATH/InkSurface), pelo pelo (WRATH/InkFur) e pelo céu (WRATH/AbyssSky).
// O degradê do abismo (branco no zênite, bruma clara no horizonte, cinza no fundo) é a cor do céu E da névoa:
// a arquitetura distante dissolve na bruma luminosa sem emenda.
// As cores são globais (Shader.SetGlobal*, ver Wrath.Act4.AbyssAtmosphere): céu, névoa e luz ambiente sempre combinam.
#ifndef WRATH_ABYSS_COMMON_INCLUDED
#define WRATH_ABYSS_COMMON_INCLUDED

float4 _AbyssZenith;
float4 _AbyssUpper;
float4 _AbyssHorizon;
float4 _AbyssLower;
float4 _AbyssNadir;
float4 _AbyssFog;        // x início (m), y fim (m), z expoente da curva, w névoa do fundo do abismo (0..1)
float4 _AbyssSun;        // xyz direção PARA o sol (normalizada), w força do brilho no céu
float4 _AbyssSunColor;
float4 _AbyssAmbSky;     // luz ambiente vinda de cima (hemisfério)
float4 _AbyssAmbGround;  // luz ambiente vinda de baixo (o abismo rebatendo)
float4 _AbyssHole;       // xyz posição do buraco negro, w 0..1 (o fim: o céu escurece e tudo puxa para ele)

// Cor do céu na direção 'dir' (normalizada).
float3 AbyssGradient(float3 dir)
{
    float y = dir.y;
    float3 c;
    if (y >= 0.0)
    {
        float t1 = smoothstep(0.0, 1.0, saturate(y / 0.22));
        float t2 = smoothstep(0.0, 1.0, saturate((y - 0.22) / 0.78));
        c = lerp(_AbyssHorizon.rgb, _AbyssUpper.rgb, t1);
        c = lerp(c, _AbyssZenith.rgb, t2);
    }
    else
    {
        float t1 = smoothstep(0.0, 1.0, saturate(-y / 0.25));
        float t2 = smoothstep(0.0, 1.0, saturate((-y - 0.25) / 0.75));
        c = lerp(_AbyssHorizon.rgb, _AbyssLower.rgb, t1);
        c = lerp(c, _AbyssNadir.rgb, t2);
    }
    // o buraco negro: o mundo inteiro escurece enquanto ele engole tudo
    if (_AbyssHole.w > 0.001)
    {
        c *= 1.0 - 0.55 * _AbyssHole.w;
    }
    return c;
}

// Fator da névoa (0 = limpo, 1 = cor do céu). Distância com curva + o fundo do abismo mais enevoado.
float AbyssFogFactor(float3 positionWS, float dist)
{
    float range = max(_AbyssFog.y - _AbyssFog.x, 1.0);
    float f = saturate((dist - _AbyssFog.x) / range);
    f = 1.0 - pow(1.0 - f, max(_AbyssFog.z, 0.5));
    // quanto mais fundo no abismo, mais névoa (a queda infinita some na bruma)
    float deep = saturate((-positionWS.y - 40.0) / 520.0) * _AbyssFog.w;
    return saturate(f + deep * (1.0 - f));
}

float3 AbyssApplyFog(float3 color, float3 positionWS, float3 cameraWS)
{
    float3 v = positionWS - cameraWS;
    float dist = length(v);
    float3 dir = v / max(dist, 0.0001);
    return lerp(color, AbyssGradient(dir), AbyssFogFactor(positionWS, dist));
}

// ---------------- Ruído e formas (padrões das faces) ----------------

float AbyssHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float AbyssSdSegment(float2 p, float2 a, float2 b)
{
    float2 pa = p - a;
    float2 ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h);
}

// ---------------- Cel shading e hachura (tinta) ----------------

// Três degraus de papel pela luz (luminância): claro, médio, escuro. Bordas curtas (sem serrilhado).
float AbyssToon(float lum)
{
    float t = 0.76;
    t += 0.12 * smoothstep(0.27, 0.31, lum);
    t += 0.12 * smoothstep(0.58, 0.62, lum);
    return t;
}

// Uma família de traços paralelos na direção 'dir' (coordenadas 'p' em metros sobre a superfície).
// coverage = fração do espaçamento coberta de tinta (0..~0,5). Longe (espaço < ~4 px) vira o cinza médio equivalente.
float AbyssHatchLayer(float2 p, float2 dir, float spacing, float coverage, float px, float jitterSeed)
{
    if (coverage <= 0.001) return 0.0;
    float2 perp = float2(-dir.y, dir.x);
    float t = dot(p, perp) / spacing;
    // traço à mão: cada linha tem um deslocamento próprio e ondula um pouco ao longo do comprimento
    float lineId = floor(t + 0.5);
    t += (AbyssHash21(float2(lineId, jitterSeed)) - 0.5) * 0.18;
    t += sin(dot(p, dir) / spacing * 0.9 + lineId * 2.1) * 0.045;
    float d = abs(frac(t + 0.5) - 0.5) * spacing;            // distância até o centro do traço (m)
    float hw = coverage * spacing * 0.5;
    float mask = 1.0 - smoothstep(hw - px * 0.5, hw + px * 0.5, d);
    float near = saturate((spacing / max(px, 1e-5) - 3.0) / 3.0);
    return lerp(coverage, mask, near);
}

// Hachura completa pela luz 'lum': simples (médio), cruzada (escuro), densa (muito escuro).
// 'faceId' muda a direção por face (planos vizinhos não ficam com traços paralelos).
float AbyssHatch(float2 p, float faceId, float lum, float px, float spacing)
{
    float s = max(spacing, 0.01);
    float flip = fmod(faceId, 2.0) > 0.5 ? 1.0 : -1.0;
    float2 d1 = normalize(float2(1.0, flip));
    float2 d2 = float2(-d1.y, d1.x);
    float c1 = saturate((0.62 - lum) / 0.3) * 0.36;
    float c2 = saturate((0.36 - lum) / 0.22) * 0.36;
    float c3 = saturate((0.17 - lum) / 0.12) * 0.42;
    float h1 = AbyssHatchLayer(p, d1, s, c1, px, faceId);
    float h2 = AbyssHatchLayer(p, d2, s, c2, px, faceId + 7.0);
    float h3 = AbyssHatchLayer(p, float2(1.0, 0.0), s * 0.5, c3, px, faceId + 13.0);
    return 1.0 - (1.0 - h1) * (1.0 - h2) * (1.0 - h3);
}

#endif
