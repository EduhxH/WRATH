// Ato 4 "Up is Down": funções compartilhadas pelo bloco (WRATH/AbyssBlock, URP) e pelo céu (WRATH/AbyssSky, skybox).
// O degradê do abismo (pêssego no zênite, creme no horizonte, ciano no nadir) é a cor do céu E da névoa:
// a arquitetura distante dissolve no céu sem emenda, como no infinito do Ato 4.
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
float4 _AbyssAmbGround;  // luz ambiente vinda de baixo (o ciano do abismo rebatendo)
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
    // o buraco negro: o céu perto dele apaga (e todo o resto escurece um pouco)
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
    // quanto mais fundo no abismo, mais névoa (a queda infinita some no ciano)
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

#endif
