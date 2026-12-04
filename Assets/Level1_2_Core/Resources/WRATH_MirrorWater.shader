// Espelho d'água do poço (Ato 1): mostra a imagem da câmera do reflexo (MirrorWaterTransition) em espaço de tela,
// com ondulação, cáusticas e uma onda em anel (_Bulge) quando a mão rompe a superfície.
// A câmera do reflexo é uma câmera normal posta embaixo d'água: a imagem dela sai espelhada na horizontal,
// por isso o u é invertido aqui (1 - u). Assim não é preciso inverter o culling.
Shader "WRATH/MirrorWater"
{
    Properties
    {
        _ReflectionTex ("Reflexo", 2D) = "black" {}
        _RippleTex ("Ondulação (cáusticas)", 2D) = "gray" {}
        _Tint ("Cor do reflexo (a = força)", Color) = (0.85, 0.97, 1, 0.94)
        _Deep ("Cor do fundo", Color) = (0.03, 0.1, 0.11, 1)
        _Distort ("Distorção", Float) = 0.012
        _Alpha ("Alfa", Range(0, 1)) = 0.92
        _Bulge ("Onda da mão", Float) = 0
        _BulgeCenter ("Centro da onda (mundo)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "MirrorWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_ReflectionTex); SAMPLER(sampler_ReflectionTex);
            TEXTURE2D(_RippleTex); SAMPLER(sampler_RippleTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ReflectionTex_ST;
                float4 _RippleTex_ST;
                half4 _Tint;
                half4 _Deep;
                float _Distort;
                half _Alpha;
                float _Bulge;
                float4 _BulgeCenter;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = v.positionCS;
                o.screenPos = v.positionNDC;
                o.positionWS = v.positionWS;
                o.uv = TRANSFORM_TEX(input.uv, _RippleTex);
                o.fogFactor = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = i.screenPos.xy / max(i.screenPos.w, 1e-5);
                half4 rip = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, i.uv + _Time.y * float2(0.021, 0.014));
                half4 rip2 = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, i.uv * 1.7 - _Time.y * float2(0.013, 0.019));
                float2 off = (float2(rip.a, rip2.a) - 0.5) * _Distort;

                // onda em anel saindo de onde a mão rompe a água
                float2 d = i.positionWS.xz - _BulgeCenter.xz;
                float dist = length(d) + 1e-4;
                float ring = sin(dist * 22.0 - _Time.y * 16.0) * exp(-dist * 2.2) * _Bulge;
                off += (d / dist) * ring * 0.035;

                float2 uv = float2(1.0 - (suv.x + off.x), suv.y + off.y);
                half3 refl = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, uv).rgb;
                half3 col = lerp(_Deep.rgb, refl * _Tint.rgb, _Tint.a);
                col += (rip.a * rip2.a) * 0.06 * _Tint.rgb;          // brilho das cáusticas
                col += saturate(ring) * 0.25 * _Tint.rgb;            // crista da onda
                col = MixFog(col, i.fogFactor);
                return half4(col, _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
