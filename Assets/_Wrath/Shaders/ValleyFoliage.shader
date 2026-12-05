// Folhagem do epílogo (copas das árvores, samambaias, grama): cartões com recorte alfa, dupla face,
// balançando na brisa (ValleyWindOffset) e com contraluz: folha iluminada por trás brilha dourada ao pôr do sol.
// Cor de vértice: r = peso do balanço (0 na base, 1 na ponta), g = variação de tom, a = oclusão.
// A sombra projetada e a profundidade usam o mesmo balanço e o mesmo recorte (a sombra das folhas também se mexe).
Shader "WRATH/ValleyFoliage"
{
    Properties
    {
        [NoScaleOffset] _LeafTex ("Texture (RGBA)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        _Sway ("Wind sway (x global wind)", Float) = 1
        _Translucency ("Back-light glow", Range(0, 2)) = 0.6
        [ToggleUI] _KeepNormals ("Keep vertex normals (grass up / canopy sphere)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Cutoff;
            float _Sway;
            float _Translucency;
            float _KeepNormals;
        CBUFFER_END

        TEXTURE2D(_LeafTex); SAMPLER(sampler_LeafTex);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 color : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                positionWS += ValleyWindOffset(positionWS, IN.color.r) * _Sway;
                OUT.positionWS = positionWS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fog = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, IN.uv);
                clip(tex.a - _Cutoff);

                // cartão: a face de trás usa a normal invertida; grama (normal para cima) e copa (normal esférica)
                // mantêm a normal do vértice dos dois lados (_KeepNormals), senão o verso fica escuro
                float3 N = normalize(IN.normalWS);
                float3 flipped = IS_FRONT_VFACE(face, N, -N);
                N = _KeepNormals > 0.5 ? N : flipped;
                float3 sunColor;
                float sunShadow;
                float3 sunDir;
                float3 lit = ValleyLighting(IN.positionWS, N, 0.5, sunColor, sunShadow, sunDir);
                // contraluz: o sol atravessando a folha (mais forte olhando na direção do sol)
                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float through = pow(saturate(dot(-V, sunDir)), 3.0);
                float back = saturate(dot(-N, sunDir));
                lit += sunColor * (sunShadow * _Translucency * (back * 0.45 + through));

                float3 albedo = tex.rgb * _BaseColor.rgb * lerp(0.78, 1.18, IN.color.g) * IN.color.a;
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "ValleyCommon.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(ShadowAttributes IN)
            {
                ShadowVaryings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                positionWS += ValleyWindOffset(positionWS, IN.color.r) * _Sway;
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, IN.uv).a - _Cutoff);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "ValleyCommon.hlsl"

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DepthVaryings DepthVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                positionWS += ValleyWindOffset(positionWS, IN.color.r) * _Sway;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, IN.uv).a - _Cutoff);
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
