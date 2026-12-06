using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// O Ossário se monta (4,2 s, no lugar da antiga subida do chão):
    ///   0,0 s  um círculo dourado se abre no chão, o chão treme, ossos (espinhos) saem da terra e giram num redemoinho;
    ///   0,5 s  as partes do corpo saem da terra onde estavam os cadáveres e voam até o lugar, uma a uma:
    ///          pelve, pernas, tronco, braços e por último a cabeça (cada chegada: estalo, poeira de osso, tremor);
    ///   3,0 s  o redemoinho é sugado para o peito aberto;
    ///   3,4 s  os olhos acendem, a auréola aparece, ele abre os braços e ruge (flash, onda de poeira, tremor forte).
    /// Tudo em espaço de mundo depois do Animate() do Ossário, então funciona com qualquer hierarquia de nós.
    /// </summary>
    public class OssuaryAssembly
    {
        public const float Duration = 4.2f;
        const float Ignite = 3.4f, Flight = 0.55f, SuckStart = 3.0f, SuckTime = 0.4f;

        class Part
        {
            public Transform node;
            public Vector3 restLocal;
            public Quaternion restLocalRot;
            public float launch;
            public Vector3 from;
            public Quaternion spin;
            public float arc;
            public int depth;
            public bool landed;
        }

        class Shard
        {
            public Transform t;
            public float angle, radius, height, speed, rise, size;
            public Vector3 spinAxis;
        }

        readonly Transform owner;
        readonly GoblinRig rig;
        readonly Transform halo;
        readonly List<Part> parts = new List<Part>();
        readonly List<Shard> shards = new List<Shard>();
        readonly Transform fxRoot;
        readonly MeshRenderer glyph, glyphInner;
        float t;
        bool ignited, sucked, finished;
        Vector3 haloScale = Vector3.one;

        public bool Ignited => ignited;

        public OssuaryAssembly(Transform owner, GoblinRig rig, Transform halo, IReadOnlyList<Vector3> corpses)
        {
            this.owner = owner;
            this.rig = rig;
            this.halo = halo;
            if (halo != null) { haloScale = halo.localScale; halo.localScale = Vector3.zero; }

            Vector3 c = owner.position;
            var piles = new List<Vector3>();
            if (corpses != null) foreach (var p in corpses) piles.Add(new Vector3(p.x, c.y, p.z));
            if (piles.Count == 0)
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI * 2f / 3f + Random.value;
                    piles.Add(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4f);
                }

            // ordem de chegada: de baixo para cima, a cabeça por último
            AddPart(rig.Pelvis, 0.5f, piles, 0);
            AddPart(rig.LegL, 0.9f, piles, 1);
            AddPart(rig.LegR, 1.1f, piles, 2);
            AddPart(rig.Spine, 1.5f, piles, 3);
            AddPart(rig.ArmL, 1.9f, piles, 4);
            AddPart(rig.ArmR, 2.1f, piles, 5);
            AddPart(rig.Head, 2.6f, piles, 6);
            parts.Sort((a, b) => a.depth.CompareTo(b.depth));   // pais antes dos filhos

            fxRoot = new GameObject("Ossuary Assembly FX").transform;
            fxRoot.position = c;

            glyph = AngelFX.MeshObject("Glyph", AngelFX.ThinAnnulus, WrathMaterials.HolyGlow, fxRoot);
            glyph.transform.localPosition = Vector3.up * 0.05f;
            glyphInner = AngelFX.MeshObject("Glyph Inner", AngelFX.Annulus, WrathMaterials.HolyGlow, fxRoot);
            glyphInner.transform.localPosition = Vector3.up * 0.06f;

            int n = 26;
            for (int i = 0; i < n; i++)
            {
                var r = AngelFX.MeshObject("Bone Shard", i % 3 == 0 ? AngelFX.Octahedron : AngelFX.Spike, WrathMaterials.Bone, fxRoot);
                var s = new Shard
                {
                    t = r.transform,
                    angle = Random.value * Mathf.PI * 2f,
                    radius = Random.Range(2.2f, 5f),
                    height = Random.Range(0.4f, 3.4f),
                    speed = Random.Range(1.6f, 2.8f) * (Random.value < 0.15f ? -1f : 1f),
                    rise = Random.Range(0.1f, 0.9f),
                    size = Random.Range(0.12f, 0.32f),
                    spinAxis = Random.onUnitSphere,
                };
                s.t.localScale = Vector3.zero;
                shards.Add(s);
            }

            Sfx.Play("boss/angel_summon", c, 1f, 0.55f, 70f, maxInstances: 1, priority: 20);
            Sfx.Play("boss/angel_judgement_charge", c, 0.9f, 0.5f, 70f, follow: owner, fitTo: Ignite, maxInstances: 1, priority: 25);
            AngelFX.RingBurst(c + Vector3.up * 0.1f, 4.5f, 40, GoblinRig.Gold, 3f, -3f, 0.18f, 0.7f);
        }

        void AddPart(Transform node, float launch, List<Vector3> piles, int order)
        {
            if (node == null) return;
            Vector3 pile = piles[order % piles.Count];
            Vector2 j = Random.insideUnitCircle * 0.8f;
            parts.Add(new Part
            {
                node = node,
                restLocal = node.localPosition,
                restLocalRot = node.localRotation,
                launch = launch,
                from = pile + new Vector3(j.x, -0.7f, j.y),   // começa enterrada no monte de cadáveres
                spin = Random.rotationUniform,
                arc = Random.Range(1.5f, 3f),
                depth = Depth(node),
            });
        }

        int Depth(Transform n)
        {
            int d = 0;
            for (var p = n; p != null && p != owner; p = p.parent) d++;
            return d;
        }

        /// <summary>Avança o tempo. true quando acabou.</summary>
        public bool Tick(float dt)
        {
            if (finished) return true;
            t += dt;
            Vector3 c = owner.position;
            Vector3 chest = c + Vector3.up * 1.9f;

            // tremor contínuo que cresce até a ignição
            if (!ignited) Trauma(dt * Mathf.Lerp(0.25f, 0.6f, t / Ignite));

            // círculo no chão: abre, gira, pulsa
            float open = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.6f), 3f);
            float fade = t < Ignite ? 1f : Mathf.Clamp01(1f - (t - Ignite) / (Duration - Ignite));
            float pulse = 0.75f + 0.25f * Mathf.Sin(t * 14f);
            glyph.transform.localScale = new Vector3(1f, 1f, 1f) * (4.6f * open + (ignited ? (t - Ignite) * 6f : 0f));
            glyph.transform.localRotation = Quaternion.Euler(0f, t * 40f, 0f);
            AngelFX.SetColor(glyph, AngelPalette.WithAlpha(GoblinRig.Gold * 2.5f, 0.9f * fade * pulse));
            glyphInner.transform.localScale = Vector3.one * (2.2f * open * (0.9f + 0.1f * Mathf.Sin(t * 9f)));
            glyphInner.transform.localRotation = Quaternion.Euler(0f, -t * 70f, 0f);
            AngelFX.SetColor(glyphInner, AngelPalette.WithAlpha(GoblinRig.Gold * 1.5f, 0.5f * fade));

            // faíscas sendo puxadas para o centro
            if (!ignited && Random.value < dt * 30f) AngelFX.Converge(chest, 3.5f, 2, GoblinRig.Gold, 0.6f, 0.12f);

            UpdateShards(dt, c, chest);

            if (!ignited && t >= Ignite) DoIgnite(c, chest);
            if (t >= Duration)
            {
                finished = true;
                Object.Destroy(fxRoot.gameObject);
                if (halo != null) halo.localScale = haloScale;
                return true;
            }
            return false;
        }

        void UpdateShards(float dt, Vector3 c, Vector3 chest)
        {
            if (sucked) return;
            float suck = Mathf.Clamp01((t - SuckStart) / SuckTime);
            float appear = Mathf.Clamp01(t / 0.5f);
            foreach (var s in shards)
            {
                s.angle += s.speed * dt * (1f + t * 0.6f);   // o redemoinho acelera
                float radius = s.radius * Mathf.Lerp(1f, 0.55f, t / SuckStart);
                float h = Mathf.Lerp(-0.5f, s.height, Mathf.Clamp01((t - s.rise * 0.4f) / 0.6f)) + Mathf.Sin(t * 3f + s.angle) * 0.25f;
                Vector3 orbit = c + new Vector3(Mathf.Cos(s.angle) * radius, h, Mathf.Sin(s.angle) * radius);
                float e = suck * suck * suck;
                s.t.position = Vector3.Lerp(orbit, chest, e);
                s.t.rotation = Quaternion.AngleAxis(t * 500f, s.spinAxis);
                s.t.localScale = Vector3.one * s.size * appear * (1f - e * 0.7f);
            }
            if (suck >= 1f)
            {
                sucked = true;
                foreach (var s in shards) Object.Destroy(s.t.gameObject);
                shards.Clear();
                AngelFX.Burst(chest, Vector3.up, 30, GoblinRig.Gold, 2f, 7f, 1f, 0.06f, 0.2f, 0.2f, 0.5f);
                Sfx.Play("gore/gib_burst", chest, 0.9f, 0.6f, 50f, maxInstances: 2, priority: 40);
            }
        }

        void DoIgnite(Vector3 c, Vector3 chest)
        {
            ignited = true;
            Sfx.Play("boss/angel_judgement_shatter", chest, 1f, 0.6f, 80f, maxInstances: 1, priority: 20);
            Sfx.Play("enemies/husk_growl", chest, 1.2f, 0.42f, 80f, follow: owner, maxInstances: 2, priority: 20);
            Sfx.Play("player/slam_impact", c, 1f, 0.6f, 60f, maxInstances: 2, priority: 30);
            AngelFX.Flash(chest, 5f, GoblinRig.Gold, 0.6f, 16f);
            AngelFX.RingBurst(c + Vector3.up * 0.15f, 1.2f, 60, new Color(0.85f, 0.78f, 0.65f), 1.5f, 9f, 0.3f, 0.8f);
            AngelFX.Burst(c + Vector3.up * 0.3f, Vector3.up, 40, new Color(0.8f, 0.74f, 0.62f), 3f, 10f, 1.2f, 0.08f, 0.25f, 0.4f, 1f, 1.2f);
            Trauma(0.65f);
            GameEvents.RaiseBigMessage("OSSUARY", "KILL THE THURIFER FIRST");
        }

        /// <summary>Chamar depois do Animate(): sobrescreve posição/rotação das partes que ainda voam, olhos e auréola.</summary>
        public void Apply()
        {
            if (finished) return;
            foreach (var p in parts)
            {
                if (p.node == null) continue;
                // o voo mexe na posição do nó: volta ao lugar de descanso antes de calcular (o Animate só gira os nós,
                // e a pelve ele nem gira)
                p.node.localPosition = p.restLocal;
                if (p.node == rig.Pelvis) p.node.localRotation = p.restLocalRot;
                Vector3 restPos = p.node.position;
                Quaternion restRot = p.node.rotation;
                float k = Mathf.Clamp01((t - p.launch) / Flight);
                if (k >= 1f)
                {
                    if (!p.landed) Land(p, restPos);
                    continue;
                }
                // antes do voo: tremendo enterrada; no voo: acelera em arco (chega batendo)
                float e = k * k * k;
                Vector3 from = p.from + (k <= 0f ? Random.insideUnitSphere * 0.04f : Vector3.zero)
                             + Vector3.up * Mathf.Clamp01((t - p.launch + 0.4f) / 0.4f) * 0.6f;   // sobe da terra antes de voar
                Vector3 pos = Vector3.Lerp(from, restPos, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * p.arc;
                p.node.SetPositionAndRotation(pos, Quaternion.Slerp(p.spin, restRot, e) * Quaternion.AngleAxis((1f - e) * 720f, Vector3.up));
            }

            // ruge: braços abertos, peito para trás
            float roar = ignited ? Mathf.Sin(Mathf.Clamp01((t - Ignite) / (Duration - Ignite)) * Mathf.PI) : 0f;
            if (roar > 0f)
            {
                Add(rig.ArmL, -110f * roar, 0f, 35f * roar);
                Add(rig.ArmR, -110f * roar, 0f, -35f * roar);
                Add(rig.Spine, -22f * roar, 0f, 0f);
                Add(rig.Head, -30f * roar, 0f, 0f);
            }

            float eyes = ignited ? Mathf.Lerp(5f, 2f, (t - Ignite) / (Duration - Ignite)) : 0f;
            rig.SetEyes(eyes, GoblinRig.Gold);
            if (halo != null)
            {
                float hk = ignited ? Mathf.Clamp01((t - Ignite) / 0.35f) : 0f;
                float pop = hk < 1f ? hk * (1f + 0.3f * Mathf.Sin(hk * Mathf.PI)) : 1f;
                halo.localScale = haloScale * pop;
            }
        }

        static void Add(Transform n, float pitch, float yaw, float roll)
        {
            if (n != null) n.localRotation *= Quaternion.Euler(pitch, yaw, roll);
        }

        void Land(Part p, Vector3 at)
        {
            p.landed = true;
            Sfx.Play("weapons/impact_stone", at, 1f, 0.55f, 50f, maxInstances: 4, priority: 60, minInterval: 0f);
            Sfx.Play("gore/gib_bounce", at, 0.8f, 0.7f, 40f, maxInstances: 4, priority: 80, minInterval: 0f);
            AngelFX.Flash(at, 1.1f, GoblinRig.Gold, 0.2f, 5f);
            AngelFX.Burst(at, Vector3.up, 14, new Color(0.82f, 0.76f, 0.64f), 1.5f, 5f, 1.5f, 0.05f, 0.16f, 0.3f, 0.7f, 0.3f);
            Trauma(p.node == rig.Head ? 0.3f : 0.15f);
        }

        void Trauma(float amount)
        {
            var player = WrathPlayer.Instance;
            if (player == null || player.Camera == null) return;
            float d = Vector3.Distance(player.transform.position, owner.position);
            player.Camera.AddTrauma(amount * Mathf.Clamp01(1f - d / 35f));
        }
    }
}
