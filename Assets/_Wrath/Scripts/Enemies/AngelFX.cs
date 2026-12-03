using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Enemies
{
    /// <summary>
    /// Cores dos efeitos do anjo. Fase 1 = luz dourada; fase 2 (auréola rachada) = carmesim e violeta.
    /// As cores são HDR (acima de 1 = brilha com o bloom).
    /// </summary>
    public struct AngelPalette
    {
        public Color Core;       // núcleo quase branco
        public Color Glow;       // brilho principal
        public Color Fire;       // fogo (início da vida da partícula)
        public Color FireDark;   // fogo (fim)
        public Color Telegraph;  // avisos no chão

        public static readonly AngelPalette Holy = new AngelPalette
        {
            Core = new Color(4f, 3.6f, 2.8f, 1f),
            Glow = new Color(3f, 2.1f, 0.8f, 1f),
            Fire = new Color(2.6f, 1.3f, 0.3f, 1f),
            FireDark = new Color(1.2f, 0.25f, 0.04f, 1f),
            Telegraph = new Color(1.7f, 1.0f, 0.35f, 1f),
        };

        public static readonly AngelPalette Wrath = new AngelPalette
        {
            Core = new Color(4f, 2.4f, 2.6f, 1f),
            Glow = new Color(3.4f, 0.25f, 0.32f, 1f),
            Fire = new Color(1.7f, 0.35f, 3.0f, 1f),
            FireDark = new Color(0.9f, 0.02f, 0.2f, 1f),
            Telegraph = new Color(1.9f, 0.2f, 0.3f, 1f),
        };

        /// <summary>Versão LDR (para Light.color).</summary>
        public static Color Ldr(Color hdr)
        {
            float m = Mathf.Max(1f, hdr.maxColorComponent);
            return new Color(hdr.r / m, hdr.g / m, hdr.b / m, 1f);
        }

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }

    /// <summary>
    /// Kit de efeitos do anjo, tudo gerado por código (sem prefabs), no estilo low poly do jogo:
    /// malhas (anel, disco, coluna, faixa, meia-lua, espinho, octaedro, esfera), partículas de brilho em pool,
    /// emissores de fogo e luzes. As malhas têm cor de vértice (o material HolyGlow multiplica pela cor do MPB).
    /// </summary>
    public static class AngelFX
    {
        static Mesh annulus, thinAnnulus, disc, column, band, crescent, spike, octahedron, sphere, featherBlade, quad;
        static MaterialPropertyBlock mpb;
        static ParticleSystem glowPS;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            annulus = thinAnnulus = disc = column = band = crescent = spike = octahedron = sphere = featherBlade = quad = null;
            mpb = null;
            glowPS = null;
        }

        // =====================================================================
        // Malhas
        // =====================================================================

        public static Mesh Annulus { get { if (annulus == null) annulus = BuildAnnulus("FX_Annulus", 40, 0.84f); return annulus; } }
        public static Mesh ThinAnnulus { get { if (thinAnnulus == null) thinAnnulus = BuildAnnulus("FX_ThinAnnulus", 48, 0.94f); return thinAnnulus; } }
        public static Mesh Disc { get { if (disc == null) disc = BuildDisc(); return disc; } }
        /// <summary>Cilindro sem tampa, raio 1, de y=0 a y=1 (pilares de luz).</summary>
        public static Mesh Column { get { if (column == null) column = BuildWall("FX_Column", 10, 1f, 0.55f); return column; } }
        /// <summary>Parede de anel, raio 1, de y=0 a y=1, some no topo (onda da auréola).</summary>
        public static Mesh Band { get { if (band == null) band = BuildWall("FX_Band", 40, 1f, 0f); return band; } }
        public static Mesh Crescent { get { if (crescent == null) crescent = BuildCrescent(); return crescent; } }
        public static Mesh Spike { get { if (spike == null) spike = BuildSpike(); return spike; } }
        public static Mesh Octahedron { get { if (octahedron == null) octahedron = BuildOctahedron(); return octahedron; } }
        public static Mesh Sphere { get { if (sphere == null) sphere = BuildIcosphere(); return sphere; } }
        public static Mesh FeatherBlade { get { if (featherBlade == null) featherBlade = BuildFeatherBlade(); return featherBlade; } }
        /// <summary>Quadrado 1x1 com UV (para o brilho suave em billboard).</summary>
        public static Mesh Quad { get { if (quad == null) quad = BuildQuad(); return quad; } }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "FX_Quad" };
            m.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            m.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            m.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2 }, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh NewMesh(string name, List<Vector3> v, List<Color> c, List<int> t, bool normals = false)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            if (normals) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildAnnulus(string name, int segs, float inner)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d); c.Add(Color.white);
                v.Add(d * inner); c.Add(new Color(1f, 1f, 1f, 0.55f));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = ((i + 1) % segs) * 2;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(b); t.Add(b + 1); t.Add(a + 1);
            }
            return NewMesh(name, v, c, t);
        }

        static Mesh BuildDisc()
        {
            const int segs = 32;
            var v = new List<Vector3> { Vector3.zero }; var c = new List<Color> { new Color(1f, 1f, 1f, 0.35f) }; var t = new List<int>();
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))); c.Add(Color.white);
            }
            for (int i = 0; i < segs; i++) { t.Add(0); t.Add(1 + (i + 1) % segs); t.Add(1 + i); }
            return NewMesh("FX_Disc", v, c, t);
        }

        static Mesh BuildWall(string name, int segs, float bottomAlpha, float topAlpha)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d); c.Add(new Color(1f, 1f, 1f, bottomAlpha));
                v.Add(d + Vector3.up); c.Add(new Color(1f, 1f, 1f, topAlpha));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = ((i + 1) % segs) * 2;
                t.Add(a); t.Add(a + 1); t.Add(b);
                t.Add(b); t.Add(a + 1); t.Add(b + 1);
            }
            return NewMesh(name, v, c, t);
        }

        /// <summary>Meia-lua no plano XZ (frente = +Z), raio 1, pontas finas e transparentes.</summary>
        static Mesh BuildCrescent()
        {
            const int segs = 18;
            const float arc = 200f;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float k = i / (float)segs;
                float a = Mathf.Deg2Rad * (90f - arc * 0.5f + arc * k);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float w = Mathf.Sin(k * Mathf.PI);
                float alpha = Mathf.Clamp01(w * 1.4f);
                v.Add(d); c.Add(new Color(1f, 1f, 1f, alpha));
                v.Add(d * (1f - 0.28f * w)); c.Add(new Color(1f, 1f, 1f, alpha * 0.25f));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = (i + 1) * 2;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(b); t.Add(b + 1); t.Add(a + 1);
            }
            return NewMesh("FX_Crescent", v, c, t);
        }

        static Mesh BuildSpike()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            var apex = new Vector3(0f, 1f, 0f);
            var b = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0f, 0f, 0.5f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0f, -0.5f) };
            for (int i = 0; i < 4; i++)
            {
                int o = v.Count;
                v.Add(b[i]); c.Add(new Color(1f, 1f, 1f, 0.5f));
                v.Add(apex); c.Add(Color.white);
                v.Add(b[(i + 1) % 4]); c.Add(new Color(1f, 1f, 1f, 0.5f));
                t.Add(o); t.Add(o + 1); t.Add(o + 2);
            }
            return NewMesh("FX_Spike", v, c, t);
        }

        static Mesh BuildOctahedron()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            var top = new Vector3(0f, 1f, 0f); var bot = new Vector3(0f, -1f, 0f);
            var r = new[] { new Vector3(0.55f, 0f, 0f), new Vector3(0f, 0f, 0.55f), new Vector3(-0.55f, 0f, 0f), new Vector3(0f, 0f, -0.55f) };
            for (int i = 0; i < 4; i++)
            {
                var a = r[i]; var b = r[(i + 1) % 4];
                int o = v.Count;
                v.Add(top); v.Add(b); v.Add(a);
                v.Add(bot); v.Add(a); v.Add(b);
                for (int k = 0; k < 6; k++) { c.Add(Color.white); t.Add(o + k); }
            }
            return NewMesh("FX_Octahedron", v, c, t, true);
        }

        static Mesh BuildIcosphere()
        {
            float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var pts = new List<Vector3>
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < f.Length; i += 3)
            {
                // subdivide uma vez (80 faces, facetado)
                Vector3 a = pts[f[i]].normalized, b = pts[f[i + 1]].normalized, d = pts[f[i + 2]].normalized;
                Vector3 ab = (a + b).normalized, bd = (b + d).normalized, da = (d + a).normalized;
                foreach (var tri in new[] { (a, ab, da), (ab, b, bd), (da, bd, d), (ab, bd, da) })
                {
                    int o = v.Count;
                    v.Add(tri.Item1); v.Add(tri.Item3); v.Add(tri.Item2);
                    c.Add(Color.white); c.Add(Color.white); c.Add(Color.white);
                    t.Add(o); t.Add(o + 1); t.Add(o + 2);
                }
            }
            return NewMesh("FX_Icosphere", v, c, t, true);
        }

        /// <summary>Pena-lâmina do projétil: losango horizontal + aleta vertical (visível de qualquer ângulo). Frente = +Z.</summary>
        static Mesh BuildFeatherBlade()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            void Kite(Vector3 side)
            {
                var tail = new Vector3(0f, 0f, -0.5f); var tip = new Vector3(0f, 0f, 0.55f);
                var l = -side; var r = side;
                int o = v.Count;
                v.Add(tail); v.Add(l); v.Add(tip); v.Add(r);
                c.Add(new Color(1f, 1f, 1f, 0.6f)); c.Add(Color.white); c.Add(Color.white); c.Add(Color.white);
                t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3);
                t.Add(o); t.Add(o + 2); t.Add(o + 1); t.Add(o); t.Add(o + 3); t.Add(o + 2);
            }
            Kite(new Vector3(0.13f, 0f, 0.05f));
            Kite(new Vector3(0f, 0.06f, 0.05f));
            return NewMesh("FX_FeatherBlade", v, c, t);
        }

        // =====================================================================
        // Objetos
        // =====================================================================

        /// <summary>Cria um objeto com malha + material (sem sombra, sem collider).</summary>
        public static MeshRenderer MeshObject(string name, Mesh mesh, string material, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = WrathMaterials.Get(material);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            return r;
        }

        /// <summary>Muda a cor (HDR, com alpha) de um renderer sem criar material novo.</summary>
        public static void SetColor(Renderer r, Color c)
        {
            if (r == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(mpb);
        }

        public static Light PointLight(Transform parent, Vector3 localPos, Color color, float range, float intensity, bool shadows = false)
        {
            var go = new GameObject("FXLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = AngelPalette.Ldr(color);
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        /// <summary>Emissor de fogo contínuo (partículas aditivas que sobem e somem). Espaço do mundo: deixa rastro.</summary>
        public static ParticleSystem FireEmitter(Transform parent, Vector3 localPos, Vector3 boxSize, float rate, AngelPalette pal, float size = 0.25f, float life = 0.45f)
        {
            var go = new GameObject("FireFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.gravityModifier = -0.35f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

            SetFireColors(ps, pal);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyFire);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        public static void SetFireColors(ParticleSystem ps, AngelPalette pal)
        {
            if (ps == null) return;
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(pal.Fire, pal.Core * 0.6f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(AngelPalette.Ldr(pal.FireDark), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        // =====================================================================
        // Partículas de brilho (pool global)
        // =====================================================================

        static ParticleSystem Glow
        {
            get
            {
                if (glowPS != null) return glowPS;
                var go = new GameObject("[AngelFX]");
                glowPS = go.AddComponent<ParticleSystem>();
                glowPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = glowPS.main;
                main.playOnAwake = false;
                main.loop = true;
                main.maxParticles = 5000;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startSpeed = 0f;
                main.startLifetime = 1f;
                var emission = glowPS.emission;
                emission.enabled = false;
                var shape = glowPS.shape;
                shape.enabled = false;
                var col = glowPS.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
                var sol = glowPS.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyFire);
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                glowPS.Play();
                return glowPS;
            }
        }

        static readonly ParticleSystem.EmitParams Ep = new ParticleSystem.EmitParams();

        /// <summary>Estouro de faíscas/brasas brilhantes.</summary>
        public static void Burst(Vector3 pos, Vector3 dir, int count, Color color, float speedMin = 3f, float speedMax = 12f,
                                 float spread = 0.8f, float sizeMin = 0.08f, float sizeMax = 0.3f, float lifeMin = 0.3f, float lifeMax = 0.8f, float posJitter = 0.1f)
        {
            var ps = Glow;
            var ep = Ep;
            Vector3 d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                ep.position = pos + Random.insideUnitSphere * posJitter;
                ep.velocity = (d + Random.insideUnitSphere * spread).normalized * Random.Range(speedMin, speedMax);
                ep.startSize = Random.Range(sizeMin, sizeMax);
                ep.startLifetime = Random.Range(lifeMin, lifeMax);
                ep.startColor = color;
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Partículas num anel horizontal (bordas de ondas, círculos no chão).</summary>
        public static void RingBurst(Vector3 center, float radius, int count, Color color, float upSpeed = 2f, float outSpeed = 2f, float size = 0.2f, float life = 0.5f)
        {
            var ps = Glow;
            var ep = Ep;
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ep.position = center + d * radius + Vector3.up * Random.Range(0f, 0.3f);
                ep.velocity = d * outSpeed * Random.Range(0.5f, 1.2f) + Vector3.up * upSpeed * Random.Range(0.4f, 1.3f);
                ep.startSize = size * Random.Range(0.5f, 1.3f);
                ep.startLifetime = life * Random.Range(0.6f, 1.3f);
                ep.startColor = color;
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Partículas sugadas para um ponto (carga de energia).</summary>
        public static void Converge(Vector3 center, float radius, int count, Color color, float life = 0.5f, float size = 0.18f)
        {
            var ps = Glow;
            var ep = Ep;
            for (int i = 0; i < count; i++)
            {
                Vector3 off = Random.onUnitSphere * radius * Random.Range(0.7f, 1f);
                ep.position = center + off;
                ep.velocity = -off / life;
                ep.startSize = size * Random.Range(0.5f, 1.3f);
                ep.startLifetime = life;
                ep.startColor = color;
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Esfera de luz que cresce e some (impactos, flashes).</summary>
        public static void Flash(Vector3 pos, float radius, Color color, float duration = 0.25f, float lightIntensity = 10f)
        {
            // brilho suave (textura redonda, HDR) virado para a câmera: lê como clarão, não como bola facetada
            var r = MeshObject("FX_Flash", Quad, WrathMaterials.HolyFire);
            r.transform.position = pos;
            var f = r.gameObject.AddComponent<FlashFX>();
            f.radius = radius; f.color = color; f.duration = duration;
            if (lightIntensity > 0f) f.light = PointLight(r.transform, Vector3.zero, color, radius * 5f, lightIntensity);
        }

        /// <summary>Raycast para baixo que ignora inimigos, cristais e gatilhos: o chão "de verdade".</summary>
        public static bool GroundBelow(Vector3 from, float maxDist, out RaycastHit ground)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Hits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            ground = default;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c == null || c.GetComponentInParent<IDamageable>() != null) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; ground = Hits[i]; }
            }
            return best < float.MaxValue;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[16];
    }

    /// <summary>Esfera de luz que expande e some.</summary>
    public class FlashFX : MonoBehaviour
    {
        public float radius = 1f, duration = 0.25f;
        public Color color = Color.white;
        public Light light;
        Renderer rend;
        float age;

        void Awake() => rend = GetComponent<Renderer>();

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            var cam = WrathPlayer.Instance != null && WrathPlayer.Instance.Camera != null && WrathPlayer.Instance.Camera.Cam != null
                ? WrathPlayer.Instance.Camera.Cam : Camera.main;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
            transform.localScale = Vector3.one * radius * 2.6f * Mathf.Lerp(0.5f, 1f, 1f - (1f - t) * (1f - t));
            AngelFX.SetColor(rend, AngelPalette.WithAlpha(color, (1f - t) * (1f - t)));
            if (light != null) light.intensity *= 1f - Mathf.Clamp01(Time.deltaTime * 8f);
            if (age >= duration) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Rastro da lâmina no espaço do mundo (faixa entre a base e a ponta da espada nos últimos instantes).
    /// Fica num objeto próprio na raiz da cena (não herda o movimento do anjo).
    /// </summary>
    public class BladeTrail : MonoBehaviour
    {
        public float lifetime = 0.16f;
        public Color color = Color.white;
        public bool Emitting { get; set; }

        Transform baseT, tipT;
        Mesh mesh;
        MeshRenderer rend;
        readonly List<Vector3> bases = new List<Vector3>();
        readonly List<Vector3> tips = new List<Vector3>();
        readonly List<float> times = new List<float>();
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> cols = new List<Color>();
        readonly List<int> tris = new List<int>();

        public static BladeTrail Create(Transform bladeBase, Transform bladeTip)
        {
            var r = AngelFX.MeshObject("AngelBladeTrail", null, WrathMaterials.Trail);
            var bt = r.gameObject.AddComponent<BladeTrail>();
            bt.baseT = bladeBase;
            bt.tipT = bladeTip;
            bt.rend = r;
            bt.mesh = new Mesh { name = "AngelBladeTrail" };
            bt.mesh.MarkDynamic();
            r.GetComponent<MeshFilter>().sharedMesh = bt.mesh;
            return bt;
        }

        void LateUpdate()
        {
            if (baseT == null || tipT == null) { Destroy(gameObject); return; }
            float now = Time.time;
            if (Emitting)
            {
                bases.Add(baseT.position);
                tips.Add(tipT.position);
                times.Add(now);
            }
            while (times.Count > 0 && now - times[0] > lifetime)
            {
                bases.RemoveAt(0); tips.RemoveAt(0); times.RemoveAt(0);
            }

            mesh.Clear();
            rend.enabled = times.Count >= 2;
            if (times.Count < 2) return;
            verts.Clear(); cols.Clear(); tris.Clear();
            for (int i = 0; i < times.Count; i++)
            {
                float k = 1f - (now - times[i]) / lifetime;
                verts.Add(bases[i]);
                verts.Add(tips[i]);
                cols.Add(new Color(color.r, color.g, color.b, k * 0.25f));
                cols.Add(new Color(color.r, color.g, color.b, k));
                if (i > 0)
                {
                    int a = (i - 1) * 2, b = i * 2;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
                }
            }
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }
    }
}
