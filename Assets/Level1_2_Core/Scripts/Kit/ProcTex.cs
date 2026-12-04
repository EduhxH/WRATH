using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Levels
{
    /// <summary>
    /// Texturas procedurais dos Atos 1-2, pequenas e com pixels nítidos (estilo PS1). Todas repetem sem emenda.
    /// Geradas uma vez (em paralelo) e guardadas em cache: ao reiniciar a cena não são geradas de novo.
    /// As funções de pixel precisam ser puras (sem estado compartilhado), porque rodam em várias threads.
    /// Para trocar por arte feita à mão, substitua o material no LevelKit.
    /// </summary>
    public static class ProcTex
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        // =====================================================================
        // Ruído
        // =====================================================================

        static float H(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        /// <summary>Ruído de valor que repete a cada "period" células.</summary>
        static float VN(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = H(Mod(x0, period), Mod(y0, period), seed), b = H(Mod(x0 + 1, period), Mod(y0, period), seed);
            float c = H(Mod(x0, period), Mod(y0 + 1, period), seed), d = H(Mod(x0 + 1, period), Mod(y0 + 1, period), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        /// <summary>Ruído fractal (0..1) em coordenadas de textura 0..1, repetindo nas bordas.</summary>
        static float Fbm(float u, float v, int baseCells, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int cells = baseCells;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * VN(u * cells, v * cells, cells, seed + o * 31);
                norm += amp;
                amp *= 0.5f;
                cells *= 2;
            }
            return sum / norm;
        }

        /// <summary>Voronoi que repete: f1/f2 = distâncias ao ponto mais próximo e ao segundo; id = célula.</summary>
        static void Voronoi(float u, float v, int cells, int seed, out float f1, out float f2, out int id)
        {
            float x = u * cells, y = v * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            f1 = f2 = 9f;
            id = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cx + dx, gy = cy + dy;
                    int wx = Mod(gx, cells), wy = Mod(gy, cells);
                    float px = gx + 0.12f + 0.76f * H(wx, wy, seed), py = gy + 0.12f + 0.76f * H(wx, wy, seed + 7);
                    float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    if (d < f1) { f2 = f1; f1 = d; id = wx + wy * cells; }
                    else if (d < f2) f2 = d;
                }
        }

        static Texture2D Make(string name, int w, int h, Func<int, int, Color> px, FilterMode filter = FilterMode.Point)
        {
            if (Cache.TryGetValue(name, out var cached) && cached != null) return cached;
            // os pixels são calculados em paralelo (funções puras de ruído): ~8x mais rápido que uma linha de cada vez
            var pixels = new Color[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                int row = y * w;
                for (int x = 0; x < w; x++) pixels[row + x] = px(x, y);
            });
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, filterMode = filter, wrapMode = TextureWrapMode.Repeat, anisoLevel = 0 };
            t.SetPixels(pixels);
            t.Apply(true, false);
            Cache[name] = t;
            return t;
        }

        static Color Grain(Color c, float amount, int x, int y, int seed)
        {
            float g = 1f + (H(x, y, seed) - 0.5f) * amount;
            return new Color(c.r * g, c.g * g, c.b * g, c.a);
        }

        // =====================================================================
        // Ato 1 — pedra, musgo, madeira morta
        // =====================================================================

        /// <summary>Paredes: blocos de pedra aparelhada com argamassa, bisel, manchas de água e musgo.</summary>
        public static Texture2D Ashlar() => Make("Ashlar", 128, 128, (x, y) =>
        {
            const int S = 128, rowH = 32;
            int row = y / rowH;
            int shift = (int)(H(row, 0, 3) * S);
            int sx = Mod(x + shift, S);
            // 2 ou 3 blocos por linha, com cortes que repetem a cada 128 px
            int cut1 = 40 + (int)(H(row, 1, 3) * 30), cut2 = H(row, 2, 3) > 0.45f ? 84 + (int)(H(row, 4, 3) * 26) : S;
            int bx0 = sx < cut1 ? 0 : sx < cut2 ? cut1 : cut2;
            int bx1 = sx < cut1 ? cut1 : sx < cut2 ? cut2 : S;
            int lx = sx - bx0, ly = y - row * rowH, bw = bx1 - bx0;
            int blockId = row * 7 + bx0;
            float u = x / (float)S, v = y / (float)S;

            if (lx < 2 || ly < 2) return Grain(new Color(0.09f, 0.09f, 0.08f), 0.4f, x, y, 5);   // argamassa
            float tone = 0.82f + 0.3f * H(blockId, 9, 3);
            var c = new Color(0.36f, 0.37f, 0.32f) * tone;
            c = Color.Lerp(c, new Color(0.3f, 0.29f, 0.25f), Fbm(u, v, 4, 3, 11) * 0.6f);
            // bisel: luz em cima/esquerda, sombra embaixo/direita
            if (ly < 4 || lx < 4) c *= 1.18f;
            if (ly > rowH - 4 || lx > bw - 4) c *= 0.72f;
            // escorridos de água (verticais) e lascas
            float streak = VN(u * 32f, v * 4f, 32, 21);
            if (streak > 0.72f) c *= 0.78f;
            float pit = Fbm(u, v, 16, 2, 31);
            if (pit > 0.7f) c *= 0.7f;
            // rachas finas em alguns blocos
            Voronoi(u, v, 6, 41, out float f1, out float f2, out _);
            if (H(blockId, 5, 3) > 0.6f && f2 - f1 < 0.035f) c *= 0.55f;
            // musgo
            float moss = Fbm(u, v, 8, 3, 51);
            if (moss > 0.64f) c = Color.Lerp(c, new Color(0.2f, 0.3f, 0.11f), Mathf.Clamp01((moss - 0.64f) * 6f));
            c.a = 1f;
            return Grain(c, 0.22f, x, y, 7);
        });

        /// <summary>Chão: lajes irregulares com terra e musgo nas frestas.</summary>
        public static Texture2D Flagstones() => Make("Flagstones", 128, 128, (x, y) =>
        {
            float u = x / 128f, v = y / 128f;
            Voronoi(u, v, 5, 61, out float f1, out float f2, out int id);
            float edge = f2 - f1;
            if (edge < 0.06f)
            {
                var gap = Color.Lerp(new Color(0.08f, 0.07f, 0.05f), new Color(0.13f, 0.2f, 0.07f), Fbm(u, v, 8, 2, 63));
                return Grain(gap, 0.4f, x, y, 9);
            }
            float tone = 0.78f + 0.35f * H(id, 3, 61);
            var c = Color.Lerp(new Color(0.3f, 0.29f, 0.25f), new Color(0.27f, 0.3f, 0.24f), H(id, 4, 61)) * tone;
            c *= 0.85f + 0.3f * Fbm(u, v, 8, 3, 65);
            if (edge < 0.12f) c *= 0.82f;                       // borda gasta
            if (edge > 0.25f && Fbm(u, v, 16, 2, 67) > 0.7f) c *= 0.75f;
            float moss = Fbm(u, v, 4, 4, 69);
            if (moss > 0.6f && edge < 0.2f) c = Color.Lerp(c, new Color(0.18f, 0.27f, 0.09f), Mathf.Clamp01((moss - 0.6f) * 5f));
            c.a = 1f;
            return Grain(c, 0.25f, x, y, 11);
        });

        /// <summary>Pedra de pilar: grão, escorridos e manchas de musgo (sem juntas).</summary>
        public static Texture2D MossyStone() => Make("MossyStone", 64, 64, (x, y) =>
        {
            float u = x / 64f, v = y / 64f;
            var c = Color.Lerp(new Color(0.42f, 0.42f, 0.37f), new Color(0.32f, 0.32f, 0.28f), Fbm(u, v, 4, 3, 71));
            float streak = VN(u * 16f, v * 2f, 16, 73);
            if (streak > 0.68f) c *= 0.8f;
            if (Fbm(u, v, 16, 2, 75) > 0.72f) c *= 0.72f;
            float moss = Fbm(u, v, 4, 3, 77);
            if (moss > 0.62f) c = Color.Lerp(c, new Color(0.2f, 0.29f, 0.11f), Mathf.Clamp01((moss - 0.62f) * 5f));
            c.a = 1f;
            return Grain(c, 0.25f, x, y, 13);
        });

        /// <summary>Casca de árvore morta: fibras verticais, sulcos escuros e nós.</summary>
        public static Texture2D Bark() => Make("Bark", 64, 64, (x, y) =>
        {
            float u = x / 64f, v = y / 64f;
            float fiber = VN(u * 16f, v * 2f, 16, 81) * 0.7f + VN(u * 32f, v * 4f, 32, 83) * 0.3f;
            var c = Color.Lerp(new Color(0.12f, 0.1f, 0.09f), new Color(0.34f, 0.3f, 0.26f), Mathf.SmoothStep(0.25f, 0.75f, fiber));
            Voronoi(u, v, 3, 85, out float f1, out _, out int id);
            if (H(id, 1, 85) > 0.6f && f1 < 0.12f) c = Color.Lerp(c, new Color(0.08f, 0.07f, 0.06f), 1f - f1 / 0.12f);   // nó
            c.a = 1f;
            return Grain(c, 0.2f, x, y, 15);
        });

        /// <summary>Faixa entalhada (capitéis, altar, friso): rosetas em quadros, em relevo.</summary>
        public static Texture2D Carving(bool marble) => Make(marble ? "CarvingMarble" : "CarvingStone", 64, 64, (x, y) =>
        {
            float Height(int px, int py)
            {
                px = Mod(px, 64); py = Mod(py, 64);
                float cu = (px % 32) / 32f - 0.5f, cv = (py % 32) / 32f - 0.5f;
                float frame = (Mathf.Abs(cu) > 0.43f || Mathf.Abs(cv) > 0.43f) ? 1f : 0f;
                float r = Mathf.Sqrt(cu * cu + cv * cv), a = Mathf.Atan2(cv, cu);
                float petal = r < 0.18f + 0.12f * Mathf.Abs(Mathf.Cos(2f * a)) ? 0.8f : 0f;
                float core = r < 0.07f ? 1f : 0f;
                return Mathf.Max(frame, Mathf.Max(petal, core));
            }
            float h = Height(x, y);
            float shade = 1f + 0.35f * (Height(x - 1, y + 1) - Height(x + 1, y - 1));
            var baseC = marble ? new Color(0.72f, 0.82f, 0.82f) : new Color(0.4f, 0.4f, 0.35f);
            var c = baseC * (0.62f + 0.38f * h) * shade;
            c *= 0.9f + 0.2f * Fbm(x / 64f, y / 64f, 4, 2, marble ? 91 : 93);
            c.a = 1f;
            return Grain(c, 0.15f, x, y, 17);
        });

        // =====================================================================
        // Ato 2 — mármore, azulejos, água
        // =====================================================================

        /// <summary>Mármore claro esverdeado com veios.</summary>
        public static Texture2D Marble(bool dark) => Make(dark ? "MarbleDark" : "Marble", 128, 128, (x, y) =>
        {
            float u = x / 128f, v = y / 128f;
            float n = Fbm(u, v, 4, 4, dark ? 101 : 103);
            float vein = Mathf.Abs(Mathf.Sin((u * 2f + v * 1f + n * 2.2f) * Mathf.PI * 2f));
            float vein2 = Mathf.Abs(Mathf.Sin((u * 1f - v * 3f + n * 3f) * Mathf.PI * 2f));
            Color baseC = dark ? new Color(0.16f, 0.3f, 0.32f) : new Color(0.76f, 0.85f, 0.85f);
            Color veinC = dark ? new Color(0.62f, 0.78f, 0.78f) : new Color(0.42f, 0.54f, 0.56f);
            var c = baseC * (0.9f + 0.18f * Fbm(u, v, 8, 3, 105));
            c = Color.Lerp(c, veinC, Mathf.Clamp01(1f - vein / 0.07f) * 0.8f);
            c = Color.Lerp(c, veinC, Mathf.Clamp01(1f - vein2 / 0.04f) * 0.45f);
            c.a = 1f;
            return Grain(c, 0.08f, x, y, 19);
        });

        /// <summary>
        /// Azulejos vidrados (2x2 por textura) com rejunte, brilho do esmalte e craquelê.
        /// cracked = versão rachada (para o chão começando a quebrar); a emissão vermelha vem de CracksGlow().
        /// </summary>
        public static Texture2D GlazedTiles(bool cracked) => Make(cracked ? "GlazedTilesCracked" : "GlazedTiles", 128, 128, (x, y) =>
        {
            int tx = x / 64, ty = y / 64, lx = x % 64, ly = y % 64;
            float u = x / 128f, v = y / 128f;
            if (lx < 2 || ly < 2) return Grain(new Color(0.55f, 0.6f, 0.57f), 0.2f, x, y, 21);   // rejunte
            float pick = H(tx, ty, 111);
            var c = pick > 0.85f ? new Color(0.78f, 0.86f, 0.84f) : Color.Lerp(new Color(0.15f, 0.38f, 0.39f), new Color(0.24f, 0.53f, 0.52f), H(tx, ty, 113));
            // esmalte: mais claro no meio, borda escura, brilho no canto
            float dx = (lx - 33f) / 31f, dy = (ly - 33f) / 31f;
            c *= 1.08f - 0.22f * Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
            if (ly > 58 || lx > 58) c *= 0.75f;
            if (ly < 6 || lx < 6) c *= 1.15f;
            c *= 0.93f + 0.12f * Fbm(u, v, 8, 2, 115);
            Voronoi(u, v, 10, 117, out float f1, out float f2, out _);
            if (f2 - f1 < 0.02f) c *= 0.88f;   // craquelê fino
            if (cracked && CrackAt(x, y) > 0f) c = new Color(0.05f, 0.03f, 0.03f);
            c.a = 1f;
            return Grain(c, 0.08f, x, y, 23);
        });

        /// <summary>Rachas irregulares (Voronoi entortado por ruído): 0 = inteiro, até 1 no meio da racha.</summary>
        static float CrackAt(int x, int y)
        {
            float u = x / 128f, v = y / 128f;
            float wu = u + (Fbm(u, v, 4, 3, 125) - 0.5f) * 0.22f, wv = v + (Fbm(u, v, 4, 3, 127) - 0.5f) * 0.22f;
            Voronoi(wu, wv, 4, 119, out float g1, out float g2, out int id);
            float e = g2 - g1, width = 0.025f + 0.02f * H(id, 3, 119);
            // algumas células não racham: as rachas ficam ramificadas, não uma colmeia
            if (H(id, 1, 119) > 0.72f && e > width * 0.5f) return 0f;
            return e < width ? 1f - e / width : 0f;
        }

        /// <summary>Emissão das rachas: vermelho onde GlazedTiles(true) está rachado, preto no resto.</summary>
        public static Texture2D CracksGlow() => Make("CracksGlow", 128, 128, (x, y) =>
        {
            float k = CrackAt(x, y);
            return k > 0f ? new Color(1f, 0.25f, 0.12f, 1f) * (0.5f + 0.5f * k) : Color.black;
        });

        /// <summary>Água: teia de cáusticas (rola com UVScroll).</summary>
        public static Texture2D Water() => Make("Water", 64, 64, (x, y) =>
        {
            float u = x / 64f, v = y / 64f;
            Voronoi(u, v, 4, 121, out float f1, out float f2, out _);
            float web = Mathf.Clamp01(1f - (f2 - f1) / 0.12f);
            float n = Fbm(u, v, 4, 2, 123);
            float a = 0.45f + 0.4f * web + 0.1f * n;
            var c = Color.Lerp(new Color(0.2f, 0.55f, 0.6f), new Color(0.75f, 1f, 1f), web * 0.8f);
            c.a = a;
            return c;
        });

        /// <summary>Cascata: fios de água verticais com transparência (rola para baixo).</summary>
        public static Texture2D Waterfall() => Make("Waterfall", 64, 64, (x, y) =>
        {
            float u = x / 64f, v = y / 64f;
            float s = VN(u * 32f, v * 2f, 32, 131) * 0.6f + VN(u * 16f, v * 4f, 16, 133) * 0.4f;
            float foam = Fbm(u, v, 4, 3, 135);
            float a = Mathf.Clamp01(Mathf.SmoothStep(0.35f, 0.85f, s) * 0.85f + foam * 0.15f);
            return new Color(0.7f + 0.3f * s, 0.95f, 1f, a);
        });

        // =====================================================================
        // Efeitos e vegetação
        // =====================================================================

        /// <summary>Feixe de luz: forte no meio e em cima, some nas bordas e embaixo (alfa).</summary>
        public static Texture2D Shaft() => Make("Shaft", 32, 64, (x, y) =>
        {
            float u = (x + 0.5f) / 32f, v = (y + 0.5f) / 64f;
            float across = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u * 2f - 1f)), 1.6f);
            float along = Mathf.Clamp01(v * 1.4f - 0.15f) * Mathf.Clamp01((1f - v) * 8f);   // v = 1 em cima
            float streak = 0.75f + 0.25f * VN(u * 8f, v * 1f, 8, 141);
            return new Color(1f, 1f, 1f, across * along * streak);
        }, FilterMode.Bilinear);

        /// <summary>Folhagem (recorte): punhado de folhas para heras e trepadeiras.</summary>
        public static Texture2D Leaves() => Make("Leaves", 64, 64, (x, y) =>
        {
            for (int i = 0; i < 46; i++)
            {
                float cx = H(i, 1, 151) * 64f, cy = H(i, 2, 151) * 64f, ang = H(i, 3, 151) * Mathf.PI;
                float ddx = x - cx, ddy = y - cy;
                ddx = ddx > 32f ? ddx - 64f : ddx < -32f ? ddx + 64f : ddx;
                ddy = ddy > 32f ? ddy - 64f : ddy < -32f ? ddy + 64f : ddy;
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                float lu = ddx * ca + ddy * sa, lv = -ddx * sa + ddy * ca;
                float len = 5f + 3f * H(i, 4, 151), wid = 2.2f + 1.3f * H(i, 5, 151);
                if ((lu * lu) / (len * len) + (lv * lv) / (wid * wid) < 1f)
                {
                    var c = Color.Lerp(new Color(0.1f, 0.18f, 0.06f), new Color(0.24f, 0.34f, 0.1f), H(i, 6, 151));
                    if (Mathf.Abs(lv) < 0.5f) c *= 0.7f;   // nervura
                    c.a = 1f;
                    return c;
                }
            }
            return new Color(0f, 0f, 0f, 0f);
        });

        /// <summary>Tufos de capim seco (recorte).</summary>
        public static Texture2D Grass() => Make("Grass", 64, 64, (x, y) =>
        {
            for (int i = 0; i < 26; i++)
            {
                float bx = 4f + H(i, 1, 161) * 56f, hgt = 22f + H(i, 2, 161) * 40f, bend = (H(i, 3, 161) - 0.5f) * 14f;
                if (y > hgt) continue;
                float t = y / hgt;
                float cx = bx + bend * t * t;
                float w = Mathf.Lerp(1.6f, 0.4f, t);
                if (Mathf.Abs(x - cx) <= w)
                {
                    var c = Color.Lerp(new Color(0.16f, 0.2f, 0.07f), new Color(0.44f, 0.42f, 0.2f), t * 0.7f + H(i, 4, 161) * 0.3f);
                    c.a = 1f;
                    return c;
                }
            }
            return new Color(0f, 0f, 0f, 0f);
        });

        /// <summary>Trepadeira pendurada: caule com folhas alternadas (recorte), repete na vertical.</summary>
        public static Texture2D Vine() => Make("Vine", 32, 128, (x, y) =>
        {
            float stem = 16f + Mathf.Sin(y / 128f * Mathf.PI * 4f) * 3f;
            if (Mathf.Abs(x - stem) < 1.1f) return new Color(0.15f, 0.17f, 0.08f, 1f);
            for (int i = 0; i < 12; i++)
            {
                float ly = i * (128f / 12f) + 4f;
                float side = (i % 2 == 0) ? 1f : -1f;
                float lx = stem + side * 5f;
                float ddx = (x - lx) / 5f, ddy = (y - ly) / 3f;
                if (ddx * ddx + ddy * ddy < 1f)
                {
                    var c = Color.Lerp(new Color(0.11f, 0.19f, 0.06f), new Color(0.25f, 0.33f, 0.11f), H(i, 1, 171));
                    c.a = 1f;
                    return c;
                }
            }
            return new Color(0f, 0f, 0f, 0f);
        });

        /// <summary>Folhas secas espalhadas no chão (recorte).</summary>
        public static Texture2D DeadLeaves() => Make("DeadLeaves", 64, 64, (x, y) =>
        {
            for (int i = 0; i < 18; i++)
            {
                float cx = H(i, 1, 181) * 64f, cy = H(i, 2, 181) * 64f, ang = H(i, 3, 181) * Mathf.PI;
                float ddx = x - cx, ddy = y - cy;
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                float lu = ddx * ca + ddy * sa, lv = -ddx * sa + ddy * ca;
                if ((lu * lu) / 25f + (lv * lv) / 7f < 1f)
                {
                    var c = Color.Lerp(new Color(0.25f, 0.15f, 0.07f), new Color(0.45f, 0.3f, 0.12f), H(i, 4, 181));
                    c.a = 1f;
                    return c;
                }
            }
            return new Color(0f, 0f, 0f, 0f);
        });

        /// <summary>Mancha de musgo para decalques (recorte com borda irregular).</summary>
        public static Texture2D MossPatch() => Make("MossPatch", 64, 64, (x, y) =>
        {
            float u = (x + 0.5f) / 64f - 0.5f, v = (y + 0.5f) / 64f - 0.5f;
            float r = Mathf.Sqrt(u * u + v * v) * 2f;
            float n = Fbm(x / 64f, y / 64f, 4, 3, 191);
            if (r + (n - 0.5f) * 0.7f > 0.85f) return new Color(0f, 0f, 0f, 0f);
            var c = Color.Lerp(new Color(0.12f, 0.2f, 0.06f), new Color(0.26f, 0.36f, 0.12f), Fbm(x / 64f, y / 64f, 8, 2, 193));
            c.a = 1f;
            return Grain(c, 0.3f, x, y, 25);
        });

        /// <summary>Nuvem/névoa: manchas suaves de ruído (alfa), para camadas de névoa e bruma.</summary>
        public static Texture2D Cloud() => Make("Cloud", 64, 64, (x, y) =>
        {
            float n = Fbm(x / 64f, y / 64f, 3, 4, 201);
            return new Color(1f, 1f, 1f, Mathf.SmoothStep(0.35f, 0.8f, n));
        }, FilterMode.Bilinear);

        /// <summary>Fiapo de névoa para partículas: mancha redonda e macia com ruído (sem bordas quadradas).</summary>
        public static Texture2D Puff() => Make("Puff", 32, 32, (x, y) =>
        {
            float u = (x + 0.5f) / 32f - 0.5f, v = (y + 0.5f) / 32f - 0.5f;
            float r = Mathf.Sqrt(u * u + v * v) * 2f;
            float n = Fbm(x / 32f, y / 32f, 2, 3, 203);
            float a = Mathf.Clamp01(1f - r) * (0.6f + 0.4f * n);
            return new Color(1f, 1f, 1f, a * a);
        }, FilterMode.Bilinear);

        /// <summary>Estandarte rasgado: tecido carmesim gasto, símbolo apagado e barra esfiapada.</summary>
        public static Texture2D Banner() => Make("Banner", 32, 64, (x, y) =>
        {
            float u = (x + 0.5f) / 32f, v = (y + 0.5f) / 64f;   // v = 0 embaixo
            float rag = 0.12f + 0.2f * VN(u * 8f, 0f, 8, 211);
            if (v < rag) return new Color(0f, 0f, 0f, 0f);
            if (Fbm(u, v, 4, 3, 213) > 0.74f && v < 0.7f) return new Color(0f, 0f, 0f, 0f);   // furos
            var c = new Color(0.34f, 0.05f, 0.05f) * (0.8f + 0.3f * Fbm(u, v, 8, 2, 215));
            float cu = u - 0.5f, cv = v - 0.62f;
            float r = Mathf.Sqrt(cu * cu * 1.6f + cv * cv * 4f);
            if (Mathf.Abs(r - 0.18f) < 0.025f || (Mathf.Abs(cu) < 0.02f && Mathf.Abs(cv) < 0.16f)) c = new Color(0.55f, 0.42f, 0.2f) * 0.8f;
            if (u < 0.06f || u > 0.94f) c *= 0.7f;
            c.a = 1f;
            return c;
        });

        /// <summary>Pena para asas de estátuas (recorte).</summary>
        public static Texture2D Feathers() => Make("Feathers", 64, 32, (x, y) =>
        {
            float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 32f;
            float rows = v * 4f;
            int row = Mathf.FloorToInt(rows);
            float fv = rows - row;
            float edge = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin((u * (6 + row * 2)) * Mathf.PI));
            float span = Mathf.Lerp(1f, 0.55f, v);   // a asa afina para cima
            if (u > span || fv > edge) return new Color(0f, 0f, 0f, 0f);
            var c = new Color(0.86f, 0.9f, 0.88f) * (0.8f + 0.2f * fv);
            c.a = 1f;
            return c;
        });
    }
}
