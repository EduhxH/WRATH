// Riacho do epílogo: água rasa e limpa correndo. Faixa de malha ao longo do riacho
// (UV.x = metros ao longo da correnteza, UV.y = 0..1 de margem a margem; cor de vértice a = profundidade, g = espuma extra).
// Ondinhas de ruído correndo (normal por diferenças finitas), reflexo do céu dourado pelo Fresnel,
// brilho do sol nas cristas (HDR: faísca no bloom), espuma nas margens. Transparente, sem escrever profundidade.
Shader "WRATH/StreamWater"
{
    Properties
    {
        _ShallowColor ("Shallow", Color) = (0.36, 0.46, 0.34, 0.5)
        _DeepColor ("Deep", Color) = (0.07, 0.18, 0.2, 0.86)
        _SkyTint ("Reflection", Color) = (1.25, 0.92, 0.62, 1)
        _FoamColor ("Foam", Color) = (1, 0.94, 0.85, 1)
        _Flow ("Flow speed", Float) = 0.8
        _RippleScale ("Ripple size (m)", Float) = 1.2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyTint;
                half4 _FoamColor;
                float _Flow;
                float _RippleScale;
            CBUFFER_END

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
                float2 uv : TEXCOORD1;
                float4 color : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fog = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            float H(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 43758.5453); }

            float VN(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(H(i), H(i + float2(1, 0)), u.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), u.x), u.y);
            }

            float Waves(float2 p, float t)
            {
                float2 flow = float2(t * _Flow, 0.0);
                return VN(p - flow) * 0.6 + VN(p * 2.3 - flow * 1.6 + 7.1) * 0.3 + VN(p * 5.1 - flow * 2.4 + 3.3) * 0.1;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 q = float2(IN.uv.x, IN.uv.y * 3.5) / max(_RippleScale, 0.05);
                const float e = 0.06;
                float h0 = Waves(q, t);
                float hx = Waves(q + float2(e, 0.0), t);
                float hy = Waves(q + float2(0.0, e), t);
                float3 n = normalize(float3((h0 - hx) * 2.4, 1.0, (h0 - hy) * 2.4));

                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float fres = pow(1.0 - saturate(dot(n, V)), 4.0);
                Light mainLight = GetMainLight(ValleyShadowCoord(IN.positionWS), IN.positionWS, half4(1, 1, 1, 1));
                float3 R = reflect(-V, n);
                float spec = pow(saturate(dot(R, mainLight.direction)), 160.0) * mainLight.shadowAttenuation;

                float depth = saturate(IN.color.a);
                float3 amb = ValleyAmbient(float3(0.0, 1.0, 0.0));
                float3 baseCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depth) * (amb * 1.15 + mainLight.color * 0.25 * mainLight.shadowAttenuation);
                float3 col = lerp(baseCol, _SkyTint.rgb, fres * 0.85);
                col += mainLight.color * spec * 3.0;

                // espuma: margens + onde o ValleyBuilder pintou (pedras)
                float bank = 1.0 - smoothstep(0.0, 0.14, min(IN.uv.y, 1.0 - IN.uv.y));
                float foamNoise = smoothstep(0.45, 0.75, VN(q * 3.0 + float2(-t * _Flow * 2.0, 0.0)));
                float foam = saturate((bank * 0.8 + IN.color.g) * foamNoise);
                col = lerp(col, _FoamColor.rgb * amb * 1.3, foam * 0.7);

                float alpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, depth) + fres * 0.35 + foam * 0.5);
                col = MixFog(col, IN.fog);
                col = PS2Quantize(col, IN.positionCS.xy);   // PS2: Bayer 4×4 + 5 bits por canal (PS2Dither.hlsl)
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
