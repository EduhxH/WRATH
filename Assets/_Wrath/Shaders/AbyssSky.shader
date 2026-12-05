// Céu do Ato 4 "Up is Down": a luz infinita. Degradê pastel (pêssego no zênite, creme no horizonte, ciano no nadir),
// brilho difuso de um sol de bruma (sem disco) e faixas leves de neblina perto do horizonte.
// As cores vêm das variáveis globais do AbyssCommon.hlsl (o AbyssAtmosphere define): o céu é a própria névoa dos blocos.
// Usado como skybox (RenderSettings.skybox). Funciona no URP (shader de skybox sem iluminação).
Shader "WRATH/AbyssSky"
{
    Properties
    {
        _SunGlow ("Sun glow", Range(0, 2)) = 0.8
        _Bands ("Haze bands", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "AbyssCommon.hlsl"

            float _SunGlow;
            float _Bands;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 c = AbyssGradient(d);

                // sol de bruma: só o brilho, quente e largo
                float3 sunDir = normalize(_AbyssSun.xyz + float3(0.0, 0.0001, 0.0));
                float s = saturate(dot(d, sunDir));
                c += _AbyssSunColor.rgb * (pow(s, 6.0) * 0.16 + pow(s, 40.0) * 0.42) * _SunGlow * _AbyssSun.w;

                // faixas de neblina (camadas do infinito), só perto do horizonte
                float az = atan2(d.z, d.x);
                float band = sin(d.y * 46.0 + sin(az * 3.0) * 0.7) * 0.5 + 0.5;
                float nearHorizon = exp(-abs(d.y) * 6.0);
                c = lerp(c, c * 1.035 + 0.012, band * nearHorizon * _Bands);

                // fim do ato: o buraco negro apaga o céu na direção dele
                if (_AbyssHole.w > 0.001)
                {
                    float3 toHole = normalize(_AbyssHole.xyz - _WorldSpaceCameraPos.xyz);
                    float k = saturate(dot(d, toHole));
                    c *= 1.0 - _AbyssHole.w * pow(k, 12.0) * 0.6;
                }
                return half4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
