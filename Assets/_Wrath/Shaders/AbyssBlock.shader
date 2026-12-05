// Bloco do Ato 4 "Up is Down": arquitetura geométrica clara com contorno escuro nas arestas (desenho técnico),
// iluminada por uma luz infinita (hemisfério pêssego em cima, ciano do abismo embaixo + sol suave com sombras).
// Feito para a malha de cubo unitário do AbyssKit (vértices em ±0,5, normal por face): as arestas e os padrões
// saem da posição no espaço do objeto × escala, então ficam com espessura certa em blocos de qualquer tamanho.
//
// Padrões das faces (_Pattern):
//   0 liso | 1 painéis (grade que divide a face por igual) | 2 nervuras | 3 moldura recuada |
//   4 runas brilhantes (superfícies escaláveis do Colosso) | 5 fissuras ciano (blocos vermelhos/petróleo das espirais)
// Linhas: largura em metros, com um mínimo em pixels (longe continuam nítidas) e somem aos poucos na distância.
// Névoa: a cor do céu na direção do pixel (AbyssCommon.hlsl), então o infinito dissolve sem emenda no céu.
// _Flash (MaterialPropertyBlock, só enquanto o bloco se monta) acende o bloco inteiro.
// Compatível com o SRP Batcher (UnityPerMaterial) e com Graphics.RenderMeshInstanced (instancing).
Shader "WRATH/AbyssBlock"
{
    Properties
    {
        _BaseColor ("Base color", Color) = (0.95, 0.93, 0.88, 1)
        _LineColor ("Line color", Color) = (0.11, 0.1, 0.12, 1)
        _LineWidth ("Line width (m)", Range(0.005, 0.3)) = 0.045
        _LinePixels ("Min line width (px)", Range(0, 4)) = 1.1
        _LineFade ("Line fade distance (m)", Float) = 480
        [Enum(Plain,0,Panels,1,Ribs,2,Frame,3,Runes,4,Fissures,5)] _Pattern ("Pattern", Float) = 1
        _PatternScale ("Pattern cell (m)", Float) = 2
        _PatternStrength ("Pattern strength", Range(0, 1)) = 0.4
        [HDR] _GlowColor ("Glow color (runes, fissures)", Color) = (0.35, 2.4, 2.8, 1)
        _GlowAmount ("Glow amount", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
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
            float _LineWidth;
            float _LinePixels;
            float _LineFade;
            float _Pattern;
            float _PatternScale;
            float _PatternStrength;
            half4 _GlowColor;
            float _GlowAmount;
            float _Seed;
            float _Flash;
        CBUFFER_END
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 boxPos : TEXCOORD2;    // posição no objeto × escala (metros, centrada)
                float3 boxHalf : TEXCOORD3;   // meia extensão do bloco (metros)
                float3 normalOS : TEXCOORD4;  // normal no objeto: diz qual face é
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD5;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                OUT.boxPos = IN.positionOS.xyz * scale;
                OUT.boxHalf = 0.5 * scale;
                OUT.normalOS = IN.normalOS;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                OUT.shadowCoord = GetShadowCoord(pos);
            #endif
                return OUT;
            }

            // Coordenadas 2D da face (metros, centradas), meia extensão da face e um id (1..6) por face.
            void FaceCoords(float3 boxPos, float3 boxHalf, float3 nOS, out float2 p, out float2 h, out float faceId)
            {
                float3 an = abs(nOS);
                if (an.x >= an.y && an.x >= an.z) { p = boxPos.zy; h = boxHalf.zy; faceId = nOS.x > 0.0 ? 1.0 : 2.0; }
                else if (an.y >= an.z)            { p = boxPos.xz; h = boxHalf.xz; faceId = nOS.y > 0.0 ? 3.0 : 4.0; }
                else                              { p = boxPos.xy; h = boxHalf.xy; faceId = nOS.z > 0.0 ? 5.0 : 6.0; }
            }

            // 1 dentro da linha (distância d < largura), borda de ~1 pixel.
            float LineMask(float d, float width, float px)
            {
                return 1.0 - smoothstep(width - px * 0.5, width + px * 0.5, d);
            }

            // Distância até a linha de grade mais próxima num eixo; as células se ajustam para dividir a face por igual.
            float GridDist(float p, float h, float cell)
            {
                float n = max(1.0, floor(2.0 * h / cell + 0.5));
                float c = max(2.0 * h / n, 0.0001);
                float t = (p + h) / c;
                return abs(frac(t + 0.5) - 0.5) * c;
            }

            // Segmentos possíveis de uma runa: grade de 3×3 pontos (6 horizontais, 6 verticais, 4 diagonais do centro).
            void GlyphSegment(int k, out float2 a, out float2 b)
            {
                if (k < 6)
                {
                    float i = (float)(k % 2);
                    float j = (float)(k / 2);
                    a = float2(0.2 + 0.3 * i, 0.2 + 0.3 * j);
                    b = a + float2(0.3, 0.0);
                }
                else if (k < 12)
                {
                    int kk = k - 6;
                    float i = (float)(kk / 2);
                    float j = (float)(kk % 2);
                    a = float2(0.2 + 0.3 * i, 0.2 + 0.3 * j);
                    b = a + float2(0.0, 0.3);
                }
                else
                {
                    int kk = k - 12;
                    a = float2(0.5, 0.5);
                    b = float2((kk % 2) == 0 ? 0.2 : 0.8, (kk / 2) == 0 ? 0.2 : 0.8);
                }
            }

            // Distância até o traço mais próximo da runa da célula (uv 0..1). Cada célula sorteia ~1/3 dos segmentos.
            float RuneGlyph(float2 uv, float seed)
            {
                float d = 10.0;
                [unroll] for (int k = 0; k < 16; k++)
                {
                    float r = AbyssHash21(float2(seed * 91.7, k * 1.37 + 0.5));
                    if (r < 0.36)
                    {
                        float2 a, b;
                        GlyphSegment(k, a, b);
                        d = min(d, AbyssSdSegment(uv, a, b));
                    }
                }
                return d;
            }

            // Distância até a borda da célula de Voronoi (fissuras). Pontos afastados da borda da célula: rachas mais retas.
            float VoronoiEdge(float2 x, float seed)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float2 mg = 0.0;
                float2 mr = 0.0;
                float md = 8.0;
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    [unroll] for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = 0.15 + 0.7 * float2(AbyssHash21(n + g + seed), AbyssHash21(n + g + seed + 17.7));
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md) { md = d; mr = r; mg = g; }
                    }
                }
                md = 8.0;
                [unroll] for (int j2 = -2; j2 <= 2; j2++)
                {
                    [unroll] for (int i2 = -2; i2 <= 2; i2++)
                    {
                        float2 g = mg + float2(i2, j2);
                        float2 o = 0.15 + 0.7 * float2(AbyssHash21(n + g + seed), AbyssHash21(n + g + seed + 17.7));
                        float2 r = g + o - f;
                        float2 dr = r - mr;
                        if (dot(dr, dr) > 0.00001)
                            md = min(md, dot(0.5 * (mr + r), normalize(dr)));
                    }
                }
                return md;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float2 p, h;
                float faceId;
                FaceCoords(IN.boxPos, IN.boxHalf, IN.normalOS, p, h, faceId);
                float2 de = h - abs(p);
                float edgeD = min(de.x, de.y);                       // distância até a aresta mais próxima (m)
                float px = max(length(fwidth(p)) * 0.7071, 1e-5);    // metros por pixel nesta face
                float dist = distance(IN.positionWS, _WorldSpaceCameraPos);
                float lineFade = saturate(1.0 - dist / max(_LineFade, 1.0));

                // contorno (aresta do bloco)
                float wEdge = max(_LineWidth, _LinePixels * px);
                float edge = LineMask(edgeD, wEdge, px) * (0.3 + 0.7 * lineFade);

                // padrões da face
                float inner = 0.0;
                float glow = 0.0;
                float wInner = max(_LineWidth * 0.55, _LinePixels * 0.8 * px);
                float cell = max(_PatternScale, 0.1);
                [branch] if (_Pattern > 0.5 && _Pattern < 1.5)
                {
                    float gd = min(GridDist(p.x, h.x, cell), GridDist(p.y, h.y, cell));
                    inner = LineMask(gd, wInner, px);
                }
                else if (_Pattern > 1.5 && _Pattern < 2.5)
                {
                    float gd = h.x >= h.y ? GridDist(p.x, h.x, cell * 0.5) : GridDist(p.y, h.y, cell * 0.5);
                    inner = LineMask(gd, wInner, px);
                }
                else if (_Pattern > 2.5 && _Pattern < 3.5)
                {
                    float inset = clamp(cell * 0.18, 0.06, min(h.x, h.y) * 0.45);
                    inner = LineMask(abs(edgeD - inset), wInner, px);
                }
                else if (_Pattern > 3.5 && _Pattern < 4.5)
                {
                    float2 nCells = max(float2(1.0, 1.0), floor(2.0 * h / cell + 0.5));
                    float2 cs = max(2.0 * h / nCells, float2(0.0001, 0.0001));
                    float2 q = (p + h) / cs;
                    float2 id = floor(q);
                    float2 uv = frac(q);
                    float seed = AbyssHash21(id + faceId * 17.0 + _Seed + h * 3.7);
                    float csMin = min(cs.x, cs.y);
                    float pxUv = px / csMin;
                    float wr = max(0.035, pxUv * 1.1);
                    float rune = 1.0 - smoothstep(wr, wr + pxUv, RuneGlyph(uv, seed));
                    float pulse = 0.6 + 0.4 * sin(_Time.y * 2.3 + seed * 6.2831);
                    glow = rune * pulse;
                    float frame = LineMask(min(GridDist(p.x, h.x, cell), GridDist(p.y, h.y, cell)), wInner, px);
                    inner = max(rune, frame * 0.7);
                }
                else if (_Pattern > 4.5)
                {
                    float vd = VoronoiEdge(p / cell + faceId * 7.31 + _Seed, _Seed);
                    float pxUv = px / cell;
                    float wf = max(0.025, pxUv * 1.1);
                    float fis = 1.0 - smoothstep(wf, wf + pxUv, vd);
                    fis *= smoothstep(0.04, 0.22, edgeD);            // as rachas não cruzam o contorno
                    glow = fis * (0.75 + 0.25 * sin(_Time.y * 1.7 + faceId));
                    inner = fis;
                }
                inner *= lineFade;

                // luz: hemisfério (ambiente) + sol com sombra + luzes extras (espada, Sigilos)
                float3 N = normalize(IN.normalWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord = IN.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
            #else
                float4 shadowCoord = float4(0, 0, 0, 0);
            #endif
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1, 1, 1, 1));
                float ndl = saturate(dot(N, mainLight.direction));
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

                float3 col = _BaseColor.rgb * lightSum;
                // as linhas têm cor própria (sem luz): o desenho fica nítido em qualquer face
                col = lerp(col, _LineColor.rgb * (0.65 + 0.35 * amb), saturate(inner * _PatternStrength));
                col = lerp(col, _LineColor.rgb, saturate(edge));
                // emissão: runas/fissuras e o brilho de montagem
                col += _GlowColor.rgb * (glow * _GlowAmount);
                col += float3(1.7, 1.5, 1.15) * _Flash;

                col = AbyssApplyFog(col, IN.positionWS, _WorldSpaceCameraPos);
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
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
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
