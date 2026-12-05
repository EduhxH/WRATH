// Objetos do epílogo (pedras do riacho, troncos, a cerca de madeira): textura em projeção triplanar (filtro Point,
// estilo PS2), cor de vértice = cor base (rgb) e oclusão (a), musgo crescendo nas faces viradas para cima
// (_Moss: 0 = madeira limpa, 1 = pedra do riacho). Mesma luz do vale (ValleyCommon.hlsl) e névoa do Unity.
Shader "WRATH/ValleyProp"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Detail texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _MossColor ("Moss", Color) = (0.36, 0.5, 0.18, 1)
        _Moss ("Moss amount", Range(0, 1)) = 0
        _TexScale ("Texture size (m)", Float) = 1.2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _MossColor;
            float _Moss;
            float _TexScale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "ValleyCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.fog = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 w = pow(abs(N), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                float3 p = IN.positionWS / max(_TexScale, 0.01);
                half3 tx = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.zy).rgb;
                half3 ty = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xz).rgb;
                half3 tz = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xy).rgb;
                half3 detail = tx * w.x + ty * w.y + tz * w.z;

                float3 albedo = IN.color.rgb * _BaseColor.rgb * detail;
                // musgo nas faces de cima (com a mesma textura quebrando a borda)
                float moss = saturate((N.y - 0.25 + (detail.g - 0.5) * 0.6) * 2.6) * _Moss;
                albedo = lerp(albedo, _MossColor.rgb * (0.7 + 0.6 * detail.g), moss);
                albedo *= IN.color.a;

                float3 sunColor;
                float sunShadow;
                float3 sunDir;
                float3 lit = ValleyLighting(IN.positionWS, N, 0.05, sunColor, sunShadow, sunDir);
                float3 col = albedo * lit;
                col = MixFog(col, IN.fog);
                col = PS2Quantize(col, IN.positionCS.xy);   // PS2: Bayer 4×4 + 5 bits por canal (PS2Dither.hlsl)
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes IN)
            {
                ShadowVaryings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // Profundidade para quando o URP fizer pré-passe (depth priming, SSAO por profundidade, Rendering Debugger)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
