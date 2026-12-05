using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Act4
{
    /// <summary>
    /// Kit visual do Ato 4 "Up is Down" em tinta e papel (só branco puro, preto profundo e hachuras), tudo por código:
    /// - blocos (WRATH/AbyssBlock: contorno de tinta nas arestas, painéis, nervuras, moldura, mármore partido,
    ///   sombra em hachura cruzada); cubo unitário com normal por face (o shader acha as arestas por ela);
    /// - malhas curvas (WRATH/InkSurface: cel shading em degraus, hachura triplanar, contorno grosso por casca
    ///   invertida, ondulação de vértice para mantos e penas): prismas, espinhos, anéis, lâminas, fitas e a máscara;
    /// - o pelo/tinta arrepiada das zonas agarráveis (WRATH/InkFur, conchas e aletas: ver ShellFur);
    /// - partículas de pó de giz e de tinta, céu (WRATH/AbyssSky) e o buraco negro do fim.
    /// Em jogo os materiais são sempre criados aqui (os .mat em Resources/Act4 existem só para a build levar os
    /// shaders; WRATH > Utilitários > Gerar Materiais do Ato 4 cria os que faltarem).
    /// </summary>
    public static class AbyssKit
    {
        public const string ResourcesFolder = "Act4";

        // ---- blocos (WRATH/AbyssBlock) ----
        public const string White = "Act4_White";           // arquitetura: painéis
        public const string Cream = "Act4_Cream";           // papel liso com moldura recuada
        public const string Slab = "Act4_Slab";             // lajes da espiral: nervuras
        public const string Pillar = "Act4_Pillar";         // pilares, degraus, muretas
        public const string Marble = "Act4_Marble";         // mármore partido: rachas pretas
        public const string Shell = "Act4_Shell";           // Colosso: placas de armadura branca (moldura)
        public const string ShellDark = "Act4_ShellDark";   // tinta preta: juntas, grades, portões, monólitos em bloco
        public const string Far = "Act4_Far";               // megaestruturas distantes (instanciadas, linhas grossas)
        // ---- malhas (WRATH/InkSurface) ----
        public const string InkWhite = "Act4_InkWhite";     // mármore curvo: máscara, anéis, lâminas, dedos
        public const string InkBlack = "Act4_InkBlack";     // tinta: coroa, auréola, garras
        public const string InkCloth = "Act4_InkCloth";     // mantos rasgados (ondulam ao vento)
        public const string InkFeather = "Act4_InkFeather"; // penas de tinta das asas (ondulam)
        // ---- especiais ----
        public const string Fur = "Act4_Fur";               // pelo/tinta arrepiada agarrável (WRATH/InkFur)
        public const string Glow = "Act4_Glow";             // luz pura (olhos): cor HDR por MaterialPropertyBlock
        public const string InkDust = "Act4_InkDust";       // partículas de tinta (pretas, alpha)
        public const string ChalkDust = "Act4_ChalkDust";   // partículas de giz (claras, alpha)
        public const string Sky = "Act4_Sky";               // skybox
        public const string HoleCore = "Act4_HoleCore";     // esfera preta
        public const string HoleDisk = "Act4_HoleDisk";     // anel de luz branca
        public const string HoleLens = "Act4_HoleLens";     // lente gravitacional

        public static readonly string[] AllMaterials =
        {
            White, Cream, Slab, Pillar, Marble, Shell, ShellDark, Far,
            InkWhite, InkBlack, InkCloth, InkFeather, Fur, Glow, InkDust, ChalkDust, Sky, HoleCore, HoleDisk, HoleLens,
        };

        // ---------------- Paleta: papel e tinta ----------------
        public static readonly Color Paper = new Color(0.95f, 0.95f, 0.94f);
        public static readonly Color PaperShade = new Color(0.86f, 0.86f, 0.85f);
        public static readonly Color Ink = new Color(0.035f, 0.035f, 0.04f);
        public static readonly Color InkSoft = new Color(0.16f, 0.16f, 0.17f);
        /// <summary>Branco "quente" HDR dos olhos e das luzes (sem cor: o pós-processamento tira a saturação).</summary>
        public static readonly Color WhiteGlow = new Color(3.2f, 3.2f, 3.2f);
        public static readonly Color MoteColor = new Color(0.08f, 0.08f, 0.09f, 0.75f);

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static Mesh cube, quadXY, quadXZ, torus, thinTorus, blade, ribbon, mask, spike;
        static readonly Dictionary<int, Mesh> Prisms = new Dictionary<int, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            Prisms.Clear();
            cube = quadXY = quadXZ = torus = thinTorus = blade = ribbon = mask = spike = null;
        }

        // =====================================================================
        // Materiais
        // =====================================================================

        /// <summary>Material compartilhado (criado uma vez por sessão com a paleta atual).</summary>
        public static Material Mat(string name)
        {
            if (Cache.TryGetValue(name, out var m) && m != null) return m;
            m = CreateMaterial(name);
            Cache[name] = m;
            return m;
        }

        /// <summary>Define cada material. Usado em runtime e pelo editor para salvar os assets.</summary>
        public static Material CreateMaterial(string name)
        {
            Material m;
            switch (name)
            {
                case White: m = BlockMat(Paper, Ink, 1, 2f, 0.55f, 1f); break;
                case Cream: m = BlockMat(Paper, Ink, 3, 2.5f, 0.6f, 2f); break;
                case Slab: m = BlockMat(Paper, Ink, 2, 1.6f, 0.5f, 3f); break;
                case Pillar: m = BlockMat(Paper, Ink, 2, 0.9f, 0.45f, 4f); break;
                case Marble: m = BlockMat(Paper, Ink, 5, 1.7f, 0.95f, 5f); break;
                case Shell: m = BlockMat(Paper, Ink, 3, 1.8f, 0.6f, 7f); break;
                case ShellDark:
                    m = BlockMat(Ink, InkSoft, 1, 1.2f, 0.5f, 8f);
                    m.SetFloat("_HatchStrength", 0f);
                    break;
                case Far:
                    m = BlockMat(Paper, Ink, 1, 9f, 0.5f, 11f);
                    m.SetFloat("_LineWidth", 0.4f);
                    m.SetFloat("_LineFade", 2600f);
                    m.SetFloat("_HatchScale", 2.4f);
                    break;
                case InkWhite: m = InkMat(Paper, Ink, 0.07f, 1f, 0f, 0f, 0f, 0f); break;
                case InkBlack: m = InkMat(Ink, Ink, 0.05f, 0f, 0.65f, 0f, 0f, 0f); break;
                case InkCloth: m = InkMat(Ink, Ink, 0.04f, 0f, 0.5f, 0.55f, 2.2f, 1.6f); break;
                case InkFeather:
                    m = InkMat(Ink, Ink, 0.035f, 0f, 0.7f, 0.28f, 3.1f, 2.4f);
                    m.SetVector("_WaveAxis", new Vector4(0f, 1f, 0f, 0f));   // a pena é chata em Y: ondula para cima e para baixo
                    break;
                case Fur:
                    m = new Material(WrathMaterials.FindShader("WRATH/InkFur", "Universal Render Pipeline/Unlit"));
                    m.SetColor("_RootColor", Ink);
                    m.SetColor("_TipColor", new Color(0.3f, 0.3f, 0.31f));
                    m.SetColor("_BaseColor", Ink);
                    break;
                case Glow: m = WrathMaterials.Unlit(Color.white); break;
                case InkDust: m = DustMat(new Color(0.05f, 0.05f, 0.06f, 0.85f)); break;
                case ChalkDust: m = DustMat(new Color(0.97f, 0.97f, 0.96f, 0.8f)); break;
                case Sky: m = new Material(WrathMaterials.FindShader("WRATH/AbyssSky", "Skybox/Procedural")); break;
                case HoleCore: m = WrathMaterials.Unlit(Color.black); break;
                case HoleDisk:
                    m = new Material(WrathMaterials.FindShader("WRATH/BlackHoleDisk", "Universal Render Pipeline/Unlit"));
                    // anel de luz branca pura (nada de dourado: o ato é preto e branco)
                    m.SetColor("_InnerColor", new Color(6f, 6f, 6f, 1f));
                    m.SetColor("_OuterColor", new Color(2.2f, 2.2f, 2.2f, 1f));
                    break;
                case HoleLens: m = new Material(WrathMaterials.FindShader("WRATH/BlackHoleLens", "Universal Render Pipeline/Unlit")); break;
                default: m = WrathMaterials.Unlit(Color.magenta); break;
            }
            m.name = name;
            return m;
        }

        static Material BlockMat(Color baseColor, Color line, int pattern, float cell, float strength, float seed)
        {
            var m = new Material(WrathMaterials.FindShader("WRATH/AbyssBlock", "Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_LineColor", line);
            m.SetFloat("_LineWidth", 0.06f);
            m.SetFloat("_LinePixels", 1.6f);
            m.SetFloat("_Pattern", pattern);
            m.SetFloat("_PatternScale", cell);
            m.SetFloat("_PatternStrength", strength);
            m.SetColor("_GlowColor", Color.black);
            m.SetFloat("_GlowAmount", 0f);
            m.SetFloat("_HatchScale", 0.22f);
            m.SetFloat("_HatchStrength", 1f);
            m.SetFloat("_Seed", seed);
            m.enableInstancing = true;
            return m;
        }

        static Material InkMat(Color baseColor, Color line, float outline, float hatch, float rim, float waveAmp, float waveFreq, float waveSpeed)
        {
            var m = new Material(WrathMaterials.FindShader("WRATH/InkSurface", "Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_LineColor", line);
            m.SetFloat("_OutlineWidth", outline);
            m.SetFloat("_HatchStrength", hatch);
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_WaveAmp", waveAmp);
            m.SetFloat("_WaveFreq", waveFreq);
            m.SetFloat("_WaveSpeed", waveSpeed);
            m.enableInstancing = true;
            return m;
        }

        static Material DustMat(Color c)
        {
            var m = WrathMaterials.ParticlesTransparent(c, false);
            m.SetTexture("_BaseMap", WrathMaterials.SoftTexture());
            m.SetTexture("_MainTex", WrathMaterials.SoftTexture());
            m.SetFloat("_Cull", 0f);
            return m;
        }

        /// <summary>O material aceita o clarão _Flash (WRATH/AbyssBlock e WRATH/InkSurface).</summary>
        public static bool IsBlockMaterial(Material m) => m != null && m.HasProperty("_Flash");

        // =====================================================================
        // Malhas
        // =====================================================================

        /// <summary>Cubo unitário (±0,5), 24 vértices, normal por face. O WRATH/AbyssBlock desenha as arestas a partir dele.</summary>
        public static Mesh Cube => cube != null ? cube : (cube = BuildCube());

        /// <summary>Quad no plano XY (±0,5), virado para +Z.</summary>
        public static Mesh QuadXY => quadXY != null ? quadXY : (quadXY = BuildQuad(false));

        /// <summary>Quad deitado no plano XZ (±0,5), virado para +Y.</summary>
        public static Mesh QuadXZ => quadXZ != null ? quadXZ : (quadXZ = BuildQuad(true));

        /// <summary>Prisma de 'sides' lados ao longo de +Z (z 0..1), raio 0,5 em z = 0 e 0,5 × top em z = 1. Arestas duras.</summary>
        public static Mesh Prism(int sides, float top)
        {
            int key = sides * 1000 + Mathf.RoundToInt(Mathf.Clamp01(top) * 100f);
            if (Prisms.TryGetValue(key, out var m) && m != null) return m;
            m = BuildPrism(Mathf.Clamp(sides, 3, 24), Mathf.Clamp01(top));
            Prisms[key] = m;
            return m;
        }

        /// <summary>Espinho (pirâmide de 5 lados) ao longo de +Y: base raio 0,5 em y = 0, ponta em (0,1,0). Monólitos da coroa.</summary>
        public static Mesh Spike => spike != null ? spike : (spike = BuildSpike(5));

        /// <summary>Anel (toro) no plano XZ, eixo Y, diâmetro externo 1, tubo grosso (juntas flutuantes).</summary>
        public static Mesh Torus => torus != null ? torus : (torus = BuildTorus(48, 10, 0.1f, "Act4_Torus"));

        /// <summary>Anel fino (linha): a auréola geométrica.</summary>
        public static Mesh ThinTorus => thinTorus != null ? thinTorus : (thinTorus = BuildTorus(96, 6, 0.012f, "Act4_ThinTorus"));

        /// <summary>Lâmina/pena ao longo de +Z (comprimento 1, largura 0,16, espessura 0,04), ponta afiada. uv.x = 0 na raiz, 1 na ponta.</summary>
        public static Mesh Blade => blade != null ? blade : (blade = BuildBlade());

        /// <summary>Fita de pano pendurada ao longo de −Y (comprimento 1, largura 1), ponta rasgada, dupla face. uv.x = 0 em cima, 1 embaixo.</summary>
        public static Mesh Ribbon => ribbon != null ? ribbon : (ribbon = BuildRibbon(14));

        /// <summary>
        /// Máscara de estátua antiga virada para +Z (largura 1, altura 1,2, profundidade 0,5, centro na origem):
        /// testa lisa, arco das sobrancelhas, olhos fundos, nariz longo, maçãs do rosto, boca fechada, queixo.
        /// </summary>
        public static Mesh Mask => mask != null ? mask : (mask = BuildMask(40, 48));

        /// <summary>Ponto de cada olho da máscara (espaço da malha) e o centro da testa.</summary>
        public static readonly Vector3 MaskEyeL = new Vector3(-0.17f, 0.1f, 0.2f);
        public static readonly Vector3 MaskEyeR = new Vector3(0.17f, 0.1f, 0.2f);
        public static readonly Vector3 MaskForehead = new Vector3(0f, 0.36f, 0.24f);

        static Mesh BuildCube()
        {
            var v = new List<Vector3>(24);
            var n = new List<Vector3>(24);
            var uv = new List<Vector2>(24);
            var tri = new List<int>(36);
            void Face(Vector3 normal, Vector3 up)
            {
                Vector3 right = Vector3.Cross(normal, up);
                Vector3 c = normal * 0.5f;
                int i = v.Count;
                v.Add(c - right * 0.5f - up * 0.5f);
                v.Add(c - right * 0.5f + up * 0.5f);
                v.Add(c + right * 0.5f + up * 0.5f);
                v.Add(c + right * 0.5f - up * 0.5f);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
                tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
                tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
            }
            Face(Vector3.right, Vector3.up);
            Face(Vector3.left, Vector3.up);
            Face(Vector3.up, Vector3.forward);
            Face(Vector3.down, Vector3.back);
            Face(Vector3.forward, Vector3.up);
            Face(Vector3.back, Vector3.up);
            var mesh = new Mesh { name = "Act4_Cube" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static Mesh BuildQuad(bool flat)
        {
            var mesh = new Mesh { name = flat ? "Act4_QuadXZ" : "Act4_QuadXY" };
            if (flat)
            {
                mesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
                mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            }
            else
            {
                mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) };
                mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            }
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Monta a malha com as normais "de contorno" (média por posição) em uv3, lidas pela casca invertida.</summary>
        static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.SetUVs(3, OutlineNormals(v, n));
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Média das normais de todos os vértices na mesma posição (arestas duras não abrem a casca do contorno).</summary>
        static List<Vector3> OutlineNormals(List<Vector3> v, List<Vector3> n)
        {
            var sum = new Dictionary<Vector3Int, Vector3>(v.Count);
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2048f), Mathf.RoundToInt(p.y * 2048f), Mathf.RoundToInt(p.z * 2048f));
            for (int i = 0; i < v.Count; i++)
            {
                var k = Key(v[i]);
                sum.TryGetValue(k, out var s);
                sum[k] = s + n[i];
            }
            var outN = new List<Vector3>(v.Count);
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 s = sum[Key(v[i])];
                outN.Add(s.sqrMagnitude > 1e-8f ? s.normalized : n[i]);
            }
            return outN;
        }

        static Mesh BuildPrism(int sides, float top)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            float r0 = 0.5f, r1 = 0.5f * top;
            Vector3 Ring(int i, float r, float z)
            {
                float a = (i + 0.5f) / sides * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a0 = Ring(i, r0, 0f), b0 = Ring(i + 1, r0, 0f), a1 = Ring(i, r1, 1f), b1 = Ring(i + 1, r1, 1f);
                Vector3 nn = Vector3.Cross(b0 - a0, a1 - a0).normalized;
                if (Vector3.Dot(nn, (a0 + b0) * 0.5f) < 0f) nn = -nn;
                int k = v.Count;
                v.Add(a0); v.Add(b0); v.Add(b1); v.Add(a1);
                for (int q = 0; q < 4; q++) n.Add(nn);
                float u0 = (float)i / sides, u1 = (float)(i + 1) / sides;
                uv.Add(new Vector2(u0, 0f)); uv.Add(new Vector2(u1, 0f)); uv.Add(new Vector2(u1, 1f)); uv.Add(new Vector2(u0, 1f));
                tri.Add(k); tri.Add(k + 2); tri.Add(k + 1);
                tri.Add(k); tri.Add(k + 3); tri.Add(k + 2);
            }
            // tampas
            void Cap(float z, float r, Vector3 nn, bool flip)
            {
                int c = v.Count;
                v.Add(new Vector3(0f, 0f, z)); n.Add(nn); uv.Add(new Vector2(0.5f, z));
                for (int i = 0; i < sides; i++) { v.Add(Ring(i, r, z)); n.Add(nn); uv.Add(new Vector2((float)i / sides, z)); }
                for (int i = 0; i < sides; i++)
                {
                    int a = c + 1 + i, b = c + 1 + (i + 1) % sides;
                    if (flip) { tri.Add(c); tri.Add(a); tri.Add(b); }
                    else { tri.Add(c); tri.Add(b); tri.Add(a); }
                }
            }
            Cap(0f, r0, Vector3.back, false);
            if (r1 > 0.001f) Cap(1f, r1, Vector3.forward, true);
            return Finish("Act4_Prism" + sides, v, n, uv, tri);
        }

        static Mesh BuildSpike(int sides)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            Vector3 apex = new Vector3(0.06f, 1f, -0.04f);   // ponta um pouco torta: monólito irregular
            Vector3 Ring(int i)
            {
                float a = (i + 0.25f) / sides * Mathf.PI * 2f;
                float r = 0.5f * (i % 2 == 0 ? 1f : 0.82f);
                return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(i), b = Ring((i + 1) % sides);
                Vector3 nn = Vector3.Cross(apex - a, b - a).normalized;
                if (Vector3.Dot(nn, (a + b) * 0.5f) < 0f) nn = -nn;
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(apex);
                n.Add(nn); n.Add(nn); n.Add(nn);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0.5f, 1f));
                tri.Add(k); tri.Add(k + 2); tri.Add(k + 1);
            }
            int c = v.Count;
            v.Add(Vector3.zero); n.Add(Vector3.down); uv.Add(new Vector2(0.5f, 0f));
            for (int i = 0; i < sides; i++) { v.Add(Ring(i)); n.Add(Vector3.down); uv.Add(new Vector2((float)i / sides, 0f)); }
            for (int i = 0; i < sides; i++) { tri.Add(c); tri.Add(c + 1 + i); tri.Add(c + 1 + (i + 1) % sides); }
            return Finish("Act4_Spike", v, n, uv, tri);
        }

        static Mesh BuildTorus(int major, int minor, float tube, string name)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            float R = 0.5f - tube;
            for (int i = 0; i <= major; i++)
            {
                float a = (float)i / major * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= minor; j++)
                {
                    float b = (float)j / minor * Mathf.PI * 2f;
                    Vector3 nn = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(dir * R + nn * tube);
                    n.Add(nn);
                    uv.Add(new Vector2((float)i / major, (float)j / minor));
                }
            }
            int row = minor + 1;
            for (int i = 0; i < major; i++)
                for (int j = 0; j < minor; j++)
                {
                    int a = i * row + j, b = (i + 1) * row + j;
                    tri.Add(a); tri.Add(a + 1); tri.Add(b);
                    tri.Add(b); tri.Add(a + 1); tri.Add(b + 1);
                }
            return Finish(name, v, n, uv, tri);
        }

        static Mesh BuildBlade()
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            const int K = 10;
            const float W = 0.08f, H = 0.02f;
            // perfil: estreita na raiz, larga no terço, ponta afiada
            float Width(float t) => W * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(t), 0.7f)) + (t < 0.05f ? 0.01f : 0f);
            // 4 faixas (cima-direita, cima-esquerda, baixo-esquerda, baixo-direita), normal por faixa
            Vector3 P(int corner, float t)
            {
                float w = Width(t), h = H * (1f - t * 0.6f);
                switch (corner)
                {
                    case 0: return new Vector3(w, 0f, t);
                    case 1: return new Vector3(0f, h, t);
                    case 2: return new Vector3(-w, 0f, t);
                    default: return new Vector3(0f, -h, t);
                }
            }
            for (int s = 0; s < 4; s++)
            {
                int c0 = s, c1 = (s + 1) % 4;
                for (int k = 0; k < K; k++)
                {
                    float t0 = (float)k / K, t1 = (float)(k + 1) / K;
                    Vector3 a = P(c0, t0), b = P(c1, t0), c = P(c1, t1), d = P(c0, t1);
                    Vector3 nn = Vector3.Cross(b - a, d - a);
                    if (nn.sqrMagnitude < 1e-10f) nn = Vector3.Cross(c - b, a - b);
                    nn.Normalize();
                    Vector3 mid = (a + b) * 0.5f;
                    mid.z = 0f;
                    if (Vector3.Dot(nn, mid) < 0f) nn = -nn;
                    int i = v.Count;
                    v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                    for (int q = 0; q < 4; q++) n.Add(nn);
                    uv.Add(new Vector2(t0, 0f)); uv.Add(new Vector2(t0, 1f)); uv.Add(new Vector2(t1, 1f)); uv.Add(new Vector2(t1, 0f));
                    tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
                    tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
                    // garante a orientação para fora
                    Vector3 fn = Vector3.Cross(b - a, c - a);
                    if (Vector3.Dot(fn, nn) < 0f)
                    {
                        int last = tri.Count;
                        (tri[last - 5], tri[last - 4]) = (tri[last - 4], tri[last - 5]);
                        (tri[last - 2], tri[last - 1]) = (tri[last - 1], tri[last - 2]);
                    }
                }
            }
            return Finish("Act4_Blade", v, n, uv, tri);
        }

        static Mesh BuildRibbon(int segs)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            var rng = new System.Random(77);
            for (int side = 0; side < 2; side++)
            {
                int start = v.Count;
                Vector3 nn = side == 0 ? Vector3.forward : Vector3.back;
                for (int k = 0; k <= segs; k++)
                {
                    float t = (float)k / segs;
                    // ponta rasgada: as duas bordas terminam em alturas diferentes (zigue-zague)
                    float yl = -t, yr = -t;
                    if (k == segs) { yl = -1f + 0.18f; yr = -1f; }
                    float w = 0.5f * (1f - 0.25f * t);
                    float jag = k > segs - 3 ? ((float)rng.NextDouble() - 0.5f) * 0.12f : 0f;
                    v.Add(new Vector3(-w + jag, yl, 0f));
                    v.Add(new Vector3(w + jag, yr, 0f));
                    n.Add(nn); n.Add(nn);
                    uv.Add(new Vector2(t, 0f)); uv.Add(new Vector2(t, 1f));
                }
                for (int k = 0; k < segs; k++)
                {
                    int a = start + k * 2;
                    if (side == 0) { tri.Add(a); tri.Add(a + 2); tri.Add(a + 1); tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 3); }
                    else { tri.Add(a); tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 1); tri.Add(a + 3); tri.Add(a + 2); }
                }
            }
            return Finish("Act4_Ribbon", v, n, uv, tri);
        }

        /// <summary>Relevo da máscara: quanto a superfície sai (+) ou afunda (−) em (x, y) da face.</summary>
        static float MaskRelief(float x, float y)
        {
            float Bump(float cx, float cy, float rx, float ry, float h)
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                return h * Mathf.Exp(-(dx * dx + dy * dy));
            }
            float r = 0f;
            r += Bump(0f, 0.2f, 0.32f, 0.045f, 0.035f);                 // arco das sobrancelhas
            r += Bump(-0.17f, 0.1f, 0.085f, 0.06f, -0.085f);            // olho fundo esquerdo
            r += Bump(0.17f, 0.1f, 0.085f, 0.06f, -0.085f);             // olho fundo direito
            // nariz: crista longa e estreita, mais saliente na ponta
            float nose = Mathf.Clamp01((0.16f - y) / 0.34f) * Mathf.Clamp01((y + 0.2f) / 0.06f);
            r += 0.12f * nose * Mathf.Exp(-(x * x) / (0.045f * 0.045f)) * (0.4f + 0.6f * nose);
            r += Bump(-0.26f, -0.06f, 0.1f, 0.08f, 0.03f);              // maçãs do rosto
            r += Bump(0.26f, -0.06f, 0.1f, 0.08f, 0.03f);
            r += Bump(0f, -0.3f, 0.14f, 0.018f, -0.03f);                // linha da boca fechada
            r += Bump(0f, -0.335f, 0.11f, 0.03f, 0.02f);                // lábio de baixo
            r += Bump(0f, -0.47f, 0.13f, 0.06f, 0.035f);                // queixo
            r += Bump(-0.1f, -0.2f, 0.06f, 0.12f, -0.015f);             // sulcos do rosto
            r += Bump(0.1f, -0.2f, 0.06f, 0.12f, -0.015f);
            return r;
        }

        static Mesh BuildMask(int cols, int rows)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            const float HW = 0.5f, HH = 0.6f, D = 0.3f;
            for (int j = 0; j <= rows; j++)
            {
                float vv = (float)j / rows;
                for (int i = 0; i <= cols; i++)
                {
                    float uu = (float)i / cols;
                    // hemisfério da frente de um elipsoide (lat/long), pontos em x ∈ [−HW, HW], y ∈ [−HH, HH]
                    float lon = (uu - 0.5f) * Mathf.PI;          // −90°..90°
                    float lat = (vv - 0.5f) * Mathf.PI;          // −90°..90°
                    float cx = Mathf.Sin(lon) * Mathf.Cos(lat);
                    float cy = Mathf.Sin(lat);
                    float cz = Mathf.Cos(lon) * Mathf.Cos(lat);
                    float x = cx * HW, y = cy * HH;
                    // o rosto é mais chato que uma bola: a testa e o queixo estreitam (formato de ovo)
                    float taper = 1f - 0.18f * Mathf.Clamp01(-cy) - 0.08f * Mathf.Clamp01(cy);
                    x *= taper;
                    float z = cz * D + MaskRelief(x, y) * Mathf.Clamp01(cz * 3f);
                    v.Add(new Vector3(x, y, z));
                    uv.Add(new Vector2(uu, vv));
                }
            }
            int row = cols + 1;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    int a = j * row + i, b = a + row;
                    tri.Add(a); tri.Add(b); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
                }
            // tampa de trás (plana, fica escondida no capuz)
            int c = v.Count;
            v.Add(new Vector3(0f, 0f, 0f));
            uv.Add(new Vector2(0.5f, 0.5f));
            int ringStart = v.Count;
            int ringCount = 0;
            for (int j = 0; j <= rows; j++)
            {
                v.Add(new Vector3(v[j * row].x, v[j * row].y, 0f)); uv.Add(Vector2.zero); ringCount++;
            }
            for (int j = rows; j >= 0; j--)
            {
                v.Add(new Vector3(v[j * row + cols].x, v[j * row + cols].y, 0f)); uv.Add(Vector2.zero); ringCount++;
            }
            for (int k = 0; k < ringCount; k++)
            {
                int a = ringStart + k, b = ringStart + (k + 1) % ringCount;
                tri.Add(c); tri.Add(a); tri.Add(b);
            }
            var mesh = new Mesh { name = "Act4_Mask" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            var nn = new List<Vector3>();
            mesh.GetNormals(nn);
            mesh.SetUVs(3, OutlineNormals(v, nn));
            mesh.RecalculateBounds();
            return mesh;
        }

        // =====================================================================
        // Fábrica
        // =====================================================================

        /// <summary>
        /// Cria um bloco (cubo unitário escalado) como filho de 'parent'. size = dimensões em metros.
        /// collider = BoxCollider do tamanho do bloco (a malha tem ±0,5, então o colisor padrão já serve).
        /// </summary>
        public static Transform Block(Transform parent, Vector3 localPos, Vector3 size, Quaternion localRot, string material,
                                      bool collider = true, bool castShadows = true, string name = "Block")
        {
            var t = Part(parent, Cube, localPos, localRot, size, material, castShadows, name);
            if (collider) t.gameObject.AddComponent<BoxCollider>();
            return t;
        }

        /// <summary>Peça de malha qualquer (sem colisor) com material compartilhado.</summary>
        public static Transform Part(Transform parent, Mesh mesh, Vector3 localPos, Quaternion localRot, Vector3 scale, string material,
                                     bool castShadows = true, string name = "Part")
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = localRot;
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(material);
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return t;
        }

        /// <summary>Prisma de 'from' a 'to' (espaço local de 'parent'), raio r0 na base e r1 na ponta.</summary>
        public static Transform Limb(Transform parent, Vector3 from, Vector3 to, float r0, float r1, int sides, string material,
                                     Vector3? upHint = null, string name = "Limb", bool castShadows = true)
        {
            Vector3 d = to - from;
            float len = Mathf.Max(0.01f, d.magnitude);
            Vector3 up = upHint ?? Vector3.up;
            if (Mathf.Abs(Vector3.Dot(up.normalized, d / len)) > 0.98f) up = Vector3.right;
            var rot = Quaternion.LookRotation(d / len, up);
            float rr = Mathf.Max(0.01f, r0 * 2f);
            return Part(parent, Prism(sides, r1 / Mathf.Max(0.001f, r0)), from, rot, new Vector3(rr, rr, len), material, castShadows, name);
        }

        /// <summary>Objeto de luz pura (olho) com cor HDR própria (MaterialPropertyBlock).</summary>
        public static MeshRenderer GlowObject(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 scale, Color hdr, string material = Glow)
        {
            var t = Part(parent, mesh, localPos, Quaternion.identity, scale, material, false, name);
            var r = t.GetComponent<MeshRenderer>();
            r.receiveShadows = false;
            SetColor(r, hdr);
            return r;
        }

        static MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Cor HDR de um objeto de luz (Unlit) sem criar material novo.</summary>
        public static void SetColor(Renderer r, Color c)
        {
            if (r == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(mpb);
        }

        /// <summary>Sistema de partículas de pó (giz ou tinta) caindo, preso a 'parent'.</summary>
        public static ParticleSystem Dust(Transform parent, string name, string material, Vector3 localPos, Vector3 box, float rate,
                                          Vector2 size, Vector2 life, Vector3 velocity, float gravity, int max = 900)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = Color.white;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(velocity.x - 0.4f, velocity.x + 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(velocity.y - 0.3f, velocity.y + 0.3f);
            vel.z = new ParticleSystem.MinMaxCurve(velocity.z - 0.4f, velocity.z + 0.4f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = Mat(material);
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static readonly ParticleSystem.EmitParams Ep = new ParticleSystem.EmitParams();
        static ParticleSystem splash;

        /// <summary>Respingo de tinta preta (ferida, impacto da mão, cair no abismo).</summary>
        public static void InkBurst(Vector3 pos, Vector3 dir, int count, float speedMin, float speedMax, float spread, float sizeMin, float sizeMax, float life)
        {
            if (splash == null)
            {
                var go = new GameObject("[InkSplash]");
                splash = go.AddComponent<ParticleSystem>();
                splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = splash.main;
                main.playOnAwake = false;
                main.loop = false;
                main.startSpeed = 0f;
                main.gravityModifier = 0.9f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 2000;
                var em = splash.emission;
                em.enabled = false;
                var shape = splash.shape;
                shape.enabled = false;
                var sol = splash.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
                var pr = go.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = Mat(InkDust);
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                splash.Play();
            }
            var ep = Ep;
            Vector3 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                ep.position = pos + UnityEngine.Random.insideUnitSphere * 0.15f;
                ep.velocity = (d + UnityEngine.Random.insideUnitSphere * spread).normalized * UnityEngine.Random.Range(speedMin, speedMax);
                ep.startSize = UnityEngine.Random.Range(sizeMin, sizeMax);
                ep.startLifetime = life * UnityEngine.Random.Range(0.6f, 1.2f);
                ep.startColor = Color.white;
                splash.Emit(ep, 1);
            }
        }

        // =====================================================================
        // Curvas
        // =====================================================================

        public static float EaseOutBack(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }

        public static float EaseOutCubic(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        public static float EaseInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Número aleatório determinístico (0..1) por inteiro e seed.</summary>
        public static float Hash(int x, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) + (uint)(seed * 668265263) + 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
