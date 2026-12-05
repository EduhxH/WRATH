// Raios de sol do epílogo (truque da era PS2): cartões aditivos que saem das copas na direção da luz do sol baixo.
// Cada raio é uma faixa ao longo do seu eixo, virada para a câmera em volta dele (não some de lado); começa dentro da
// copa, some na ponta, apaga quando a câmera olha ao longo dele ou chega perto (atravessar o feixe não estoura a tela)
// e desaparece na névoa. O brilho pulsa com a brisa nas folhas e também é pontilhado em 5 bits (PS2Dither.hlsl).
// Malha (ValleyBuilder.BuildShafts): posição = ponto na linha central, normal = direção do raio,
// uv = (ao longo 0..1, através −1..1, largura em m, semente).
Shader "WRATH/ValleyShaft"
{
    Properties
    {
        [HDR] _Color ("Light", Color) = (1, 0.8, 0.55, 1)
        _Intensity ("Intensity", Float) = 0.22
        _NearFade ("Near fade (m)", Float) = 6
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }

        Pass
        {
            Name "Shafts"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PS2Dither.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _NearFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;   // x ao longo, y através, z visibilidade (ângulo e distância), w semente
                float fog : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 center = TransformObjectToWorld(IN.positionOS.xyz);
                float3 axis = normalize(TransformObjectToWorldDir(IN.normalOS));
                float3 toCam = _WorldSpaceCameraPos - center;
                float dist = length(toCam);
                float3 view = toCam / max(dist, 1e-4);
                // largura virada para a câmera em volta do eixo do raio
                float3 side = cross(axis, view);
                float sideLen = length(side);
                side = sideLen > 1e-4 ? side / sideLen : float3(1.0, 0.0, 0.0);
                float3 positionWS = center + side * (IN.uv.y * IN.uv.z * 0.5);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                // olhando ao longo do raio o cartão vira uma linha (apaga); perto da câmera também apaga
                float vis = saturate(sideLen * 1.6) * saturate((dist - 1.5) / max(_NearFade, 0.01));
                OUT.uv = float4(IN.uv.x, IN.uv.y, vis, IN.uv.w);
                OUT.fog = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u = IN.uv.x;
                float v = IN.uv.y;
                // começa dentro da copa, mais forte no primeiro terço, some na ponta; bordas macias
                float along = smoothstep(0.0, 0.12, u) * (1.0 - smoothstep(0.35, 1.0, u));
                float across = 1.0 - v * v;
                across *= across;
                // as folhas mexendo na brisa: o raio pulsa devagar; poeira dourada descendo pelo feixe
                float t = _Time.y;
                float seed = IN.uv.w;
                float flicker = 0.7 + 0.3 * sin(t * 0.9 + seed * 6.2831) * sin(t * 0.37 + seed * 3.1);
                float motes = 0.85 + 0.15 * sin(u * 40.0 - t * 1.3 + seed * 17.0);
                float3 col = _Color.rgb * (_Intensity * along * across * flicker * motes * IN.uv.z);
                // aditivo: a névoa leva o raio para o preto (some na distância)
                col = MixFogColor(col, half3(0.0, 0.0, 0.0), IN.fog);
                col = PS2Quantize(col, IN.positionCS.xy);   // feixe fraco vira trama pontilhada, como no PS2
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
