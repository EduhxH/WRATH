// Céu do Limbo: nuvens de fogo animadas, um sol eclipsado com coroa em chamas, brasas no céu e relâmpagos.
// Usado como skybox (RenderSettings.skybox) pelo HellSky.cs. Funciona no URP (shader de skybox sem iluminação).
Shader "WRATH/HellSky"
{
    Properties
    {
        _HorizonColor ("Horizon", Color) = (0.62, 0.11, 0.04, 1)
        _ZenithColor ("Zenith", Color) = (0.07, 0.012, 0.02, 1)
        _CloudColor ("Clouds (dark)", Color) = (0.24, 0.04, 0.03, 1)
        _CloudLitColor ("Clouds (fire-lit)", Color) = (1.5, 0.45, 0.12, 1)
        _SunDir ("Eclipse direction", Vector) = (0.45, 0.42, 0.79, 0)
        _CoronaColor ("Corona", Color) = (2.8, 0.62, 0.16, 1)
        _SunSize ("Eclipse radius (rad)", Float) = 0.13
        _CloudSpeed ("Cloud speed", Float) = 0.012
        _CloudScale ("Cloud scale", Float) = 1.6
        _Lightning ("Lightning (0-1, script)", Float) = 0
        _LightningColor ("Lightning color", Color) = (1.4, 1.1, 1.6, 1)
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

            half4 _HorizonColor, _ZenithColor, _CloudColor, _CloudLitColor, _CoronaColor, _LightningColor;
            float4 _SunDir;
            float _SunSize, _CloudSpeed, _CloudScale, _Lightning;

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

            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++) { v += a * noise(p); p = p * 2.03 + float2(17.1, 9.2); a *= 0.5; }
                return v;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;
                float t = _Time.y;

                // degradê: horizonte em brasa -> zênite quase preto; abaixo do horizonte, névoa escura
                float up = saturate(h);
                half3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 0.45));
                col = h < 0.0 ? _HorizonColor.rgb * lerp(1.0, 0.35, saturate(-h * 4.0)) : col;

                // nuvens: projeção num plano acima da câmera, duas camadas andando em direções diferentes
                float2 uv = dir.xz / (max(h, 0.0) + 0.18) * _CloudScale;
                float n1 = fbm(uv + float2(t * _CloudSpeed, t * _CloudSpeed * 0.4));
                float n2 = fbm(uv * 1.9 - float2(t * _CloudSpeed * 1.7, -t * _CloudSpeed * 0.6) + 31.0);
                float density = smoothstep(0.42, 0.78, n1 * 0.65 + n2 * 0.45);
                float lit = saturate(n2 * 1.4 - 0.3) * (1.0 - up * 0.6);          // barriga das nuvens iluminada pelo fogo de baixo
                half3 cloud = lerp(_CloudColor.rgb, _CloudLitColor.rgb, lit * lit);
                float horizonFade = smoothstep(-0.02, 0.12, h) * (1.0 - smoothstep(0.75, 1.0, h) * 0.5);
                col = lerp(col, cloud, density * horizonFade * 0.92);

                // sol eclipsado: disco preto, aro fino em brasa e coroa com labaredas que giram
                float3 sd = normalize(_SunDir.xyz);
                float ang = acos(saturate(dot(dir, sd)));
                float3 tx = normalize(cross(sd, float3(0, 1, 0)));
                float3 ty = cross(tx, sd);
                float polar = atan2(dot(dir, ty), dot(dir, tx));
                float flare = fbm(float2(polar * 3.0 + t * 0.15, t * 0.25)) * 0.9 + fbm(float2(polar * 9.0 - t * 0.3, 3.0)) * 0.35;
                float outside = max(ang - _SunSize, 0.0);
                float corona = exp(-outside * (14.0 - flare * 7.0)) * (0.55 + flare);
                float rim = exp(-abs(ang - _SunSize) * 260.0) * 2.5;
                float inside = 1.0 - smoothstep(_SunSize - 0.004, _SunSize, ang);
                col += _CoronaColor.rgb * corona * (1.0 - inside) * (1.0 - density * 0.55);
                col = lerp(col, half3(0.025, 0.004, 0.003), inside);          // o disco escuro cobre tudo atrás
                col += _CoronaColor.rgb * rim;                                // aro fino em brasa por cima

                // brasas no céu: pontos que piscam
                float2 g = dir.xz / (h + 1.2) * 140.0 + float2(0, t * 0.6);
                float2 cell = floor(g);
                float e = hash21(cell);
                float2 fp = frac(g) - 0.5;
                float spark = step(0.985, e) * smoothstep(0.12, 0.0, length(fp)) * (0.6 + 0.4 * sin(t * (3.0 + e * 9.0) + e * 50.0));
                col += half3(1.6, 0.5, 0.12) * spark * saturate(h * 3.0 + 0.2) * (1.0 - density);

                // relâmpago: clareia as nuvens e um pouco do céu
                col += _LightningColor.rgb * _Lightning * (density * 1.6 + 0.15) * (0.6 + 0.4 * n2);

                return half4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
