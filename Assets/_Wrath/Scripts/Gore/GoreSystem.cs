using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Gore
{
    /// <summary>
    /// Sangue, gibs, manchas e poeira — tudo gerado por código (sem prefabs).
    /// O sangue também CURA o jogador se ele estiver perto (BloodHealRadius): lute de perto ou morra.
    /// Criado sob demanda. Use as funções estáticas: GoreSystem.Blood(...), GoreSystem.Explode(...), etc.
    /// </summary>
    public class GoreSystem : MonoBehaviour
    {
        /// <summary>Multiplicador global de gore (1 = normal, 2 = absurdo).</summary>
        public static float GoreMultiplier = 1.5f;
        public static float BloodHealRadius = 6f;
        public static int MaxDecals = 220;
        public static int MaxGibs = 160;

        static GoreSystem instance;

        [Header("Gibs extras (ex.: gib1-3.mdl do LibreQuake)")]
        [Tooltip("Preenchido pelo menu WRATH > Criar Arena Demo quando os .mdl estão no projeto. Vazio = só primitivas.")]
        public Mesh[] extraGibMeshes = new Mesh[0];
        public Material[] extraGibMaterials = new Material[0];
        [Range(0f, 1f)] public float extraGibShare = 0.5f;

        ParticleSystem bloodPS;
        ParticleSystem sparkPS;
        readonly List<Transform> decals = new List<Transform>();
        int decalCursor;
        readonly List<Gib> gibs = new List<Gib>();
        int gibCursor;
        Mesh quadMesh;
        Mesh cubeMesh, sphereMesh, capsuleMesh;

        static readonly Color BloodDark = new Color(0.25f, 0f, 0f);
        static readonly Color BloodBright = new Color(0.75f, 0.02f, 0.03f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        static GoreSystem I
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[GoreSystem]");
                    instance = go.AddComponent<GoreSystem>();
                }
                return instance;
            }
        }

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            bloodPS = MakeParticles("Blood", WrathMaterials.Get(WrathMaterials.Blood), 6000, 2.4f, true);
            sparkPS = MakeParticles("Sparks", WrathMaterials.Get(WrathMaterials.Spark), 1500, 1.2f, true);
            quadMesh = BuildQuad();
            cubeMesh = PrimitiveMesh(PrimitiveType.Cube);
            sphereMesh = PrimitiveMesh(PrimitiveType.Sphere);
            capsuleMesh = PrimitiveMesh(PrimitiveType.Capsule);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>Jorra sangue. amount ~ dano causado. healAmount = cura se o jogador estiver perto.</summary>
        public static void Blood(Vector3 pos, Vector3 dir, float amount, float healAmount)
        {
            if (amount >= 14f) Sfx.Play("gore/blood_spray", pos, Mathf.Clamp01(0.4f + amount / 80f), range: 30f, maxInstances: 3, priority: 180, minInterval: 0.06f);
            var g = I;
            int count = Mathf.Clamp(Mathf.RoundToInt(amount * 0.9f * GoreMultiplier), 5, 220);
            Vector3 d = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.up;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 v = (d + Random.insideUnitSphere * 0.95f + Vector3.up * 0.35f).normalized * Random.Range(2.5f, 13f);
                ep.position = pos + Random.insideUnitSphere * 0.15f;
                ep.velocity = v;
                ep.startSize = Random.Range(0.05f, 0.22f);
                ep.startLifetime = Random.Range(0.5f, 1.6f);
                ep.startColor = Color.Lerp(BloodDark, BloodBright, Random.value);
                g.bloodPS.Emit(ep, 1);
            }

            int splats = Mathf.Clamp(Mathf.RoundToInt(amount / 12f * GoreMultiplier), 1, 8);
            for (int i = 0; i < splats; i++)
            {
                Vector3 rd = (d * 0.4f + Random.insideUnitSphere + Vector3.down * 0.9f).normalized;
                if (SurfaceHit(pos, rd, 7f, out RaycastHit hit))
                    Splat(hit.point, hit.normal, Random.Range(0.5f, 1.6f) * Mathf.Lerp(0.8f, 1.6f, Mathf.Clamp01(amount / 60f)));
            }

            if (healAmount > 0f) TryHeal(pos, healAmount);
        }

        /// <summary>Explosão de carne: gibs + muito sangue + manchas em volta. Use na morte dos inimigos.</summary>
        public static void Explode(Vector3 pos, float size, int gibCount)
        {
            Sfx.Play("gore/gib_burst", pos, Mathf.Clamp01(0.7f + 0.15f * size), range: 50f, maxInstances: 3, priority: 50);
            int n = Mathf.RoundToInt(gibCount * GoreMultiplier);
            Gibs(pos, n, 9f * Mathf.Sqrt(size), size);
            for (int i = 0; i < 4; i++)
                Blood(pos + Random.insideUnitSphere * 0.5f * size, Random.onUnitSphere + Vector3.up, 45f * size, 0f);
            // anel de manchas no chão
            for (int i = 0; i < 10; i++)
            {
                Vector3 off = Random.insideUnitCircle * 4f * size;
                Vector3 origin = pos + new Vector3(off.x, 1.5f, off.y);
                if (SurfaceHit(origin, Vector3.down, 12f, out RaycastHit hit))
                    Splat(hit.point, hit.normal, Random.Range(1f, 2.6f) * size);
            }
        }

        static readonly RaycastHit[] SurfaceHits = new RaycastHit[16];

        /// <summary>A primeira superfície visível no raio onde uma mancha pode ficar. Pula corpos (o inimigo que morre
        /// ainda tem colisor neste quadro: a mancha do Ossário ficava no ar, em cima dele) e colisores invisíveis
        /// marcados com NoDecals (as paredes invisíveis atrás da cascata: a mancha ficava em pé na frente da água).</summary>
        static bool SurfaceHit(Vector3 origin, Vector3 dir, float dist, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(origin, dir, SurfaceHits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = SurfaceHits[i];
                if (h.distance >= bestD || h.collider is CharacterController || h.collider.GetComponentInParent<IDamageable>() != null
                    || h.collider.GetComponent<NoDecals>() != null) continue;
                best = h; bestD = h.distance;
            }
            return bestD < float.MaxValue;
        }

        public static void Gibs(Vector3 pos, int count, float force, float scale = 1f)
        {
            var g = I;
            for (int i = 0; i < count; i++)
            {
                var gib = g.NextGib();
                Vector3 vel = (Random.insideUnitSphere + Vector3.up * 0.9f).normalized * Random.Range(force * 0.35f, force);
                gib.Launch(pos + Random.insideUnitSphere * 0.4f * scale, vel, Random.Range(0.12f, 0.4f) * scale);
            }
        }

        public static void Sparks(Vector3 pos, Vector3 normal, int count, Color color)
        {
            var g = I;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = pos;
                ep.velocity = (normal + Random.insideUnitSphere * 0.8f).normalized * Random.Range(4f, 14f);
                ep.startSize = Random.Range(0.03f, 0.08f);
                ep.startLifetime = Random.Range(0.15f, 0.45f);
                ep.startColor = color;
                g.sparkPS.Emit(ep, 1);
            }
        }

        public static void Sparks(Vector3 pos, Vector3 normal, int count) => Sparks(pos, normal, count, new Color(1f, 0.75f, 0.35f));

        /// <summary>Anel de poeira/destroços (slam, aterrissagem pesada, impacto do boss).</summary>
        public static void Dust(Vector3 pos, float size)
        {
            var g = I;
            var ep = new ParticleSystem.EmitParams();
            int n = Mathf.RoundToInt(30 * size);
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a));
                ep.position = pos + dir * 0.4f + Vector3.up * 0.1f;
                ep.velocity = dir * Random.Range(5f, 11f) * Mathf.Sqrt(size) + Vector3.up * Random.Range(0.5f, 3f);
                ep.startSize = Random.Range(0.1f, 0.3f);
                ep.startLifetime = Random.Range(0.3f, 0.7f);
                float s = Random.Range(0.25f, 0.45f);
                ep.startColor = new Color(s, s * 0.9f, s * 0.85f);
                g.bloodPS.Emit(ep, 1);
            }
        }

        /// <summary>Uma mancha de sangue numa superfície.</summary>
        public static void Splat(Vector3 point, Vector3 normal, float size)
        {
            var g = I;
            Transform t;
            if (g.decals.Count < MaxDecals)
            {
                var go = new GameObject("BloodDecal");
                go.transform.SetParent(g.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = g.quadMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = WrathMaterials.Get(WrathMaterials.BloodDecal);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                t = go.transform;
                g.decals.Add(t);
            }
            else
            {
                t = g.decals[g.decalCursor];
                g.decalCursor = (g.decalCursor + 1) % g.decals.Count;
            }
            float offset = 0.01f + 0.002f * (g.decals.IndexOf(t) % 6);
            t.position = point + normal * offset;
            t.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            t.localScale = Vector3.one * size;
            t.gameObject.SetActive(true);
        }

        // =====================================================================
        // Interno
        // =====================================================================

        static void TryHeal(Vector3 pos, float amount)
        {
            var p = Player.WrathPlayer.Instance;
            if (p == null || p.Health == null || p.Health.IsDead) return;
            float dist = Vector3.Distance(p.Center, pos);
            if (dist > BloodHealRadius) return;
            float falloff = dist < BloodHealRadius * 0.5f ? 1f : 0.6f;
            p.Health.Heal(amount * falloff);

            // gotas voando até o jogador (feedback visual da cura)
            var g = I;
            var ep = new ParticleSystem.EmitParams();
            Vector3 target = p.EyePosition + p.transform.forward * 0.6f + Vector3.down * 0.4f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 start = pos + Random.insideUnitSphere * 0.3f;
                float life = Random.Range(0.2f, 0.3f);
                ep.position = start;
                // compensa a gravidade das partículas (gravityModifier 2.4) para chegar no alvo
                ep.velocity = (target - start) / life + Vector3.up * (-Physics.gravity.y * 2.4f * 0.5f * life);
                ep.startSize = Random.Range(0.08f, 0.16f);
                ep.startLifetime = life;
                ep.startColor = BloodBright;
                g.bloodPS.Emit(ep, 1);
            }
        }

        Gib NextGib()
        {
            if (gibs.Count < MaxGibs)
            {
                var extra = PickExtraGib(gibs.Count, out var extraMat);
                var gib = Gib.Create(transform, cubeMesh, sphereMesh, capsuleMesh, gibs.Count, extra, extraMat);
                gibs.Add(gib);
                return gib;
            }
            var reuse = gibs[gibCursor];
            gibCursor = (gibCursor + 1) % gibs.Count;
            return reuse;
        }

        /// <summary>Parte do pool (extraGibShare) usa as malhas extras, distribuídas de forma intercalada.</summary>
        Mesh PickExtraGib(int index, out Material material)
        {
            material = null;
            if (extraGibMeshes == null || extraGibMeshes.Length == 0 || extraGibShare <= 0f) return null;
            if ((index * 0.618034f) % 1f >= extraGibShare) return null;
            int k = index % extraGibMeshes.Length;
            if (extraGibMeshes[k] == null) return null;
            if (extraGibMaterials != null && k < extraGibMaterials.Length) material = extraGibMaterials[k];
            return extraGibMeshes[k];
        }

        ParticleSystem MakeParticles(string name, Material mat, int max, float gravity, bool collide)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = 0.1f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.enabled = true;

            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));

            if (collide)
            {
                var col = ps.collision;
                col.enabled = true;
                col.type = ParticleSystemCollisionType.World;
                col.mode = ParticleSystemCollisionMode.Collision3D;
                col.dampen = 0.7f;
                col.bounce = 0.05f;
                col.lifetimeLoss = 0.4f;
                col.quality = ParticleSystemCollisionQuality.Medium;
                col.collidesWith = Physics.DefaultRaycastLayers;
                col.radiusScale = 0.5f;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            ps.Play();
            return ps;
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "WRATH_DecalQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.RecalculateBounds();
            return m;
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var tmp = GameObject.CreatePrimitive(type);
            var mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return mesh;
        }
    }
}
