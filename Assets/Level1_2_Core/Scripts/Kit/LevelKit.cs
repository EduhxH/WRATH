using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Levels
{
    /// <summary>
    /// Kit de construção dos níveis em código: malhas com UV em escala de mundo (a textura não estica), cilindros
    /// canelados, arcos de verdade, plantas de dois lados, feixes de luz, partículas e luzes.
    /// Guarda os materiais e malhas que cria e apaga tudo em Dispose() (chamado quando o mundo some).
    /// </summary>
    public class LevelKit
    {
        readonly List<Object> owned = new List<Object>();
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public void Dispose()
        {
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
            meshes.Clear();
            mats.Clear();
        }

        T Own<T>(T o) where T : Object
        {
            owned.Add(o);
            return o;
        }

        /// <summary>Passa um objeto criado fora do kit (ex.: malha combinada) para ser apagado junto no Dispose().</summary>
        public void Track(Object o) => owned.Add(o);

        static string Key(params object[] parts)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in parts) sb.Append(p is float f ? f.ToString("0.###", CultureInfo.InvariantCulture) : p?.ToString()).Append('|');
            return sb.ToString();
        }

        // =====================================================================
        // Materiais
        // =====================================================================

        /// <summary>Material com luz (URP Lit). emission opcional (mapa + cor).</summary>
        public Material Lit(Texture2D tex, Color tint, float smoothness = 0.1f, Texture2D emissionMap = null, Color emission = default)
        {
            string k = Key("lit", tex != null ? tex.name : "-", tint, smoothness, emissionMap != null ? emissionMap.name : "-", emission);
            if (mats.TryGetValue(k, out var m) && m != null) return m;
            m = WrathMaterials.Lit(tint, smoothness, Color.black, tex);
            if (emissionMap != null || emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                if (emissionMap != null) m.SetTexture("_EmissionMap", emissionMap);
                m.SetColor("_EmissionColor", emission.maxColorComponent > 0.001f ? emission : Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            mats[k] = m;
            return Own(m);
        }

        /// <summary>Material com luz e recorte por alfa, dos dois lados (folhas, capim, tecido).</summary>
        public Material Cutout(Texture2D tex, Color tint)
        {
            string k = Key("cut", tex.name, tint);
            if (mats.TryGetValue(k, out var m) && m != null) return m;
            m = WrathMaterials.Lit(tint, 0.05f, Color.black, tex);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            mats[k] = m;
            return Own(m);
        }

        /// <summary>Sem luz, cor chapada (HDR acima de 1 brilha com o bloom).</summary>
        public Material Glow(Color c, Texture2D tex = null)
        {
            string k = Key("glow", c, tex != null ? tex.name : "-");
            if (mats.TryGetValue(k, out var m) && m != null) return m;
            m = WrathMaterials.Unlit(c, tex);
            mats[k] = m;
            return Own(m);
        }

        /// <summary>Transparente sem luz. additive = soma luz (feixes, brilho); senão mistura normal (água, véu).</summary>
        public Material Transparent(Texture2D tex, Color c, bool additive, bool unique = false)
        {
            string k = Key("tr", tex != null ? tex.name : "-", c, additive);
            if (!unique && mats.TryGetValue(k, out var m) && m != null) return m;
            m = WrathMaterials.Unlit(c, tex);
            WrathMaterials.MakeTransparent(m, additive);
            m.SetFloat("_Cull", 0f);
            if (!unique) mats[k] = m;
            return Own(m);
        }

        /// <summary>Material de partícula (soma luz), cor vem da partícula.</summary>
        public Material Particle(Texture2D tex, bool additive = true)
        {
            string k = Key("pt", tex != null ? tex.name : "-", additive);
            if (mats.TryGetValue(k, out var m) && m != null) return m;
            m = WrathMaterials.Particles(Color.white, tex, false);
            WrathMaterials.MakeTransparent(m, additive);
            mats[k] = m;
            return Own(m);
        }

        // =====================================================================
        // Objetos
        // =====================================================================

        public enum Col { None, Box, Mesh }

        /// <summary>Quaternion não informado (tudo zero) vira identidade. (== compara por produto escalar e não serve aqui.)</summary>
        static Quaternion Norm(Quaternion q) => q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? Quaternion.identity : q;

        // =====================================================================
        // Modo lote: geometria parada sem um GameObject por peça
        // =====================================================================

        Transform batchRoot;
        readonly Dictionary<(Material, bool), List<CombineInstance>> batch = new Dictionary<(Material, bool), List<CombineInstance>>();

        /// <summary>
        /// Liga o modo lote: tudo que for criado dentro de root vira geometria combinada em EndBatch() (uma malha por
        /// material e sombra), sem criar um GameObject por peça. Peças com colisor ganham um objeto só com o colisor.
        /// Dentro do lote, Box/Quad/... devolvem esse objeto do colisor (ou null): não dá para mexer na peça depois.
        /// </summary>
        public void BeginBatch(Transform root)
        {
            batchRoot = root;
            batch.Clear();
        }

        /// <summary>Fecha o lote: cria as malhas combinadas (filhas da raiz do lote).</summary>
        public void EndBatch()
        {
            if (batchRoot == null) return;
            Matrix4x4 toLocal = batchRoot.worldToLocalMatrix;
            foreach (var kv in batch)
            {
                var items = kv.Value.ToArray();
                for (int i = 0; i < items.Length; i++) items[i].transform = toLocal * items[i].transform;
                var mesh = Own(new Mesh { name = "Batch_" + kv.Key.Item1.name, indexFormat = IndexFormat.UInt32 });
                mesh.CombineMeshes(items, true, true, false);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(batchRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key.Item1;
                r.shadowCastingMode = kv.Key.Item2 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            batch.Clear();
            batchRoot = null;
        }

        bool InBatch(Transform parent) => batchRoot != null && parent != null && (parent == batchRoot || parent.IsChildOf(batchRoot));

        public GameObject Place(Transform parent, string name, Mesh mesh, Material m, Vector3 pos, Quaternion rot, Col col = Col.Mesh, bool shadows = true, Vector3? scale = null)
        {
            Vector3 sc = scale ?? Vector3.one;
            rot = Norm(rot);
            if (InBatch(parent))
            {
                var key = (m, shadows);
                if (!batch.TryGetValue(key, out var list)) batch[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, subMeshIndex = 0, transform = parent.localToWorldMatrix * Matrix4x4.TRS(pos, rot, sc) });
                if (col == Col.None) return null;
                var cgo = new GameObject(name);
                cgo.transform.SetParent(parent, false);
                cgo.transform.localPosition = pos;
                cgo.transform.localRotation = rot;
                cgo.transform.localScale = sc;
                if (col == Col.Box)
                {
                    var bc = cgo.AddComponent<BoxCollider>();
                    bc.center = mesh.bounds.center;
                    bc.size = mesh.bounds.size;
                }
                else cgo.AddComponent<MeshCollider>().sharedMesh = mesh;
                return cgo;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = sc;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (col == Col.Box)
            {
                var b = go.AddComponent<BoxCollider>();
                b.center = mesh.bounds.center;
                b.size = mesh.bounds.size;
            }
            else if (col == Col.Mesh) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>Caixa centrada em pos, com UV em escala de mundo (1 repetição da textura a cada texSize metros).</summary>
        public GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, float texSize, Quaternion rot = default, bool collide = true, bool shadows = true)
        {
            return Place(parent, name, BoxMesh(size, texSize), m, pos, Norm(rot), collide ? Col.Box : Col.None, shadows);
        }

        /// <summary>Cilindro em pé com a base em basePos. flutes = caneluras (colunas clássicas).</summary>
        public GameObject Cylinder(Transform parent, string name, Vector3 basePos, float rBottom, float rTop, float height, Material m, float texSize,
                                   int sides = 16, int flutes = 0, float fluteDepth = 0f, Quaternion rot = default, bool collide = true, bool inward = false, bool shadows = true)
        {
            var mesh = CylinderMesh(rBottom, rTop, height, sides, flutes, fluteDepth, texSize, !inward, inward);
            return Place(parent, name, mesh, m, basePos, Norm(rot), collide ? Col.Mesh : Col.None, shadows);
        }

        /// <summary>
        /// Arco: painel de parede com uma abertura em meio círculo. A origem fica no centro da linha de nascença
        /// (onde o arco começa a curvar). width = largura do painel; height = altura do painel acima da nascença.
        /// </summary>
        public GameObject Arch(Transform parent, string name, Vector3 pos, Quaternion rot, float width, float height, float radius, float depth, Material m, float texSize, bool collide = true)
        {
            return Place(parent, name, ArchMesh(width, height, radius, depth, 16, texSize), m, pos, rot, collide ? Col.Mesh : Col.None);
        }

        /// <summary>Arquivolta: anel em meio círculo (raio interno → externo), para moldura de arco ou aduelas.</summary>
        public GameObject ArchRing(Transform parent, string name, Vector3 pos, Quaternion rot, float radius, float outerRadius, float depth, Material m, float texSize)
        {
            return Place(parent, name, ArchMesh(outerRadius * 2f, outerRadius, radius, depth, 16, texSize, outerRadius), m, pos, rot, Col.None);
        }

        /// <summary>Quadrado plano de 1x1 (escala define o tamanho), virado para +Z. Bom para plantas e decalques.</summary>
        public GameObject Quad(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size, Material m, bool shadows = false)
        {
            return Place(parent, name, QuadMesh(), m, pos, rot, Col.None, shadows, new Vector3(size.x, size.y, 1f));
        }

        /// <summary>Tufo/planta: dois quads cruzados com a base em pos.</summary>
        public void Plant(Transform parent, Vector3 pos, float height, float width, Material m, float yaw)
        {
            for (int i = 0; i < 2; i++)
                Quad(parent, "Plant", pos + Vector3.up * (height * 0.5f), Quaternion.Euler(0f, yaw + i * 90f, 0f), new Vector2(width, height), m);
        }

        /// <summary>Decalque deitado no chão (musgo, folhas, poças), um pouco acima para não piscar.</summary>
        public void Decal(Transform parent, Vector3 pos, float size, Material m, float yaw, float lift = 0.012f)
        {
            Quad(parent, "Decal", pos + Vector3.up * lift, Quaternion.Euler(90f, yaw, 0f), new Vector2(size, size), m);
        }

        /// <summary>
        /// Feixe de luz ("god ray"): dois quads cruzados ao longo da direção da luz, com textura que some nas bordas.
        /// top = onde a luz entra; dir = direção em que ela anda (para baixo). Ponha numa raiz que será combinada
        /// (MeshCombine/static batching): todos os feixes usam o mesmo material e viram um único desenho.
        /// </summary>
        public GameObject Shaft(Transform parent, Vector3 top, Vector3 dir, float length, float width, Color color)
        {
            var root = new GameObject("LightShaft").transform;
            root.SetParent(parent, false);
            root.localPosition = top + dir.normalized * (length * 0.5f);
            root.localRotation = Quaternion.FromToRotation(Vector3.up, -dir.normalized);
            var m = Transparent(ProcTex.Shaft(), color, true);
            for (int i = 0; i < 2; i++)
                Quad(root, "Plane", Vector3.zero, Quaternion.Euler(0f, 45f + i * 90f, 0f), new Vector2(width, length), m);
            return root.gameObject;
        }

        // =====================================================================
        // Luzes
        // =====================================================================

        public static Light Point(Transform parent, Vector3 pos, Color c, float range, float intensity)
        {
            var go = new GameObject("PointLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        public static Light Spot(Transform parent, Vector3 pos, Vector3 dir, Color c, float range, float angle, float intensity)
        {
            var go = new GameObject("SpotLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.LookRotation(dir);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = c;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.5f;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        // =====================================================================
        // Partículas
        // =====================================================================

        /// <summary>
        /// Sistema de partículas genérico (já tocando, cheio desde o começo). shape = caixa de tamanho box.
        /// velocity em espaço do mundo (constante). size e life = intervalo (mín., máx.).
        /// </summary>
        public ParticleSystem Particles(Transform parent, string name, Vector3 pos, Vector3 box, int max, float rate, Vector2 life, Vector2 size,
                                        Color a, Color b, Vector3 velocity, float noise, Texture2D tex, bool stretch = false, bool prewarm = true, bool additive = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = prewarm;
            main.duration = 5f;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = velocity.x;
            vel.y = velocity.y;
            vel.z = velocity.z;
            if (noise > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noise;
                n.frequency = 0.3f;
                n.scrollSpeed = 0.15f;
            }
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Particle(tex != null ? tex : WrathMaterials.SoftTexture(), additive);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.06f;
                r.lengthScale = 1f;
            }
            ps.Play();
            return ps;
        }

        /// <summary>Sistema para rajadas sob demanda (Emit): poeira, lascas, respingos. Não emite sozinho.</summary>
        public ParticleSystem BurstSystem(Transform parent, string name, int max, float gravity, Texture2D tex, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Particle(tex != null ? tex : WrathMaterials.SoftTexture(), additive);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>Solta count partículas em pos com velocidade aleatória dentro de um cone para cima.</summary>
        public static void Burst(ParticleSystem ps, Vector3 pos, int count, Color color, float speedMin, float speedMax, float size, float life, float spread = 1f, float upBias = 0.6f)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 d = Random.insideUnitSphere * spread;
                d.y = Mathf.Abs(d.y) + upBias;
                p.position = pos + Random.insideUnitSphere * 0.3f;
                p.velocity = d.normalized * Random.Range(speedMin, speedMax);
                p.startSize = size * Random.Range(0.6f, 1.4f);
                p.startLifetime = life * Random.Range(0.7f, 1.3f);
                p.startColor = color;
                p.rotation = Random.value * 360f;
                ps.Emit(p, 1);
            }
        }

        // =====================================================================
        // Malhas
        // =====================================================================

        class MeshBuilder
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            /// <summary>Triângulo com normal chapada; a ordem é corrigida para a face da frente olhar para "normal".</summary>
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 normal)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
                {
                    (b, c) = (c, b);
                    (ub, uc) = (uc, ub);
                }
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(ua); uv.Add(ub); uv.Add(uc);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 normal)
            {
                Tri(a, b, c, ua, ub, uc, normal);
                Tri(a, c, d, ua, uc, ud, normal);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        public Mesh BoxMesh(Vector3 size, float texSize)
        {
            string k = Key("box", size.x, size.y, size.z, texSize);
            if (meshes.TryGetValue(k, out var cached) && cached != null) return cached;
            var mb = new MeshBuilder();
            float s = 1f / Mathf.Max(0.01f, texSize);
            Vector3 h = size * 0.5f;
            void Face(Vector3 nrm, Vector3 u, Vector3 w, float hn, float hu, float hw)
            {
                Vector3 c = nrm * hn, du = u * hu, dw = w * hw;
                mb.Quad(c - du - dw, c - du + dw, c + du + dw, c + du - dw,
                        new Vector2(0f, 0f), new Vector2(0f, 2f * hw * s), new Vector2(2f * hu * s, 2f * hw * s), new Vector2(2f * hu * s, 0f), nrm);
            }
            Face(Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y);
            Face(Vector3.left, Vector3.back, Vector3.up, h.x, h.z, h.y);
            Face(Vector3.forward, Vector3.left, Vector3.up, h.z, h.x, h.y);
            Face(Vector3.back, Vector3.right, Vector3.up, h.z, h.x, h.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z);
            Face(Vector3.down, Vector3.left, Vector3.forward, h.y, h.x, h.z);
            var mesh = Own(mb.Build(k));
            meshes[k] = mesh;
            return mesh;
        }

        /// <summary>Cilindro com faces chapadas (visual PS1). inward = paredes viradas para dentro (borda de piscina).</summary>
        public Mesh CylinderMesh(float rBottom, float rTop, float height, int sides, int flutes, float fluteDepth, float texSize, bool caps, bool inward)
        {
            string k = Key("cyl", rBottom, rTop, height, sides, flutes, fluteDepth, texSize, caps, inward);
            if (meshes.TryGetValue(k, out var cached) && cached != null) return cached;
            var mb = new MeshBuilder();
            float s = 1f / Mathf.Max(0.01f, texSize);
            float circumference = Mathf.PI * (rBottom + rTop);
            Vector3 Ring(int i, float r, float y)
            {
                float a = i * Mathf.PI * 2f / sides;
                float f = flutes > 0 ? 1f - fluteDepth * 0.5f * (1f + Mathf.Cos(a * flutes)) : 1f;
                return new Vector3(Mathf.Cos(a) * r * f, y, Mathf.Sin(a) * r * f);
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 b0 = Ring(i, rBottom, 0f), b1 = Ring(i + 1, rBottom, 0f), t0 = Ring(i, rTop, height), t1 = Ring(i + 1, rTop, height);
                Vector3 mid = (b0 + b1) * 0.5f; mid.y = 0f;
                Vector3 nrm = Vector3.Cross(t0 - b0, b1 - b0).normalized;
                if (Vector3.Dot(nrm, mid) < 0f) nrm = -nrm;
                if (inward) nrm = -nrm;
                float u0 = i / (float)sides * circumference * s, u1 = (i + 1) / (float)sides * circumference * s;
                mb.Quad(b0, t0, t1, b1, new Vector2(u0, 0f), new Vector2(u0, height * s), new Vector2(u1, height * s), new Vector2(u1, 0f), nrm);
                if (caps)
                {
                    mb.Tri(new Vector3(0f, height, 0f), t0, t1, new Vector2(0f, 0f), new Vector2(t0.x * s, t0.z * s), new Vector2(t1.x * s, t1.z * s), Vector3.up);
                    mb.Tri(Vector3.zero, b0, b1, new Vector2(0f, 0f), new Vector2(b0.x * s, b0.z * s), new Vector2(b1.x * s, b1.z * s), Vector3.down);
                }
            }
            var mesh = Own(mb.Build(k));
            meshes[k] = mesh;
            return mesh;
        }

        public Mesh ArchMesh(float width, float height, float radius, float depth, int segments, float texSize, float ringOuter = 0f)
        {
            string k = Key("arch", width, height, radius, depth, segments, texSize, ringOuter);
            if (meshes.TryGetValue(k, out var cached) && cached != null) return cached;
            var mb = new MeshBuilder();
            float s = 1f / Mathf.Max(0.01f, texSize);
            float hw = width * 0.5f, hd = depth * 0.5f;

            // ângulos do arco + os cantos do painel (para o contorno passar exatamente por eles)
            var angles = new List<float>();
            for (int i = 0; i <= segments; i++) angles.Add(Mathf.PI * i / segments);
            if (ringOuter <= 0f)
            {
                float corner = Mathf.Atan2(height, hw);
                angles.Add(corner);
                angles.Add(Mathf.PI - corner);
                angles.Sort();
            }

            Vector2 Outer(float a)
            {
                if (ringOuter > 0f) return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ringOuter;
                float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                float t = float.MaxValue;
                if (Mathf.Abs(c) > 1e-4f) t = Mathf.Min(t, hw / Mathf.Abs(c));
                if (sn > 1e-4f) t = Mathf.Min(t, height / sn);
                return new Vector2(c * t, sn * t);
            }

            float arc = 0f, border = 0f;
            for (int i = 0; i < angles.Count - 1; i++)
            {
                float a0 = angles[i], a1 = angles[i + 1];
                if (a1 - a0 < 1e-5f) continue;
                Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius, p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
                Vector2 q0 = Outer(a0), q1 = Outer(a1);
                Vector3 P0f = new Vector3(p0.x, p0.y, -hd), P1f = new Vector3(p1.x, p1.y, -hd), Q0f = new Vector3(q0.x, q0.y, -hd), Q1f = new Vector3(q1.x, q1.y, -hd);
                Vector3 P0b = P0f + Vector3.forward * depth, P1b = P1f + Vector3.forward * depth, Q0b = Q0f + Vector3.forward * depth, Q1b = Q1f + Vector3.forward * depth;
                Vector2 U(Vector2 p) => p * s;

                mb.Quad(P0f, P1f, Q1f, Q0f, U(p0), U(p1), U(q1), U(q0), Vector3.back);       // frente
                mb.Quad(P0b, P1b, Q1b, Q0b, U(p0), U(p1), U(q1), U(q0), Vector3.forward);    // trás

                float al = Vector2.Distance(p0, p1);
                Vector3 inN = -new Vector3(Mathf.Cos((a0 + a1) * 0.5f), Mathf.Sin((a0 + a1) * 0.5f), 0f);
                mb.Quad(P0f, P1f, P1b, P0b, new Vector2(arc * s, 0f), new Vector2((arc + al) * s, 0f), new Vector2((arc + al) * s, depth * s), new Vector2(arc * s, depth * s), inN);
                arc += al;

                Vector2 e = q1 - q0;
                float bl = e.magnitude;
                if (bl > 1e-4f)
                {
                    Vector3 outN = new Vector3(e.y, -e.x, 0f).normalized;
                    mb.Quad(Q0f, Q1f, Q1b, Q0b, new Vector2(border * s, 0f), new Vector2((border + bl) * s, 0f), new Vector2((border + bl) * s, depth * s), new Vector2(border * s, depth * s), outN);
                    border += bl;
                }
            }
            // faces de baixo, que pousam nos capitéis
            mb.Quad(new Vector3(radius, 0f, -hd), new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd), new Vector3(radius, 0f, hd),
                    Vector2.zero, new Vector2((hw - radius) * s, 0f), new Vector2((hw - radius) * s, depth * s), new Vector2(0f, depth * s), Vector3.down);
            mb.Quad(new Vector3(-radius, 0f, -hd), new Vector3(-hw, 0f, -hd), new Vector3(-hw, 0f, hd), new Vector3(-radius, 0f, hd),
                    Vector2.zero, new Vector2((hw - radius) * s, 0f), new Vector2((hw - radius) * s, depth * s), new Vector2(0f, depth * s), Vector3.down);
            var mesh = Own(mb.Build(k));
            meshes[k] = mesh;
            return mesh;
        }

        public Mesh QuadMesh()
        {
            const string k = "quad";
            if (meshes.TryGetValue(k, out var cached) && cached != null) return cached;
            var mb = new MeshBuilder();
            mb.Quad(new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), Vector3.back);
            var mesh = Own(mb.Build(k));
            meshes[k] = mesh;
            return mesh;
        }
    }
}
