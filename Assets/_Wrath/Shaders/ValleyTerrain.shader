// Chão do epílogo: grama e terra batida misturadas pela cor de vértice (ValleyBuilder pinta a trilha e as margens).
// Cor de vértice: r = terra (trilha), g = margem úmida/musgo (riacho), a = oclusão. Texturas em projeção de cima
// (XZ do mundo, filtro Point, estilo PS1) com uma variação grande para a grama não repetir.
// Luz: sol baixo com sombras + ambiente SH (ValleyCommon.hlsl); névoa do Unity (RenderSettings); saída em 5 bits
// por canal com pontilhado Bayer 4×4, como o framebuffer do PS2 (PS2Dither.hlsl).
Shader "WRATH/ValleyTerrain"
{
    Properties
    {
        [NoScaleOffset] _GrassTex ("Grass", 2D) = "white" {}
        [NoScaleOffset] _DirtTex ("Dirt", 2D) = "white" {}
        _GrassColor ("Grass tint", Color) = (0.56, 0.74, 0.3, 1)
        _DirtColor ("Dirt tint", Color) = (0.66, 0.5, 0.34, 1)
        _MossColor ("Wet bank tint", Color) = (0.42, 0.5, 0.24, 1)
        _TexScale ("Texture size (m)", Float) = 2.5
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GrassColor;
            half4 _DirtColor;
            half4 _MossColor;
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

            TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
            TEXTURE2D(_DirtTex); SAMPLER(sampler_DirtTex);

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
                float2 uv = IN.positionWS.xz / max(_TexScale, 0.01);
                half3 grass = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uv).rgb * _GrassColor.rgb;
                // manchas grandes (a mesma textura bem ampliada): campos mais claros e mais escuros
                half patch = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uv * 0.045 + 0.37).g;
                grass *= 0.82 + 0.36 * patch;
                half3 dirt = SAMPLE_TEXTURE2D(_DirtTex, sampler_DirtTex, uv * 1.3).rgb * _DirtColor.rgb;
                float3 albedo = lerp(grass, dirt, saturate(IN.color.r));
                albedo = lerp(albedo, albedo * _MossColor.rgb * 1.7, saturate(IN.color.g));
                albedo *= IN.color.a;

                float3 N = normalize(IN.normalWS);
                float3 sunColor;
                float sunShadow;
                float3 sunDir;
                float3 lit = ValleyLighting(IN.positionWS, N, 0.12, sunColor, sunShadow, sunDir);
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
