using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Act4
{
    /// <summary>Efeitos curtos do Ato 4 (AbyssSynth.Get).</summary>
    public enum AbyssSfx
    {
        Clack,      // bloco encaixando sem nota
        Slide,      // laje deslizando (ilha de resgate subindo, ponte desmontando)
        Flap,       // batida de asa do Colosso
        Roar,       // rugido do Serafim Colosso
        Groan,      // aviso do tremor
        Stab,       // a espada entrando na testa do Colosso (e cada clique do cravar)
        Shatter,    // o Colosso vencido (barra do cravar cheia)
        Geyser,     // gêiser de luz
        Glare,      // o olhar do Colosso (começo do QTE e o salto)
        Gust,       // rajada da asa
        Whistle,    // bloco caindo em você
        Impact,     // bloco batendo / mão do Colosso pousando
        Grab,       // agarrar o pelo / subir numa borda
        Scrape,     // passo de escalada
        Reveal,     // a janela do ESPAÇO abre (QTE)
        Implode,    // o núcleo implode (buraco negro)
    }

    /// <summary>
    /// Sons do Ato 4 e do epílogo sintetizados em código (22 kHz mono, como o resto do jogo), sem arquivos:
    /// - os sinos de vidro da montagem dos blocos (Chime: lá menor pentatônico, 10 notas, modos de barra livre);
    /// - efeitos do Colosso, da espada e do fim (AbyssSfx);
    /// - loops: vento do abismo, tremor, zumbido do núcleo, brilho da bússola de luz, fundo de acorde;
    /// - epílogo: riacho, brisa nas folhas e pássaros distantes.
    /// Loops de ruído emendam com crossfade; loops tonais usam frequências que fecham o período exato.
    /// Para trocar por sons da equipe: devolva o AudioClip em Get / Chime / os loops.
    /// </summary>
    public static class AbyssSynth
    {
        public const int Rate = 22050;
        public const int ChimeNotes = 10;

        /// <summary>Lá menor pentatônico (lá, dó, ré, mi, sol) em duas oitavas.</summary>
        static readonly float[] Scale = { 440f, 523.25f, 587.33f, 659.25f, 783.99f, 880f, 1046.5f, 1174.66f, 1318.51f, 1567.98f };

        static readonly Dictionary<AbyssSfx, AudioClip> Cache = new Dictionary<AbyssSfx, AudioClip>();
        static readonly AudioClip[] chimes = new AudioClip[ChimeNotes];
        static readonly AudioClip[] birds = new AudioClip[3];
        static AudioClip wind, rumble, hum, beam, drone, stream, breeze;
        static System.Random rng = new System.Random(4404);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            System.Array.Clear(chimes, 0, chimes.Length);
            System.Array.Clear(birds, 0, birds.Length);
            wind = rumble = hum = beam = drone = stream = breeze = null;
            rng = new System.Random(4404);
        }

        /// <summary>Gravação em Resources/Audio/act4/ (RecordedClips) ou, sem arquivo, o som sintetizado.</summary>
        public static AudioClip Get(AbyssSfx s)
        {
            var rec = RecordedClips.Get("act4/" + s.ToString().ToLowerInvariant());
            if (rec != null) return rec;
            if (Cache.TryGetValue(s, out var c) && c != null) return c;
            float[] d;
            switch (s)
            {
                case AbyssSfx.Clack: d = Clack(); break;
                case AbyssSfx.Slide: d = SlideSound(); break;
                case AbyssSfx.Flap: d = Flap(); break;
                case AbyssSfx.Roar: d = Roar(); break;
                case AbyssSfx.Groan: d = Groan(); break;
                case AbyssSfx.Stab: d = Stab(); break;
                case AbyssSfx.Shatter: d = Shatter(); break;
                case AbyssSfx.Geyser: d = Geyser(); break;
                case AbyssSfx.Glare: d = Glare(); break;
                case AbyssSfx.Gust: d = Gust(); break;
                case AbyssSfx.Whistle: d = Whistle(); break;
                case AbyssSfx.Impact: d = Impact(); break;
                case AbyssSfx.Grab: d = Grab(); break;
                case AbyssSfx.Scrape: d = Scrape(); break;
                case AbyssSfx.Reveal: d = Reveal(); break;
                default: d = Implode(); break;
            }
            c = Make("Act4_" + s, d);
            Cache[s] = c;
            return c;
        }

        /// <summary>Nota de sino da escala (0 = lá 440 Hz ... 9 = sol 1568 Hz).</summary>
        public static AudioClip Chime(int note)
        {
            note = Mathf.Clamp(note, 0, ChimeNotes - 1);
            var c = chimes[note];
            if (c == null) chimes[note] = c = Make("Act4_Chime" + note, Bell(Scale[note], 0.95f));
            return c;
        }

        /// <summary>Canto de pássaro distante (epílogo), 3 variações.</summary>
        public static AudioClip Bird(int variant)
        {
            var rec = RecordedClips.Get("epilogue/bird");
            if (rec != null) return rec;
            variant = Mathf.Clamp(variant, 0, birds.Length - 1);
            var c = birds[variant];
            if (c == null) birds[variant] = c = Make("Epilogue_Bird" + variant, BirdData(variant));
            return c;
        }

        public static AudioClip WindLoop => RecordedClips.Get("act4/wind_loop") ?? (wind != null ? wind : (wind = Make("Act4_Wind", WindData())));
        public static AudioClip RumbleLoop => RecordedClips.Get("act4/rumble_loop") ?? (rumble != null ? rumble : (rumble = Make("Act4_Rumble", RumbleData())));
        public static AudioClip HumLoop => RecordedClips.Get("act4/hum_loop") ?? (hum != null ? hum : (hum = Make("Act4_Hum", HumData())));
        public static AudioClip BeamLoop => RecordedClips.Get("act4/beam_loop") ?? (beam != null ? beam : (beam = Make("Act4_Beam", BeamData())));
        public static AudioClip DroneLoop => RecordedClips.Get("act4/drone_loop") ?? (drone != null ? drone : (drone = Make("Act4_Drone", DroneData())));
        public static AudioClip StreamLoop => RecordedClips.Get("epilogue/stream_loop") ?? (stream != null ? stream : (stream = Make("Epilogue_Stream", StreamData())));
        public static AudioClip BreezeLoop => RecordedClips.Get("epilogue/breeze_loop") ?? (breeze != null ? breeze : (breeze = Make("Epilogue_Breeze", BreezeData())));

        /// <summary>Gera tudo de uma vez no carregamento (nada de engasgo no meio da luta).</summary>
        public static void Warmup(bool epilogue)
        {
            if (epilogue)
            {
                _ = StreamLoop;
                _ = BreezeLoop;
                for (int i = 0; i < birds.Length; i++) Bird(i);
                return;
            }
            foreach (AbyssSfx s in System.Enum.GetValues(typeof(AbyssSfx))) Get(s);
            for (int i = 0; i < ChimeNotes; i++) Chime(i);
            _ = WindLoop;
            _ = RumbleLoop;
            _ = HumLoop;
            _ = BeamLoop;
            _ = DroneLoop;
        }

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
        static float R() => (float)rng.NextDouble();
        static float Coef(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);
        const float TwoPi = Mathf.PI * 2f;

        static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        /// <summary>Fim sem estalo: rampa linear nos últimos 'seconds'.</summary>
        static void FadeTail(float[] d, float seconds)
        {
            int n = Mathf.Min(d.Length, Mathf.RoundToInt(seconds * Rate));
            for (int i = 0; i < n; i++) d[d.Length - 1 - i] *= (float)i / n;
        }

        /// <summary>Filtro de estado variável (passa-banda), para varrer frequências.</summary>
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
        // Montagem
        // =====================================================================

        /// <summary>
        /// Sino de vidro: modos de uma barra livre (1; 2,756; 5,404; 8,933) + uma cópia 0,35% desafinada (cintilar),
        /// os agudos morrendo antes, e 5 ms de "toque" de cerâmica no ataque.
        /// </summary>
        static float[] Bell(float f0, float length)
        {
            var d = Buf(length);
            float[] ratio = { 1f, 1.0035f, 2.756f, 5.404f, 8.933f };
            float[] amp = { 1f, 0.35f, 0.42f, 0.2f, 0.08f };
            float[] decay = { 4.2f, 5f, 7.5f, 12f, 18f };
            for (int p = 0; p < ratio.Length; p++)
            {
                float hz = f0 * ratio[p];
                if (hz > Rate * 0.45f) continue;
                double w = 2.0 * System.Math.PI * hz / Rate;
                for (int i = 0; i < d.Length; i++)
                    d[i] += (float)System.Math.Sin(w * i) * amp[p] * Mathf.Exp(-decay[p] * i / (float)Rate);
            }
            float prev = 0f;
            int click = Mathf.RoundToInt(0.005f * Rate);
            for (int i = 0; i < click && i < d.Length; i++)
            {
                float x = N();
                d[i] += (x - prev) * 0.35f * (1f - (float)i / click);
                prev = x;
            }
            FadeTail(d, 0.08f);
            return d;
        }

        /// <summary>Bloco encaixando: "toc" seco de cerâmica com corpo.</summary>
        static float[] Clack()
        {
            var d = Buf(0.25f);
            var f = new Svf();
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                ph += TwoPi * Mathf.Lerp(310f, 210f, Mathf.Clamp01(t / 0.04f)) / Rate;
                float body = Mathf.Sin(ph) * Mathf.Exp(-34f * t);
                float tick = f.Band(N(), 2600f, 5f) * Mathf.Exp(-140f * t);
                d[i] = body * 0.9f + tick * 2.2f;
            }
            FadeTail(d, 0.03f);
            return d;
        }

        /// <summary>Laje deslizando: atrito grave e granulado.</summary>
        static float[] SlideSound()
        {
            const float len = 0.9f;
            var d = Buf(len);
            float lp = 0f, a = Coef(700f), lp2 = 0f, a2 = Coef(120f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float x = N();
                lp += a * (x - lp);
                lp2 += a2 * (lp - lp2);
                float grain = rng.NextDouble() < 0.015 ? 1.8f : 1f;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((len - t) / 0.4f);
                d[i] = ((lp - lp2) * grain + lp2 * 1.5f) * env;
            }
            return d;
        }

        // =====================================================================
        // Colosso
        // =====================================================================

        /// <summary>Batida de asa: deslocamento de ar grave (ruído passa-baixa que fecha) + 42 Hz.</summary>
        static float[] Flap()
        {
            const float len = 1.1f;
            var d = Buf(len);
            float lp = 0f, ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                lp += Coef(Mathf.Lerp(900f, 180f, Mathf.Clamp01(t / 0.8f))) * (N() - lp);
                ph += TwoPi * 42f / Rate;
                float env = Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-3.2f * Mathf.Max(0f, t - 0.12f));
                d[i] = (lp * 2.4f + Mathf.Sin(ph) * 0.5f) * env;
            }
            FadeTail(d, 0.15f);
            return d;
        }

        /// <summary>
        /// Rugido do Serafim Colosso: serras graves desafinadas caindo de 92 para 64 Hz por formantes de "oh",
        /// um coro agudo (duas oitavas e uma quinta acima) que entra depois, ruído marrom de pedra; saturação suave.
        /// </summary>
        static float[] Roar()
        {
            const float len = 3f;
            var d = Buf(len);
            var f1 = new Svf();
            var f2 = new Svf();
            var f3 = new Svf();
            var fc = new Svf();
            float p1 = 0f, p2 = 0f, p3 = 0f, pc1 = 0f, pc2 = 0f, brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = t / len;
                float f0 = Mathf.Lerp(92f, 64f, k) * (1f + 0.03f * Mathf.Sin(t * 29f) * k);
                p1 = Mathf.Repeat(p1 + f0 / Rate, 1f);
                p2 = Mathf.Repeat(p2 + f0 * 1.012f / Rate, 1f);
                p3 = Mathf.Repeat(p3 + f0 * 0.5f / Rate, 1f);
                float saw = (p1 * 2f - 1f) + (p2 * 2f - 1f) + 0.8f * (p3 * 2f - 1f);
                float growl = f1.Band(saw, 420f, 2.5f) + 0.8f * f2.Band(saw, 780f, 3f) + 0.5f * f3.Band(saw, 160f, 1.5f);
                pc1 = Mathf.Repeat(pc1 + f0 * 4f / Rate, 1f);
                pc2 = Mathf.Repeat(pc2 + f0 * 6.02f / Rate, 1f);
                float choir = fc.Band((pc1 * 2f - 1f) + (pc2 * 2f - 1f), 1100f, 4f);
                brown = brown * 0.985f + N() * 0.15f;
                float env = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((len - t) / 1.2f);
                float choirEnv = Mathf.Clamp01((t - 0.2f) / 0.8f);
                float v = growl * 1.6f + choir * 0.6f * choirEnv + brown * 1.2f;
                d[i] = (float)System.Math.Tanh(v * 1.8f) * env;
            }
            return d;
        }

        /// <summary>Aviso do tremor: o corpo de pedra range (serra grave subindo de 38 a 55 Hz num passa-baixa) com estalos.</summary>
        static float[] Groan()
        {
            const float len = 1.5f;
            var d = Buf(len);
            float p = 0f, lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = t / len;
                float f0 = Mathf.Lerp(38f, 55f, k * k) * (1f + 0.04f * Mathf.Sin(t * 11f));
                p = Mathf.Repeat(p + f0 / Rate, 1f);
                float saw = p * 2f - 1f + N() * 0.3f;
                lp += Coef(Mathf.Lerp(220f, 520f, k)) * (saw - lp);
                float crack = rng.NextDouble() < 0.0025 ? N() * 3f : 0f;
                float env = Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((len - t) / 0.25f);
                d[i] = ((float)System.Math.Tanh(lp * 2.2f) + crack) * env;
            }
            return d;
        }

        /// <summary>Rajada da asa: ruído num passa-banda varrendo 150 → 1100 → 220 Hz, com corpo grave.</summary>
        static float[] Gust()
        {
            const float len = 1.4f;
            var d = Buf(len);
            var f = new Svf();
            float lp = 0f, a = Coef(160f);
            for (int i = 0; i < d.Length; i++)
            {
                float k = (float)i / d.Length;
                float hz = k < 0.4f ? Mathf.Lerp(150f, 1100f, k / 0.4f) : Mathf.Lerp(1100f, 220f, (k - 0.4f) / 0.6f);
                float x = N();
                lp += a * (x - lp);
                float env = Mathf.Sin(Mathf.PI * k);
                d[i] = (f.Band(x, hz, 1.8f) + lp * 1.8f) * env * env;
            }
            return d;
        }

        /// <summary>Bloco caindo em você: assobio descendo de 1,9 kHz a 500 Hz com sopro.</summary>
        static float[] Whistle()
        {
            const float len = 1.3f;
            var d = Buf(len);
            var f = new Svf();
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float k = (float)i / d.Length;
                float hz = Mathf.Lerp(1900f, 500f, k * k);
                ph += TwoPi * hz / Rate;
                float air = f.Band(N(), hz, 6f);
                float env = Mathf.Clamp01(k / 0.6f) * Mathf.Clamp01((1f - k) / 0.08f);
                d[i] = (Mathf.Sin(ph) * 0.35f + air * 1.2f) * env;
            }
            return d;
        }

        /// <summary>Bloco batendo na ilha / mão do Colosso pousando: baque grave + cascalho.</summary>
        static float[] Impact()
        {
            var d = Buf(0.9f);
            float ph = 0f, lp = 0f, a = Coef(900f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                ph += TwoPi * Mathf.Lerp(95f, 34f, Mathf.Clamp01(t / 0.35f)) / Rate;
                lp += a * (N() - lp);
                float grains = t < 0.5f && rng.NextDouble() < 0.006 ? N() * 1.4f * Mathf.Exp(-5f * t) : 0f;
                d[i] = Mathf.Sin(ph) * Mathf.Exp(-7f * t) * 1.2f + lp * Mathf.Exp(-22f * t) * 1.8f + grains;
            }
            FadeTail(d, 0.1f);
            return d;
        }

        // =====================================================================
        // Escalada e espada
        // =====================================================================

        /// <summary>Mão agarrando a runa: estalo curto de pedra + toque grave.</summary>
        static float[] Grab()
        {
            var d = Buf(0.16f);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = f.Band(N(), 1500f, 3f) * Mathf.Exp(-70f * t) * 1.5f + Mathf.Sin(TwoPi * 140f * t) * Mathf.Exp(-40f * t) * 0.7f;
            }
            FadeTail(d, 0.02f);
            return d;
        }

        /// <summary>Escalando: arrasto curto de pano e pedra.</summary>
        static float[] Scrape()
        {
            var d = Buf(0.28f);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float k = (float)i / d.Length;
                float env = Mathf.Sin(Mathf.PI * k);
                float grain = rng.NextDouble() < 0.03 ? 1.7f : 1f;
                d[i] = f.Band(N(), Mathf.Lerp(900f, 1500f, k), 1.5f) * env * env * grain;
            }
            return d;
        }

        /// <summary>Reflexo nos olhos: cintilar agudo (sinos curtos espalhados de 2 a 6 kHz).</summary>
        static float[] Glare()
        {
            var d = Buf(0.8f);
            for (int g = 0; g < 18; g++)
            {
                int start = (int)(R() * 0.45f * Rate);
                float hz = 2000f + R() * 4000f;
                float amp = 0.3f + R() * 0.5f;
                for (int i = start; i < d.Length; i++)
                {
                    float tt = (float)(i - start) / Rate;
                    d[i] += Mathf.Sin(TwoPi * hz * tt) * amp * Mathf.Exp(-16f * tt) * Mathf.Clamp01(tt / 0.002f);
                }
            }
            FadeTail(d, 0.1f);
            return d;
        }

        /// <summary>Estocada no Sigilo: baque grave + "tinido" de cristal (parciais inarmônicos) + crepitar.</summary>
        static float[] Stab()
        {
            var d = Buf(1f);
            float ph = 0f, lp = 0f, a = Coef(1800f);
            float[] hz = { 1870f, 2790f, 4130f, 5260f };
            float[] amp = { 0.5f, 0.35f, 0.25f, 0.15f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                ph += TwoPi * Mathf.Lerp(130f, 52f, Mathf.Clamp01(t / 0.18f)) / Rate;
                lp += a * (N() - lp);
                float v = Mathf.Sin(ph) * Mathf.Exp(-11f * t) * 1.2f + lp * Mathf.Exp(-30f * t) * 1.6f;
                for (int p = 0; p < hz.Length; p++) v += Mathf.Sin(TwoPi * hz[p] * t) * amp[p] * Mathf.Exp(-(5f + p * 3f) * t);
                if (t < 0.3f && rng.NextDouble() < 0.01) v += N() * Mathf.Exp(-8f * t) * 1.2f;
                d[i] = v;
            }
            FadeTail(d, 0.1f);
            return d;
        }

        /// <summary>Sigilo destruído: estrondo grave, chuva de cristal e um acorde de sino que se apaga.</summary>
        static float[] Shatter()
        {
            var d = Buf(2.4f);
            float ph = 0f, brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                ph += TwoPi * Mathf.Lerp(70f, 30f, Mathf.Clamp01(t / 0.6f)) / Rate;
                brown = brown * 0.99f + N() * 0.12f;
                d[i] = Mathf.Sin(ph) * Mathf.Exp(-3.5f * t) * 1.1f + brown * Mathf.Exp(-4f * t) * 1.4f;
            }
            float prev = 0f;
            for (int g = 0; g < 140; g++)
            {
                int start = (int)(Mathf.Pow(R(), 2f) * 1.4f * Rate);
                float hz = 2200f + R() * 6000f;
                int glen = (int)(Rate * (0.02f + R() * 0.12f));
                float amp = (0.15f + R() * 0.35f) * Mathf.Exp(-1.2f * start / Rate);
                for (int j = 0; j < glen && start + j < d.Length; j++)
                {
                    float tt = (float)j / Rate;
                    float x = N();
                    float hp = x - prev;
                    prev = x;
                    d[start + j] += (Mathf.Sin(TwoPi * hz * tt) * 0.7f + hp * 0.3f) * amp * Mathf.Exp(-40f * tt);
                }
            }
            float[] chord = { 440f, 523.25f, 659.25f, 987.77f };
            foreach (float c in chord)
            {
                double w = 2.0 * System.Math.PI * c / Rate;
                double w2 = w * 2.756;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-1.6f * t) * 0.18f;
                    d[i] += ((float)System.Math.Sin(w * i) + 0.4f * (float)System.Math.Sin(w2 * i) * Mathf.Exp(-3f * t)) * env;
                }
            }
            FadeTail(d, 0.3f);
            return d;
        }

        /// <summary>Gêiser de luz: ruído num passa-banda subindo de 250 Hz a 5 kHz e um acorde maior (lá) que abre.</summary>
        static float[] Geyser()
        {
            const float len = 3f;
            var d = Buf(len);
            var f = new Svf();
            float[] chord = { 220f, 277.18f, 329.63f, 440f, 554.37f, 659.25f, 880f };
            var ph = new float[chord.Length];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = t / len;
                float hz = 250f * Mathf.Pow(20f, Mathf.Clamp01(k * 1.6f));
                float rush = f.Band(N(), hz, 1.4f) * Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((len - t) / 1.6f);
                float pad = 0f;
                for (int n = 0; n < chord.Length; n++)
                {
                    ph[n] = Mathf.Repeat(ph[n] + TwoPi * chord[n] / Rate, TwoPi);
                    pad += Mathf.Sin(ph[n]) / (1f + n * 0.25f);
                }
                float padEnv = Mathf.Clamp01((t - 0.15f) / 0.9f) * Mathf.Clamp01((len - t) / 1.4f);
                d[i] = rush * 1.3f + pad * 0.16f * padEnv;
            }
            return d;
        }

        /// <summary>Um Sigilo desperta: acorde suave (lá com nona) que abre devagar, com um sino no topo.</summary>
        static float[] Reveal()
        {
            const float len = 2.6f;
            var d = Buf(len);
            float[] chord = { 220f, 329.63f, 440f, 493.88f, 659.25f };
            var ph = new float[chord.Length];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.9f) * Mathf.Clamp01((len - t) / 1.2f);
                float v = 0f;
                for (int n = 0; n < chord.Length; n++)
                {
                    float vib = 1f + 0.002f * Mathf.Sin(t * (4.1f + n));
                    ph[n] = Mathf.Repeat(ph[n] + TwoPi * chord[n] * vib / Rate, TwoPi);
                    v += Mathf.Sin(ph[n]) / (1f + n * 0.3f);
                }
                d[i] = v * env;
            }
            var bell = Bell(1318.51f, 1.4f);
            int off = (int)(0.6f * Rate);
            for (int i = 0; i < bell.Length && off + i < d.Length; i++) d[off + i] += bell[i] * 0.8f;
            return d;
        }

        /// <summary>
        /// Implosão do núcleo: ruído agudo crescendo ao contrário e cortando seco em 1,75 s,
        /// um grave que despenca de 180 a 22 Hz e o estrondo surdo do vácuo.
        /// </summary>
        static float[] Implode()
        {
            const float len = 3.5f;
            var d = Buf(len);
            float ph = 0f, prev = 0f, lp = 0f, a = Coef(4000f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = t / len;
                ph += TwoPi * Mathf.Lerp(180f, 22f, Mathf.Pow(k, 0.6f)) / Rate;
                float x = N();
                float hp = x - prev;
                prev = x;
                lp += a * (hp - lp);
                float suck = lp * Mathf.Pow(Mathf.Clamp01(t / 1.6f), 3f) * Mathf.Clamp01((1.75f - t) / 0.05f);
                float boom = Mathf.Sin(ph) * Mathf.Clamp01((t - 1.7f) / 0.05f) * Mathf.Exp(-1.1f * Mathf.Max(0f, t - 1.75f));
                float pre = Mathf.Sin(ph) * 0.35f * Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((1.7f - t) / 0.1f);
                d[i] = suck * 1.6f + boom * 1.4f + pre;
            }
            FadeTail(d, 0.4f);
            return d;
        }

        // =====================================================================
        // Loops do Ato 4
        // =====================================================================

        /// <summary>Vento do abismo: ruído num passa-banda oscilando devagar + um assobio fino e distante. 4 s.</summary>
        static float[] WindData()
        {
            int fade = Rate / 2;
            var d = new float[Rate * 4 + fade];
            var f = new Svf();
            var w = new Svf();
            float lp = 0f, a = Coef(240f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float hz = 480f + 260f * Mathf.Sin(t * 1.7f) + 110f * Mathf.Sin(t * 4.3f);
                float x = N();
                lp += a * (x - lp);
                float whistle = w.Band(x, 1650f + 180f * Mathf.Sin(t * 0.9f), 14f) * (0.5f + 0.5f * Mathf.Sin(t * 1.3f + 1f));
                d[i] = f.Band(x, hz, 1.5f) * 0.75f + lp * 0.9f + whistle * 0.35f;
            }
            return Loop(d, fade);
        }

        /// <summary>Tremor do Colosso: ruído marrom grave, 33 Hz trêmulo e estalos de pedra. 3 s.</summary>
        static float[] RumbleData()
        {
            int fade = Rate / 2;
            var d = new float[Rate * 3 + fade];
            float brown = 0f, lp = 0f, a = Coef(150f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                brown = brown * 0.985f + N() * 0.15f;
                lp += a * (brown - lp);
                float flutter = 0.6f + 0.4f * Mathf.Sin(t * 19f + Mathf.Sin(t * 5f) * 2f);
                float crack = rng.NextDouble() < 0.0012 ? N() * 2.2f : 0f;
                d[i] = lp * 2.4f + Mathf.Sin(TwoPi * 33f * t) * 0.5f * flutter + crack;
            }
            return Loop(d, fade);
        }

        /// <summary>
        /// Zumbido do núcleo (3D no peito do Colosso): 55/82,5/110 Hz com harmônicos de "oh" e um coro 440/660.
        /// Tudo múltiplo de 0,5 Hz: 2 s fecham o período exato, sem emenda.
        /// </summary>
        static float[] HumData()
        {
            var d = new float[Rate * 2];
            float[] fund = { 55f, 82.5f, 110f, 110.5f, 165f, 440f, 660f, 440.5f };
            float[] amp = { 1f, 0.6f, 0.7f, 0.4f, 0.35f, 0.18f, 0.12f, 0.1f };
            for (int n = 0; n < fund.Length; n++)
            {
                int harmonics = fund[n] < 200f ? 6 : 2;
                for (int h = 1; h <= harmonics; h++)
                {
                    float hz = fund[n] * h;
                    if (hz > Rate * 0.45f) break;
                    float formant = Mathf.Exp(-Mathf.Pow((hz - 450f) / 300f, 2f)) + 0.3f;
                    float a = amp[n] * formant / h;
                    double ph = rng.NextDouble() * System.Math.PI * 2.0;
                    double w = 2.0 * System.Math.PI * hz / Rate;
                    for (int i = 0; i < d.Length; i++) d[i] += (float)System.Math.Sin(w * i + ph) * a;
                }
            }
            return d;
        }

        /// <summary>Bússola de luz: brilho agudo e suave (mi/lá/si altos) com batimentos lentos. 2 s, período exato.</summary>
        static float[] BeamData()
        {
            var d = new float[Rate * 2];
            float[] hz = { 659.5f, 660f, 880f, 880.5f, 987.5f, 1320f, 1760f, 1760.5f };
            float[] amp = { 0.6f, 0.6f, 0.5f, 0.5f, 0.3f, 0.3f, 0.15f, 0.15f };
            for (int n = 0; n < hz.Length; n++)
            {
                double ph = rng.NextDouble() * System.Math.PI * 2.0;
                double w = 2.0 * System.Math.PI * hz[n] / Rate;
                for (int i = 0; i < d.Length; i++) d[i] += (float)System.Math.Sin(w * i + ph) * amp[n];
            }
            return d;
        }

        /// <summary>Fundo do abismo: acorde aberto de lá menor (com nona) que respira devagar. 8 s, período exato.</summary>
        static float[] DroneData()
        {
            const float len = 8f;
            var d = new float[(int)(Rate * len)];
            float[] hz = { 110f, 164.875f, 220f, 220.25f, 246.875f, 329.625f, 440f, 493.875f, 659.25f };
            float[] amp = { 0.9f, 0.6f, 0.6f, 0.4f, 0.35f, 0.4f, 0.25f, 0.2f, 0.15f };
            for (int n = 0; n < hz.Length; n++)
            {
                double ph = rng.NextDouble() * System.Math.PI * 2.0;
                double w = 2.0 * System.Math.PI * hz[n] / Rate;
                double am = 2.0 * System.Math.PI * (1 + n % 3) / (len * Rate);   // 1 a 3 respirações por volta
                double amPh = rng.NextDouble() * System.Math.PI * 2.0;
                for (int i = 0; i < d.Length; i++)
                {
                    float breathe = 0.55f + 0.45f * (float)System.Math.Sin(am * i + amPh);
                    d[i] += (float)System.Math.Sin(w * i + ph) * amp[n] * breathe;
                }
            }
            return d;
        }

        // =====================================================================
        // Epílogo
        // =====================================================================

        /// <summary>Riacho: leito de ruído (grave + chiado médio) e bolhas que sobem de tom (300 Hz a 1,4 kHz). 4 s.</summary>
        static float[] StreamData()
        {
            int fade = Rate / 2;
            var d = new float[Rate * 4 + fade];
            float lp = 0f, a = Coef(900f), lp2 = 0f, a2 = Coef(2500f);
            for (int i = 0; i < d.Length; i++)
            {
                float x = N();
                lp += a * (x - lp);
                lp2 += a2 * (x - lp2);
                d[i] = lp * 0.5f + (lp2 - lp) * 0.35f;
            }
            for (int b = 0; b < 220; b++)
            {
                int start = rng.Next(d.Length);
                float f0 = 300f + R() * 1100f;
                float blen = 0.015f + R() * 0.05f;
                int n = (int)(blen * Rate);
                float amp = 0.15f + R() * 0.35f;
                float ph = 0f;
                for (int j = 0; j < n && start + j < d.Length; j++)
                {
                    float tt = (float)j / Rate;
                    ph += TwoPi * f0 * (1f + 2.5f * tt / blen) / Rate;
                    d[start + j] += Mathf.Sin(ph) * amp * Mathf.Sin(Mathf.PI * j / n);
                }
            }
            return Loop(d, fade);
        }

        /// <summary>Brisa nas folhas: sopro grave que incha devagar + farfalhar agudo em rajadas. 6 s.</summary>
        static float[] BreezeData()
        {
            int fade = Rate;
            var d = new float[Rate * 6 + fade];
            float lp = 0f, a = Coef(350f), prev = 0f, hlp = 0f, ha = Coef(5000f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float x = N();
                lp += a * (x - lp);
                float hp = x - prev;
                prev = x;
                hlp += ha * (hp - hlp);
                float swell = 0.5f + 0.3f * Mathf.Sin(t * 0.7f) + 0.2f * Mathf.Sin(t * 1.9f + 1.3f);
                float rustle = Mathf.Max(0f, Mathf.Sin(t * 1.1f + Mathf.Sin(t * 0.37f) * 3f));
                float flutter = rng.NextDouble() < 0.08 ? 1.6f : 1f;
                d[i] = lp * 0.8f * swell + hlp * 0.4f * rustle * rustle * flutter;
            }
            return Loop(d, fade);
        }

        /// <summary>Pássaro distante: notas curtas de seno que sobem/descem rápido (2,6 a 5,5 kHz) com trinado.</summary>
        static float[] BirdData(int variant)
        {
            var d = Buf(1.2f);
            int notes = 2 + variant + rng.Next(3);
            float t0 = 0f;
            for (int n = 0; n < notes; n++)
            {
                float dur = variant == 1 ? 0.06f : 0.09f + R() * 0.06f;
                float fA = 2600f + R() * 1500f;
                float fB = fA * (variant == 2 ? 0.7f : 1.35f);
                int start = (int)(t0 * Rate);
                int len = (int)(dur * Rate);
                float ph = 0f;
                for (int j = 0; j < len && start + j < d.Length; j++)
                {
                    float k = (float)j / len;
                    float hz = Mathf.Lerp(fA, fB, variant == 0 ? k : Mathf.Sin(Mathf.PI * k));
                    hz *= 1f + 0.06f * Mathf.Sin(TwoPi * 38f * j / Rate);
                    ph += TwoPi * hz / Rate;
                    float env = Mathf.Sin(Mathf.PI * k);
                    d[start + j] += Mathf.Sin(ph) * env * env;
                }
                t0 += dur + 0.04f + R() * 0.08f;
            }
            FadeTail(d, 0.05f);
            return d;
        }
    }
}
