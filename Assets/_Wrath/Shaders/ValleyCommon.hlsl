// Epílogo (o vale ao entardecer): luz e vento compartilhados pelos shaders URP do vale
// (WRATH/ValleyTerrain, WRATH/ValleyFoliage, WRATH/StreamWater).
// Ambiente de hemisfério e vento são globais (Wrath.Epilogue.ValleyBuilder define com Shader.SetGlobal*).
#ifndef WRATH_VALLEY_COMMON_INCLUDED
#define WRATH_VALLEY_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _ValleyAmbSky;     // luz do céu (de cima)
float4 _ValleyAmbGround;  // rebatida do chão (de baixo)
float4 _ValleyWind;       // xy direção do vento (xz do mundo), z força (m), w frequência

float3 ValleyAmbient(float3 n)
{
    return lerp(_ValleyAmbGround.rgb, _ValleyAmbSky.rgb, saturate(n.y * 0.5 + 0.5));
}

float4 ValleyShadowCoord(float3 positionWS)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    return TransformWorldToShadowCoord(positionWS);
#else
    return float4(0.0, 0.0, 0.0, 0.0);
#endif
}

// Sol (com sombra) + hemisfério. wrap > 0 amacia o terminador (folhas, grama).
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
