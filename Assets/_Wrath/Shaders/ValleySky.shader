// Céu do epílogo: fim de tarde dourado. Degradê (azul-lavanda no zênite → pêssego → ouro no horizonte),
// sol baixo com disco e halo, espalhamento quente em volta dele e uma camada de nuvens em projeção plana,
// acesas por baixo e com a borda brilhando perto do sol. _SunDir tem que bater com a luz direcional (ValleyBuilder).
Shader "WRATH/ValleySky"
{
    Properties
    {
        _SunDir ("Sun direction (to the sun)", Vector) = (-0.55, 0.1, 0.83, 0)
        [HDR] _SunColor ("Sun", Color) = (9, 7, 4.6, 1)
        _SunSize ("Sun radius (rad)", Float) = 0.03
        _Zenith ("Zenith", Color) = (0.24, 0.35, 0.62, 1)
        _Mid ("Mid sky", Color) = (0.82, 0.6, 0.5, 1)
        _Horizon ("Horizon", Color) = (1.2, 0.84, 0.48, 1)
        _Ground ("Below horizon", Color) = (0.5, 0.4, 0.32, 1)
        _CloudLit ("Clouds (sunlit)", Color) = (1.5, 1.02, 0.66, 1)
        _CloudShade ("Clouds (shade)", Color) = (0.56, 0.44, 0.48, 1)
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.5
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
            #include "PS2Dither.hlsl"

            float4 _SunDir;
            half4 _SunColor, _Zenith, _Mid, _Horizon, _Ground, _CloudLit, _CloudShade;
            float _SunSize, _CloudCover;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float VN(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(H(i), H(i + float2(1, 0)), u.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    v += a * VN(p);
                    p = p * 2.02 + 11.3;
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_SunDir.xyz);
                float h = d.y;
                float3 c;
                if (h >= 0.0)
                {
                    c = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.2, h));
                    c = lerp(c, _Zenith.rgb, smoothstep(0.12, 0.9, h));
                }
                else
                {
                    c = lerp(_Horizon.rgb, _Ground.rgb, smoothstep(0.0, 0.1, -h));
                }

                float s = saturate(dot(d, sun));
                // espalhamento quente em volta do sol (mais forte perto do horizonte)
                c += _SunColor.rgb * (pow(s, 5.0) * 0.035 + pow(s, 60.0) * 0.12) * (1.0 - saturate(h) * 0.5);

                // nuvens: camada plana, acesas por baixo do lado do sol, borda prateada perto dele
                if (h > 0.0)
                {
                    float2 uv = d.xz / (h + 0.09) * 0.55 + _Time.y * float2(0.0025, 0.001);
                    float n = Fbm(uv * 1.4);
                    float cover = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + 0.25, n);
                    float thick = smoothstep(1.0 - _CloudCover + 0.1, 1.0, n);
                    float toward = pow(s, 3.0);
                    float3 cc = lerp(_CloudShade.rgb, _CloudLit.rgb, saturate(0.35 + toward * 0.9 - thick * 0.4));
                    cc += _SunColor.rgb * 0.05 * pow(s, 12.0) * (1.0 - thick);
                    float fade = smoothstep(0.0, 0.08, h) * (1.0 - smoothstep(0.55, 0.95, h) * 0.6);
                    c = lerp(c, cc, cover * fade * 0.9);
                }

                // disco do sol
                float ang = acos(s);
                float disc = 1.0 - smoothstep(_SunSize * 0.85, _SunSize, ang);
                c += _SunColor.rgb * disc;
                c = PS2Quantize(c, i.pos.xy);   // PS2: o degradê do céu em 5 bits por canal, pontilhado (Bayer 4×4)
                return half4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
