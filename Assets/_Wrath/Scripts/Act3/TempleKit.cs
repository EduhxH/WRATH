using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Act3
{
    public enum ChunkStyle { Entry, Path, Seal, Approach, Temple }

    /// <summary>
    /// Arte procedural do Ato 3 no visual PS1 do jogo (texturas de pixel com filtro "nearest", low-poly facetado):
    /// um caminho de lajes de mármore que se monta enquanto o jogador corre, no fundo de um vale de ruínas gigantes
    /// (colunas coríntias tortas, esferas de mármore, dunas e grama clara), à noite, sob névoa prateada.
    /// Cada módulo tem 24 m: 6 segmentos de 4 m × 3 faixas de laje (as que viram buraco), bordas com degraus,
    /// colunata, areia, a fenda escura embaixo do caminho (aparece nos buracos e no desmoronamento) e as ruínas.
    /// Os materiais podem ser salvos em Resources/Act3 pelo editor (WRATH > Criar Ato 3): a build não perde variantes.
    /// Para trocar por arte da equipe: substitua as malhas mantendo PathChunk, PathTile e os tamanhos das lajes.
    /// </summary>
    public static class TempleKit
    {
        public const string ResourcesFolder = "Act3";

        public const string Slab = "Act3_Slab";               // lajes do caminho (juntas emissivas)
        public const string Stone = "Act3_Stone";             // degraus e laterais das lajes
        public const string Marble = "Act3_Marble";           // capitéis, esferas, ruínas, obstáculos
        public const string Column = "Act3_Column";           // fuste com caneluras
        public const string Sand = "Act3_Sand";
        public const string Grass = "Act3_Grass";             // tufos (recorte, dupla face)
        public const string Trench = "Act3_Trench";           // a fenda escura sob o caminho
        public const string Crack = "Act3_Crack";             // rachadura do aviso (corte alfa animado por renderer)
        public const string CrackStatic = "Act3_CrackStatic"; // rachaduras fixas (aproximação do templo)
        public const string Line = "Act3_FallLine";           // faixa no chão: onde a coluna vai cair
        public const string HolyLight = "Act3_HolyLight";     // porta do templo
        public const string LightCard = "Act3_LightCard";     // raios de luz e o feixe
        public const string Cloud = "Act3_Cloud";             // nuvens da queda de entrada
        public const string Rune = "Act3_Rune";               // selo no chão
        public const string Dust = "Act3_Dust";               // partículas de poeira (alpha blend, cor da partícula)
        public const string Shard = "Act3_Shard";             // estilhaços de mármore (partícula de malha)
        public const string CorruptColumn = "Act3_CorruptColumn"; // obstáculo: fuste com veios que acendem na cor do anjo
        public const string CorruptMarble = "Act3_CorruptMarble"; // obstáculo: plinto e capitel com veios
        public const string Haze = "Act3_Haze";               // névoa de brasa subindo da fenda (aviso, buraco aberto)
        public const string Sky = "Act3_NightSky";            // skybox (shader WRATH/TempleNight)

        public static readonly string[] AllMaterials =
        {
            Slab, Stone, Marble, Column, Sand, Grass, Trench, Crack, CrackStatic, Line, HolyLight, LightCard, Cloud, Rune,
            Dust, Shard, Sky, CorruptColumn, CorruptMarble, Haze,
        };

        // ---- medidas (m) ----
        public const float SegmentLength = 4f;
        /// <summary>Borda das lajes (as faixas vão até 3,6; o resto é a borda onde ficam as colunas).</summary>
        public const float PathHalf = 4.8f;
        public const float ColumnX = 4.2f;
        public const float SandY = -1.05f;
        public const float TrenchHalf = 6.3f;
        public const float TrenchDepth = 40f;
        public const float ColumnRadius = 0.5f;
        /// <summary>Coluna inteira: deitada cobre 2 faixas. Quebrada: 1 faixa.</summary>
        public const float ColumnHeight = 5.4f;
        public const float BrokenHeight = 3.0f;
        /// <summary>Plano da porta do templo (z local no último módulo).</summary>
        public const float TempleDoorLocalZ = 15.5f;
        /// <summary>Caminho (a partir do módulo do templo) da sala de luz atrás da porta.</summary>
        public const string LightRoomName = "LightRoom";
        public const string LightRoomPath = "DivineLight/" + LightRoomName;
        public const float TempleFloorY = 0.9f;
        /// <summary>Queda de entrada: começa nesta altura, em cima do ponto de pouso.</summary>
        public const float SpawnHeight = 118f;
        public const float LandingZ = 7f;
        const float SlabWorld = 6f;     // a textura das lajes repete a cada 6 m (contínua entre peças e módulos)

        public static readonly Color SeamGlow = new Color(2.6f, 2.1f, 1.4f);
        public static readonly Color SeamIdle = new Color(0.07f, 0.055f, 0.035f);
        public static readonly Color GoldGlow = new Color(3f, 2.35f, 1.35f);
        public static readonly Color DivineLight = new Color(3.4f, 3.05f, 2.35f);
        public static readonly Color DustColor = new Color(0.72f, 0.72f, 0.74f, 0.5f);
        public static readonly Color ShardColor = new Color(0.86f, 0.85f, 0.83f);
        /// <summary>A cor do anjo: tudo que ele invoca (aviso, veios, névoa do buraco). O dourado fica para o sagrado.</summary>
        public static readonly Color CorruptGlow = new Color(2.6f, 0.5f, 0.2f);
        /// <summary>Juntas do caminho pulsando no aviso de obstáculo.</summary>
        public static readonly Color CorruptSeam = new Color(2.3f, 0.55f, 0.25f);

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            MeshCache.Clear();
        }

        // =====================================================================
        // Materiais
        // =====================================================================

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
                case Slab:
                    // a emissão usa só as juntas (mapa): o caminho brilha nas emendas quando se monta e fica com um resto de luz
                    m = WrathMaterials.Lit(Color.white, 0.3f, SeamIdle, SlabTexture());
                    m.SetTexture("_EmissionMap", SlabSeamTexture());
                    break;
                case Stone: m = WrathMaterials.Lit(new Color(0.8f, 0.79f, 0.78f), 0.08f, Color.black, StoneTexture()); break;
                // emissão quase zero só para ligar a keyword: o brilho (montagem, aviso) vem por MaterialPropertyBlock
                case Marble: m = WrathMaterials.Lit(Color.white, 0.36f, new Color(0.002f, 0.002f, 0.002f), MarbleTexture()); break;
                case Column: m = WrathMaterials.Lit(Color.white, 0.3f, new Color(0.002f, 0.002f, 0.002f), ColumnTexture()); break;
                case Sand: m = WrathMaterials.Lit(new Color(0.86f, 0.85f, 0.83f), 0.02f, Color.black, SandTexture()); break;
                case Grass: m = LitCutout(new Color(0.88f, 0.87f, 0.8f), GrassTexture()); break;
                case Trench: m = WrathMaterials.Unlit(Color.white, TrenchTexture()); break;
                case Crack: m = WrathMaterials.UnlitCutout(CorruptGlow, CrackTexture()); break;
                case CrackStatic: m = WrathMaterials.UnlitCutout(GoldGlow * 0.55f, CrackTexture()); m.SetFloat("_Cutoff", 0.02f); break;
                case Line:
                    m = WrathMaterials.UnlitTransparent(new Color(2.2f, 0.45f, 0.2f, 0.75f), true);
                    m.SetTexture("_BaseMap", LineTexture());
                    m.SetFloat("_Cull", 0f);
                    break;
                case HolyLight: m = WrathMaterials.Unlit(DivineLight); m.SetFloat("_Cull", 0f); break;
                case LightCard:
                    m = WrathMaterials.UnlitTransparent(new Color(1.5f, 1.38f, 1.08f, 0.2f), true);
                    m.SetTexture("_BaseMap", RayTexture());
                    m.SetFloat("_Cull", 0f);
                    break;
                case Cloud:
                    m = WrathMaterials.UnlitTransparent(new Color(0.6f, 0.62f, 0.68f, 0.6f), false);
                    m.SetTexture("_BaseMap", CloudTexture());
                    m.SetFloat("_Cull", 0f);
                    break;
                case Rune: m = WrathMaterials.UnlitCutout(GoldGlow * 0.8f, RuneTexture()); m.SetFloat("_Cull", 0f); break;
                case Dust: m = WrathMaterials.Particles(Color.white, WrathMaterials.SoftTexture(), false); WrathMaterials.MakeTransparent(m, false); break;
                case Shard: m = WrathMaterials.Particles(Color.white, MarbleTexture(), false); break;
                case CorruptColumn:
                    // veios só na emissão: apagados parecem mármore um pouco mais escuro; o brilho vem por MaterialPropertyBlock
                    m = WrathMaterials.Lit(new Color(0.8f, 0.78f, 0.78f), 0.3f, new Color(0.002f, 0.002f, 0.002f), ColumnTexture());
                    m.SetTexture("_EmissionMap", VeinTexture());
                    break;
                case CorruptMarble:
                    m = WrathMaterials.Lit(new Color(0.8f, 0.78f, 0.78f), 0.36f, new Color(0.002f, 0.002f, 0.002f), MarbleTexture());
                    m.SetTexture("_EmissionMap", VeinTexture());
                    break;
                case Haze:
                    m = WrathMaterials.UnlitTransparent(new Color(2.2f, 0.5f, 0.22f, 0.5f), true);
                    m.SetTexture("_BaseMap", RayTexture());
                    m.SetFloat("_Cull", 0f);
                    break;
                case Sky: m = new Material(WrathMaterials.FindShader("WRATH/TempleNight", "Skybox/Procedural")); break;
                default: m = WrathMaterials.Lit(Color.magenta, 0.5f, Color.black); break;
            }
            m.name = name;
            return m;
        }

        static Material LitCutout(Color c, Texture tex)
        {
            var m = WrathMaterials.Lit(c, 0f, Color.black, tex);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            return m;
        }

        // =====================================================================
        // Texturas (pixel art procedural, filtro "nearest")
        // =====================================================================

        static Texture2D Tex(string name, int w, int h, Func<int, int, Color> pixel, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, filterMode = FilterMode.Point, wrapMode = wrap, anisoLevel = 0 };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel(x, y);
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        /// <summary>Ruído suave que repete a cada (w, h) pixels, células de 'cell' px.</summary>
        static float Noise(int x, int y, int w, int h, int cell, int seed)
        {
            int nx = Mathf.Max(1, w / cell), ny = Mathf.Max(1, h / cell);
            float fx = (float)x / cell, fy = (float)y / cell;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Hash(Mod(x0, nx), Mod(y0, ny), seed), b = Hash(Mod(x0 + 1, nx), Mod(y0, ny), seed);
            float c = Hash(Mod(x0, nx), Mod(y0 + 1, ny), seed), d = Hash(Mod(x0 + 1, nx), Mod(y0 + 1, ny), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // ---- lajes irregulares (Voronoi que repete): 128 px = 6 m ----
        const int SlabPx = 128;
        static float[] slabEdge;
        static int[] slabCell;

        static void SlabCells()
        {
            if (slabEdge != null) return;
            const int S = SlabPx, G = 8;   // 8×8 pedras por repetição (~0,75 m cada, tamanhos variados)
            var pts = new Vector2[G * G];
            var rng = new System.Random(4242);
            for (int j = 0; j < G; j++)
                for (int i = 0; i < G; i++)
                    pts[j * G + i] = new Vector2((i + 0.12f + 0.76f * (float)rng.NextDouble()) * S / G, (j + 0.12f + 0.76f * (float)rng.NextDouble()) * S / G);
            slabEdge = new float[S * S];
            slabCell = new int[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d1 = 1e9f, d2 = 1e9f;
                    int best = 0;
                    int ci = x * G / S, cj = y * G / S;
                    var q = new Vector2(x + 0.5f, y + 0.5f);
                    for (int dj = -2; dj <= 2; dj++)
                        for (int di = -2; di <= 2; di++)
                        {
                            int ii = ci + di, jj = cj + dj;
                            int wi = Mod(ii, G), wj = Mod(jj, G);
                            int ox = ii < 0 ? -1 : (ii >= G ? 1 : 0), oy = jj < 0 ? -1 : (jj >= G ? 1 : 0);
                            Vector2 p = pts[wj * G + wi] + new Vector2(ox * S, oy * S);
                            float d = Vector2.Distance(q, p);
                            if (d < d1) { d2 = d1; d1 = d; best = wj * G + wi; }
                            else if (d < d2) d2 = d;
                        }
                    slabEdge[y * S + x] = d2 - d1;   // ~2× a distância até a junta (px)
                    slabCell[y * S + x] = best;
                }
        }

        public static Texture2D SlabTexture()
        {
            SlabCells();
            return Tex("Act3_SlabTex", SlabPx, SlabPx, (x, y) =>
            {
                int k = y * SlabPx + x;
                float e = slabEdge[k];
                int c = slabCell[k];
                if (e < 1.7f) return new Color(0.15f, 0.15f, 0.16f);                       // junta
                float tone = 0.72f + 0.22f * Hash(c, 0, 91);                                  // cada laje um tom
                float n = 0.9f + 0.14f * Noise(x, y, SlabPx, SlabPx, 16, 92) + (Hash(x, y, 93) - 0.5f) * 0.06f;
                float bevel = e < 3.4f ? 0.84f : 1f;                                          // borda gasta
                float warp = Noise(x, y, SlabPx, SlabPx, 32, 94) * 20f;
                float vein = Mathf.Abs(Mathf.Sin((x + warp) * 0.11f + y * 0.05f + c));
                float v = vein < 0.05f ? 0.8f : 1f;
                float crack = Hash(c, 1, 96) > 0.8f && Mathf.Abs((x - y * 0.7f + c * 13) % 23) < 0.6f ? 0.6f : 1f;   // trincas dentro da laje
                float kk = tone * n * bevel * v * crack;
                if (Hash(x, y, 95) > 0.985f) kk *= 0.72f;                                      // pintas
                return new Color(0.86f * kk, 0.855f * kk, 0.85f * kk);
            });
        }

        /// <summary>Máscara de emissão das lajes: só as juntas acendem.</summary>
        public static Texture2D SlabSeamTexture()
        {
            SlabCells();
            return Tex("Act3_SlabSeamTex", SlabPx, SlabPx, (x, y) =>
            {
                float e = slabEdge[y * SlabPx + x];
                float g = e < 1.7f ? 1f : (e < 2.8f ? 0.3f : 0f);
                return new Color(g, g, g, 1f);
            });
        }

        /// <summary>Cantaria cinza 64×64 = 2 m: fiadas de 0,5 m, blocos desencontrados.</summary>
        public static Texture2D StoneTexture() => Tex("Act3_StoneTex", 64, 64, (x, y) =>
        {
            int row = y / 16;
            int off = (row % 2) * 16;
            if (y % 16 == 0 || (x + off) % 32 == 0) return new Color(0.2f, 0.2f, 0.21f);
            float n = 0.8f + 0.2f * Noise(x, y, 64, 64, 8, 71) + (Hash(x, y, 72) - 0.5f) * 0.08f;
            float block = 0.88f + 0.12f * Hash((x + off) / 32, row, 73);
            if (y % 16 == 15 || (x + off) % 32 == 1) n *= 1.12f;
            return Shade(new Color(0.66f, 0.65f, 0.64f), n * block);
        });

        /// <summary>Mármore branco com veios cinza e manchas de tempo.</summary>
        public static Texture2D MarbleTexture() => Tex("Act3_MarbleTex", 64, 64, (x, y) =>
        {
            float n = 0.9f + 0.12f * Noise(x, y, 64, 64, 16, 61) + (Hash(x, y, 62) - 0.5f) * 0.05f;
            Color c = new Color(0.86f * n, 0.85f * n, 0.84f * n);
            float warp = Noise(x, y, 64, 64, 16, 63) * 18f;
            float vein = Mathf.Abs(Mathf.Sin((x + warp) * 0.196f + y * 0.0982f));
            if (vein < 0.06f) c = Shade(new Color(0.58f, 0.58f, 0.6f), n);
            if (Noise(x, y, 64, 64, 8, 64) > 0.82f) c = Shade(c, 0.86f);
            return c;
        });

        /// <summary>Fuste com caneluras: 8 sulcos por repetição (claro no meio, escuro nas arestas).</summary>
        public static Texture2D ColumnTexture() => Tex("Act3_ColumnTex", 64, 64, (x, y) =>
        {
            float f = Mathf.Sin(Mathf.PI * ((x % 8) + 0.5f) / 8f);
            float k = x % 8 == 0 ? 0.97f : 0.64f + 0.34f * f;
            float n = 0.92f + 0.1f * Noise(x, y, 64, 64, 16, 81) + (Hash(x, y, 82) - 0.5f) * 0.05f;
            float streak = Hash(x / 2, 0, 83) > 0.86f ? 0.88f : 1f;
            return Shade(new Color(0.86f, 0.85f, 0.84f), k * n * streak);
        });

        /// <summary>Areia clara com ondulações do vento: 64×64 = 8 m.</summary>
        public static Texture2D SandTexture() => Tex("Act3_SandTex", 64, 64, (x, y) =>
        {
            float warp = Noise(x, y, 64, 64, 16, 101) * 9f;
            float ripple = Mathf.Sin((y + warp) * Mathf.PI * 2f / 8f);
            float n = 0.9f + 0.1f * Noise(x, y, 64, 64, 8, 102) + (Hash(x, y, 103) - 0.5f) * 0.08f;
            return Shade(new Color(0.6f, 0.59f, 0.56f), n * (0.93f + 0.07f * ripple));
        });

        /// <summary>Tufo de grama seca, quase branca (recorte).</summary>
        public static Texture2D GrassTexture()
        {
            const int S = 32;
            var a = new float[S * S];
            var rng = new System.Random(515);
            for (int blade = 0; blade < 16; blade++)
            {
                float x0 = 3 + (float)rng.NextDouble() * (S - 6);
                float h = 12 + (float)rng.NextDouble() * (S - 14);
                float lean = ((float)rng.NextDouble() - 0.5f) * 0.6f;
                for (int y = 0; y < h; y++)
                {
                    float t = y / h;
                    int x = Mathf.RoundToInt(x0 + lean * y + lean * t * t * 6f);
                    if (x < 0 || x >= S) break;
                    a[y * S + x] = 1f;
                    if (t < 0.35f && x + 1 < S) a[y * S + x + 1] = 1f;
                }
            }
            return Tex("Act3_GrassTex", S, S, (x, y) =>
            {
                if (a[y * S + x] < 0.5f) return new Color(0.8f, 0.79f, 0.72f, 0f);
                float k = 0.6f + 0.4f * y / S + (Hash(x, y, 516) - 0.5f) * 0.1f;
                return new Color(0.8f * k, 0.79f * k, 0.72f * k, 1f);
            }, TextureWrapMode.Clamp);
        }

        /// <summary>Parede da fenda: cinza escuro em cima, preto no fundo.</summary>
        public static Texture2D TrenchTexture() => Tex("Act3_TrenchTex", 8, 64, (x, y) =>
        {
            float t = y / 63f;
            float k = Mathf.Pow(t, 3f) * (0.85f + 0.3f * Hash(x, y, 111));
            return new Color(0.09f * k, 0.09f * k, 0.1f * k);
        });

        /// <summary>
        /// Rachadura 64×64: caminhos aleatórios a partir do centro. O alfa de cada pixel = 1 − distância percorrida no
        /// caminho, então animar o "cutoff" de 1 para 0 faz a rachadura crescer do centro para fora.
        /// </summary>
        public static Texture2D CrackTexture()
        {
            const int S = 64;
            var dist = new float[S * S];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1f;
            var rng = new System.Random(1337);
            float maxD = 1f;

            void Walk(float px, float py, float ang, int steps, float d0, bool thick, int depth)
            {
                float x = px, y = py, d = d0;
                for (int s = 0; s < steps; s++)
                {
                    ang += (float)(rng.NextDouble() - 0.5) * 0.9f;
                    x += Mathf.Cos(ang);
                    y += Mathf.Sin(ang);
                    d += 1f;
                    int ix = Mathf.RoundToInt(x), iy = Mathf.RoundToInt(y);
                    if (ix < 1 || iy < 1 || ix >= S - 1 || iy >= S - 1) return;
                    Mark(ix, iy, d);
                    if (thick) Mark(ix + 1, iy, d + 0.5f);
                    if (depth < 2 && rng.NextDouble() < 0.07)
                        Walk(x, y, ang + (rng.NextDouble() < 0.5 ? 0.9f : -0.9f), 5 + rng.Next(8), d, false, depth + 1);
                }
            }

            void Mark(int ix, int iy, float d)
            {
                int k = iy * S + ix;
                if (dist[k] < 0f || d < dist[k]) dist[k] = d;
                if (d > maxD) maxD = d;
            }

            const int branches = 6;
            for (int b = 0; b < branches; b++)
            {
                float a = b * Mathf.PI * 2f / branches + (float)(rng.NextDouble() - 0.5) * 0.6f;
                Walk(S / 2f, S / 2f, a, 18 + rng.Next(12), 0f, true, 0);
            }
            Mark(S / 2, S / 2, 0f);
            Mark(S / 2 + 1, S / 2, 0f);
            Mark(S / 2, S / 2 + 1, 0f);

            return Tex("Act3_CrackTex", S, S, (x, y) =>
            {
                float d = dist[y * S + x];
                if (d < 0f) return new Color(1f, 1f, 1f, 0f);
                return new Color(1f, 1f, 1f, 1f - 0.97f * d / maxD);
            }, TextureWrapMode.Clamp);
        }

        /// <summary>
        /// Veios da corrupção (mapa de emissão dos obstáculos), 64×64 que repete nos dois sentidos: caminhos finos que
        /// sobem tortos e se ramificam. Branco = acende na cor do anjo; o resto do mármore fica apagado.
        /// </summary>
        public static Texture2D VeinTexture()
        {
            const int S = 64;
            var v = new float[S * S];
            var rng = new System.Random(4242);

            void Put(int x, int y, float k)
            {
                int i = Mod(y, S) * S + Mod(x, S);
                if (k > v[i]) v[i] = k;
            }

            void Walk(int x, int y, int steps, float k, int depth)
            {
                for (int s = 0; s < steps; s++)
                {
                    Put(x, y, k);
                    Put(x + 1, y, k * 0.25f);
                    Put(x - 1, y, k * 0.25f);
                    y++;
                    double r = rng.NextDouble();
                    if (r < 0.3) x--;
                    else if (r > 0.7) x++;
                    if (depth < 2 && rng.NextDouble() < 0.06) Walk(x, y, 6 + rng.Next(14), k * 0.75f, depth + 1);
                }
            }

            for (int i = 0; i < 5; i++) Walk(rng.Next(S), rng.Next(S), 36 + rng.Next(40), 1f, 0);
            return Tex("Act3_VeinTex", S, S, (x, y) =>
            {
                float k = v[y * S + x];
                return new Color(k, k, k, 1f);
            });
        }

        /// <summary>Faixa suave (no sentido v): a marca de onde a coluna vai cair.</summary>
        public static Texture2D LineTexture() => Tex("Act3_LineTex", 4, 16, (x, y) =>
        {
            float v = (y + 0.5f) / 16f;
            return new Color(1f, 1f, 1f, Mathf.Pow(1f - Mathf.Abs(v * 2f - 1f), 2f));
        }, TextureWrapMode.Clamp);

        /// <summary>Raio de luz: forte em cima, some embaixo e nas laterais.</summary>
        public static Texture2D RayTexture() => Tex("Act3_RayTex", 16, 32, (x, y) =>
        {
            float u = (x + 0.5f) / 16f, v = (y + 0.5f) / 32f;
            float side = 1f - Mathf.Pow(Mathf.Abs(u * 2f - 1f), 1.5f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(side * Mathf.Pow(v, 1.4f)));
        }, TextureWrapMode.Clamp);

        /// <summary>Nuvem macia que repete (fbm no alfa).</summary>
        public static Texture2D CloudTexture() => Tex("Act3_CloudTex", 64, 64, (x, y) =>
        {
            float n = 0.55f * Noise(x, y, 64, 64, 16, 121) + 0.3f * Noise(x, y, 64, 64, 8, 122) + 0.15f * Noise(x, y, 64, 64, 4, 123);
            float a = Mathf.Clamp01((n - 0.4f) * 2.6f);
            float k = 0.85f + 0.15f * n;
            return new Color(k, k, k, a);
        });

        /// <summary>Selo: dois anéis com greca entre eles e o sinal no centro (recorte).</summary>
        public static Texture2D RuneTexture() => Tex("Act3_RuneTex", 64, 64, (x, y) =>
        {
            float cx = x + 0.5f - 32f, cy = y + 0.5f - 32f;
            float r = Mathf.Sqrt(cx * cx + cy * cy);
            float a = Mathf.Atan2(cy, cx);
            bool ring = Mathf.Abs(r - 29f) < 1.1f || Mathf.Abs(r - 22f) < 0.9f;
            float seg = (a / (Mathf.PI * 2f) + 0.5f) * 20f;
            float fs = seg - Mathf.Floor(seg);
            float rr = (r - 22f) / 7f;
            bool meander = r > 22f && r < 29f &&
                           ((fs < 0.16f && rr < 0.82f) || (rr > 0.64f && rr < 0.82f && fs < 0.62f) ||
                            (fs > 0.46f && fs < 0.62f && rr > 0.28f) || (rr > 0.28f && rr < 0.44f && fs > 0.46f && fs < 0.86f));
            bool center = (Mathf.Abs(cx) < 1.2f && Mathf.Abs(cy) < 14f) || (Mathf.Abs(cy - 4f) < 1.2f && Mathf.Abs(cx) < 9f) || Mathf.Abs(r - 6f) < 1f;
            return ring || meander || center ? Color.white : new Color(1f, 1f, 1f, 0f);
        }, TextureWrapMode.Clamp);

        // =====================================================================
        // Malhas compartilhadas
        // =====================================================================

        public static Mesh CachedMesh(string key, Func<Mesh> build)
        {
            if (MeshCache.TryGetValue(key, out var m) && m != null) return m;
            m = build();
            MeshCache[key] = m;
            return m;
        }

        /// <summary>Quad deitado (virado para cima), centrado, sx por sz (em x e z).</summary>
        public static Mesh FlatQuad(string key, Material m, float sx, float sz, bool facingDown = false) => CachedMesh(key, () =>
        {
            var b = new MeshBuilder();
            float x = sx * 0.5f, z = sz * 0.5f;
            if (!facingDown) b.QuadUnit(m, new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z));
            else b.QuadUnit(m, new Vector3(x, 0f, -z), new Vector3(x, 0f, z), new Vector3(-x, 0f, z), new Vector3(-x, 0f, -z));
            return b.Build(key);
        });

        static void Side(MeshBuilder b, Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float world)
        {
            float w = Vector3.Distance(p0, p3) / world, h = Vector3.Distance(p0, p1) / world;
            b.Quad(m, p0, p1, p2, p3, new Vector2(0f, 0f), new Vector2(0f, h), new Vector2(w, h), new Vector2(w, 0f));
        }

        /// <summary>Laje (caixa): topo com UV nas coordenadas do módulo (o desenho continua de uma peça para a outra), laterais em cantaria.</summary>
        static void SlabBox(MeshBuilder b, Material top, Material side, Vector3 min, Vector3 max, Vector3 uvOrigin)
        {
            Vector2 U(Vector3 p) => new Vector2((p.x + uvOrigin.x) / SlabWorld, (p.z + uvOrigin.z) / SlabWorld);
            Vector3 a = new Vector3(min.x, max.y, min.z), bb = new Vector3(min.x, max.y, max.z), c = new Vector3(max.x, max.y, max.z), d = new Vector3(max.x, max.y, min.z);
            b.Quad(top, a, bb, c, d, U(a), U(bb), U(c), U(d));
            Side(b, side, new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, min.y, max.z), 2f);
            Side(b, side, new Vector3(min.x, min.y, max.z), new Vector3(min.x, max.y, max.z), new Vector3(min.x, max.y, min.z), new Vector3(min.x, min.y, min.z), 2f);
            Side(b, side, new Vector3(max.x, min.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z), new Vector3(min.x, min.y, max.z), 2f);
            Side(b, side, new Vector3(min.x, min.y, min.z), new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, min.y, min.z), 2f);
        }

        static Vector3[] icoVerts;
        static int[] icoTris;

        /// <summary>Esfera low-poly (icosaedro subdividido uma vez: 80 faces planas). radii permite achatar (dunas).</summary>
        public static void Sphere(MeshBuilder b, Material m, Vector3 center, Vector3 radii, Quaternion rot)
        {
            if (icoVerts == null) BuildIcosphere();
            for (int i = 0; i < icoTris.Length; i += 3)
            {
                Vector3 u0 = icoVerts[icoTris[i]], u1 = icoVerts[icoTris[i + 1]], u2 = icoVerts[icoTris[i + 2]];
                Vector3 p0 = center + rot * Vector3.Scale(u0, radii);
                Vector3 p1 = center + rot * Vector3.Scale(u1, radii);
                Vector3 p2 = center + rot * Vector3.Scale(u2, radii);
                Vector3 c = (p0 + p1 + p2) / 3f - center;
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), c) < 0f) { var t = p1; p1 = p2; p2 = t; var tu = u1; u1 = u2; u2 = tu; }
                b.Triangle(m, p0, p1, p2, SphereUV(u0, radii.x), SphereUV(u1, radii.x), SphereUV(u2, radii.x));
            }
        }

        static Vector2 SphereUV(Vector3 u, float r) => new Vector2((Mathf.Atan2(u.x, u.z) / (Mathf.PI * 2f) + 0.5f) * r * 2f, (Mathf.Asin(Mathf.Clamp(u.y, -1f, 1f)) / Mathf.PI + 0.5f) * r);

        static void BuildIcosphere()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var tris = new List<int>();
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int i)) return i;
                v.Add(((v[a] + v[b]) * 0.5f).normalized);
                mid[key] = v.Count - 1;
                return v.Count - 1;
            }
            for (int i = 0; i < f.Length; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            icoVerts = v.ToArray();
            icoTris = tris.ToArray();
        }

        /// <summary>
        /// Coluna clássica (plinto, toro, fuste com caneluras e êntase, capitel coríntio simplificado com volutas e ábaco)
        /// da base 'basePos' ao longo de rot·up. broken: topo partido, sem capitel. Os detalhes escalam com o raio.
        /// </summary>
        public static void AddColumn(MeshBuilder b, Vector3 basePos, Quaternion rot, float height, float radius, bool broken, int seed, bool plinth = true)
        {
            Material marble = Mat(Marble), fluted = Mat(Column);
            Vector3 up = rot * Vector3.up;
            Vector3 P(float y) => basePos + up * y;
            float r = radius;
            float uvM = Mathf.Max(1f, r * 2f);
            float shaftStart = 0.1f;
            if (plinth)
            {
                b.Box(marble, P(0.2f * r), new Vector3(2.5f * r, 0.4f * r, 2.5f * r), uvM, rot);
                b.Prism(marble, P(0.4f * r), P(0.75f * r), 1.2f * r, 1.04f * r, 12, uvM, null, false, true);
                shaftStart = 0.75f * r;
            }
            float shaftTop = broken ? height : height - 1.25f * r;
            float[] jitter = null;
            if (broken)
            {
                var rng = new System.Random(seed);
                jitter = new float[12];
                for (int i = 0; i < jitter.Length; i++) jitter[i] = -(float)rng.NextDouble() * 1.4f * r;
            }
            // 2 repetições da textura em volta = 16 caneluras
            b.Prism(fluted, P(shaftStart), P(shaftTop), r, 0.88f * r, 12, Mathf.PI * 1.88f * r / 2f, jitter, false, true);
            if (broken) return;
            b.Prism(marble, P(shaftTop), P(shaftTop + 0.75f * r), 0.88f * r, 1.22f * r, 12, uvM, null, false, false);   // sino
            for (int i = 0; i < 4; i++)
            {
                Quaternion q = rot * Quaternion.Euler(0f, 45f + i * 90f, 0f);
                b.Box(marble, P(shaftTop + 0.62f * r) + q * Vector3.forward * 1.08f * r, new Vector3(0.5f * r, 0.44f * r, 0.34f * r), uvM, q);   // volutas
            }
            b.Box(marble, P(shaftTop + 0.92f * r), new Vector3(2.7f * r, 0.34f * r, 2.7f * r), uvM, rot);                  // ábaco
        }

        // =====================================================================
        // Módulos
        // =====================================================================

        public static PathChunk BuildChunk(ChunkStyle style, int variant, ChaseTuning t)
        {
            float L = t.chunkLength;
            var root = new GameObject("Chunk_" + style + "_" + variant);
            root.SetActive(false);
            var chunk = root.AddComponent<PathChunk>();
            chunk.style = style;
            chunk.variant = variant;
            chunk.length = L;
            var rng = new System.Random(1000 + (int)style * 97 + variant * 13);
            Transform tr = root.transform;

            int segs = Mathf.Max(1, Mathf.RoundToInt(L / SegmentLength));
            int pathSegs = style == ChunkStyle.Temple ? 2 : segs;   // no templo as lajes param em z = 8 (escadaria)
            for (int s = 0; s < pathSegs; s++)
            {
                float zc = s * SegmentLength + SegmentLength * 0.5f;
                for (int lane = -1; lane <= 1; lane++) LaneTile(tr, t, lane, s, zc);
                for (int side = -1; side <= 1; side += 2) EdgePiece(tr, t, side, s, zc);
            }

            // paredes invisíveis: o jogador fica nas 3 faixas
            for (int side = -1; side <= 1; side += 2)
            {
                var wall = root.AddComponent<BoxCollider>();
                wall.center = new Vector3(side * (t.halfWidth + 0.5f), 4f, L * 0.5f);
                wall.size = new Vector3(1f, 12f, L + 0.02f);
            }

            SandAndTrench(tr, L, style == ChunkStyle.Temple);

            switch (style)
            {
                case ChunkStyle.Entry: EntryDecor(tr, rng); break;
                case ChunkStyle.Path: Colonnade(tr, rng, 0.55f); break;
                case ChunkStyle.Seal: Colonnade(tr, rng, 0.4f); SealGate(tr, t); break;
                case ChunkStyle.Approach: Colonnade(tr, rng, 0.85f); Approach(tr, rng, L); break;
                case ChunkStyle.Temple: Temple(tr, t); break;
            }
            Ruins(tr, style, variant, L);

            chunk.Collect();
            return chunk;
        }

        static Transform Piece(Transform root, string name, Vector3 localPos, Mesh mesh, Material[] mats, bool castShadows, PathTile.Kind kind)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            var tile = go.AddComponent<PathTile>();
            tile.kind = kind;
            return go.transform;
        }

        static void LaneTile(Transform root, ChaseTuning t, int lane, int seg, float zc)
        {
            float x = t.LaneX(lane), hw = t.laneWidth * 0.5f;
            int uvKey = Mathf.RoundToInt(zc) % Mathf.RoundToInt(SlabWorld);
            var mesh = CachedMesh("Act3_LaneTile_" + lane + "_" + uvKey + "_" + hw.ToString("0.00"), () =>
            {
                var b = new MeshBuilder();
                SlabBox(b, Mat(Slab), Mat(Stone), new Vector3(-hw, -1f, -SegmentLength * 0.5f), new Vector3(hw, 0f, SegmentLength * 0.5f), new Vector3(x, 0f, zc));
                return b.Build("Act3_LaneTile");
            });
            var p = Piece(root, "Tile_" + lane + "_" + seg, new Vector3(x, 0f, zc), mesh, new[] { Mat(Slab), Mat(Stone) }, false, PathTile.Kind.Lane);
            var col = p.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.5f, 0f);
            col.size = new Vector3(t.laneWidth, 1f, SegmentLength);
            var tile = p.GetComponent<PathTile>();
            tile.lane = lane;
            tile.segment = seg;
        }

        /// <summary>Borda de um lado (laje da colunata + três degraus até a areia).</summary>
        static void EdgePiece(Transform root, ChaseTuning t, int side, int seg, float zc)
        {
            float inner = t.halfWidth, cx = side * 5f;
            int uvKey = Mathf.RoundToInt(zc) % Mathf.RoundToInt(SlabWorld);
            var mesh = CachedMesh("Act3_Edge_" + side + "_" + uvKey + "_" + inner.ToString("0.0"), () =>
            {
                var b = new MeshBuilder();
                float h = SegmentLength * 0.5f;
                float x0 = Mathf.Min(side * inner, side * PathHalf) - cx, x1 = Mathf.Max(side * inner, side * PathHalf) - cx;
                SlabBox(b, Mat(Slab), Mat(Stone), new Vector3(x0, -1f, -h), new Vector3(x1, 0f, h), new Vector3(cx, 0f, zc));
                Material stone = Mat(Stone);
                float[] tops = { -0.35f, -0.7f, -1f };
                for (int i = 0; i < 3; i++)
                {
                    float a = PathHalf + i * 0.5f, c = a + 0.5f;
                    float sx0 = Mathf.Min(side * a, side * c) - cx, sx1 = Mathf.Max(side * a, side * c) - cx;
                    float y0 = SandY - 0.3f;
                    b.Box(stone, new Vector3((sx0 + sx1) * 0.5f, (y0 + tops[i]) * 0.5f, 0f), new Vector3(sx1 - sx0, tops[i] - y0, SegmentLength), 2f, false);
                }
                return b.Build("Act3_Edge");
            });
            Piece(root, "Edge_" + side + "_" + seg, new Vector3(cx, 0f, zc), mesh, new[] { Mat(Slab), Mat(Stone) }, false, PathTile.Kind.Edge);
        }

        static void SandAndTrench(Transform root, float L, bool temple)
        {
            var mesh = CachedMesh("Act3_Ground_" + L.ToString("0") + (temple ? "_T" : ""), () =>
            {
                var b = new MeshBuilder();
                Material sand = Mat(Sand), trench = Mat(Trench);
                const float far = 170f, uvS = 8f;
                float y = SandY;
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = side * TrenchHalf, c = side * far;
                    float x0 = Mathf.Min(a, c), x1 = Mathf.Max(a, c);
                    b.Quad(sand, new Vector3(x0, y, 0f), new Vector3(x0, y, L), new Vector3(x1, y, L), new Vector3(x1, y, 0f),
                           new Vector2(x0 / uvS, 0f), new Vector2(x0 / uvS, L / uvS), new Vector2(x1 / uvS, L / uvS), new Vector2(x1 / uvS, 0f));
                }
                if (temple)
                {
                    // atrás do templo a areia fecha a fenda (o fim do caminho)
                    b.Quad(sand, new Vector3(-TrenchHalf, y, 9f), new Vector3(-TrenchHalf, y, L), new Vector3(TrenchHalf, y, L), new Vector3(TrenchHalf, y, 9f),
                           new Vector2(0f, 0f), new Vector2(0f, 2f), new Vector2(1.5f, 2f), new Vector2(1.5f, 0f));
                }
                float bottom = -TrenchDepth;
                // paredes da fenda (viradas para dentro) e fundo preto
                b.Quad(trench, new Vector3(-TrenchHalf, bottom, 0f), new Vector3(-TrenchHalf, y, 0f), new Vector3(-TrenchHalf, y, L), new Vector3(-TrenchHalf, bottom, L),
                       new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(L / 8f, 1f), new Vector2(L / 8f, 0f));
                b.Quad(trench, new Vector3(TrenchHalf, bottom, L), new Vector3(TrenchHalf, y, L), new Vector3(TrenchHalf, y, 0f), new Vector3(TrenchHalf, bottom, 0f),
                       new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(L / 8f, 1f), new Vector2(L / 8f, 0f));
                b.Quad(trench, new Vector3(-TrenchHalf, bottom, 0f), new Vector3(-TrenchHalf, bottom, L), new Vector3(TrenchHalf, bottom, L), new Vector3(TrenchHalf, bottom, 0f),
                       Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                return b.Build("Act3_Ground");
            });
            var go = new GameObject("Ground");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { Mat(Sand), Mat(Trench) };
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        // ---- colunata ----

        static Mesh ColumnMesh(bool broken, int v) => CachedMesh("Act3_Colonnade_" + (broken ? "B" + v : "F"), () =>
        {
            var b = new MeshBuilder();
            float h = broken ? 1.6f + v * 0.7f : ColumnHeight;
            AddColumn(b, Vector3.zero, Quaternion.identity, h, ColumnRadius, broken, 900 + v);
            return b.Build("Act3_Colonnade");
        });

        /// <summary>Colunata dos dois lados em z = 2 e 10 (longe das fileiras de obstáculos em 6, 14 e 18); algumas quebradas, outras faltando.</summary>
        static void Colonnade(Transform root, System.Random rng, float intact)
        {
            float[] zs = { 2f, 10f };
            for (int side = -1; side <= 1; side += 2)
            {
                bool both = true;
                foreach (float z in zs)
                {
                    double r = rng.NextDouble();
                    if (r < intact)
                        Piece(root, "Column_" + side + "_" + z, new Vector3(side * ColumnX, 0f, z), ColumnMesh(false, 0), new[] { Mat(Marble), Mat(Column) }, true, PathTile.Kind.Prop);
                    else if (r < intact + (1f - intact) * 0.6f)
                    {
                        both = false;
                        Piece(root, "Stump_" + side + "_" + z, new Vector3(side * ColumnX, 0f, z), ColumnMesh(true, rng.Next(3)), new[] { Mat(Marble), Mat(Column) }, true, PathTile.Kind.Prop);
                    }
                    else both = false;
                }
                if (both && rng.NextDouble() < 0.5)
                {
                    var mesh = CachedMesh("Act3_Architrave", () =>
                    {
                        var b = new MeshBuilder();
                        b.Box(Mat(Marble), new Vector3(0f, 0.35f, 0f), new Vector3(1.25f, 0.7f, 9.2f), 1f);
                        b.Box(Mat(Marble), new Vector3(0f, 0.82f, 0f), new Vector3(1.4f, 0.24f, 9.4f), 1f);
                        return b.Build("Act3_Architrave");
                    });
                    var p = Piece(root, "Architrave_" + side, new Vector3(side * ColumnX, ColumnHeight - 0.08f, 6f), mesh, new[] { Mat(Marble) }, true, PathTile.Kind.Prop);
                    p.GetComponent<PathTile>().extraDelay = 0.35f;
                }
            }
        }

        static void EntryDecor(Transform root, System.Random rng)
        {
            // marca do pouso: o selo no chão, onde o jogador cai do céu
            var mesh = FlatQuad("Act3_LandingRune", Mat(Rune), 5f, 5f);
            Piece(root, "LandingRune", new Vector3(0f, 0.015f, LandingZ), mesh, new[] { Mat(Rune) }, false, PathTile.Kind.Prop);
            for (int side = -1; side <= 1; side += 2)
                Piece(root, "Stump_" + side, new Vector3(side * ColumnX, 0f, 16f), ColumnMesh(true, rng.Next(3)), new[] { Mat(Marble), Mat(Column) }, true, PathTile.Kind.Prop);
        }

        // ---- selo (checkpoint): portal alto, braseiros de fogo branco e o selo no chão ----

        static void SealGate(Transform root, ChaseTuning t)
        {
            const float z = 12f, gx = 5.9f, gr = 0.72f, gh = 10.4f;
            var colMesh = CachedMesh("Act3_GateColumn", () =>
            {
                var b = new MeshBuilder();
                AddColumn(b, Vector3.zero, Quaternion.identity, gh, gr, false, 0);
                return b.Build("Act3_GateColumn");
            });
            for (int side = -1; side <= 1; side += 2)
                Piece(root, "GateColumn_" + side, new Vector3(side * gx, SandY, z), colMesh, new[] { Mat(Marble), Mat(Column) }, true, PathTile.Kind.Prop);
            var lintel = CachedMesh("Act3_GateLintel", () =>
            {
                var b = new MeshBuilder();
                Material m = Mat(Marble);
                b.Box(m, new Vector3(0f, 0.5f, 0f), new Vector3(gx * 2f + 2.2f, 1f, 1.6f), 1f);
                b.Box(m, new Vector3(0f, 1.25f, 0f), new Vector3(gx * 2f + 1.6f, 0.5f, 1.3f), 1f);
                b.Box(m, new Vector3(0f, 1.66f, 0f), new Vector3(gx * 2f + 2.6f, 0.32f, 1.9f), 1f);
                return b.Build("Act3_GateLintel");
            });
            var lt = Piece(root, "GateLintel", new Vector3(0f, SandY + gh, z), lintel, new[] { Mat(Marble) }, true, PathTile.Kind.Prop);
            lt.GetComponent<PathTile>().extraDelay = 0.45f;

            var bowl = CachedMesh("Act3_Brazier", () =>
            {
                var b = new MeshBuilder();
                Material m = Mat(Marble);
                b.Box(m, new Vector3(0f, 0.55f, 0f), new Vector3(0.6f, 1.1f, 0.6f), 1f);
                b.Prism(m, new Vector3(0f, 1.1f, 0f), new Vector3(0f, 1.45f, 0f), 0.35f, 0.62f, 8, 1f);
                return b.Build("Act3_Brazier");
            });
            for (int side = -1; side <= 1; side += 2)
            {
                var p = Piece(root, "Brazier_" + side, new Vector3(side * ColumnX, 0f, z), bowl, new[] { Mat(Marble) }, true, PathTile.Kind.Prop);
                Flame(p, new Vector3(0f, 1.5f, 0f));
            }
            var rune = FlatQuad("Act3_SealRune", Mat(Rune), 2.3f, 2.3f);
            for (int lane = -1; lane <= 1; lane++)
                Piece(root, "SealRune_" + lane, new Vector3(t.LaneX(lane), 0.015f, z), rune, new[] { Mat(Rune) }, false, PathTile.Kind.Prop);
        }

        /// <summary>Fogo branco do braseiro: partículas + luz pontual quente.</summary>
        static void Flame(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("Flame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.86f, 0.95f), new Color(1f, 0.85f, 0.6f, 0.75f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.gravityModifier = -0.15f;
            var em = ps.emission;
            em.rateOverTime = 28f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.22f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.8f, 0.55f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyFire);

            var lightGo = new GameObject("FlameLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.9f, 0.72f);
            l.range = 11f;
            l.intensity = 3f;
            l.shadows = LightShadows.None;
        }

        // ---- aproximação do templo (Up is Down): rachaduras acesas e pedras subindo devagar ----

        static void Approach(Transform root, System.Random rng, float L)
        {
            var crack = FlatQuad("Act3_ApproachCrack", Mat(CrackStatic), 2.6f, 2.6f);
            for (int i = 0; i < 4; i++)
            {
                var p = Piece(root, "Crack_" + i, new Vector3(((float)rng.NextDouble() - 0.5f) * 6f, 0.012f, 2f + i * 5.5f + (float)rng.NextDouble() * 2f),
                              crack, new[] { Mat(CrackStatic) }, false, PathTile.Kind.Prop);
                p.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            }
            for (int i = 0; i < 7; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                bool sphere = rng.NextDouble() < 0.55;
                float s = 0.6f + (float)rng.NextDouble() * 1.6f;
                var mesh = sphere
                    ? CachedMesh("Act3_FloatSphere", () => { var b = new MeshBuilder(); Sphere(b, Mat(Marble), Vector3.zero, Vector3.one, Quaternion.identity); return b.Build("Act3_FloatSphere"); })
                    : CachedMesh("Act3_FloatDrum", () => { var b = new MeshBuilder(); b.Prism(Mat(Column), new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f), 0.9f, 0.9f, 12, 2.8f); return b.Build("Act3_FloatDrum"); });
                var go = new GameObject("Floater_" + i);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(side * (8f + (float)rng.NextDouble() * 16f), SandY + s, (float)rng.NextDouble() * L);
                go.transform.localScale = Vector3.one * s;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = sphere ? Mat(Marble) : Mat(Column);
                r.shadowCastingMode = ShadowCastingMode.On;
                var f = go.AddComponent<Floater>();
                f.riseSpeed = 0.5f + (float)rng.NextDouble() * 1.1f;
                f.spin = new Vector3((float)rng.NextDouble() * 30f - 15f, (float)rng.NextDouble() * 40f - 20f, (float)rng.NextDouble() * 30f - 15f);
            }
            var dust = ChaseFx.CreateFloaters(root, new Vector3(0f, 2.5f, L * 0.5f), new Vector3(16f, 5f, L));
            if (dust != null) dust.gameObject.name = "UpDownMotes";
        }

        // ---- o templo do fim: escadaria, colunata da frente, frontão e a porta de luz ----

        static void Temple(Transform root, ChaseTuning t)
        {
            float y = TempleFloorY;
            Material marble = Mat(Marble), stone = Mat(Stone);

            // escadaria (visual) de z = 8 a 11 e a rampa (colisão) por baixo
            var steps = CachedMesh("Act3_TempleSteps", () =>
            {
                var b = new MeshBuilder();
                for (int i = 0; i < 3; i++)
                {
                    float top = (i + 1) * 0.3f;
                    float z0 = 8f + i, z1 = 11f;
                    b.Box(marble, new Vector3(0f, (top + SandY) * 0.5f, (z0 + z1) * 0.5f - 9.5f), new Vector3(30f - i * 0.6f, top - SandY, z1 - z0), 1.5f);
                }
                return b.Build("Act3_TempleSteps");
            });
            Piece(root, "Steps", new Vector3(0f, 0f, 9.5f), steps, new[] { marble }, false, PathTile.Kind.Prop);
            var ramp = new GameObject("Ramp");
            ramp.transform.SetParent(root, false);
            float theta = Mathf.Atan2(y, 3f);
            ramp.transform.localRotation = Quaternion.Euler(-theta * Mathf.Rad2Deg, 0f, 0f);
            ramp.transform.localPosition = new Vector3(0f, y * 0.5f - 0.5f * Mathf.Cos(theta), 9.5f + 0.5f * Mathf.Sin(theta));
            var rc = ramp.AddComponent<BoxCollider>();
            rc.size = new Vector3(t.halfWidth * 2f + 2f, 1f, 3f / Mathf.Cos(theta) + 0.4f);

            // estilóbato (piso do templo)
            var floor = CachedMesh("Act3_TempleFloor", () =>
            {
                var b = new MeshBuilder();
                SlabBox(b, Mat(Slab), stone, new Vector3(-15f, -2f, -10f), new Vector3(15f, 0f, 10f), new Vector3(0f, 0f, 21f));
                return b.Build("Act3_TempleFloor");
            });
            var fp = Piece(root, "TempleFloor", new Vector3(0f, y, 21f), floor, new[] { Mat(Slab), stone }, false, PathTile.Kind.Prop);
            var fc = fp.gameObject.AddComponent<BoxCollider>();
            fc.center = new Vector3(0f, -1f, 0f);
            fc.size = new Vector3(30f, 2f, 20f);

            // colunata da frente (o vão do meio fica livre: a porta)
            var big = CachedMesh("Act3_TempleColumn", () =>
            {
                var b = new MeshBuilder();
                AddColumn(b, Vector3.zero, Quaternion.identity, 9f, 0.75f, false, 0);
                return b.Build("Act3_TempleColumn");
            });
            float[] xs = { -12.2f, -8.6f, -5f, 5f, 8.6f, 12.2f };
            for (int i = 0; i < xs.Length; i++)
            {
                var p = Piece(root, "TempleColumn_" + i, new Vector3(xs[i], y, 12.2f), big, new[] { marble, Mat(Column) }, true, PathTile.Kind.Prop);
                p.GetComponent<PathTile>().extraDelay = 0.1f * i;
            }

            // parede da cela com a porta (7,2 × 8,1 m) e paredes laterais
            var cella = CachedMesh("Act3_TempleCella", () =>
            {
                var b = new MeshBuilder();
                const float z0 = 15f, z1 = 16f, top = 9f, door = 3.6f, doorTop = 8.1f;
                b.Box(stone, new Vector3(-(door + 10.5f) * 0.5f, top * 0.5f, (z0 + z1) * 0.5f), new Vector3(10.5f - door, top, z1 - z0), 2f);
                b.Box(stone, new Vector3((door + 10.5f) * 0.5f, top * 0.5f, (z0 + z1) * 0.5f), new Vector3(10.5f - door, top, z1 - z0), 2f);
                b.Box(stone, new Vector3(0f, (doorTop + top) * 0.5f, (z0 + z1) * 0.5f), new Vector3(door * 2f, top - doorTop, z1 - z0), 2f);
                // batentes de mármore
                b.Box(marble, new Vector3(-door - 0.25f, doorTop * 0.5f, z0 - 0.1f), new Vector3(0.5f, doorTop, 0.4f), 1f);
                b.Box(marble, new Vector3(door + 0.25f, doorTop * 0.5f, z0 - 0.1f), new Vector3(0.5f, doorTop, 0.4f), 1f);
                b.Box(marble, new Vector3(0f, doorTop + 0.3f, z0 - 0.1f), new Vector3(door * 2f + 1f, 0.6f, 0.4f), 1f);
                for (int side = -1; side <= 1; side += 2)
                    b.Box(stone, new Vector3(side * 10f, top * 0.5f, 22f), new Vector3(1f, top, 13f), 2f);
                return b.Build("Act3_TempleCella");
            });
            var cp = Piece(root, "Cella", new Vector3(0f, y, 0f), cella, new[] { stone, marble }, true, PathTile.Kind.Prop);
            cp.GetComponent<PathTile>().extraDelay = 0.2f;

            // entablamento e frontão
            var roof = CachedMesh("Act3_TempleRoof", () =>
            {
                var b = new MeshBuilder();
                float z0 = 11.2f, z1 = 29f, zm = (z0 + z1) * 0.5f, len = z1 - z0;
                b.Box(marble, new Vector3(0f, 9.5f, zm), new Vector3(26.4f, 1f, len), 1.5f);                 // arquitrave
                b.Box(marble, new Vector3(0f, 10.4f, zm), new Vector3(26f, 0.8f, len - 0.3f), 1.5f);         // friso
                b.Box(marble, new Vector3(0f, 11f, zm), new Vector3(27.2f, 0.4f, len + 0.6f), 1.5f);         // cornija
                // frontão: triângulo na frente e atrás + telhado de duas águas
                Vector3 l0 = new Vector3(-13.4f, 11.2f, z0 - 0.3f), r0 = new Vector3(13.4f, 11.2f, z0 - 0.3f), a0 = new Vector3(0f, 15f, z0 - 0.3f);
                Vector3 l1 = new Vector3(-13.4f, 11.2f, z1 + 0.3f), r1 = new Vector3(13.4f, 11.2f, z1 + 0.3f), a1 = new Vector3(0f, 15f, z1 + 0.3f);
                b.Triangle(marble, l0, a0, r0, new Vector2(0f, 0f), new Vector2(6.7f, 2f), new Vector2(13.4f, 0f));
                b.Triangle(marble, r1, a1, l1, new Vector2(0f, 0f), new Vector2(6.7f, 2f), new Vector2(13.4f, 0f));
                b.Quad(stone, l0, l1, a1, a0, new Vector2(0f, 0f), new Vector2(9f, 0f), new Vector2(9f, 7f), new Vector2(0f, 7f));
                b.Quad(stone, a0, a1, r1, r0, new Vector2(0f, 7f), new Vector2(9f, 7f), new Vector2(9f, 0f), new Vector2(0f, 0f));
                return b.Build("Act3_TempleRoof");
            });
            var rp = Piece(root, "Roof", new Vector3(0f, y, 0f), roof, new[] { marble, stone }, true, PathTile.Kind.Prop);
            rp.GetComponent<PathTile>().extraDelay = 0.6f;

            // a porta de luz (não monta: brilha desde que o módulo nasce, atravessando a névoa)
            var lightRoot = new GameObject("DivineLight").transform;
            lightRoot.SetParent(root, false);
            var fill = new GameObject("DoorLight");
            fill.transform.SetParent(lightRoot, false);
            fill.AddComponent<MeshFilter>().sharedMesh = CachedMesh("Act3_DoorFill", () =>
            {
                var b = new MeshBuilder();
                float zf = TempleDoorLocalZ + 0.3f;
                b.QuadUnit(Mat(HolyLight), new Vector3(-3.6f, y, zf), new Vector3(-3.6f, y + 8.1f, zf), new Vector3(3.6f, y + 8.1f, zf), new Vector3(3.6f, y, zf));
                return b.Build("Act3_DoorFill");
            });
            var fr = fill.AddComponent<MeshRenderer>();
            fr.sharedMaterial = Mat(HolyLight);
            fr.shadowCastingMode = ShadowCastingMode.Off;

            // depois da porta só existe luz: fundo, paredes, teto e chão brancos por dentro da cela.
            // Desligada até o templo despertar (Act3Director): antes de a cela se montar seria uma caixa branca no ar.
            var room = new GameObject(LightRoomName);
            room.transform.SetParent(lightRoot, false);
            room.AddComponent<MeshFilter>().sharedMesh = CachedMesh("Act3_LightRoom", () =>
            {
                var b = new MeshBuilder();
                Material m = Mat(HolyLight);
                float x = 9.45f, y0 = y + 0.03f, y1 = y + 8.95f, z0 = 16.05f, z1 = 29.4f;
                b.QuadUnit(m, new Vector3(-x, y0, z1), new Vector3(-x, y1, z1), new Vector3(x, y1, z1), new Vector3(x, y0, z1));   // fundo
                b.QuadUnit(m, new Vector3(-x, y0, z0), new Vector3(-x, y1, z0), new Vector3(-x, y1, z1), new Vector3(-x, y0, z1)); // esquerda
                b.QuadUnit(m, new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0), new Vector3(x, y0, z0));     // direita
                b.QuadUnit(m, new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(-x, y1, z1), new Vector3(-x, y1, z0));   // teto
                b.QuadUnit(m, new Vector3(-x, y0, z0), new Vector3(-x, y0, z1), new Vector3(x, y0, z1), new Vector3(x, y0, z0));   // chão
                return b.Build("Act3_LightRoom");
            });
            var lr = room.AddComponent<MeshRenderer>();
            lr.sharedMaterial = Mat(HolyLight);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            room.SetActive(false);

            // raios saindo da porta e o feixe até o céu (cartões aditivos)
            var rays = new GameObject("Rays");
            rays.transform.SetParent(lightRoot, false);
            rays.AddComponent<MeshFilter>().sharedMesh = CachedMesh("Act3_TempleRays", () =>
            {
                var b = new MeshBuilder();
                Material m = Mat(LightCard);
                float zd = TempleDoorLocalZ - 0.6f;
                for (int i = 0; i < 5; i++)
                {
                    float x = -2.8f + i * 1.4f, w = 0.9f + (i % 2) * 0.5f;
                    float zf = 3f + (i % 3) * 1.5f;
                    // de baixo (chão, longe da porta) para cima (alto da porta): v = 1 no alto
                    b.QuadUnit(m, new Vector3(x - w, 0.05f, zf), new Vector3(x - w * 0.6f, y + 7.6f, zd), new Vector3(x + w * 0.6f, y + 7.6f, zd), new Vector3(x + w, 0.05f, zf));
                }
                for (int i = 0; i < 2; i++)
                {
                    Quaternion q = Quaternion.Euler(0f, 45f + i * 90f, 0f);
                    Vector3 r = q * Vector3.right * 2.4f;
                    Vector3 c = new Vector3(0f, 0f, 21f);
                    // feixe: v = 1 embaixo (forte perto do templo), some para cima
                    b.Quad(m, c - r + Vector3.up * 280f, c - r + Vector3.up * 14f, c + r + Vector3.up * 14f, c + r + Vector3.up * 280f,
                           new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
                }
                return b.Build("Act3_TempleRays");
            });
            var rr = rays.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Mat(LightCard);
            rr.shadowCastingMode = ShadowCastingMode.Off;

            var lightGo = new GameObject("DoorGlow");
            lightGo.transform.SetParent(lightRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, y + 4f, TempleDoorLocalZ - 1.5f);
            var dl = lightGo.AddComponent<Light>();
            dl.type = LightType.Point;
            dl.color = new Color(1f, 0.93f, 0.8f);
            dl.range = 34f;
            dl.intensity = 5f;
            dl.shadows = LightShadows.None;
        }

        // ---- o vale: ruínas gigantes, esferas, dunas e grama (uma malha por módulo) ----

        static void Ruins(Transform root, ChunkStyle style, int variant, float L)
        {
            var rng = new System.Random(5000 + (int)style * 131 + variant * 17);
            float R() => (float)rng.NextDouble();
            var b = new MeshBuilder();
            var g = new MeshBuilder();
            Material marble = Mat(Marble), sand = Mat(Sand), grass = Mat(Grass);

            for (int side = -1; side <= 1; side += 2)
            {
                // perto: tocos, esferas, pedestais e tambores caídos
                int near = 1 + rng.Next(2);
                for (int i = 0; i < near; i++)
                {
                    float x = side * (10f + R() * 18f), z = R() * L;
                    Vector3 basePos = new Vector3(x, SandY - 0.2f, z);
                    int kind = rng.Next(4);
                    if (kind == 0)
                    {
                        Quaternion tilt = Quaternion.AngleAxis(R() * 12f, new Vector3(R() - 0.5f, 0f, R() - 0.5f).normalized);
                        AddColumn(b, basePos, tilt, 3f + R() * 7f, 0.6f + R() * 0.5f, R() < 0.6f, rng.Next(1000));
                    }
                    else if (kind == 1)
                    {
                        float r = 0.8f + R() * 1.4f;
                        Sphere(b, marble, basePos + Vector3.up * r * 0.85f, Vector3.one * r, Quaternion.Euler(R() * 360f, R() * 360f, 0f));
                    }
                    else if (kind == 2)
                    {
                        float w = 1.6f + R() * 0.8f, h = 1.8f + R() * 1.6f;
                        Quaternion yaw = Quaternion.Euler(0f, R() * 40f - 20f, R() * 8f - 4f);
                        b.Box(marble, basePos + Vector3.up * h * 0.5f, new Vector3(w, h, w), 1f, yaw);
                        b.Box(marble, basePos + Vector3.up * (h + 0.12f), new Vector3(w * 1.15f, 0.24f, w * 1.15f), 1f, yaw);
                        Sphere(b, marble, basePos + Vector3.up * (h + 0.24f + w * 0.42f), Vector3.one * w * 0.42f, Quaternion.identity);
                    }
                    else
                    {
                        Quaternion lie = Quaternion.Euler(0f, R() * 180f, 90f);
                        float r = 0.7f + R() * 0.4f;
                        Vector3 a = basePos + Vector3.up * (r + 0.1f);
                        for (int d = 0; d < 3; d++)
                        {
                            Vector3 off = lie * Vector3.up * (d * 1.5f);
                            b.Prism(Mat(Column), a + off, a + off + lie * Vector3.up * 1.3f, r, r, 12, 2f, null, true, true);
                        }
                    }
                }

                // longe: colunas gigantes, umas tortas, umas com esfera no topo
                int far = 1 + rng.Next(2);
                for (int i = 0; i < far; i++)
                {
                    float x = side * (30f + R() * 65f), z = R() * L;
                    float r = 1.6f + R() * 1.6f, h = 22f + R() * 30f;
                    Quaternion tilt = Quaternion.AngleAxis(R() < 0.55f ? R() * 18f : R() * 4f, new Vector3(R() - 0.5f, 0f, R() - 0.5f).normalized);
                    bool broken = R() < 0.3f;
                    Vector3 basePos = new Vector3(x, SandY - 1f, z);
                    AddColumn(b, basePos, tilt, h, r, broken, rng.Next(1000));
                    if (!broken && R() < 0.45f)
                    {
                        float sr = r * (1.15f + R() * 0.4f);
                        Sphere(b, marble, basePos + tilt * Vector3.up * (h + sr * 0.95f), Vector3.one * sr, Quaternion.Euler(R() * 360f, 0f, R() * 360f));
                    }
                }

                // esfera gigante meio enterrada
                if (R() < 0.3f)
                {
                    float r = 5f + R() * 6f;
                    Sphere(b, marble, new Vector3(side * (35f + R() * 50f), SandY + r * 0.35f, R() * L), Vector3.one * r, Quaternion.Euler(R() * 360f, R() * 360f, 0f));
                }

                // dunas
                if (R() < 0.65f)
                {
                    float rr = 14f + R() * 18f;
                    Sphere(b, sand, new Vector3(side * (24f + R() * 60f), SandY - 0.2f, R() * L), new Vector3(rr, 2f + R() * 3f, rr * (0.7f + R() * 0.6f)), Quaternion.Euler(0f, R() * 180f, 0f));
                }

                // grama clara perto do caminho e em volta das ruínas
                int tufts = 10 + rng.Next(10);
                for (int i = 0; i < tufts; i++)
                {
                    float d = R();
                    Vector3 p = new Vector3(side * (6.8f + d * d * 26f), SandY, R() * L);
                    float h = 0.45f + R() * 0.6f;
                    float yaw = R() * 180f;
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 rr = Quaternion.Euler(0f, yaw + k * 90f, 0f) * Vector3.right * (h * 0.65f);
                        g.QuadUnit(grass, p - rr, p - rr + Vector3.up * h, p + rr + Vector3.up * h, p + rr);
                    }
                }
            }

            if (!b.IsEmpty)
            {
                var r = b.Emit(root, "Ruins", true);
                r.receiveShadows = true;
            }
            if (!g.IsEmpty)
            {
                var r = g.Emit(root, "Grass", false);
                r.receiveShadows = true;
            }
        }

        // =====================================================================
        // Queda de entrada: camadas de nuvem (sóbrias, sem neon)
        // =====================================================================

        /// <summary>Três camadas de nuvem cinza entre o céu e o vale, centradas no ponto de pouso. Some depois do pouso.</summary>
        public static GameObject BuildIntroClouds(Vector3 landing)
        {
            var root = new GameObject("[IntroClouds]");
            root.transform.position = landing;
            Material m = Mat(Cloud);
            float[] heights = { 96f, 74f, 52f };
            for (int i = 0; i < heights.Length; i++)
            {
                var b = new MeshBuilder();
                float s = 180f, uv = 3f + i;
                float off = i * 0.37f;
                b.Quad(m, new Vector3(-s, 0f, -s), new Vector3(-s, 0f, s), new Vector3(s, 0f, s), new Vector3(s, 0f, -s),
                       new Vector2(off, off), new Vector2(off, uv + off), new Vector2(uv + off, uv + off), new Vector2(uv + off, off));
                var r = b.Emit(root.transform, "CloudLayer_" + i, false);
                r.transform.localPosition = new Vector3(0f, heights[i], 0f);
                r.transform.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
            }
            return root;
        }
    }
}
