using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Epilogue
{
    /// <summary>
    /// Materiais e texturas do epílogo (referências 3-4: vale de fantasia do começo dos anos 2000 ao entardecer).
    /// Texturas pequenas geradas em código (64-128 px, filtro Point como o resto do jogo): grama, terra batida, cachos
    /// de folhas, samambaia, tufos de grama, flores, casca, madeira velha e pedra. As de recorte (folhas, samambaia,
    /// grama, flores) têm mipmaps que preservam a cobertura: a copa não "derrete" nem some de longe. O editor salva os materiais em
    /// Resources/Epilogue (WRATH > Utilitários > Gerar Materiais do Ato 4); sem eles, são criados na hora.
    /// </summary>
    public static class ValleyKit
    {
        public const string ResourcesFolder = "Epilogue";

        public const string Terrain = "Epilogue_Terrain";   // grama + trilha + margem úmida (cor de vértice)
        public const string Leaves = "Epilogue_Leaves";     // copas (cartões, normal esférica)
        public const string Fern = "Epilogue_Fern";         // samambaias
        public const string Grass = "Epilogue_Grass";       // tufos de grama (normal para cima)
        public const string Flowers = "Epilogue_Flowers";   // flores do campo
        public const string Water = "Epilogue_Water";       // riacho
        public const string Stone = "Epilogue_Stone";       // pedras com musgo
        public const string Bark = "Epilogue_Bark";         // troncos e galhos
        public const string Wood = "Epilogue_Wood";         // a cerca rústica
        public const string Sky = "Epilogue_Sky";           // céu dourado
        public const string Shafts = "Epilogue_Shafts";     // raios de sol entre as copas (aditivo)

        public static readonly string[] AllMaterials = { Terrain, Leaves, Fern, Grass, Flowers, Water, Stone, Bark, Wood, Sky, Shafts };

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        /// <summary>Esquece os materiais já carregados/criados (o editor chama depois de salvar os assets).</summary>
        public static void ClearCache() => Cache.Clear();

        public static Material Mat(string name)
        {
            if (Cache.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>(ResourcesFolder + "/" + name);
            if (m == null) m = CreateMaterial(name);
            Cache[name] = m;
            return m;
        }

        /// <summary>Define cada material. Usado em runtime e pelo editor para salvar os assets.</summary>
        public static Material CreateMaterial(string name)
        {
            Material m;
            switch (name)
            {
                case Terrain:
                    m = new Material(WrathMaterials.FindShader("WRATH/ValleyTerrain", "Universal Render Pipeline/Lit"));
                    m.SetTexture("_GrassTex", GroundTexture(7, false));
                    m.SetTexture("_DirtTex", GroundTexture(11, true));
                    m.SetFloat("_TexScale", 2.6f);
                    break;
                case Leaves: m = Foliage(PreserveCoverage(LeafTexture(3), 0.5f), 0.5f, 0.55f, 0.9f, true, new Color(0.92f, 1f, 0.86f)); break;
                case Fern: m = Foliage(PreserveCoverage(FernTexture(5), 0.45f), 0.45f, 0.9f, 0.7f, false, Color.white); break;
                case Grass: m = Foliage(PreserveCoverage(BladeTexture(9, false), 0.4f), 0.4f, 1.25f, 0.6f, true, Color.white); break;
                case Flowers: m = Foliage(PreserveCoverage(BladeTexture(13, true), 0.4f), 0.4f, 1.15f, 0.6f, true, Color.white); break;
                case Water:
                    m = new Material(WrathMaterials.FindShader("WRATH/StreamWater", "Universal Render Pipeline/Unlit"));
                    m.renderQueue = 3000;
                    break;
                case Stone: m = Prop(StoneTexture(17), new Color(0.98f, 0.96f, 0.92f), 1f, 1.1f); break;
                case Bark: m = Prop(BarkTexture(19), new Color(0.95f, 0.9f, 0.86f), 0.12f, 1.4f); break;
                case Wood: m = Prop(WoodTexture(23), new Color(1f, 0.95f, 0.88f), 0.08f, 0.9f); break;
                case Sky: m = new Material(WrathMaterials.FindShader("WRATH/ValleySky", "Skybox/Procedural")); break;
                case Shafts:
                {
                    // sem o shader, sem raios (um cartão opaco do shader reserva estragaria a imagem)
                    var shader = Shader.Find("WRATH/ValleyShaft");
                    if (shader == null) return null;
                    m = new Material(shader);
                    m.SetColor("_Color", new Color(1f, 0.8f, 0.55f));
                    m.SetFloat("_Intensity", 0.22f);
                    m.SetFloat("_NearFade", 6f);
                    break;
                }
                default: m = WrathMaterials.Lit(Color.magenta, 0.5f, Color.black); break;
            }
            m.name = name;
            return m;
        }

        static Material Foliage(Texture2D tex, float cutoff, float sway, float translucency, bool keepNormals, Color tint)
        {
            var m = new Material(WrathMaterials.FindShader("WRATH/ValleyFoliage", "Universal Render Pipeline/Unlit"));
            m.SetTexture("_LeafTex", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Cutoff", cutoff);
            m.SetFloat("_Sway", sway);
            m.SetFloat("_Translucency", translucency);
            m.SetFloat("_KeepNormals", keepNormals ? 1f : 0f);
            m.renderQueue = 2450;
            return m;
        }

        static Material Prop(Texture2D tex, Color tint, float moss, float scale)
        {
            var m = new Material(WrathMaterials.FindShader("WRATH/ValleyProp", "Universal Render Pipeline/Lit"));
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Moss", moss);
            m.SetFloat("_TexScale", scale);
            return m;
        }

        // =====================================================================
        // Ruído repetível (texturas sem emenda)
        // =====================================================================

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(seed * 1442695041) + 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float TileNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int v) => ((v % period) + period) % period;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>fBm repetível: 'cells' células na primeira oitava (dobra a cada oitava). 0..1.</summary>
        static float TileFbm(float u, float v, int cells, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = cells;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * TileNoise(u * p, v * p, p, seed + i * 31);
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        static Texture2D NewTex(int w, int h, string name, bool alpha)
        {
            return new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                anisoLevel = 0,
            };
        }

        static Texture2D Finish(Texture2D t, Color[] px)
        {
            if (t.format == TextureFormat.RGBA32)
            {
                // pixels vazios ganham a cor média das folhas: sem borda preta nos mips (a média puxaria para o preto)
                Color sum = Color.clear;
                int n = 0;
                foreach (var c in px) if (c.a > 0.5f) { sum += c; n++; }
                Color fill = n > 0 ? sum / n : Color.gray;
                for (int i = 0; i < px.Length; i++)
                    if (px[i].a <= 0f) px[i] = new Color(fill.r, fill.g, fill.b, 0f);
            }
            t.SetPixels(px);
            t.Apply(true, false);
            return t;
        }

        /// <summary>
        /// Mipmaps com a mesma cobertura do nível 0 (como o "Preserve Coverage" do importador): a média do alfa nos mips
        /// menores derruba as folhas finas abaixo do recorte. Para cada mip, acha a escala do alfa (busca binária) que
        /// deixa a mesma fração de pixels acima do recorte.
        /// </summary>
        static Texture2D PreserveCoverage(Texture2D t, float cutoff)
        {
            float target = Coverage(t.GetPixels(0), cutoff, 1f);
            if (target <= 0f) return t;
            for (int mip = 1; mip < t.mipmapCount; mip++)
            {
                var px = t.GetPixels(mip);
                float lo = 0f, hi = 4f, scale = 1f;
                for (int i = 0; i < 12; i++)
                {
                    scale = (lo + hi) * 0.5f;
                    if (Coverage(px, cutoff, scale) < target) lo = scale; else hi = scale;
                }
                for (int i = 0; i < px.Length; i++) px[i].a = Mathf.Clamp01(px[i].a * scale);
                t.SetPixels(px, mip);
            }
            t.Apply(false, false);
            return t;
        }

        static float Coverage(Color[] px, float cutoff, float scale)
        {
            int n = 0;
            for (int i = 0; i < px.Length; i++) if (px[i].a * scale > cutoff) n++;
            return (float)n / Mathf.Max(1, px.Length);
        }

        // =====================================================================
        // Texturas
        // =====================================================================

        /// <summary>Chão: grama (manchas e talos escuros) ou terra batida (pedrinhas claras e marcas).</summary>
        public static Texture2D GroundTexture(int seed, bool dirt)
        {
            const int S = 64;
            var t = NewTex(S, S, dirt ? "Epilogue_DirtTex" : "Epilogue_GrassTex", false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float n = TileFbm(u, v, 4, seed, 4);
                    float fine = Hash(x, y, seed + 5);
                    Color c;
                    if (!dirt)
                    {
                        c = Color.Lerp(new Color(0.34f, 0.5f, 0.17f), new Color(0.58f, 0.72f, 0.27f), n);
                        if (fine > 0.86f) c *= 0.72f;                       // talos na sombra
                        else if (fine < 0.08f) c = Color.Lerp(c, new Color(0.78f, 0.82f, 0.4f), 0.5f);   // pontas secas
                    }
                    else
                    {
                        c = Color.Lerp(new Color(0.46f, 0.35f, 0.23f), new Color(0.7f, 0.56f, 0.38f), n);
                        float pebble = TileNoise(u * 16f, v * 16f, 16, seed + 9);
                        if (pebble > 0.78f) c = Color.Lerp(c, new Color(0.8f, 0.74f, 0.64f), (pebble - 0.78f) * 3f);
                        if (fine > 0.9f) c *= 0.8f;
                    }
                    px[y * S + x] = c;
                }
            return Finish(t, px);
        }

        /// <summary>Cacho de folhas (RGBA, recorte): ~80 folhas ovais em vários verdes dentro de um contorno redondo.</summary>
        public static Texture2D LeafTexture(int seed)
        {
            const int S = 128;
            var t = NewTex(S, S, "Epilogue_LeafTex", true);
            var px = new Color[S * S];
            var r = new System.Random(seed);
            for (int i = 0; i < 90; i++)
            {
                // mais folhas perto do centro, mas cobrindo até a borda do cacho
                float ang = (float)r.NextDouble() * Mathf.PI * 2f;
                float rad = Mathf.Sqrt((float)r.NextDouble()) * 50f;
                float cx = 64f + Mathf.Cos(ang) * rad, cy = 64f + Mathf.Sin(ang) * rad;
                float len = 9f + (float)r.NextDouble() * 7f, wid = len * (0.42f + (float)r.NextDouble() * 0.15f);
                float rot = (float)r.NextDouble() * Mathf.PI;
                float shade = (float)r.NextDouble();
                Color baseC = Color.Lerp(new Color(0.2f, 0.4f, 0.12f), new Color(0.46f, 0.66f, 0.2f), shade);
                float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
                int x0 = Mathf.Max(0, (int)(cx - len - 1)), x1 = Mathf.Min(S - 1, (int)(cx + len + 1));
                int y0 = Mathf.Max(0, (int)(cy - len - 1)), y1 = Mathf.Min(S - 1, (int)(cy + len + 1));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        float lx = dx * cs + dy * sn, ly = -dx * sn + dy * cs;
                        float e = (lx * lx) / (len * len) + (ly * ly) / (wid * wid);
                        if (e > 1f) continue;
                        // nervura central mais clara, borda mais escura, um lado mais claro (luz de cima)
                        float vein = Mathf.Abs(ly) < 0.8f ? 0.12f : 0f;
                        float light = 0.85f + 0.3f * (ly / wid) + vein;
                        Color c = baseC * light;
                        if (e > 0.78f) c *= 0.7f;
                        c.a = 1f;
                        px[y * S + x] = c;
                    }
            }
            return Finish(t, px);
        }

        /// <summary>Folha de samambaia (RGBA): haste curva da base (v = 0) à ponta, folíolos que encurtam até a ponta.</summary>
        public static Texture2D FernTexture(int seed)
        {
            const int W = 64, H = 128;
            var t = NewTex(W, H, "Epilogue_FernTex", true);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[W * H];
            var r = new System.Random(seed);
            Vector2 Stem(float k) => new Vector2(32f + Mathf.Sin(k * 2.2f) * 4f * k, 2f + k * (H - 6f));
            // folíolos
            for (int i = 0; i < 26; i++)
            {
                float k = 0.06f + i / 26f * 0.9f;
                Vector2 s = Stem(k);
                float len = Mathf.Lerp(24f, 4f, Mathf.Pow(k, 1.3f)) * (0.9f + 0.2f * (float)r.NextDouble());
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 dir = new Vector2(side * 0.86f, 0.5f).normalized;
                    Color c = Color.Lerp(new Color(0.18f, 0.42f, 0.12f), new Color(0.42f, 0.66f, 0.2f), k * 0.7f + 0.3f * (float)r.NextDouble());
                    Segment(px, W, H, s, s + dir * len, Mathf.Lerp(3.2f, 1.4f, k), 0.6f, c);
                }
            }
            for (int i = 0; i < 60; i++)
            {
                float k0 = i / 60f, k1 = (i + 1) / 60f;
                Segment(px, W, H, Stem(k0), Stem(k1), Mathf.Lerp(1.8f, 0.6f, k0), 0.6f, new Color(0.3f, 0.45f, 0.16f));
            }
            return Finish(t, px);
        }

        /// <summary>Tufo de grama (RGBA): lâminas finas da base (v = 0) para cima; com flores, cabeças de 5 pétalas.</summary>
        public static Texture2D BladeTexture(int seed, bool flowers)
        {
            const int S = 64;
            var t = NewTex(S, S, flowers ? "Epilogue_FlowerTex" : "Epilogue_BladeTex", true);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[S * S];
            var r = new System.Random(seed);
            int blades = flowers ? 9 : 16;
            for (int i = 0; i < blades; i++)
            {
                float x0 = 6f + (float)r.NextDouble() * 52f;
                float h = 30f + (float)r.NextDouble() * 32f;
                float lean = ((float)r.NextDouble() - 0.5f) * 22f;
                var c0 = new Color(0.22f, 0.4f, 0.12f);
                var c1 = Color.Lerp(new Color(0.5f, 0.7f, 0.24f), new Color(0.74f, 0.78f, 0.36f), (float)r.NextDouble() * 0.6f);
                const int Steps = 12;
                for (int s = 0; s < Steps; s++)
                {
                    float k0 = (float)s / Steps, k1 = (float)(s + 1) / Steps;
                    var a = new Vector2(x0 + lean * k0 * k0, k0 * h);
                    var b = new Vector2(x0 + lean * k1 * k1, k1 * h);
                    Segment(px, S, S, a, b, Mathf.Lerp(2.2f, 0.4f, k0), 0.5f, Color.Lerp(c0, c1, k0));
                }
            }
            if (flowers)
            {
                Color[] petals = { new Color(1f, 0.86f, 0.3f), new Color(0.96f, 0.95f, 0.9f), new Color(0.78f, 0.62f, 0.95f), new Color(1f, 0.6f, 0.45f) };
                for (int i = 0; i < 5; i++)
                {
                    float x = 10f + (float)r.NextDouble() * 44f, y = 34f + (float)r.NextDouble() * 24f;
                    Segment(px, S, S, new Vector2(x, 0f), new Vector2(x, y), 1f, 0.5f, new Color(0.28f, 0.46f, 0.15f));
                    Color pc = petals[r.Next(petals.Length)];
                    for (int p = 0; p < 5; p++)
                    {
                        float a = p / 5f * Mathf.PI * 2f + (float)r.NextDouble();
                        Disc(px, S, S, new Vector2(x + Mathf.Cos(a) * 2.6f, y + Mathf.Sin(a) * 2.6f), 2.2f, pc);
                    }
                    Disc(px, S, S, new Vector2(x, y), 1.4f, new Color(0.95f, 0.7f, 0.2f));
                }
            }
            return Finish(t, px);
        }

        public static Texture2D BarkTexture(int seed)
        {
            const int S = 64;
            var t = NewTex(S, S, "Epilogue_BarkTex", false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    // sulcos verticais: ruído esticado em v
                    float ridges = TileNoise(u * 16f, v * 3f, 16, seed);
                    float n = TileFbm(u, v, 4, seed + 3, 3);
                    float k = Mathf.Clamp01(ridges * 0.7f + n * 0.5f);
                    Color c = Color.Lerp(new Color(0.22f, 0.17f, 0.13f), new Color(0.52f, 0.44f, 0.36f), k);
                    if (ridges < 0.25f) c *= 0.7f;
                    px[y * S + x] = c;
                }
            return Finish(t, px);
        }

        public static Texture2D WoodTexture(int seed)
        {
            const int S = 64;
            var t = NewTex(S, S, "Epilogue_WoodTex", false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float grain = TileNoise(u * 2f, v * 24f, 2, seed) * 0.6f + TileNoise(u * 4f, v * 48f, 4, seed + 1) * 0.4f;
                    float n = TileFbm(u, v, 4, seed + 7, 3);
                    Color c = Color.Lerp(new Color(0.34f, 0.27f, 0.2f), new Color(0.62f, 0.54f, 0.44f), grain * 0.7f + n * 0.3f);
                    if (Hash(x, y, seed) > 0.96f) c *= 0.75f;
                    px[y * S + x] = c;
                }
            return Finish(t, px);
        }

        public static Texture2D StoneTexture(int seed)
        {
            const int S = 64;
            var t = NewTex(S, S, "Epilogue_StoneTex", false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float n = TileFbm(u, v, 4, seed, 4);
                    float crack = Mathf.Abs(TileNoise(u * 8f, v * 8f, 8, seed + 2) - 0.5f);
                    Color c = Color.Lerp(new Color(0.42f, 0.42f, 0.4f), new Color(0.72f, 0.7f, 0.66f), n);
                    if (crack < 0.03f) c *= 0.65f;
                    float speck = Hash(x, y, seed + 4);
                    if (speck > 0.93f) c *= 1.15f;
                    else if (speck < 0.05f) c *= 0.8f;
                    px[y * S + x] = c;
                }
            return Finish(t, px);
        }

        // =====================================================================
        // Desenho nos pixels
        // =====================================================================

        static void Segment(Color[] px, int w, int h, Vector2 a, Vector2 b, float radius, float soft, Color c)
        {
            int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - radius - 2)), x1 = Mathf.Min(w - 1, (int)(Mathf.Max(a.x, b.x) + radius + 2));
            int y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - radius - 2)), y1 = Mathf.Min(h - 1, (int)(Mathf.Max(a.y, b.y) + radius + 2));
            Vector2 ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float d = Vector2.Distance(p, a + ab * k);
                    float cover = Mathf.Clamp01((radius - d) / Mathf.Max(soft, 0.01f) + 0.5f);
                    if (cover <= 0f) continue;
                    int i = y * w + x;
                    Color old = px[i];
                    Color nc = new Color(c.r, c.g, c.b, 1f);
                    px[i] = old.a > 0f ? Color.Lerp(old, nc, cover) : new Color(c.r, c.g, c.b, cover > 0.5f ? 1f : cover);
                }
        }

        static void Disc(Color[] px, int w, int h, Vector2 center, float radius, Color c) =>
            Segment(px, w, h, center, center, radius, 0.6f, c);
    }
}
