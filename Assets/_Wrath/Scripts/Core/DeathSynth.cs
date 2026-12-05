using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Wrath.Core
{
    /// <summary>Efeitos curtos da tela de morte (DeathSynth.Get).</summary>
    public enum DeathSfx
    {
        Cut,        // a tela corta para o preto
        Beat,       // a alma de brasa pulsando
        Crack,      // a alma racha
        Shatter,    // a alma estilhaça
        Reform,     // RISE AGAIN: as lascas voltam e a brasa reacende
        Tick,       // trocar de opção
        Confirm,    // escolher a opção
    }

    /// <summary>
    /// Som da tela de morte gerado em código (22 kHz mono, lo-fi como o resto do jogo), sem arquivos:
    /// - música "Embers": ré menor, 72 BPM, 8 compassos (~27 s) em loop sem emenda: órgão/coro em acordes
    ///   (i - VI - III - V - i - iv - VI - V), baixo, melodia de sino de caixinha com eco, sino grave a cada
    ///   2 compassos, vento baixinho e reverb. As caudas das notas dão a volta no começo do loop.
    /// - voz: 4 "blips" curtos e soprados (onda triangular esmagada em poucos bits + sopro), um por letra.
    /// - efeitos: corte, batida, rachadura, estilhaço, reacender, tique e confirmação.
    /// Tudo é calculado numa thread (Prewarm, chamado quando a cena abre); os AudioClips são criados na thread
    /// principal na primeira vez que alguém pede. Para trocar por sons da equipe: devolva o AudioClip em Get /
    /// Voice / Music.
    /// </summary>
    public static class DeathSynth
    {
        public const int Rate = 22050;
        public const int VoiceCount = 4;
        static readonly int SfxCount = Enum.GetValues(typeof(DeathSfx)).Length;

        const float Bpm = 72f;
        const int Bars = 8;
        static float Beat => 60f / Bpm;

        static volatile float[][] sfxData;      // DeathSfx em ordem, depois as vozes
        static volatile float[] musicData;
        static Task job;
        static AudioClip[] sfxClips;
        static AudioClip musicClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // os dados (só números) ficam em cache entre as sessões de Play; os clipes são recriados
            sfxClips = null;
            musicClip = null;
        }

        /// <summary>Começa a calcular tudo numa thread (barato de chamar várias vezes).</summary>
        public static void Prewarm()
        {
            if (musicData != null && sfxData != null) return;
            if (job != null && !job.IsCompleted) return;
            job = Task.Run(() =>
            {
                try
                {
                    if (sfxData == null) sfxData = RenderSfx();
                    if (musicData == null) musicData = RenderMusic();
                }
                catch (Exception e) { Debug.LogException(e); }
            });
        }

        /// <summary>A música já está pronta (senão MusicClip devolve null: tente de novo no próximo frame).</summary>
        public static bool MusicReady => musicData != null;

        public static AudioClip Get(DeathSfx s) => Clip((int)s);

        /// <summary>Blip de voz 0..VoiceCount-1.</summary>
        public static AudioClip Voice(int i) => Clip(SfxCount + Mathf.Clamp(i, 0, VoiceCount - 1));

        public static AudioClip MusicClip
        {
            get
            {
                if (musicClip != null) return musicClip;
                var d = musicData;
                if (d == null) { Prewarm(); return null; }
                musicClip = Make("Death_Embers", d);
                return musicClip;
            }
        }

        static AudioClip Clip(int index)
        {
            if (sfxClips != null && index < sfxClips.Length && sfxClips[index] != null) return sfxClips[index];
            var data = sfxData;
            if (data == null)
            {
                data = RenderSfx();   // a thread ainda não terminou: os efeitos são curtos, calcula aqui mesmo
                sfxData = data;
            }
            if (sfxClips == null || sfxClips.Length != data.Length) sfxClips = new AudioClip[data.Length];
            if (index < 0 || index >= data.Length) return null;
            sfxClips[index] = Make("Death_" + index, data[index]);
            return sfxClips[index];
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // =====================================================================
        // Ferramentas (sem API da Unity: rodam fora da thread principal)
        // =====================================================================

        const float TwoPi = (float)(Math.PI * 2.0);

        static float Sin(float x) => (float)Math.Sin(x);
        static float Exp(float x) => (float)Math.Exp(x);
        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        static float Midi(float n) => 440f * (float)Math.Pow(2.0, (n - 69.0) / 12.0);
        static float Coef(float hz) => 1f - Exp(-TwoPi * hz / Rate);
        static float[] Buf(float seconds) => new float[Math.Max(1, (int)(seconds * Rate))];

        static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            foreach (float v in d) m = Math.Max(m, Math.Abs(v));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        /// <summary>Tabela de um período com estes harmônicos (amplitudes), normalizada.</summary>
        static float[] Table(params float[] harmonics)
        {
            const int N = 2048;
            var t = new float[N];
            for (int h = 0; h < harmonics.Length; h++)
            {
                if (harmonics[h] == 0f) continue;
                for (int i = 0; i < N; i++) t[i] += harmonics[h] * Sin(TwoPi * (h + 1) * i / N);
            }
            Normalize(t, 1f);
            return t;
        }

        static float Read(float[] table, float phase)
        {
            float p = phase * table.Length;
            int i = (int)p;
            float f = p - i;
            i %= table.Length;
            int j = (i + 1) % table.Length;
            return table[i] + (table[j] - table[i]) * f;
        }

        /// <summary>Passa-baixa de um polo "circular": roda o loop duas vezes, sem degrau na emenda.</summary>
        static void CircularLowpass(float[] d, float hz)
        {
            float a = Coef(hz), y = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < d.Length; i++)
                {
                    y += a * (d[i] - y);
                    if (pass == 1) d[i] = y;
                }
        }

        /// <summary>Eco com realimentação, circular (as repetições do fim caem no começo do loop).</summary>
        static void CircularEcho(float[] d, float seconds, float feedback, float wet)
        {
            int n = d.Length, delay = Math.Max(1, (int)(seconds * Rate));
            var line = new float[delay];
            var dry = (float[])d.Clone();
            int w = 0;
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < n; i++)
                {
                    float echo = line[w];
                    line[w] = dry[i] + echo * feedback;
                    w = (w + 1) % delay;
                    if (pass == 2) d[i] = dry[i] + echo * wet;
                }
        }

        /// <summary>Reverb de Schroeder (4 pentes + 2 passa-tudo), circular.</summary>
        static float[] CircularReverb(float[] src)
        {
            int n = src.Length;
            int[] combLen = { 558, 594, 638, 678 };
            int[] apLen = { 113, 278 };
            var combs = new float[4][];
            var combPos = new int[4];
            var combLp = new float[4];
            for (int c = 0; c < 4; c++) combs[c] = new float[combLen[c]];
            var aps = new float[2][];
            var apPos = new int[2];
            for (int a = 0; a < 2; a++) aps[a] = new float[apLen[a]];
            var o = new float[n];
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float x = src[i] * 0.25f, sum = 0f;
                    for (int c = 0; c < 4; c++)
                    {
                        float y = combs[c][combPos[c]];
                        combLp[c] = y * 0.75f + combLp[c] * 0.25f;   // amortece os agudos
                        combs[c][combPos[c]] = x + combLp[c] * 0.82f;
                        combPos[c] = (combPos[c] + 1) % combLen[c];
                        sum += y;
                    }
                    for (int a = 0; a < 2; a++)
                    {
                        float b = aps[a][apPos[a]];
                        float y = -sum + b;
                        aps[a][apPos[a]] = sum + b * 0.5f;
                        apPos[a] = (apPos[a] + 1) % apLen[a];
                        sum = y;
                    }
                    if (pass == 1) o[i] = sum;
                }
            return o;
        }

        // =====================================================================
        // Música: "Embers"
        // =====================================================================

        /// <summary>Baixo de cada compasso (MIDI): ré, si bemol, fá, lá, ré, sol, si bemol, lá.</summary>
        static readonly int[] BassNotes = { 38, 34, 41, 33, 38, 43, 34, 33 };

        /// <summary>Acordes (MIDI) de cada compasso: Rm, Sib, Fá, Lá, Rm, Solm, Sib, Lá.</summary>
        static readonly int[][] Chords =
        {
            new[] { 50, 53, 57, 62 }, new[] { 50, 53, 58, 62 }, new[] { 48, 53, 57, 60 }, new[] { 49, 52, 57, 61 },
            new[] { 50, 53, 57, 62 }, new[] { 50, 55, 58, 62 }, new[] { 50, 53, 58, 62 }, new[] { 49, 52, 57, 64 },
        };

        /// <summary>Melodia: (tempo em batidas, duração, nota MIDI). Tocada uma oitava acima no sino.</summary>
        static readonly float[,] Melody =
        {
            { 0f, 1.5f, 69 }, { 1.5f, 0.5f, 65 }, { 2f, 1f, 64 }, { 3f, 1f, 62 },
            { 4f, 1f, 65 }, { 5f, 2f, 74 }, { 7f, 1f, 72 },
            { 8f, 1.5f, 69 }, { 9.5f, 0.5f, 72 }, { 10f, 1f, 70 }, { 11f, 1f, 69 },
            { 12f, 1f, 67 }, { 13f, 1f, 64 }, { 14f, 2f, 73 },
            { 16f, 1.5f, 74 }, { 17.5f, 0.5f, 72 }, { 18f, 2f, 69 },
            { 20f, 1f, 70 }, { 21f, 1f, 67 }, { 22f, 1f, 74 }, { 23f, 1f, 70 },
            { 24f, 1.5f, 69 }, { 25.5f, 0.5f, 67 }, { 26f, 1f, 65 }, { 27f, 1f, 64 },
            { 28f, 1f, 64 }, { 29f, 1f, 61 }, { 30f, 2f, 69 },
        };

        static float[] RenderMusic()
        {
            var rng = new System.Random(9);
            float bar = Beat * 4f;
            int n = (int)(bar * Bars * Rate);
            var pad = new float[n];
            var bass = new float[n];
            var bell = new float[n];
            var toll = new float[n];

            // órgão/coro: fundamental forte, harmônicos caindo, um "ah" leve em volta de 700 Hz
            var organ = Table(1f, 0.55f, 0.38f, 0.22f, 0.16f, 0.1f, 0.07f, 0.05f);
            var sub = Table(1f, 0.3f, 0.08f);

            for (int b = 0; b < Bars; b++)
            {
                int start = (int)(b * bar * Rate);
                // acorde: ataque lento, segura o compasso, solta devagar (a cauda entra no compasso seguinte)
                float len = bar + 1.6f;
                foreach (int note in Chords[b])
                {
                    float f = Midi(note);
                    float vowel = Exp(-Math.Abs(f - 300f) / 400f) * 0.4f + 0.6f;
                    for (int v = 0; v < 2; v++)
                    {
                        float det = v == 0 ? 0.9982f : 1.0018f;
                        float ph = (float)rng.NextDouble();
                        int count = (int)(len * Rate);
                        for (int i = 0; i < count; i++)
                        {
                            float t = (float)i / Rate;
                            float env = t < 0.8f ? t / 0.8f : 1f;
                            env *= env * (3f - 2f * env);
                            if (t > bar) env *= Exp(-(t - bar) * 2.6f);
                            float vib = 1f + 0.0018f * Sin(TwoPi * 4.7f * t + v);
                            ph += f * det * vib / Rate;
                            if (ph >= 1f) ph -= 1f;
                            pad[(start + i) % n] += Read(organ, ph) * env * 0.06f * vowel;
                        }
                    }
                }

                // baixo: nota longa com ataque curto e uma oitava abaixo bem baixinha
                {
                    float f = Midi(BassNotes[b]);
                    float ph = 0f, ph2 = 0f;
                    int count = (int)((bar + 1f) * Rate);
                    for (int i = 0; i < count; i++)
                    {
                        float t = (float)i / Rate;
                        float env = Clamp01(t / 0.04f) * (0.55f + 0.45f * Exp(-t * 1.8f));
                        if (t > bar) env *= Exp(-(t - bar) * 4f);
                        ph += f / Rate; if (ph >= 1f) ph -= 1f;
                        ph2 += f * 0.5f / Rate; if (ph2 >= 1f) ph2 -= 1f;
                        bass[(start + i) % n] += (Read(sub, ph) * 0.16f + Sin(TwoPi * ph2) * 0.07f) * env;
                    }
                }

                // sino grave a cada 2 compassos (parciais de sino: zumbido, primária, terça menor, quinta, nominal)
                if (b % 2 == 0)
                {
                    float f = Midi(50);
                    float[] ratios = { 0.5f, 1f, 1.2f, 1.5f, 2f, 2.51f, 3.01f };
                    float[] amps = { 0.5f, 1f, 0.6f, 0.35f, 0.5f, 0.2f, 0.12f };
                    float[] decay = { 0.5f, 0.9f, 1.2f, 1.5f, 1.6f, 2.4f, 3f };
                    int count = (int)(6f * Rate);
                    for (int i = 0; i < count; i++)
                    {
                        float t = (float)i / Rate;
                        float s = 0f;
                        for (int k = 0; k < ratios.Length; k++) s += Sin(TwoPi * f * ratios[k] * t) * amps[k] * Exp(-t * decay[k]);
                        toll[(start + i) % n] += s * Clamp01(t / 0.004f) * 0.05f;
                    }
                }
            }

            // melodia: sino de caixinha (FM) uma oitava acima, com eco de 3/8 de batida
            for (int m = 0; m < Melody.GetLength(0); m++)
            {
                int start = (int)(Melody[m, 0] * Beat * Rate);
                float f = Midi(Melody[m, 2] + 12f);
                float vel = 0.85f + 0.15f * (float)rng.NextDouble();
                int count = (int)(2.6f * Rate);
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / Rate;
                    float index = 1.6f * Exp(-t * 7f);
                    float s = Sin(TwoPi * f * t + index * Sin(TwoPi * f * 4f * t)) * Exp(-t * 2.4f);
                    s += 0.22f * Sin(TwoPi * f * 2.76f * t) * Exp(-t * 6f);
                    bell[(start + i) % n] += s * Clamp01(t / 0.002f) * 0.11f * vel;
                }
            }
            CircularEcho(bell, Beat * 0.375f, 0.38f, 0.32f);
            CircularLowpass(pad, 1900f);

            // vento: ruído grave que respira devagar (fecha o loop com crossfade)
            int fade = Rate / 2;
            var wind = new float[n + fade];
            float lp = 0f, lp2 = 0f, a1 = Coef(420f), a2 = Coef(90f);
            for (int i = 0; i < wind.Length; i++)
            {
                float t = (float)i / Rate;
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += a1 * (x - lp);
                lp2 += a2 * (lp - lp2);
                wind[i] = (lp - lp2) * (0.6f + 0.4f * Sin(TwoPi * t / (bar * 2f))) * 0.16f;
            }
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                wind[i] = wind[i] * k + wind[n + i] * (1f - k);
            }

            var wetIn = new float[n];
            for (int i = 0; i < n; i++) wetIn[i] = pad[i] + bell[i] * 1.2f + toll[i];
            var wet = CircularReverb(wetIn);

            var o = new float[n];
            for (int i = 0; i < n; i++)
            {
                float s = pad[i] + bass[i] + bell[i] + toll[i] + wind[i] + wet[i] * 0.55f;
                o[i] = (float)Math.Tanh(s * 1.4f);
            }
            Normalize(o, 0.8f);
            return o;
        }

        // =====================================================================
        // Efeitos
        // =====================================================================

        static float[][] RenderSfx()
        {
            var rng = new System.Random(77);
            int count = SfxCount;
            var d = new float[count + VoiceCount][];
            d[(int)DeathSfx.Cut] = Cut(rng);
            d[(int)DeathSfx.Beat] = HeartBeat();
            d[(int)DeathSfx.Crack] = Crack(rng);
            d[(int)DeathSfx.Shatter] = Shatter(rng);
            d[(int)DeathSfx.Reform] = Reform(rng);
            d[(int)DeathSfx.Tick] = Blip(1250f, 0.035f, 0f, rng, 0f);
            d[(int)DeathSfx.Confirm] = Confirm();
            float[] voice = { 262f, 247f, 277f, 233f };
            for (int i = 0; i < VoiceCount; i++) d[count + i] = Blip(voice[i], 0.055f, 0.06f, rng, 0.22f);
            foreach (var a in d) Normalize(a, 0.85f);
            return d;
        }

        /// <summary>Corte para o preto: pancada grave que cai de tom + estalo de ruído abafado.</summary>
        static float[] Cut(System.Random rng)
        {
            var d = Buf(1.4f);
            float ph = 0f, lp = 0f, a = Coef(700f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float f = 62f - 26f * Clamp01(t / 0.6f);
                ph += f / Rate;
                lp += a * ((float)(rng.NextDouble() * 2.0 - 1.0) - lp);
                d[i] = Sin(TwoPi * ph) * Exp(-t * 2.6f) + lp * Exp(-t * 18f) * 1.6f;
            }
            return d;
        }

        /// <summary>Tum-tum grave e abafado (a alma pulsando).</summary>
        static float[] HeartBeat()
        {
            var d = Buf(0.55f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float lub = Sin(TwoPi * 52f * t) * Exp(-t * 16f) * Clamp01(t / 0.006f);
                float t2 = t - 0.19f;
                float dub = t2 > 0f ? Sin(TwoPi * 46f * t2) * Exp(-t2 * 19f) * Clamp01(t2 / 0.006f) * 0.65f : 0f;
                d[i] = lub + dub;
            }
            return d;
        }

        /// <summary>Rachadura: estalo agudo, "pings" de vidro e um rangido curto.</summary>
        static float[] Crack(System.Random rng)
        {
            var d = Buf(0.8f);
            float prev = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                float snap = (x - prev) * Exp(-t * 60f) * 1.4f;
                prev = x;
                float creak = t < 0.12f ? Sin(TwoPi * (180f + 900f * t) * t) * 0.25f * Exp(-t * 20f) : 0f;
                d[i] = snap + creak;
            }
            float[] pings = { 2150f, 3420f, 5180f };
            for (int p = 0; p < pings.Length; p++)
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    d[i] += Sin(TwoPi * pings[p] * t) * Exp(-t * (9f + p * 4f)) * 0.22f;
                }
            return d;
        }

        /// <summary>Estilhaço: grãos de vidro espalhados, pings e uma pancada grave por baixo.</summary>
        static float[] Shatter(System.Random rng)
        {
            var d = Buf(1.6f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = Sin(TwoPi * (90f - 40f * Clamp01(t / 0.25f)) * t) * Exp(-t * 9f) * 0.8f;
            }
            float prev = 0f;
            for (int g = 0; g < 90; g++)
            {
                int start = (int)(Math.Pow(rng.NextDouble(), 1.7) * 0.9 * Rate);
                int len = (int)(Rate * (0.008f + rng.NextDouble() * 0.03f));
                float amp = 0.25f + (float)rng.NextDouble() * 0.75f;
                for (int j = 0; j < len && start + j < d.Length; j++)
                {
                    float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                    d[start + j] += (x - prev) * amp * Exp(-6f * j / len) * 0.5f;
                    prev = x;
                }
            }
            for (int p = 0; p < 7; p++)
            {
                float hz = 2400f + (float)rng.NextDouble() * 4200f;
                int start = (int)(rng.NextDouble() * 0.35 * Rate);
                for (int i = start; i < d.Length; i++)
                {
                    float t = (float)(i - start) / Rate;
                    d[i] += Sin(TwoPi * hz * t) * Exp(-t * 7f) * 0.16f;
                }
            }
            return d;
        }

        /// <summary>Reacender: ruído subindo + acorde de ré maior brilhando, terminando num golpe claro.</summary>
        static float[] Reform(System.Random rng)
        {
            var d = Buf(1.7f);
            float prev = 0f, lp = 0f, a = Coef(4000f);
            float[] notes = { 74f, 78f, 81f, 86f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = Clamp01(t / 1.15f);
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = x - prev;
                prev = x;
                lp += a * (hp - lp);
                float swell = lp * k * k * k * 0.9f;
                float chord = 0f;
                foreach (float nt in notes) chord += Sin(TwoPi * Midi(nt) * t * (0.985f + 0.015f * k));
                chord *= 0.12f * k * k;
                float hitT = t - 1.15f;
                float hit = hitT > 0f ? (Sin(TwoPi * 110f * hitT) * 0.9f + Sin(TwoPi * Midi(86f) * hitT) * 0.4f) * Exp(-hitT * 7f) : 0f;
                float cut = t > 1.15f ? Exp(-(t - 1.15f) * 30f) : 1f;
                d[i] = (swell + chord) * cut + hit;
            }
            return d;
        }

        /// <summary>Confirmação: duas notas curtas (ré → lá).</summary>
        static float[] Confirm()
        {
            var d = Buf(0.22f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float f = t < 0.07f ? Midi(74f) : Midi(81f);
                float tt = t < 0.07f ? t : t - 0.07f;
                float sq = Sin(TwoPi * f * t) > 0f ? 1f : -1f;
                d[i] = (sq * 0.35f + Sin(TwoPi * f * t) * 0.65f) * Exp(-tt * 22f) * Clamp01(tt / 0.003f);
            }
            return d;
        }

        /// <summary>
        /// Blip curto: triângulo com o tom caindo um pouco, sopro de ruído e poucos bits (som de jogo antigo).
        /// drop = quanto o tom cai (fração); breath = quanto de sopro.
        /// </summary>
        static float[] Blip(float hz, float seconds, float drop, System.Random rng, float breath)
        {
            var d = Buf(seconds);
            float ph = 0f, lp = 0f, a = Coef(2200f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = t / seconds;
                ph += hz * (1f - drop * k) / Rate;
                if (ph >= 1f) ph -= 1f;
                float tri = 1f - 4f * Math.Abs(ph - 0.5f);
                lp += a * ((float)(rng.NextDouble() * 2.0 - 1.0) - lp);
                float env = Clamp01(t / 0.003f) * (1f - k) * (1f - k);
                float s = (tri * (1f - breath) + lp * breath * 2f) * env;
                d[i] = (float)Math.Round(s * 12f) / 12f;   // poucos níveis: lo-fi
            }
            return d;
        }
    }
}
