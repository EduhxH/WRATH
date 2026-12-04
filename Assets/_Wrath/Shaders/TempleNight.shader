// Céu do Ato 3 (noite no vale das ruínas): degradê frio quase monocromático, estrelas pixeladas que piscam,
// lua pálida com halo, faixas de névoa no horizonte e o feixe de luz divina do templo no horizonte à frente (+Z),
// que guia o jogador o nível inteiro. _Whiteout leva tudo para o branco (atravessar a porta do templo).
// Usado como skybox (RenderSettings.skybox) pelo ChaseAtmosphere. Funciona no URP (shader de skybox sem iluminação).
Shader "WRATH/TempleNight"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.008, 0.009, 0.016, 1)
        _HorizonColor ("Horizon (= cor da névoa)", Color) = (0.085, 0.095, 0.12, 1)
        _StarColor ("Stars", Color) = (1.6, 1.6, 1.75, 1)
        _StarDensity ("Star density", Range(0, 0.2)) = 0.035
        _MoonDir ("Moon direction", Vector) = (-0.35, 0.42, -0.84, 0)
        _MoonColor ("Moon", Color) = (1.9, 1.9, 2.0, 1)
        _MoonSize ("Moon radius (rad)", Float) = 0.055
        _HaloColor ("Moon halo", Color) = (0.22, 0.24, 0.3, 1)
        _BeaconColor ("Temple beacon", Color) = (2.4, 2.1, 1.5, 1)
        _BeaconWidth ("Beacon width (rad)", Float) = 0.018
        _BeaconIntensity ("Beacon intensity (script)", Float) = 0.6
        _BandColor ("Mist bands", Color) = (0.12, 0.13, 0.16, 1)
        _Whiteout ("Whiteout (script)", Range(0, 1)) = 0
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

            half4 _ZenithColor, _HorizonColor, _StarColor, _MoonColor, _HaloColor, _BeaconColor, _BandColor;
            float4 _MoonDir;
            float _StarDensity, _MoonSize, _BeaconWidth, _BeaconIntensity, _Whiteout;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;
                float az = atan2(dir.x, dir.z);          // 0 = à frente (+Z), onde está o templo

                // degradê: horizonte = névoa (o chão some nele sem emenda), zênite quase preto
                float up = saturate(h);
                half3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, smoothstep(0.0, 0.5, up));
                if (h < 0.0) col = _HorizonColor.rgb;

                // faixas de névoa no horizonte (lentas, sóbrias)
                float band = noise(float2(az * 6.0 + _Time.y * 0.01, h * 18.0)) * exp(-up * 9.0);
                col += _BandColor.rgb * band * 0.6;

                // estrelas: células numa grade esférica; piscam devagar; somem perto do horizonte
                float2 sc = float2(az * 120.0, asin(clamp(h, -1.0, 1.0)) * 120.0);
                float2 cell = floor(sc);
                float r = hash21(cell);
                if (r > 1.0 - _StarDensity)
                {
                    float2 f = frac(sc) - 0.5;
                    float s = saturate(1.0 - length(f) * 2.6);
                    float tw = 0.6 + 0.4 * sin(_Time.y * (1.0 + r * 3.0) + r * 40.0);
                    col += _StarColor.rgb * s * tw * smoothstep(0.08, 0.35, up) * (0.4 + 0.6 * hash21(cell + 7.0));
                }

                // lua: disco com manchas e halo largo
                float3 md = normalize(_MoonDir.xyz);
                float d = dot(dir, md);
                float disc = smoothstep(cos(_MoonSize), cos(_MoonSize * 0.92), d);
                float maria = noise(float2(dir.x, dir.z) * 90.0 + dir.y * 40.0);
                col = lerp(col, _MoonColor.rgb * (0.82 + 0.18 * maria), disc);
                col += _HaloColor.rgb * (pow(saturate(d), 300.0) * 1.4 + pow(saturate(d), 24.0) * 0.35);

                // feixe do templo: coluna vertical de luz no horizonte à frente + brilho baixo espalhado
                float beam = exp(-pow(az / _BeaconWidth, 2.0)) * (1.0 - smoothstep(0.0, 1.0, up));
                float glow = exp(-pow(az / 0.35, 2.0)) * exp(-up * up * 90.0);
                col += _BeaconColor.rgb * (beam * 1.2 + glow * 0.35) * _BeaconIntensity;

                col = lerp(col, half3(2.2, 2.15, 2.0), _Whiteout);
                return half4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
