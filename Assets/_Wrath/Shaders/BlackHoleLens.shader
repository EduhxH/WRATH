// Fim do Ato 4: a lente gravitacional do buraco negro.
// Quad virado para a câmera (montado no vertex shader) centrado no buraco. Cada pixel lê a imagem da cena
// (_CameraOpaqueTexture, a câmera liga "Opaque Texture" durante a sequência) na posição da equação de lente pontual:
//     fonte = x − xE²/x     (x = distância ao centro em raios do horizonte, xE = raio de Einstein)
// O que está atrás do buraco aparece empurrado para fora (o lado de trás do disco de acreção vira o arco por cima),
// e tudo dentro de xs = (1 + √(1 + 4·xE²)) / 2 é a sombra preta, com o anel de fótons na borda.
// Fora de _Extent raios o pixel é descartado; a lente some suave antes disso (sem emenda).
Shader "WRATH/BlackHoleLens"
{
    Properties
    {
        _Radius ("Horizon radius (m)", Float) = 3
        _Einstein ("Einstein radius (x horizon)", Float) = 1.5
        _Extent ("Lens extent (x horizon)", Float) = 7
        [HDR] _RingColor ("Photon ring", Color) = (4.5, 3.6, 2.4, 1)
        _Strength ("Strength (script)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+50" "IgnoreProjector"="True" }

        Pass
        {
            Name "Lens"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Radius;
                float _Einstein;
                float _Extent;
                half4 _RingColor;
                float _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float4 centerScreen : TEXCOORD1;
                float4 edgeScreen : TEXCOORD2;
            };

            // Igual ao ComputeScreenPos (o mesmo sistema de UV da _CameraOpaqueTexture).
            float4 ScreenPosOf(float4 positionCS)
            {
                float4 o = positionCS * 0.5;
                o.xy = float2(o.x, o.y * _ProjectionParams.x) + o.w;
                o.zw = positionCS.zw;
                return o;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 center = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float size = _Radius * _Extent * 2.0;
                float3 world = center + (right * IN.positionOS.x + up * IN.positionOS.y) * size;
                OUT.positionCS = TransformWorldToHClip(world);
                OUT.screenPos = ScreenPosOf(OUT.positionCS);
                OUT.centerScreen = ScreenPosOf(TransformWorldToHClip(center));
                OUT.edgeScreen = ScreenPosOf(TransformWorldToHClip(center + right * _Radius));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.screenPos.xy / IN.screenPos.w;
                float2 cuv = IN.centerScreen.xy / IN.centerScreen.w;
                float2 euv = IN.edgeScreen.xy / IN.edgeScreen.w;
                float2 k = float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float rad = max(length((euv - cuv) * k), 1e-5);     // raio do horizonte na tela
                float2 v = (uv - cuv) * k;
                float th = length(v);
                float x = th / rad;                                  // em raios do horizonte
                if (x > _Extent) discard;

                float xE = max(_Einstein, 1.0);
                float xs = 0.5 * (1.0 + sqrt(1.0 + 4.0 * xE * xE));   // raio da sombra
                float beta = x - xE * xE / max(x, 0.001);
                float w = (1.0 - smoothstep(_Extent * 0.5, _Extent * 0.97, x)) * _Strength;
                float src = lerp(x, beta, w);
                float2 dir = v / max(th, 1e-6);
                float2 suv = clamp(cuv + dir * src * rad / k, 0.001, 0.999);
                float3 col = SampleSceneColor(suv);

                // sombra preta e anel de fótons na borda dela
                float shadow = 1.0 - smoothstep(xs * 0.985, xs * 1.02, x);
                col *= 1.0 - shadow * _Strength;
                float ring = exp(-pow((x - xs * 1.03) / 0.06, 2.0)) + 0.3 * exp(-pow((x - xs * 1.18) / 0.22, 2.0));
                col += _RingColor.rgb * ring * _Strength;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
