using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Act3
{
    public enum ChaseSfx { Rumble, StoneBurst, Shatter, Thud, Ring, Whoosh, Scream, Swell, Glass, Step, Land, Heartbeat }

    /// <summary>
    /// Efeitos do Ato 3 sintetizados em código, em 22 kHz mono (lo-fi de PS1), sem arquivos externos:
    /// ronco de pedra, estouro, estilhaço, pancada, zumbido no ouvido, vento, atrito do slide, grito e coro do anjo,
    /// batimento cardíaco, passos. Para trocar por sons da equipe: devolva o AudioClip em Get/Wind/SlideLoop/Choir.
    /// Os loops têm emenda com crossfade (ruído) ou período exato (coro: frequências inteiras em 2 s).
    /// </summary>
    public static class ChaseSynth
    {
        public const int Rate = 22050;

        static readonly Dictionary<ChaseSfx, AudioClip> Cache = new Dictionary<ChaseSfx, AudioClip>();
        static AudioClip wind, slide, choir;
        static System.Random rng = new System.Random(4242);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            wind = slide = choir = null;
            rng = new System.Random(4242);
        }

        /// <summary>Gravação em Resources/Audio/act3/ (RecordedClips) ou, sem arquivo, o som sintetizado.</summary>
        public static AudioClip Get(ChaseSfx s)
        {
            var rec = RecordedClips.Get("act3/" + s.ToString().ToLowerInvariant());
            if (rec != null) return rec;
            if (Cache.TryGetValue(s, out var c) && c != null) return c;
            float[] d;
            switch (s)
            {
                case ChaseSfx.Rumble: d = Rumble(); break;
                case ChaseSfx.StoneBurst: d = StoneBurst(); break;
                case ChaseSfx.Shatter: d = Shatter(); break;
                case ChaseSfx.Thud: d = Thud(0.4f, 85f, 38f, 10f); break;
                case ChaseSfx.Ring: d = Ring(); break;
                case ChaseSfx.Whoosh: d = Whoosh(); break;
                case ChaseSfx.Scream: d = Scream(); break;
                case ChaseSfx.Swell: d = Swell(); break;
                case ChaseSfx.Glass: d = Glass(); break;
                case ChaseSfx.Step: d = Step(); break;
                case ChaseSfx.Land: d = Thud(0.35f, 70f, 45f, 12f); break;
                default: d = Heartbeat(); break;
            }
            c = Make("Act3_" + s, d);
            Cache[s] = c;
            return c;
        }

        public static AudioClip Wind => RecordedClips.Get("act3/wind_loop") ?? (wind != null ? wind : (wind = Make("Act3_Wind", WindLoop())));
        public static AudioClip SlideLoop => RecordedClips.Get("act3/slide_loop") ?? (slide != null ? slide : (slide = Make("Act3_Slide", SlideFriction())));
        public static AudioClip Choir => RecordedClips.Get("act3/choir_loop") ?? (choir != null ? choir : (choir = Make("Act3_Choir", ChoirLoop())));

        // =====================================================================
        // Ferramentas
        // =====================================================================

        static AudioClip Make(string name, float[] data)
        {
            Normalize(data, 0.85f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float[] Buf(float seconds) => new float[Mathf.Max(1, Mathf.RoundToInt(seconds * Rate))];
        static float N() => (float)(rng.NextDouble() * 2.0 - 1.0);
        static float Coef(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);

        static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        /// <summary>Filtro de estado variável (passa-banda / passa-baixa), para varrer frequências.</summary>
        struct Svf
        {
            float low, band;
            public float Band(float x, float hz, float q)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(hz, Rate * 0.24f) / Rate);
                low += f * band;
                float high = x - low - band / Mathf.Max(0.5f, q);
                band += f * high;
                return band;
            }
            public float Low => low;
        }

        /// <summary>Emenda o fim no começo (crossfade de 'fade' amostras): loop sem estalo.</summary>
        static float[] Loop(float[] src, int fade)
        {
            int n = src.Length - fade;
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = src[i];
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                o[i] = src[i] * k + src[n + i] * (1f - k);
            }
            return o;
        }

        // =====================================================================
        // Sons
        // =====================================================================

        /// <summary>Ronco de pedra (telegraph): ruído marrom grave + 38 Hz trêmulo + estalos.</summary>
        static float[] Rumble()
        {
            var d = Buf(1.2f);
            float brown = 0f, lp = 0f, a = Coef(170f), phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                brown = brown * 0.985f + N() * 0.15f;
                lp += a * (brown - lp);
                phase += 2f * Mathf.PI * 38f / Rate;
                float env = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((1.2f - t) / 0.45f);
                float flutter = 0.6f + 0.4f * Mathf.Sin(t * 23f + Mathf.Sin(t * 7f) * 2f);
                float crack = rng.NextDouble() < 0.0016 ? N() * 2.5f : 0f;
                d[i] = (lp * 2.2f + Mathf.Sin(phase) * 0.45f * flutter + crack) * env;
            }
            return d;
        }

        /// <summary>Estouro do chão/parede (obstáculo surgindo).</summary>
        static float[] StoneBurst()
        {
            var d = Buf(0.75f);
            float lp = 0f, a = Coef(1400f), phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                lp += a * (N() - lp);
                float f = Mathf.Lerp(130f, 42f, Mathf.Clamp01(t / 0.3f));
                phase += 2f * Mathf.PI * f / Rate;
                float grains = t < 0.35f && rng.NextDouble() < 0.004 ? N() * 1.5f : 0f;
                d[i] = lp * Mathf.Exp(-9f * t) * 1.4f + Mathf.Sin(phase) * Mathf.Exp(-6f * t) + grains * Mathf.Exp(-4f * t);
            }
            return d;
        }

        /// <summary>Mármore estilhaçando: grãos agudos espalhados + pancada grave.</summary>
        static float[] Shatter()
        {
            var d = Buf(0.9f);
            float prev = 0f, phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * Mathf.Lerp(95f, 45f, Mathf.Clamp01(t / 0.2f)) / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-14f * t) * 0.9f;
            }
            int grains = 70;
            for (int g = 0; g < grains; g++)
            {
                int start = (int)(Mathf.Pow((float)rng.NextDouble(), 1.8f) * 0.55f * Rate);
                int len = (int)(Rate * (0.01f + (float)rng.NextDouble() * 0.03f));
                float amp = 0.3f + (float)rng.NextDouble() * 0.7f;
                for (int j = 0; j < len && start + j < d.Length; j++)
                {
                    float x = N();
                    float hp = x - prev;   // passa-alta simples: só o "tic" agudo
                    prev = x;
                    d[start + j] += hp * amp * Mathf.Exp(-6f * j / len) * 0.5f;
                }
            }
            return d;
        }

        static float[] Thud(float length, float f0, float f1, float decay)
        {
            var d = Buf(length);
            float lp = 0f, a = Coef(500f), phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, Mathf.Clamp01(t / length)) / Rate;
                lp += a * (N() - lp);
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-decay * t) + lp * Mathf.Exp(-40f * t) * 1.5f;
            }
            return d;
        }

        /// <summary>Zumbido no ouvido (3,1 kHz com batimento leve).</summary>
        static float[] Ring()
        {
            var d = Buf(1.8f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-1.6f * t);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 3100f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 3107f * t)) * env;
            }
            return d;
        }

        /// <summary>Whoosh: ruído num passa-banda que varre 400 → 2200 → 600 Hz.</summary>
        static float[] Whoosh()
        {
            var d = Buf(0.5f);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / d.Length;
                float hz = t < 0.45f ? Mathf.Lerp(400f, 2200f, t / 0.45f) : Mathf.Lerp(2200f, 600f, (t - 0.45f) / 0.55f);
                float env = Mathf.Sin(Mathf.PI * t);
                d[i] = f.Band(N(), hz, 2.5f) * env * env;
            }
            return d;
        }

        /// <summary>Grito do anjo: serras desafinadas caindo de tom, formantes e saturação.</summary>
        static float[] Scream()
        {
            var d = Buf(1.8f);
            var f1 = new Svf();
            var f2 = new Svf();
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = t / 1.8f;
                float f0 = Mathf.Lerp(640f, 300f, k * k) * (1f + 0.02f * Mathf.Sin(t * 37f));
                p1 = Mathf.Repeat(p1 + f0 / Rate, 1f);
                p2 = Mathf.Repeat(p2 + f0 * 1.015f / Rate, 1f);
                p3 = Mathf.Repeat(p3 + f0 * 0.985f / Rate, 1f);
                float saw = (p1 * 2f - 1f) + (p2 * 2f - 1f) + (p3 * 2f - 1f) + N() * 0.6f;
                float v = f1.Band(saw, 850f, 3f) + 0.7f * f2.Band(saw, 1550f, 3f);
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1.8f - t) / 0.6f);
                d[i] = (float)System.Math.Tanh(v * 2.5f) * env;
            }
            return d;
        }

        /// <summary>Swell invertido (Up is Down): ruído agudo subindo e corte seco.</summary>
        static float[] Swell()
        {
            var d = Buf(2.5f);
            float prev = 0f, lp = 0f, a = Coef(3500f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / d.Length;
                float x = N();
                float hp = x - prev;
                prev = x;
                lp += a * (hp - lp);
                d[i] = lp * t * t * t;
            }
            return d;
        }

        /// <summary>Lâmpada estourando: estalo agudo + "pings" de vidro.</summary>
        static float[] Glass()
        {
            var d = Buf(0.6f);
            float prev = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float x = N();
                d[i] = (x - prev) * Mathf.Exp(-25f * t) * 0.8f;
                prev = x;
            }
            for (int p = 0; p < 5; p++)
            {
                float hz = 3000f + (float)rng.NextDouble() * 4000f;
                int start = (int)((float)rng.NextDouble() * 0.15f * Rate);
                for (int i = start; i < d.Length; i++)
                {
                    float t = (float)(i - start) / Rate;
                    d[i] += Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-14f * t) * 0.25f;
                }
            }
            return d;
        }

        static float[] Step()
        {
            var d = Buf(0.14f);
            float lp = 0f, a = Coef(650f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                lp += a * (N() - lp);
                d[i] = lp * Mathf.Exp(-45f * t) * 2f + Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-35f * t) * 0.6f;
            }
            return d;
        }

        /// <summary>Tum-tum: duas batidas graves.</summary>
        static float[] Heartbeat()
        {
            var d = Buf(0.6f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float lub = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-18f * t) * Mathf.Clamp01(t / 0.006f);
                float t2 = t - 0.2f;
                float dub = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 48f * t2) * Mathf.Exp(-20f * t2) * Mathf.Clamp01(t2 / 0.006f) * 0.7f : 0f;
                d[i] = lub + dub;
            }
            return d;
        }

        /// <summary>Vento (queda, abismo, corrida): ruído num passa-banda que oscila devagar.</summary>
        static float[] WindLoop()
        {
            int fade = Rate / 2;
            var d = new float[Rate * 3 + fade];
            var f = new Svf();
            float lp = 0f, a = Coef(300f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float hz = 520f + 300f * Mathf.Sin(t * 2.1f) + 120f * Mathf.Sin(t * 5.3f);
                float x = N();
                lp += a * (x - lp);
                d[i] = f.Band(x, hz, 1.6f) * 0.8f + lp * 0.9f;
            }
            return Loop(d, fade);
        }

        /// <summary>Atrito do slide: ruído grave e áspero com grãos.</summary>
        static float[] SlideFriction()
        {
            int fade = Rate / 4;
            var d = new float[Rate + Rate / 2 + fade];
            float lp = 0f, a = Coef(900f), lp2 = 0f, a2 = Coef(140f);
            for (int i = 0; i < d.Length; i++)
            {
                float x = N();
                lp += a * (x - lp);
                lp2 += a2 * (lp - lp2);
                float grain = rng.NextDouble() < 0.02 ? 1.6f : 1f;
                d[i] = (lp - lp2) * grain;
            }
            return Loop(d, fade);
        }

        /// <summary>
        /// Coro do anjo: acorde de lá menor (220/262/330/440 Hz + 221/263 desafinadas) com harmônicos moldados
        /// como uma vogal "ah". Frequências inteiras: 2 s é um período exato, o loop não estala.
        /// </summary>
        static float[] ChoirLoop()
        {
            var d = new float[Rate * 2];
            int[] fund = { 220, 262, 330, 440, 221, 263 };
            float[] amp = { 1f, 0.8f, 0.75f, 0.5f, 0.6f, 0.5f };
            for (int n = 0; n < fund.Length; n++)
            {
                for (int h = 1; h <= 8; h++)
                {
                    float hz = fund[n] * h;
                    if (hz > Rate * 0.45f) break;
                    float formant = Mathf.Exp(-Mathf.Pow((hz - 750f) / 320f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((hz - 1150f) / 260f, 2f)) + 0.15f;
                    float a = amp[n] * formant / Mathf.Sqrt(h);
                    double ph = rng.NextDouble() * System.Math.PI * 2.0;
                    double w = 2.0 * System.Math.PI * hz / Rate;   // double: a fase fecha exata no fim dos 2 s
                    for (int i = 0; i < d.Length; i++) d[i] += (float)System.Math.Sin(w * i + ph) * a;
                }
            }
            return d;
        }
    }
}
