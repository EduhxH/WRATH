using System.Collections.Generic;
using UnityEngine;
using Wrath.Enemies;

namespace Wrath.Act3
{
    /// <summary>
    /// Chuva de meteoros (módulos 12 a 30, ~35-90% da fuga): o anjo arremessa pedras do céu. Cada uma marca o chão com
    /// um anel dourado 1,4 s antes do impacto (o anel fecha até o tamanho do impacto e pisca mais rápido). Mira onde o
    /// jogador vai estar: a faixa dele (60%) ou outra. Intervalo 3,4 s → 1,7 s ao longo do trecho.
    /// Justo por construção: nunca perto de uma fileira (±4,5 m) ou de um perigo novo (±6 m), nunca num buraco, nunca
    /// dois anéis a menos de 6 m (sempre sobram faixas livres). Pular na hora do impacto também escapa (pés acima de 1,6 m).
    /// </summary>
    public class MeteorStrikeSpawner : MonoBehaviour
    {
        public const int FirstChunk = 12, LastChunk = 30;
        public const float Warning = 1.4f, ImpactRadius = 1.25f;
        public float intervalStart = 3.4f, intervalEnd = 1.7f;

        class Meteor
        {
            public Transform root, rock;
            public MeshRenderer ring, fill, rockR, glow;
            public Vector3 impact, from;
            public float t;
            public bool landed;
        }

        readonly List<Meteor> live = new List<Meteor>();
        readonly Stack<Meteor> pool = new Stack<Meteor>();
        ChaseRunner runner;
        ChunkSpawner spawner;
        float timer = 2f;
        bool stopped;

        public void Init(ChaseRunner r, ChunkSpawner s)
        {
            runner = r;
            spawner = s;
            timer = 2f;
            stopped = false;
        }

        /// <summary>A porta do templo (ou o fim): some com tudo e não cai mais nada.</summary>
        public void Stop()
        {
            stopped = true;
            for (int i = live.Count - 1; i >= 0; i--) Release(i);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (runner == null || spawner == null || dt <= 0f) return;
            for (int i = live.Count - 1; i >= 0; i--) TickMeteor(i, dt);
            if (stopped || !runner.Running || runner.Caught) return;
            int index = Mathf.FloorToInt(runner.FeetPosition.z / spawner.ChunkLength);
            if (index < FirstChunk || index > LastChunk) return;
            timer -= dt;
            if (timer > 0f) return;
            float k = Mathf.InverseLerp(FirstChunk, LastChunk, index);
            timer = TrySpawn() ? Mathf.Lerp(intervalStart, intervalEnd, k) * Random.Range(0.85f, 1.15f) : 0.3f;
        }

        bool TrySpawn()
        {
            var t = runner.Tuning;
            float v = Mathf.Max(runner.ForwardSpeed, 8f);
            float z = runner.FeetPosition.z + v * Warning;
            if (z > spawner.DoorZ - 50f) return false;
            int playerLane = Mathf.Clamp(Mathf.RoundToInt(runner.FeetPosition.x / t.laneWidth), -1, 1);
            int first = Random.value < 0.6f ? playerLane : Random.Range(-1, 2);
            for (int n = 0; n < 3; n++)
            {
                int lane = (first + 1 + n) % 3 - 1;
                if (!Clear(z, lane)) continue;
                Spawn(new Vector3(t.LaneX(lane), 0f, z));
                return true;
            }
            return false;
        }

        bool Clear(float z, int lane)
        {
            if (!spawner.LaneSolidAt(lane, z) || !spawner.LaneSolidAt(lane, z - 1.5f) || !spawner.LaneSolidAt(lane, z + 1.5f)) return false;
            foreach (var m in live) if (Mathf.Abs(m.impact.z - z) < 6f) return false;
            foreach (var c in spawner.Active)
            {
                if (c == null || c.EndZ < z - 40f || c.StartZ > z + 40f) continue;
                foreach (var o in c.obstacles)
                    if (o != null && o.NearZ - 4.5f < z && o.FarZ + 4.5f > z) return false;
                foreach (var h in c.hazards)
                {
                    if (h == null || !h.isActiveAndEnabled) continue;
                    bool sweep = h.kind == HazardKind.SweepLaser;
                    float near = sweep ? c.StartZ - 16f : h.NearZ;
                    float far = sweep ? c.EndZ : h.FarZ;
                    if (z > near - 6f && z < far + 6f) return false;
                }
            }
            return true;
        }

