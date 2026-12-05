// Epílogo (o vale ao entardecer): luz e vento compartilhados pelos shaders URP do vale
// (WRATH/ValleyTerrain, WRATH/ValleyFoliage, WRATH/ValleyProp, WRATH/StreamWater).
// Ambiente (harmônicos esféricos) e vento são globais (Wrath.Epilogue.ValleyBuilder define com Shader.SetGlobal*).
// O visual PS2 (pontilhado Bayer 4×4 + 5 bits por canal) vem de PS2Dither.hlsl: cada shader chama PS2Quantize
// no fim do fragmento.
#ifndef WRATH_VALLEY_COMMON_INCLUDED
#define WRATH_VALLEY_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "PS2Dither.hlsl"

float4 _ValleyAmbSky;     // luz do céu (de cima): reserva se os vetores SH não chegaram
float4 _ValleyAmbGround;  // rebatida do chão (de baixo): idem
float4 _ValleyWind;       // xy direção do vento (xz do mundo), z força (m), w frequência
// ambiente em SH de ordem 2 (L0+L1+L2), no formato de unity_SHAr..unity_SHC (ValleyBuilder.UploadAmbientSH)
float4 _ValleySHAr, _ValleySHAg, _ValleySHAb;
float4 _ValleySHBr, _ValleySHBg, _ValleySHBb;
float4 _ValleySHC;        // w = 1 quando o ValleyBuilder subiu o SH

// Luz ambiente que chega numa face de normal n (mesma conta do ShadeSH9 do Unity): céu em cima, chão embaixo e o
// brilho dourado do lado do sol.
float3 ValleyAmbient(float3 n)
{
    if (_ValleySHC.w < 0.5)   // cena antiga ou prévia sem o SH: o degradê de hemisfério de antes
        return lerp(_ValleyAmbGround.rgb, _ValleyAmbSky.rgb, saturate(n.y * 0.5 + 0.5));
    float4 vA = float4(n, 1.0);
    float3 l01 = float3(dot(_ValleySHAr, vA), dot(_ValleySHAg, vA), dot(_ValleySHAb, vA));
    float4 vB = n.xyzz * n.yzzx;
    float3 l2 = float3(dot(_ValleySHBr, vB), dot(_ValleySHBg, vB), dot(_ValleySHBb, vB));
    l2 += _ValleySHC.rgb * (n.x * n.x - n.y * n.y);
    return max(l01 + l2, 0.0);
}

float4 ValleyShadowCoord(float3 positionWS)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    return TransformWorldToShadowCoord(positionWS);
#else
    return float4(0.0, 0.0, 0.0, 0.0);
#endif
}

// Sol (com sombra) + ambiente SH. wrap > 0 amacia o terminador (folhas, grama).
float3 ValleyLighting(float3 positionWS, float3 N, float wrap, out float3 sunColor, out float sunShadow, out float3 sunDir)
{
    Light mainLight = GetMainLight(ValleyShadowCoord(positionWS), positionWS, half4(1.0, 1.0, 1.0, 1.0));
    sunColor = mainLight.color;
    sunShadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
    sunDir = mainLight.direction;
    float ndl = saturate((dot(N, mainLight.direction) + wrap) / (1.0 + wrap));
    return ValleyAmbient(N) + mainLight.color * (ndl * sunShadow);
}

// Balanço da brisa: onda lenta com rajadas + tremido rápido das pontas. weight = 0 na base, 1 na ponta.
float3 ValleyWindOffset(float3 positionWS, float weight)
{
    float t = _Time.y;
    float gust = 0.55 + 0.45 * sin(t * 0.63 + positionWS.x * 0.043 + positionWS.z * 0.031);
    float sway = sin(t * _ValleyWind.w + positionWS.x * 0.35 + positionWS.z * 0.27) * gust;
    float flutter = sin(t * 8.7 + positionWS.x * 3.1 + positionWS.y * 2.7 + positionWS.z * 1.9) * 0.18;
    float3 dir = float3(_ValleyWind.x, 0.0, _ValleyWind.y);
    return dir * ((sway + flutter) * _ValleyWind.z * weight) + float3(0.0, -abs(sway) * 0.15 * _ValleyWind.z * weight, 0.0);
}

#endif
