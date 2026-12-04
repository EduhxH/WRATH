using UnityEngine;
using Wrath.Enemies;

namespace Wrath.Act3
{
    /// <summary>
    /// Os dois portais do fim da fuga (70-100%):
    ///  - LowGravity: um anel de luz no começo do módulo. Ao acordar, as lajes de z 8 a 24 caem (um vão de 16 m nas três
    ///    faixas). Passar pelo anel dá ~2,6 s de gravidade ×0,32: o pulo vira ~28 m e ~5 m de altura. Duas pedras flutuam
    ///    na altura do arco do pulo (faixas diferentes, sobra uma livre): desviar no ar (A/D). Caiu no vão: tropeço e a luz
    ///    devolve para cima.
    ///  - Invert: um arco de orbes. Atravessar vira o mundo: a câmera gira 180° e A/D e o mouse espelham (ChaseRunner.SetInverted).
    ///    O caminho vira o "teto" até o templo. É ilusão de câmera: a física continua a mesma (pulo, gravidade, colisão).
    /// </summary>
    public class GravityFlipZone : ChaseHazard
    {
        public const float GateZ = 0f, GapStart = 8f, GapEnd = 24f;
        public const float LowGravityScale = 0.32f, LowGravitySeconds = 2.6f;
        const float RockRadius = 1.15f;

        MeshRenderer ring, fill;
        MeshRenderer[] rocks, rockHalos, orbs;
        Vector3[] rockHome;
        float fade, spin, dropTimer;
        int dropCursor;
        bool passedGate;

        bool IsInvert => kind == HazardKind.Invert;
        float GateWorldZ => transform.position.z + GateZ;
        public override float NearZ => GateWorldZ - 1f;
        public override float FarZ => IsInvert ? GateWorldZ + 1f : transform.position.z + GapEnd;
        protected override float WakeLead => IsInvert ? 4f : 5f;

        public static GravityFlipZone Create(HazardKind kind, Transform parent)
        {
            var h = HazardKit.Root<GravityFlipZone>("Hazard_" + kind, kind, parent);
            var t = h.transform;
            float radius = HalfWidth + 1.2f;
            h.ring = HazardKit.Glow("Ring", AngelFX.Annulus, t, new Vector3(0f, radius * 0.62f, GateZ), Vector3.one * radius, new Vector3(90f, 0f, 0f));
            h.fill = HazardKit.Glow("Fill", AngelFX.Disc, t, new Vector3(0f, radius * 0.62f, GateZ), Vector3.one * radius, new Vector3(90f, 0f, 0f));
            if (kind == HazardKind.Invert)
            {
                h.orbs = new MeshRenderer[8];
                for (int i = 0; i < h.orbs.Length; i++) h.orbs[i] = HazardKit.Orb("Orb" + i, t, Vector3.zero, 0.26f);
            }
            else
            {
                h.rocks = new MeshRenderer[2];
                h.rockHalos = new MeshRenderer[2];
                h.rockHome = new Vector3[2];
                for (int i = 0; i < 2; i++)
                {
                    h.rocks[i] = HazardKit.Rock("Rock" + i, t, Vector3.zero, RockRadius, i == 1);
                    h.rockHalos[i] = HazardKit.Glow("RockHalo" + i, AngelFX.ThinAnnulus, h.rocks[i].transform, Vector3.zero, Vector3.one * 1.45f, new Vector3(90f, 0f, 0f));
                }
            }
            return h;
        }

        protected override void ResetHazard()
        {
            fade = 0f;
            spin = 0f;
            dropTimer = 0f;
            dropCursor = 0;
            passedGate = false;
            if (rocks != null)
            {
                // param = (faixa da pedra A + 1) + 3 × (faixa da pedra B + 1)
                int a = Mathf.Clamp(Param % 3, 0, 2) - 1, b = Mathf.Clamp(Param / 3, 0, 2) - 1;
                var tuning = Runner != null ? Runner.Tuning : null;
                float lw = tuning != null ? tuning.laneWidth : 2.4f;
                rockHome[0] = new Vector3(a * lw, 3.4f, 12f);
                rockHome[1] = new Vector3(b * lw, 4.4f, 19f);
                for (int i = 0; i < 2; i++) rocks[i].transform.localPosition = rockHome[i];
            }
            Show(false);
        }

        void Show(bool on)
        {
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) r.enabled = on;
        }

        protected override void Wake()
        {
            Show(true);
            Vector3 p = new Vector3(0f, 3f, GateWorldZ);
            ChaseAudio.At(ChaseSfx.Swell, p, 0.8f, IsInvert ? 0.7f : 1.25f);
            if (!IsInvert) ChaseAudio.At(ChaseSfx.Rumble, new Vector3(0f, -1f, transform.position.z + 16f), 1f, 0.6f);
        }