        void Spawn(Vector3 impact)
        {
            var m = pool.Count > 0 ? pool.Pop() : Build();
            m.impact = impact;
            m.from = impact + new Vector3(Random.Range(-10f, 10f), 42f, Random.Range(10f, 22f));
            m.t = 0f;
            m.landed = false;
            m.root.position = impact;
            m.rockR.enabled = m.glow.enabled = true;
            m.rock.position = m.from;
            m.root.gameObject.SetActive(true);
            live.Add(m);
            ChaseAudio.At(ChaseSfx.Whoosh, m.from, 0.8f, 0.55f);
        }

        Meteor Build()
        {
            var m = new Meteor();
            m.root = new GameObject("Meteor").transform;
            m.root.SetParent(transform, false);
            m.ring = HazardKit.Glow("Ring", AngelFX.Annulus, m.root, new Vector3(0f, 0.05f, 0f), Vector3.one);
            m.fill = HazardKit.Glow("Fill", AngelFX.Disc, m.root, new Vector3(0f, 0.04f, 0f), Vector3.one * ImpactRadius);
            m.rockR = HazardKit.Rock("Rock", m.root, Vector3.zero, 0.9f, true);
            m.rock = m.rockR.transform;
            m.glow = HazardKit.Glow("Glow", AngelFX.Sphere, m.rock, Vector3.zero, Vector3.one * 1.7f);
            return m;
        }

        void TickMeteor(int i, float dt)
        {
            var m = live[i];
            m.t += dt;
            if (!m.landed)
            {
                float k = Mathf.Clamp01(m.t / Warning);
                float blink = 0.75f + 0.25f * Mathf.Sin(m.t * Mathf.Lerp(8f, 30f, k));
                m.ring.transform.localScale = Vector3.one * Mathf.Lerp(2.8f, ImpactRadius, k * k);
                AngelFX.SetColor(m.ring, HazardKit.WithAlpha(HazardKit.Gold, (0.5f + 0.7f * k) * blink));
                AngelFX.SetColor(m.fill, HazardKit.WithAlpha(HazardKit.Gold, 0.12f * k));
                AngelFX.SetColor(m.glow, HazardKit.WithAlpha(HazardKit.Gold, 0.3f));
                m.rock.position = Vector3.Lerp(m.from, m.impact, k * k);
                m.rock.rotation = Quaternion.Euler(m.t * 300f, m.t * 170f, 0f);
                if (k >= 1f) Land(m);
                return;
            }
            float f = Mathf.Clamp01((m.t - Warning) / 0.35f);
            m.ring.transform.localScale = Vector3.one * Mathf.Lerp(ImpactRadius, ImpactRadius * 2.4f, f);
            AngelFX.SetColor(m.ring, HazardKit.WithAlpha(HazardKit.Gold, 1.5f * (1f - f)));
            AngelFX.SetColor(m.fill, HazardKit.WithAlpha(HazardKit.Gold, 0.2f * (1f - f)));
            if (f >= 1f) Release(i);
        }

        void Land(Meteor m)
        {
            m.landed = true;
            m.rockR.enabled = m.glow.enabled = false;
            Vector3 p = m.impact;
            ChaseFx.Dust(p, Vector3.up, 14, TempleKit.DustColor, 4f, 1f, 1f);
            ChaseFx.Shards(p, Vector3.up, 12, 8f, TempleKit.ShardColor, 0.16f);
            AngelFX.Burst(p + Vector3.up * 0.3f, Vector3.up, 24, AngelPalette.Holy.Glow, 3f, 11f, 1f);
            ChaseAudio.At(ChaseSfx.StoneBurst, p, 1f, 0.75f);
            Vector3 feet = runner.FeetPosition;
            float dx = feet.x - p.x, dz = feet.z - p.z;
            float near = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dz * dz) / 14f);
            if (near > 0f) runner.AddTrauma(0.3f * near);
            float reach = ImpactRadius + runner.Radius;
            if (Mathf.Abs(dx) < reach && Mathf.Abs(dz) < reach && feet.y < 1.6f)
                runner.HitObstacle(null, p + Vector3.up);
        }

        void Release(int i)
        {
            var m = live[i];
            live.RemoveAt(i);
            if (m.root != null) m.root.gameObject.SetActive(false);
            pool.Push(m);
        }
    }
}
