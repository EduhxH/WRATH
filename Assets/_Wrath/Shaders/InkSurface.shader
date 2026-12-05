// Malhas curvas do Ato 4 em tinta e papel (Colosso: máscara, anéis, coroa, lâminas, penas, mantos, dedos).
// - Cel shading em três degraus de papel + hachura triplanar no espaço do objeto (anda junto com a peça: não escorrega);
// - contorno preto grosso por "casca invertida" (passe SRPDefaultUnlit: a malha inflada pelas normais suavizadas
//   do uv3, só as faces de trás). Largura em metros, presa entre um mínimo e um máximo em pixels;
// - brilho de borda e reflexo em degrau (tinta líquida) para peças pretas (_RimStrength);
// - ondulação de vértice para mantos e penas (_WaveAmp em metros, raiz parada em uv.x = 0, ponta solta em uv.x = 1),
//   aplicada igual em todos os passes (contorno e sombra acompanham).
// Compatível com o SRP Batcher (UnityPerMaterial) e com instancing.
Shader "WRATH/InkSurface"
{
    Properties
    {
        _BaseColor ("Paper/ink color", Color) = (0.95, 0.95, 0.94, 1)
        _LineColor ("Outline/hatch ink", Color) = (0.035, 0.035, 0.04, 1)
        _OutlineWidth ("Outline width (m)", Range(0, 0.5)) = 0.07
        _OutlinePixels ("Outline px (min, max)", Vector) = (1.5, 6, 0, 0)
        _HatchScale ("Hatch spacing (m)", Range(0.03, 4)) = 0.45
        _HatchStrength ("Hatch strength", Range(0, 1)) = 1
        _RimStrength ("Rim/gloss (ink objects)", Range(0, 1)) = 0
        _WaveAmp ("Wave amplitude (m)", Float) = 0
        _WaveFreq ("Wave frequency", Float) = 2
        _WaveSpeed ("Wave speed", Float) = 1.5
        _WaveAxis ("Wave axis (object)", Vector) = (0, 0, 1, 0)
        _Flash ("Flash (script)", Range(0, 2)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _LineColor;
            float _OutlineWidth;
            float4 _OutlinePixels;
            float _HatchScale;
            float _HatchStrength;
            float _RimStrength;
            float _WaveAmp;
            float _WaveFreq;
            float _WaveSpeed;
            float4 _WaveAxis;
            float _Flash;
        CBUFFER_END

        // Ondulação (mantos, penas): desloca no eixo _WaveAxis (do objeto, em metros no mundo), mais na ponta.
        float3 InkWave(float3 positionWS, float2 uv)
        {
            [branch] if (_WaveAmp > 0.0001)
            {
                float3 axis = TransformObjectToWorldDir(_WaveAxis.xyz);
                float3 origin = GetObjectToWorldMatrix()._m03_m13_m23;
                float ph = dot(origin, float3(0.37, 0.21, 0.29));
                float t = _Time.y * _WaveSpeed;
                float k = uv.x * _WaveFreq;
                float s = sin(t - k + ph) + 0.35 * sin(t * 1.7 - k * 2.3 + ph * 1.3);
                positionWS += axis * (s * _WaveAmp * uv.x * uv.x);
            }
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AbyssCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 posObj : TEXCOORD2;     // posição no objeto × escala (metros): coordenadas da hachura
                float3 normalOS : TEXCOORD3;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD4;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 positionWS = InkWave(TransformObjectToWorld(IN.positionOS.xyz), IN.uv);
                OUT.positionWS = positionWS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                OUT.posObj = IN.positionOS.xyz * scale;
                OUT.normalOS = IN.normalOS;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                VertexPositionInputs vpi = (VertexPositionInputs)0;
                vpi.positionWS = positionWS;
                vpi.positionCS = OUT.positionCS;
                OUT.shadowCoord = GetShadowCoord(vpi);
            #endif
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 N = normalize(IN.normalWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord = IN.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
            #else
                float4 shadowCoord = float4(0, 0, 0, 0);
            #endif
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1, 1, 1, 1));
                float ndlRaw = dot(N, mainLight.direction);
                float ndl = saturate(ndlRaw);
                float3 amb = lerp(_AbyssAmbGround.rgb, _AbyssAmbSky.rgb, N.y * 0.5 + 0.5);
                float3 lightSum = amb + mainLight.color * (ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation);

            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = N;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                uint pixelLightCount = (uint)GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light extra = GetAdditionalLight(lightIndex, IN.positionWS, half4(1, 1, 1, 1));
                    lightSum += extra.color * (extra.distanceAttenuation * extra.shadowAttenuation * saturate(dot(N, extra.direction)));
                LIGHT_LOOP_END
            #endif

                float lum = dot(lightSum, float3(0.299, 0.587, 0.114));
                float3 col = _BaseColor.rgb * AbyssToon(lum);

                // hachura triplanar no espaço do objeto (pesos pela normal do objeto)
                [branch] if (_HatchStrength > 0.001)
                {
                    float3 w = pow(abs(IN.normalOS), 4.0);
                    w /= max(w.x + w.y + w.z, 1e-4);
                    float2 px_ = IN.posObj.zy;
                    float2 py_ = IN.posObj.xz;
                    float2 pz_ = IN.posObj.xy;
                    float hx = AbyssHatch(px_, 1.0, lum, max(length(fwidth(px_)) * 0.7071, 1e-5), _HatchScale);
                    float hy = AbyssHatch(py_, 4.0, lum, max(length(fwidth(py_)) * 0.7071, 1e-5), _HatchScale);
                    float hz = AbyssHatch(pz_, 5.0, lum, max(length(fwidth(pz_)) * 0.7071, 1e-5), _HatchScale);
                    float dist = distance(IN.positionWS, _WorldSpaceCameraPos);
                    float hatch = (hx * w.x + hy * w.y + hz * w.z) * _HatchStrength * saturate(1.15 - dist / 600.0);
                    col = lerp(col, _LineColor.rgb, saturate(hatch));
                }

                // tinta líquida: borda clara no lado da luz e um reflexo em degrau (lê o volume de peças pretas)
                [branch] if (_RimStrength > 0.001)
                {
                    float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                    float rim = 1.0 - saturate(dot(N, V));
                    float rimMask = smoothstep(0.62, 0.68, rim) * smoothstep(-0.15, 0.2, ndlRaw);
                    float3 H = normalize(V + mainLight.direction);
                    float gloss = smoothstep(0.955, 0.965, saturate(dot(N, H))) * mainLight.shadowAttenuation;
                    float hi = saturate(max(rimMask * 0.85, gloss)) * _RimStrength;
                    col = lerp(col, float3(0.95, 0.95, 0.94), hi);
                }

                col += _Flash.xxx * 1.6;
                col = AbyssApplyFog(col, IN.positionWS, _WorldSpaceCameraPos);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // Contorno: casca invertida (faces de trás da malha inflada). Desenhado no mesmo passo dos opacos.
        Pass
        {
            Name "InkOutline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_instancing

            #include "AbyssCommon.hlsl"

            struct OutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float3 smoothNormal : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            OutlineVaryings OutlineVert(OutlineAttributes IN)
            {
                OutlineVaryings OUT = (OutlineVaryings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 nOS = dot(IN.smoothNormal, IN.smoothNormal) > 0.01 ? IN.smoothNormal : IN.normalOS;
                float3 positionWS = InkWave(TransformObjectToWorld(IN.positionOS.xyz), IN.uv);
                float3 nWS = TransformObjectToWorldNormal(nOS);
                float dist = distance(positionWS, _WorldSpaceCameraPos);
                // metros por pixel nesta distância (câmera em perspectiva)
                float pxSize = dist * 2.0 / (max(abs(UNITY_MATRIX_P[1][1]), 0.01) * max(_ScreenParams.y, 1.0));
                float w = clamp(_OutlineWidth, _OutlinePixels.x * pxSize, _OutlinePixels.y * pxSize);
                w *= step(0.0001, _OutlineWidth);
                positionWS += nWS * w;
                OUT.positionWS = positionWS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                return OUT;
            }

            half4 OutlineFrag(OutlineVaryings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 col = AbyssApplyFog(_LineColor.rgb, IN.positionWS, _WorldSpaceCameraPos);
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
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes IN)
            {
                ShadowVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 positionWS = InkWave(TransformObjectToWorld(IN.positionOS.xyz), IN.uv);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                OUT.positionCS = ApplyShadowClamping(positionCS);
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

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
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = TransformWorldToHClip(InkWave(TransformObjectToWorld(IN.positionOS.xyz), IN.uv));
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
