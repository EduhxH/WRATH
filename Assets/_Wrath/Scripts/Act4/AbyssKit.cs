using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Act4
{
    /// <summary>
    /// Kit visual do Ato 4 "Up is Down", tudo gerado por código:
    /// - materiais dos blocos (shader WRATH/AbyssBlock: contorno nas arestas, painéis, nervuras, moldura,
    ///   runas douradas = escalável, fissuras ciano = blocos das espirais), céu (WRATH/AbyssSky), luz, feixe, partículas,
    ///   e o buraco negro do fim (WRATH/BlackHoleDisk, WRATH/BlackHoleLens);
    /// - malhas: cubo unitário (vértices em ±0,5, normal por face: o shader acha as arestas por ela) e quads;
    /// - a fábrica de blocos (GameObject com malha, material e BoxCollider).
    /// Os materiais são salvos em Resources/Act4 pelo menu WRATH > Utilitários > Gerar Materiais do Ato 4
    /// (a build leva os shaders); sem os assets, são criados na hora.
    /// </summary>
    public static class AbyssKit
    {
        public const string ResourcesFolder = "Act4";

        public const string White = "Act4_White";             // arquitetura: painéis
        public const string Cream = "Act4_Cream";             // arquitetura: moldura recuada
        public const string Slab = "Act4_Slab";               // lajes do chão: nervuras
        public const string Pillar = "Act4_Pillar";           // pilares e escadas: nervuras finas
        public const string Red = "Act4_Red";                 // espirais: vermelho-escuro com fissuras ciano
        public const string Teal = "Act4_Teal";               // espirais: azul-petróleo com fissuras ciano
        public const string Shell = "Act4_Shell";             // Colosso: placas (moldura)
        public const string ShellDark = "Act4_ShellDark";     // Colosso: juntas e partes de baixo
        public const string Rune = "Act4_Rune";               // Colosso: superfície escalável (runas douradas)
        public const string RestPlate = "Act4_RestPlate";     // Colosso: plataforma de descanso
        public const string Far = "Act4_Far";                 // megaestruturas distantes (instanciadas, linhas grossas)
        public const string Glow = "Act4_Glow";               // luz pura (núcleos, olhos): cor HDR por MaterialPropertyBlock
        public const string SigilGlyph = "Act4_SigilGlyph";   // o desenho do Sigilo (recorte)
        public const string Beam = "Act4_Beam";               // feixe da espada (aditivo, cor de vértice)
        public const string Spark = "Act4_Spark";             // partículas de luz e poeira ciano (aditivo)
        public const string Sky = "Act4_Sky";                 // skybox
        public const string HoleCore = "Act4_HoleCore";       // esfera preta
        public const string HoleDisk = "Act4_HoleDisk";       // disco de acreção
        public const string HoleLens = "Act4_HoleLens";       // lente gravitacional

        public static readonly string[] AllMaterials =
        {
            White, Cream, Slab, Pillar, Red, Teal, Shell, ShellDark, Rune, RestPlate, Far,
            Glow, SigilGlyph, Beam, Spark, Sky, HoleCore, HoleDisk, HoleLens,
        };

        // ---------------- Paleta (Imagens de referência 1-2: branco/creme, contorno escuro, vermelho e petróleo, ciano) ----------------
        public static readonly Color Bone = new Color(0.95f, 0.93f, 0.88f);
        public static readonly Color CreamColor = new Color(0.93f, 0.88f, 0.78f);
        public static readonly Color Ink = new Color(0.11f, 0.1f, 0.12f);
        public static readonly Color DeepRed = new Color(0.45f, 0.07f, 0.08f);
        public static readonly Color Petrol = new Color(0.05f, 0.25f, 0.3f);
        public static readonly Color CyanGlow = new Color(0.35f, 2.2f, 2.6f);
        public static readonly Color GoldGlow = new Color(2.6f, 1.75f, 0.7f);
        public static readonly Color SigilColor = new Color(3.2f, 2.5f, 1.4f);
        public static readonly Color EyeColor = new Color(3.4f, 3.1f, 2.4f);
        public static readonly Color BeamColor = new Color(2.2f, 1.75f, 0.95f, 0.55f);
        public static readonly Color MoteColor = new Color(0.5f, 2.0f, 2.4f, 0.7f);

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static Mesh cube, quadXY, quadXZ;
        static Texture2D sigilTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            cube = quadXY = quadXZ = null;
            sigilTex = null;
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
                case White: m = BlockMat(Bone, 1, 2f, 0.4f, Color.black, 0f, 1f); break;
                case Cream: m = BlockMat(CreamColor, 3, 2.5f, 0.45f, Color.black, 0f, 2f); break;
                case Slab: m = BlockMat(Bone * 0.97f, 2, 1.6f, 0.35f, Color.black, 0f, 3f); break;
                case Pillar: m = BlockMat(Bone, 2, 0.9f, 0.3f, Color.black, 0f, 4f); break;
                case Red: m = BlockMat(DeepRed, 5, 1.3f, 0.9f, CyanGlow, 1f, 5f); break;
                case Teal: m = BlockMat(Petrol, 5, 1.5f, 0.9f, CyanGlow, 1f, 6f); break;
                case Shell: m = BlockMat(new Color(0.92f, 0.9f, 0.86f), 3, 1.8f, 0.45f, Color.black, 0f, 7f); break;
                case ShellDark: m = BlockMat(new Color(0.74f, 0.72f, 0.71f), 1, 1.2f, 0.5f, Color.black, 0f, 8f); break;
                case Rune: m = BlockMat(new Color(0.9f, 0.86f, 0.8f), 4, 1f, 0.8f, GoldGlow, 1f, 9f); break;
                case RestPlate: m = BlockMat(CreamColor * 1.03f, 3, 1.2f, 0.6f, Color.black, 0f, 10f); break;
                case Far:
                    m = BlockMat(Bone, 1, 9f, 0.45f, Color.black, 0f, 11f);
                    m.SetFloat("_LineWidth", 0.35f);
                    m.SetFloat("_LineFade", 2400f);
                    break;
                case Glow: m = WrathMaterials.Unlit(Color.white); break;
                case SigilGlyph:
                    m = WrathMaterials.UnlitCutout(SigilColor, SigilTexture());
                    m.SetFloat("_Cull", 0f);
                    break;
                case Beam:
                    m = WrathMaterials.ParticlesTransparent(Color.white, true);
                    m.SetTexture("_BaseMap", WrathMaterials.SoftTexture());
                    m.SetTexture("_MainTex", WrathMaterials.SoftTexture());
                    m.SetFloat("_Cull", 0f);
                    break;
                case Spark:
                    m = WrathMaterials.Particles(Color.white, WrathMaterials.SoftTexture(), false);
                    WrathMaterials.MakeTransparent(m, true);
                    break;
                case Sky: m = new Material(WrathMaterials.FindShader("WRATH/AbyssSky", "Skybox/Procedural")); break;
                case HoleCore: m = WrathMaterials.Unlit(Color.black); break;
                case HoleDisk: m = new Material(WrathMaterials.FindShader("WRATH/BlackHoleDisk", "Universal Render Pipeline/Unlit")); break;
                case HoleLens: m = new Material(WrathMaterials.FindShader("WRATH/BlackHoleLens", "Universal Render Pipeline/Unlit")); break;
                default: m = WrathMaterials.Lit(Color.magenta, 0.5f, Color.black); break;
            }
            m.name = name;
            return m;
        }

        static Material BlockMat(Color baseColor, int pattern, float cell, float strength, Color glow, float glowAmount, float seed)
        {
            var m = new Material(WrathMaterials.FindShader("WRATH/AbyssBlock", "Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_LineColor", Ink);
            m.SetFloat("_Pattern", pattern);
            m.SetFloat("_PatternScale", cell);
            m.SetFloat("_PatternStrength", strength);
            m.SetColor("_GlowColor", glow);
            m.SetFloat("_GlowAmount", glowAmount);
            m.SetFloat("_Seed", seed);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Material de bloco é do shader WRATH/AbyssBlock (o _Flash da montagem só existe nele).</summary>
        public static bool IsBlockMaterial(Material m) => m != null && m.HasProperty("_Flash");

        // =====================================================================
        // Malhas
        // =====================================================================

        /// <summary>Cubo unitário (±0,5), 24 vértices, normal por face. O WRATH/AbyssBlock desenha as arestas a partir dele.</summary>
        public static Mesh Cube => cube != null ? cube : (cube = BuildCube());

        /// <summary>Quad no plano XY (±0,5), virado para +Z.</summary>
        public static Mesh QuadXY => quadXY != null ? quadXY : (quadXY = BuildQuad(false));

        /// <summary>Quad deitado no plano XZ (±0,5), virado para +Y (disco de acreção).</summary>
        public static Mesh QuadXZ => quadXZ != null ? quadXZ : (quadXZ = BuildQuad(true));

        static Mesh BuildCube()
        {
            var v = new List<Vector3>(24);
            var n = new List<Vector3>(24);
            var uv = new List<Vector2>(24);
            var tri = new List<int>(36);
            void Face(Vector3 normal, Vector3 up)
            {
                Vector3 right = Vector3.Cross(normal, up);   // a direita de quem olha a face de frente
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
            // as duas faces (os materiais que usam quads têm Cull Off, mas assim também funciona com Cull Back)
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        // =====================================================================
        // Texturas
        // =====================================================================

        /// <summary>O desenho do Sigilo: dois anéis, doze raios, losango e núcleo (64 px, Point).</summary>
        public static Texture2D SigilTexture()
        {
            if (sigilTex != null) return sigilTex;
            sigilTex = Tex("Act4_SigilTex", 64, 64, (x, y) =>
            {
                float u = (x + 0.5f) / 64f * 2f - 1f;
                float v = (y + 0.5f) / 64f * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u) / (Mathf.PI * 2f) + 0.5f;
                float l1 = Mathf.Abs(u) + Mathf.Abs(v);
                bool rings = Mathf.Abs(r - 0.88f) < 0.05f || Mathf.Abs(r - 0.64f) < 0.035f;
                bool spokes = r > 0.64f && r < 0.88f && Mathf.Abs(Mathf.Repeat(a * 12f, 1f) - 0.5f) > 0.4f;
                bool diamond = l1 < 0.46f && l1 > 0.34f;
                bool cross = (Mathf.Abs(u) < 0.045f || Mathf.Abs(v) < 0.045f) && r < 0.3f;
                bool core = r < 0.1f;
                return rings || spokes || diamond || cross || core ? Color.white : new Color(1f, 1f, 1f, 0f);
            }, TextureWrapMode.Clamp);
            return sigilTex;
        }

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

        // =====================================================================
        // Fábrica de blocos
        // =====================================================================

        /// <summary>
        /// Cria um bloco (cubo unitário escalado) como filho de 'parent'. size = dimensões em metros.
        /// collider = BoxCollider do tamanho do bloco (a malha tem ±0,5, então o colisor padrão já serve).
        /// </summary>
        public static Transform Block(Transform parent, Vector3 localPos, Vector3 size, Quaternion localRot, string material,
                                      bool collider = true, bool castShadows = true, string name = "Block")
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = localRot;
            t.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Cube;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(material);
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return t;
        }

        /// <summary>Objeto de luz pura (núcleo, olho, glifo) com cor HDR própria (MaterialPropertyBlock).</summary>
        public static MeshRenderer GlowObject(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 scale, Color hdr, string material = Glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(material);
            r.shadowCastingMode = ShadowCastingMode.Off;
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

        /// <summary>Número aleatório determinístico (0..1) por inteiro e seed: as ilhas são as mesmas a cada tentativa.</summary>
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