        protected override void Tick(float dt, ChaseRunner r)
        {
            fade = Mathf.MoveTowards(fade, passedGate ? 0f : 1f, dt / (passedGate ? 0.6f : 0.8f));
            spin += dt * (IsInvert ? 70f : 25f);
            float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);
            Color c = IsInvert ? HazardKit.Gold : HazardKit.Pale;
            SetColor(ring, HazardKit.WithAlpha(c, 0.9f * fade * pulse));
            SetColor(fill, HazardKit.WithAlpha(c, 0.06f * fade));
            ring.transform.localRotation = Quaternion.Euler(90f, spin, 0f);

            if (IsInvert) TickOrbs();
            else TickGap(dt, r);

            // passou pelo portal
            if (!passedGate && r.FrontZ >= GateWorldZ)
            {
                passedGate = true;
                Vector3 p = new Vector3(0f, 3f, GateWorldZ + 2f);
                AngelFX.Flash(p, 6f, AngelPalette.Holy.Glow, 0.35f, 10f);
                if (IsInvert)
                {
                    r.SetInverted(true);
                    ChaseAudio.Play2D(ChaseSfx.Swell, 1f, 0.6f);
                    ChaseAudio.Thunder(true, 0.6f);
                    r.AddTrauma(0.35f);
                }
                else
                {
                    r.ApplyLowGravity(LowGravitySeconds, LowGravityScale);
                    ChaseAudio.Play2D(ChaseSfx.Swell, 0.9f, 1.4f);
                }
                RaiseTriggered();
            }
        }

        void TickOrbs()
        {
            float radius = (HalfWidth + 1.2f) * 0.92f;
            Vector3 center = new Vector3(0f, (HalfWidth + 1.2f) * 0.62f, GateZ);
            for (int i = 0; i < orbs.Length; i++)
            {
                float a = (spin + i * 45f) * Mathf.Deg2Rad;
                orbs[i].transform.localPosition = center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                orbs[i].transform.localScale = Vector3.one * 0.26f * Mathf.Max(0.05f, fade);
            }
        }

        void TickGap(float dt, ChaseRunner r)
        {
            // o chão do vão cai em ondas (de perto para longe) logo que o portal acorda
            var chunk = Chunk;
            if (chunk != null && chunk.Tiles != null && dropCursor < chunk.Tiles.Count)
            {
                dropTimer += dt;
                while (dropCursor < chunk.Tiles.Count && dropTimer >= dropCursor * 0.012f)
                {
                    var t = chunk.Tiles[dropCursor++];
                    if (t == null || t.kind == PathTile.Kind.Prop) continue;
                    if (t.NearZ >= GapStart - 0.01f && t.FarZ <= GapEnd + 0.01f) t.Drop(true);
                }
            }

            // pedras flutuando: balançam devagar
            for (int i = 0; i < rocks.Length; i++)
            {
                var tr = rocks[i].transform;
                tr.localPosition = rockHome[i] + new Vector3(0f, Mathf.Sin(Time.time * 1.3f + i * 2f) * 0.35f, 0f);
                tr.localRotation = Quaternion.Euler(spin * 0.7f + i * 40f, spin * (i == 0 ? 1f : -1f), 0f);
                rockHalos[i].transform.rotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, spin * 2f, 0f);
                SetColor(rockHalos[i], HazardKit.WithAlpha(HazardKit.Pale, 0.5f * Mathf.Max(fade, 0.4f)));
            }

            if (hitDone && r.FeetPosition.y > -1f) return;
            Vector3 feet = r.FeetPosition;
            float lz = feet.z - transform.position.z;

            // pedra: esfera × cápsula (segmento vertical do corpo)
            if (!hitDone)
                for (int i = 0; i < rocks.Length; i++)
                {
                    Vector3 c = rocks[i].transform.position;
                    float rad = r.Radius;
                    float y = Mathf.Clamp(c.y, feet.y + rad, feet.y + Mathf.Max(rad, r.Height - rad));
                    Vector3 closest = new Vector3(feet.x, y, feet.z);
                    if ((closest - c).sqrMagnitude < (RockRadius * 0.9f + rad) * (RockRadius * 0.9f + rad))
                    {
                        HitPlayer(r, Vector3.Lerp(closest, c, 0.5f));
                        ChaseFx.Shards(c, Vector3.back, 10, 6f, TempleKit.ShardColor, 0.14f);
                        return;
                    }
                }

            // caiu no vão: tropeço (uma vez) e a luz devolve para cima, flutuando
            if (lz > GapStart - 1f && lz < GapEnd + 1f && feet.y < -1.2f)
            {
                if (!hitDone) HitPlayer(r, feet);
                r.ApplyLowGravity(1.8f, LowGravityScale);
                r.RescueFromHole();
            }
        }
    }
}
