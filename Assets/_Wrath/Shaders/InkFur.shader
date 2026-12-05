// Pelo de tinta arrepiada do Ato 4 (as zonas agarráveis do braço do Colosso), em "conchas e aletas"
// (Shells & Fins, como no ShellFurGodot do Arnklit):
// - conchas: várias cópias da superfície, cada uma mais afastada pela normal (uv1.x = altura 0..1 da camada);
//   em cada camada só sobra o corte de cada fio (célula da grade em uv0 × _Density, altura e posição sorteadas),
//   que afina até a ponta: o fio é um espinho de tinta;
// - aletas (uv1.y = 1): tiras em pé ao longo de linhas da superfície; aparecem quando a superfície é vista de lado
//   (onde as conchas mostrariam buracos) e dão a silhueta espetada;
// - física: gravidade (o pelo pende para baixo quando o braço fica de cabeça para baixo), vento e a mola
//   (_FurPhysics, vetor no mundo vindo do ShellFur.cs: o pelo atrasa quando o braço sacode), mais forte na ponta.
// Preto com pontas um pouco mais claras e um degrau de luz nas pontas. Cull Off (visto também por baixo).
Shader "WRATH/InkFur"
{
    Properties
    {
        _RootColor ("Root ink", Color) = (0.035, 0.035, 0.04, 1)
        _TipColor ("Tip ink", Color) = (0.3, 0.3, 0.31, 1)
        _BaseColor ("Skin ink", Color) = (0.035, 0.035, 0.04, 1)
        _FurLength ("Length (m)", Float) = 0.5
        _Density ("Strands per meter", Float) = 9
        _Thickness ("Strand radius (cell)", Range(0.05, 0.7)) = 0.42
        _Gravity ("Gravity", Range(0, 3)) = 0.9
        _WindStrength ("Wind", Range(0, 2)) = 0.25
        _WindSpeed ("Wind speed", Float) = 2.2
        _WindDir ("Wind direction", Vector) = (1, 0, 0.4, 0)
        _FurPhysics ("Spring offset (script, world)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor;
            half4 _TipColor;
            half4 _BaseColor;
            float _FurLength;
            float _Density;
            float _Thickness;
            float _Gravity;
            float _WindStrength;
            float _WindSpeed;
            float4 _WindDir;
            float4 _FurPhysics;
        CBUFFER_END

        float FurHash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        struct FurAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;      // coordenadas da superfície em metros
            float2 layer : TEXCOORD1;   // x altura da camada (0..1), y 1 = aleta
            float3 finNormal : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Posição no mundo de um ponto do fio na altura L (dobrado por gravidade, vento e mola).
        float3 FurPosition(float3 positionOS, float3 normalOS, float L, out float3 nWS)
        {
            float3 baseWS = TransformObjectToWorld(positionOS);
            nWS = TransformObjectToWorldNormal(normalOS);
            float gust = 0.6 + 0.4 * sin(_Time.y * _WindSpeed + dot(baseWS, float3(0.31, 0.17, 0.23)));
            float3 wind = normalize(_WindDir.xyz + float3(0.0001, 0.0, 0.0)) * (_WindStrength * gust);
            float3 bend = (float3(0.0, -_Gravity, 0.0) + wind + _FurPhysics.xyz) * (L * L);
            float3 dir = normalize(nWS + bend);
            float along = dot(dir, nWS);
            if (along < 0.2) dir = normalize(dir + nWS * (0.2 - along));   // nunca entra na pele
            return baseWS + dir * (_FurLength * L);
        }

        // Fio da célula: false = este pixel não é pelo (clip).
        bool FurStrand(float2 uv, float L, bool fin, out float t)
        {
            t = 0.0;
            if (fin)
            {
                // aleta: tiras verticais ao longo da linha (uv.x = distância ao longo da aleta)
                float u = uv.x * _Density;
                float id = floor(u);
                float h = lerp(0.45, 1.0, FurHash(float2(id, 3.7)));
                float c = (FurHash(float2(id, 9.1)) - 0.5) * 0.35;
                t = L / h;
                float r = _Thickness * 0.9 * (1.0 - t);
                return t < 1.0 && abs(frac(u) - 0.5 - c) < r;
            }
            if (L < 0.001) return true;                       // a pele (primeira camada) é inteira
            float2 cell = uv * _Density;
            float2 id2 = floor(cell);
            float2 f = frac(cell) - 0.5;
            float h2 = lerp(0.45, 1.0, FurHash(id2));
            float2 off = (float2(FurHash(id2 + 3.1), FurHash(id2 + 7.7)) - 0.5) * 0.3;
            t = L / h2;
            float r2 = _Thickness * (1.0 - t);
            return t < 1.0 && length(f - off) < r2;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AbyssCommon.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 layer : TEXCOORD3;
                float3 finNormalWS : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(FurAttributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 nWS;
                float3 positionWS = FurPosition(IN.positionOS.xyz, IN.normalOS, IN.layer.x, nWS);
                OUT.positionWS = positionWS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = nWS;
                OUT.uv = IN.uv;
                OUT.layer = IN.layer;
                OUT.finNormalWS = TransformObjectToWorldNormal(IN.finNormal + float3(0.0, 0.0001, 0.0));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                bool fin = IN.layer.y > 0.5;
                float t;
                if (!FurStrand(IN.uv, IN.layer.x, fin, t)) discard;

                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float3 N = normalize(IN.normalWS);
                if (fin)
                {
                    // aleta só onde a superfície é vista de lado; some aos poucos (pontilhado de tela, sem transparência)
                    float side = 1.0 - abs(dot(N, V));
                    float fade = saturate((side - 0.45) / 0.35);
                    float2 sp = floor(IN.positionCS.xy);
                    float dither = FurHash(sp * 0.371 + 0.13);
                    if (dither > fade) discard;
                }

                Light mainLight = GetMainLight();
                float lum = dot(_AbyssAmbSky.rgb, float3(0.299, 0.587, 0.114))
                          + saturate(dot(N, mainLight.direction)) * dot(mainLight.color, float3(0.299, 0.587, 0.114));
                float3 col = IN.layer.x < 0.001 && !fin ? _BaseColor.rgb : lerp(_RootColor.rgb, _TipColor.rgb, t * t);
                // as pontas pegam um degrau de luz (traço de tinta com brilho)
                col += (step(0.7, t) * step(0.9, lum) * 0.12).xxx;
                col = AbyssApplyFog(col, IN.positionWS, _WorldSpaceCameraPos);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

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
            #pragma multi_compile_instancing

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 layer : TEXCOORD1;
            };

            DepthVaryings DepthVert(FurAttributes IN)
            {
                DepthVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 nWS;
                OUT.positionCS = TransformWorldToHClip(FurPosition(IN.positionOS.xyz, IN.normalOS, IN.layer.x, nWS));
                OUT.uv = IN.uv;
                OUT.layer = IN.layer;
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                float t;
                // as aletas ficam fora da profundidade (dependem do ângulo de visão)
                if (IN.layer.y > 0.5 || !FurStrand(IN.uv, IN.layer.x, false, t)) discard;
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
