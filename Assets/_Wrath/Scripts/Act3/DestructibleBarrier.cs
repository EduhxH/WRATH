using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;

namespace Wrath.Act3
{
    /// <summary>
    /// Selo de luz: parede dourada translúcida de beira a beira com um orbe no meio. Um tiro no orbe (qualquer arma)
    /// quebra a parede; atravessar com ela inteira é um tropeço (e ela quebra junto, para não prender o jogador).
    /// Acorda ~5,5 s antes do jogador chegar (70-90 m): a parede sobe da fenda e o orbe acende, dá tempo de mirar correndo.
    /// O orbe tem um SphereCollider na camada Default (os raycasts das armas acertam) e não colide com o jogador.
    /// </summary>
    public class DestructibleBarrier : ChaseHazard, IDamageable
    {
        public const float OrbY = 3.1f, OrbRadius = 0.7f, WallHeight = 4.6f;
        /// <summary>Raio do colisor do orbe em relação ao visual (mirar correndo é difícil: um pouco de folga).</summary>
        const float HitScale = 1.5f;

        MeshRenderer wall, edge, orb, halo;
        SphereCollider orbCol;
        float rise, breakT, spin;
        bool broken;

        public bool IsDead => broken || !IsAwake;
        protected override float WakeLead => 5.5f;
        public override float NearZ => transform.position.z - 0.3f;
        public override float FarZ => transform.position.z + 0.3f;

        public static DestructibleBarrier Create(Transform parent)
        {
            var b = HazardKit.Root<DestructibleBarrier>("Hazard_Barrier", HazardKind.Barrier, parent);
            float w = 2f * HalfWidth + 0.8f;
            var t = b.transform;
            b.wall = HazardKit.Glow("Wall", AngelFX.Quad, t, new Vector3(0f, WallHeight * 0.5f, 0f), new Vector3(w, WallHeight, 1f));
            b.edge = HazardKit.Glow("Edge", AngelFX.Quad, t, new Vector3(0f, 0.08f, 0f), new Vector3(w, 0.16f, 1f));
            b.halo = HazardKit.Glow("Halo", AngelFX.ThinAnnulus, t, new Vector3(0f, OrbY, -0.05f), Vector3.one * (OrbRadius * 1.9f), new Vector3(90f, 0f, 0f));
            b.orb = HazardKit.Orb("Orb", t, new Vector3(0f, OrbY, 0f), OrbRadius);
            b.orbCol = b.orb.gameObject.AddComponent<SphereCollider>();
            b.orbCol.radius = HitScale;
            return b;
        }

        protected override void ResetHazard()
        {
            broken = false;
            rise = 0f;
            breakT = 0f;
            Show(false);
            if (orbCol != null) orbCol.enabled = false;
        }

        void Show(bool on)
        {
            if (wall == null) return;
            wall.enabled = edge.enabled = orb.enabled = halo.enabled = on;
        }

        protected override void Wake()
        {
            Show(true);
            orbCol.enabled = true;
            var r = Runner;
            if (r != null && r.Controller != null) Physics.IgnoreCollision(r.Controller, orbCol, true);   // pulando embaixo não bate a cabeça
            Vector3 p = transform.position + Vector3.up * OrbY;
            ChaseAudio.At(ChaseSfx.Swell, p, 0.7f, 1.35f);
            AngelFX.RingBurst(new Vector3(0f, 0.2f, transform.position.z), HalfWidth, 18, AngelPalette.Holy.Glow, 4f, 0.5f, 0.2f, 0.6f);
        }

        public void TakeDamage(DamageInfo info)
        {
            if (broken || !IsAwake) return;
            Break(info.Point, true);
        }

        void Break(Vector3 point, bool shot)
        {
            if (broken) return;
            broken = true;
            breakT = 0f;
            orbCol.enabled = false;
            Vector3 p = orb.transform.position;
            AngelFX.Burst(p, Vector3.back, 36, AngelPalette.Holy.Glow, 4f, 14f, 1f);
            AngelFX.Flash(p, 3.5f, AngelPalette.Holy.Glow, 0.25f, 8f);
            ChaseFx.Shards(new Vector3(0f, 2f, transform.position.z), Vector3.back, 14, 7f, new Color(1f, 0.86f, 0.55f), 0.12f, new Vector3(HalfWidth, 1.8f, 0.1f));
            ChaseAudio.At(ChaseSfx.Glass, p, 1f, shot ? 1.15f : 0.8f);
            if (shot)
            {
                ChaseAudio.Play2D(ChaseSfx.Ring, 0.45f, 1.5f);
                Runner?.Cam?.Kick(2f);
                RaiseTriggered();
            }
        }

        protected override void Tick(float dt, ChaseRunner r)
        {
            spin += dt * 90f;
            if (!broken)
            {
                rise = Mathf.MoveTowards(rise, 1f, dt / 0.7f);
                float e = EaseOut(rise);
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
                wall.transform.localScale = new Vector3(wall.transform.localScale.x, WallHeight * e, 1f);
                wall.transform.localPosition = new Vector3(0f, WallHeight * e * 0.5f, 0f);
                SetColor(wall, HazardKit.WithAlpha(HazardKit.Gold, 0.11f * e * pulse));
                SetColor(edge, HazardKit.WithAlpha(HazardKit.Gold, 0.9f * e));
                SetColor(halo, HazardKit.WithAlpha(HazardKit.Gold, 0.7f * e * pulse));
                orb.transform.localScale = Vector3.one * OrbRadius * (0.2f + 0.8f * e) * (0.94f + 0.06f * Mathf.Sin(Time.time * 9f));
                halo.transform.localRotation = Quaternion.Euler(90f, spin, 0f);

                // chegou na parede com ela inteira: tropeço, e a parede quebra
                if (!hitDone && r.FrontZ >= transform.position.z - 0.1f && r.FrontZ < transform.position.z + 2f)
                {
                    Vector3 hit = new Vector3(r.FeetPosition.x, r.FeetPosition.y + 1.2f, transform.position.z);
                    HitPlayer(r, hit);
                    Break(hit, false);
                }
                return;
            }

            // quebrado: a parede some em 0,35 s, o orbe estoura
            breakT += dt;
            float k = Mathf.Clamp01(breakT / 0.35f);
            SetColor(wall, HazardKit.WithAlpha(HazardKit.Gold, 0.35f * (1f - k)));
            SetColor(edge, HazardKit.WithAlpha(HazardKit.Gold, 0.9f * (1f - k)));
            SetColor(halo, HazardKit.WithAlpha(HazardKit.Gold, 1.2f * (1f - k)));
            halo.transform.localScale = Vector3.one * OrbRadius * (1.9f + 3f * k);
            orb.transform.localScale = Vector3.one * OrbRadius * Mathf.Max(0f, 1f - k * 3f);
            if (k >= 1f) Show(false);
        }
    }
}
