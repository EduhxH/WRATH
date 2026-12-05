// Fim do Ato 4: o disco de acreção do buraco negro (branco-dourado por dentro, âmbar por fora).
// Quad deitado (plano XZ do objeto, UV 0..1). Gira como um disco kepleriano (o lado de dentro é mais rápido)
// com braços em espiral de ruído; o lado que vem na direção da câmera fica mais claro (Doppler).
// "Transparência" por pontilhado de Bayer 4×4 com recorte (o jeito PS1): o disco escreve profundidade e fica na fila
// dos opacos, então entra na _CameraOpaqueTexture e a lente (WRATH/BlackHoleLens) o dobra por cima do buraco.
Shader "WRATH/BlackHoleDisk"
{
    Properties
    {
        [HDR] _InnerColor ("Inner (hot)", Color) = (5, 4.4, 3.6, 1)
        [HDR] _OuterColor ("Outer", Color) = (2.6, 1.3, 0.45, 1)
        _Inner ("Inner radius (0..1)", Range(0, 1)) = 0.3
        _Spin ("Spin", Float) = 1.1
        _Doppler ("Doppler beaming", Range(0, 1)) = 0.55
        _Fade ("Fade (script)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest+40" }

        Pass
        {
            Name "Disk"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _InnerColor;
                half4 _OuterColor;
                float _Inner;
                float _Spin;
                float _Doppler;
                float _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                // direção do giro neste ponto (anti-horário em volta do +Y do objeto)
                float3 t = float3(-IN.positionOS.z, 0.0, IN.positionOS.x);
                OUT.tangentWS = TransformObjectToWorldDir(t);
                return OUT;
            }

            float Hash12(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash12(i);
                float b = Hash12(i + float2(1.0, 0.0));
                float c = Hash12(i + float2(0.0, 1.0));
                float d = Hash12(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    v += a * Noise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            float Bayer2(float2 a)
            {
                a = floor(a);
                return frac(a.x / 2.0 + a.y * a.y * 0.75);
            }

            float Bayer4(float2 a)
            {
                return Bayer2(0.5 * a) * 0.25 + Bayer2(a);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0 || r < _Inner * 0.8) discard;

                // rotação kepleriana + espiral (ângulo cresce com o log do raio); cos/sin evitam a emenda do atan2
                float a = atan2(p.y, p.x);
                float t = _Time.y * _Spin;
                float spinA = a + t / pow(max(r, 0.05), 1.5) + log(max(r, 0.01)) * 2.4;
                float2 q = float2(cos(spinA), sin(spinA));
                float n = Fbm(q * 2.6 + r * 7.0);
                float streaks = Noise(float2(r * 26.0, 0.0) + q * 0.9);
                float density = saturate(n * 1.35 - 0.12) * 0.7 + streaks * 0.45;

                float innerEdge = smoothstep(_Inner * 0.8, _Inner * 1.06, r);
                float outerEdge = 1.0 - smoothstep(0.5, 1.0, r);
                float alpha = density * innerEdge * outerEdge * _Fade;
                clip(alpha - (Bayer4(IN.positionCS.xy) * 0.85 + 0.08));

                float heat = saturate(1.0 - (r - _Inner) / max(1.0 - _Inner, 0.001));
                float3 col = lerp(_OuterColor.rgb, _InnerColor.rgb, heat * heat);
                float3 view = normalize(IN.positionWS - _WorldSpaceCameraPos);
                float approach = -dot(normalize(IN.tangentWS), view);
                col *= max(0.15, 1.0 + _Doppler * approach);
                col *= 0.55 + 0.9 * density;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
