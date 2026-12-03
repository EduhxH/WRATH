using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Core
{
    /// <summary>
    /// Fábrica/cache de materiais usados pelo código (sangue, gibs, projéteis, telegraphs...).
    /// Primeiro tenta carregar de Resources/WrathMaterials/&lt;nome&gt; (gerados pelo menu WRATH > Criar Arena Demo,
    /// o que garante que entrem no build). Se não existir, cria em runtime.
    /// </summary>
    public static class WrathMaterials
    {
        public const string ResourcesFolder = "WrathMaterials";

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static Texture2D circleTex, splatTex, softTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Cache.Clear(); circleTex = null; splatTex = null; softTex = null; }

        // ---- Nomes conhecidos ----
        public const string Blood = "Blood";             // partículas de sangue
        public const string BloodDecal = "BloodDecal";   // manchas no chão/parede
        public const string Gib = "Gib";                 // pedaços de carne
        public const string Bone = "Bone";
        public const string Flash = "Flash";             // flash branco de dano
        public const string HolyOrb = "HolyOrb";         // projétil do anjo
        public const string ParriedOrb = "ParriedOrb";   // projétil devolvido
        public const string Nail = "Nail";
        public const string Rocket = "Rocket";
        public const string Explosion = "Explosion";
        public const string Telegraph = "Telegraph";     // círculo de aviso no chão
        public const string Beam = "Beam";               // pilar de luz
        public const string Spark = "Spark";
        public const string Tracer = "Tracer";
        public const string SwordBlade = "SwordBlade";
        public const string SwordHilt = "SwordHilt";
        public const string Trail = "Trail";
        public const string SwordArc = "SwordArc";
        public const string AngelBody = "AngelBody";
        public const string AngelWing = "AngelWing";
        public const string AngelCorruption = "AngelCorruption";
        public const string Halo = "Halo";
        public const string HuskFlesh = "HuskFlesh";
        public const string EyeGlow = "EyeGlow";
        public const string Gun = "Gun";
        public const string Relic = "Relic";
        public const string HolyGlow = "HolyGlow";       // efeitos do anjo (anéis, pilares, ondas): cor via MaterialPropertyBlock
        public const string HolyFire = "HolyFire";       // partículas de fogo/brilho (cor vem da partícula)
        public const string GoldFeather = "GoldFeather"; // penas douradas disparadas pelo anjo
        public const string WrathFeather = "WrathFeather"; // penas na fase 2 (carmesim)
        public const string Crystal = "Crystal";         // cristais do Julgamento Divino
        public const string HellSky = "HellSky";         // céu animado (shader WRATH/HellSky)

        public static readonly string[] All =
        {
            Blood, BloodDecal, Gib, Bone, Flash, HolyOrb, ParriedOrb, Nail, Rocket, Explosion, Telegraph, Beam,
            Spark, Tracer, SwordBlade, SwordHilt, Trail, SwordArc, AngelBody, AngelWing, AngelCorruption, Halo, HuskFlesh, EyeGlow, Gun, Relic,
            HolyGlow, HolyFire, GoldFeather, WrathFeather, Crystal, HellSky
        };

        public static Material Get(string name)
        {
            if (Cache.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>(ResourcesFolder + "/" + name);
            if (m == null) m = Create(name);
            Cache[name] = m;
            return m;
        }

        /// <summary>Cria a definição de cada material. Usado em runtime e pelo editor para salvar os assets.</summary>
        public static Material Create(string name)
        {
            Material m;
            switch (name)
            {
                case Blood: m = Particles(Color.white, CircleTexture(), true); break;   // cor vem da partícula
                case BloodDecal: m = UnlitCutout(new Color(0.35f, 0.0f, 0.0f), SplatTexture()); m.SetFloat("_Cull", 0f); break;
                case Gib: m = Lit(new Color(0.45f, 0.04f, 0.05f), 0.85f, Color.black); break;
                case Bone: m = Lit(new Color(0.86f, 0.80f, 0.68f), 0.3f, Color.black); break;
                case Flash: m = Unlit(Color.white); break;
                case HolyOrb: m = Unlit(new Color(1f, 0.85f, 0.45f) * 3f); break;
                case ParriedOrb: m = Unlit(new Color(1f, 0.35f, 0.1f) * 4f); break;
                case Nail: m = Lit(new Color(0.6f, 0.6f, 0.65f), 0.8f, new Color(1f, 0.5f, 0.2f) * 0.6f); break;
                case Rocket: m = Lit(new Color(0.2f, 0.2f, 0.2f), 0.5f, new Color(1f, 0.3f, 0.05f) * 2f); break;
                case Explosion: m = UnlitTransparent(new Color(1f, 0.55f, 0.1f, 0.85f) * new Color(3f, 3f, 3f, 1f), true); break;
                case Telegraph: m = UnlitTransparent(new Color(1f, 0.1f, 0.05f, 0.45f), false); break;
                case Beam: m = UnlitTransparent(new Color(1f, 0.9f, 0.6f, 0.9f) * new Color(4f, 4f, 4f, 1f), true); break;
                case Spark: m = Particles(new Color(3f, 3f, 3f, 1f), null, false); break;
                case Tracer: m = ParticlesTransparent(new Color(2f, 1.7f, 1f, 0.8f), true); break;
                case SwordArc: m = ParticlesTransparent(new Color(2f, 1.8f, 1.5f, 0.9f), true); m.SetFloat("_Cull", 0f); break;
                case SwordBlade: m = Lit(new Color(0.85f, 0.85f, 0.9f), 0.95f, new Color(1f, 0.75f, 0.35f) * 0.6f); break;
                case SwordHilt: m = Lit(new Color(0.35f, 0.22f, 0.08f), 0.6f, Color.black); break;
                case Trail: m = ParticlesTransparent(new Color(2f, 1.8f, 1.5f, 0.7f), true); break;   // cor vem do TrailRenderer
                case AngelBody: m = Lit(new Color(0.92f, 0.9f, 0.85f), 0.4f, new Color(1f, 0.9f, 0.7f) * 0.15f); break;
                case AngelWing: m = Lit(new Color(0.95f, 0.95f, 0.95f), 0.2f, new Color(1f, 0.95f, 0.8f) * 0.25f); break;
                case AngelCorruption: m = Lit(new Color(0.05f, 0.02f, 0.02f), 0.9f, new Color(0.6f, 0f, 0f) * 0.8f); break;
                case Halo: m = Unlit(new Color(1f, 0.8f, 0.3f) * 4f); break;
                case HuskFlesh: m = Lit(new Color(0.35f, 0.25f, 0.22f), 0.35f, Color.black); break;
                case EyeGlow: m = Unlit(new Color(1f, 0.1f, 0.05f) * 5f); break;
                case Gun: m = Lit(new Color(0.25f, 0.24f, 0.26f), 0.7f, Color.black); break;
                case Relic: m = Unlit(new Color(1f, 0.7f, 0.2f) * 5f); break;
                case HolyGlow: m = ParticlesTransparent(Color.white, true); m.SetFloat("_Cull", 0f); break;   // cor de vértice x _BaseColor
                case HolyFire: m = Particles(Color.white, SoftTexture(), false); MakeTransparent(m, true); break;
                case GoldFeather: m = Unlit(new Color(1f, 0.78f, 0.32f) * 3.2f); break;
                case WrathFeather: m = Unlit(new Color(1f, 0.12f, 0.22f) * 3.6f); break;
                case Crystal: m = Lit(new Color(1f, 0.92f, 0.7f), 0.9f, new Color(1f, 0.75f, 0.3f) * 2.5f); break;
                case HellSky: m = new Material(FindShader("WRATH/HellSky", "Skybox/Procedural")); break;
                default: m = Lit(Color.magenta, 0.5f, Color.black); break;
            }
            m.name = "WRATH_" + name;
            return m;
        }

        // ---------------- Helpers de shader URP ----------------

        public static Shader FindShader(string urpName, string fallback = "Standard")
        {
            var s = Shader.Find(urpName);
            if (s == null) s = Shader.Find(fallback);
            if (s == null) s = Shader.Find("Hidden/InternalErrorShader");
            return s;
        }

        public static Material Lit(Color color, float smoothness, Color emission, Texture tex = null)
        {
            var m = new Material(FindShader("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Smoothness", smoothness);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex); }
            if (emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        public static Material Unlit(Color color, Texture tex = null)
        {
            var m = new Material(FindShader("Universal Render Pipeline/Unlit", "Unlit/Color"));
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex); }
            return m;
        }

        public static Material UnlitCutout(Color color, Texture tex)
        {
            var m = Unlit(color, tex);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            return m;
        }

        public static Material UnlitTransparent(Color color, bool additive)
        {
            var m = Unlit(color);
            MakeTransparent(m, additive);
            return m;
        }

        public static Material Particles(Color color, Texture tex, bool alphaClip)
        {
            var m = new Material(FindShader("Universal Render Pipeline/Particles/Unlit", "Particles/Standard Unlit"));
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex); }
            if (alphaClip)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
            }
            return m;
        }

        /// <summary>Partícula transparente (respeita a cor de vértice: trails, linhas, arcos).</summary>
        public static Material ParticlesTransparent(Color color, bool additive)
        {
            var m = Particles(color, null, false);
            MakeTransparent(m, additive);
            return m;
        }

        public static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
        }

        // ---------------- Texturas procedurais ----------------

        public static Texture2D CircleTexture()
        {
            if (circleTex != null) return circleTex;
            const int s = 16;
            circleTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "WRATH_Circle" };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s - 0.5f, dy = (y + 0.5f) / s - 0.5f;
                    bool inside = dx * dx + dy * dy < 0.22f;
                    px[y * s + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            circleTex.SetPixels32(px);
            circleTex.Apply(false, false);
            return circleTex;
        }

        public static Texture2D SoftTexture()
        {
            if (softTex != null) return softTex;
            const int s = 32;
            softTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "WRATH_Soft" };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s - 0.5f, dy = (y + 0.5f) / s - 0.5f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                }
            softTex.SetPixels32(px);
            softTex.Apply(false, false);
            return softTex;
        }

        /// <summary>Mancha de sangue gerada proceduralmente (blobs + respingos), estilo pixelado.</summary>
        public static Texture2D SplatTexture()
        {
            if (splatTex != null) return splatTex;
            const int s = 64;
            splatTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "WRATH_Splat" };
            var rng = new System.Random(666);
            var blobs = new List<Vector3>();
            blobs.Add(new Vector3(0.5f, 0.5f, 0.22f));
            for (int i = 0; i < 9; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = 0.12f + (float)rng.NextDouble() * 0.28f;
                blobs.Add(new Vector3(0.5f + Mathf.Cos(ang) * dist, 0.5f + Mathf.Sin(ang) * dist, 0.03f + (float)rng.NextDouble() * 0.08f));
            }
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                    float field = 0f;
                    foreach (var b in blobs)
                    {
                        float dx = u - b.x, dy = v - b.y;
                        field += (b.z * b.z) / Mathf.Max(dx * dx + dy * dy, 0.0001f);
                    }
                    bool inside = field > 1f;
                    byte shade = (byte)(200 + rng.Next(55));
                    px[y * s + x] = inside ? new Color32(shade, shade, shade, 255) : new Color32(0, 0, 0, 0);
                }
            splatTex.SetPixels32(px);
            splatTex.Apply(false, false);
            return splatTex;
        }
    }
}
