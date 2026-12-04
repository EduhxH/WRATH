using UnityEngine;
using Wrath.Enemies;

namespace Wrath.Act3
{
    /// <summary>
    /// Feixes de beira a beira (não dá para trocar de faixa: tem que pular ou deslizar):
    ///  - StoneBeam: viga de mármore suspensa por luz, de 1,2 a 2,0 m. Só passa deslizando (CTRL; a cápsula fica com 0,9 m).
    ///  - LaserLow: laser dourado a 0,45 m. Pular (deslizando ainda bate).
    ///  - LaserHigh: laser a 1,3 m. Deslizar, ou pular no tempo certo (os pés passam de 1,37 m só perto do topo do pulo).
    ///  - SweepLaser: um laser (param 0 = baixo, 1 = alto) que acende parado e depois vem na direção do jogador a 7 m/s.
    /// Acorda ~4,5 s antes: os postes acendem e o feixe pisca (aviso) antes de ficar sólido.
    /// A batida é analítica: o plano do feixe cruza o corpo do jogador com a altura sobrepondo a faixa perigosa.
    /// </summary>
    public class SweepingLaserHazard : ChaseHazard
    {
        public const float LowY = 0.45f, HighY = 1.3f, LaserHalf = 0.07f;
        public const float BeamBottom = 1.2f, BeamTop = 2.0f, BeamDepth = 0.7f;
        public const float SweepSpeed = 7f, SweepRange = 34f, WarmTime = 0.6f;

        Transform mover;
        MeshRenderer coreV, coreH, glow, posts, beam, beamGlow, chainL, chainR;
        float y0, y1, halfDepth, beamY;
        float warm, travel, prevRel, drop;
        bool live, passed;

        bool Sweeps => kind == HazardKind.SweepLaser;
        bool IsStone => kind == HazardKind.StoneBeam;
        float CurrentZ => mover != null ? mover.position.z : transform.position.z;
        public override float NearZ => CurrentZ - halfDepth;
        public override float FarZ => CurrentZ + halfDepth;

        public static SweepingLaserHazard Create(HazardKind kind, Transform parent)
        {
            var h = HazardKit.Root<SweepingLaserHazard>("Hazard_" + kind, kind, parent);
            h.mover = new GameObject("Mover").transform;
            h.mover.SetParent(h.transform, false);
            var m = h.mover;
            float w = 2f * HalfWidth + 1.2f;
            float postX = HalfWidth + 0.6f;
            if (kind == HazardKind.StoneBeam)
            {
                // lintel grego flutuando, preso por dois fios de luz; a borda de baixo brilha (a fresta para deslizar)
                h.beam = HazardKit.Stone("Lintel", m, new Vector3(0f, (BeamBottom + BeamTop) * 0.5f, 0f), new Vector3(w, BeamTop - BeamBottom, BeamDepth));
                h.beamGlow = HazardKit.Glow("UnderGlow", AngelFX.Quad, m, new Vector3(0f, BeamBottom - 0.02f, 0f), new Vector3(w, BeamDepth, 1f), new Vector3(90f, 0f, 0f));
                h.chainL = HazardKit.Glow("LightL", AngelFX.Quad, m, new Vector3(-postX + 0.3f, BeamTop + 6f, 0f), new Vector3(0.12f, 12f, 1f));
                h.chainR = HazardKit.Glow("LightR", AngelFX.Quad, m, new Vector3(postX - 0.3f, BeamTop + 6f, 0f), new Vector3(0.12f, 12f, 1f));
                h.halfDepth = BeamDepth * 0.5f;
            }
            else
            {
                h.posts = HazardKit.Stone("Posts", m, new Vector3(-postX, 1.1f, 0f), new Vector3(0.5f, 2.2f, 0.5f));
                var right = HazardKit.Stone("PostR", h.posts.transform, new Vector3(postX, 1.1f, 0f), new Vector3(0.5f, 2.2f, 0.5f));
                right.transform.localPosition = Vector3.zero;
                h.coreV = HazardKit.Glow("Core", AngelFX.Quad, m, Vector3.zero, new Vector3(w, LaserHalf * 2f, 1f));
                h.coreH = HazardKit.Glow("CoreFlat", AngelFX.Quad, m, Vector3.zero, new Vector3(w, LaserHalf * 2f, 1f), new Vector3(90f, 0f, 0f));
                h.glow = HazardKit.Glow("Glow", AngelFX.Quad, m, Vector3.zero, new Vector3(w, 0.6f, 1f));
                h.halfDepth = LaserHalf + 0.05f;
            }
            return h;
        }

        protected override float WakeLead => 4.5f;

        protected override void ResetHazard()
        {
            bool high = kind == HazardKind.LaserHigh || (kind == HazardKind.SweepLaser && Param == 1);
            if (IsStone) { y0 = BeamBottom; y1 = BeamTop; }
            else
            {
                float y = high ? HighY : LowY;
                y0 = y - LaserHalf;
                y1 = y + LaserHalf;
                beamY = y;
                coreV.transform.localPosition = coreH.transform.localPosition = glow.transform.localPosition = new Vector3(0f, y, 0f);
            }
            warm = 0f;
            travel = 0f;
            drop = 0f;
            live = false;
            passed = false;
            prevRel = float.MaxValue;
            mover.localPosition = Vector3.zero;
            SetVisible(false);
        }

        void SetVisible(bool on)
        {
            foreach (var r in mover.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = on;
        }

        protected override void Wake()
        {
            SetVisible(true);
            Vector3 p = new Vector3(0f, IsStone ? BeamBottom : beamY, CurrentZ);
            if (IsStone) ChaseAudio.At(ChaseSfx.Rumble, p + Vector3.up * 6f, 0.8f, 0.8f);
            else ChaseAudio.At(ChaseSfx.Ring, p, 0.6f, 1.7f);
        }

        protected override void Tick(float dt, ChaseRunner r)
        {
            warm += dt;
            float w = Mathf.Clamp01(warm / WarmTime);
            if (IsStone)
            {
                // desce do céu e para com um tranco (poeira)
                float d0 = drop;
                drop = Mathf.Clamp01(warm / 0.9f);
                float e = drop * drop;
                mover.localPosition = new Vector3(0f, (1f - e) * 14f, 0f);
                if (d0 < 1f && drop >= 1f)
                {
                    ChaseFx.Dust(new Vector3(0f, BeamBottom, CurrentZ), Vector3.down, 10, TempleKit.DustColor, 2f, 1f, 0.6f);
                    ChaseAudio.At(ChaseSfx.Thud, new Vector3(0f, BeamTop, CurrentZ), 0.8f, 0.7f);
                }
                float glowA = 0.25f + 0.1f * Mathf.Sin(Time.time * 5f);
                SetColor(beamGlow, HazardKit.WithAlpha(HazardKit.Gold, glowA * w));
                SetColor(chainL, HazardKit.WithAlpha(HazardKit.Pale, 0.35f * w));
                SetColor(chainR, HazardKit.WithAlpha(HazardKit.Pale, 0.35f * w));
                live = drop >= 0.85f;
            }
            else
            {
                // aviso: o feixe pisca fino; depois fica sólido
                bool on = warm >= WarmTime;
                float flicker = on ? 1f : (Mathf.Repeat(warm * 10f, 1f) < 0.5f ? 0.35f : 0.05f);
                float hum = 0.9f + 0.1f * Mathf.Sin(Time.time * 31f);
                SetColor(coreV, HazardKit.WithAlpha(HazardKit.Gold, 1.6f * flicker * hum));
                SetColor(coreH, HazardKit.WithAlpha(HazardKit.Gold, 1.6f * flicker * hum));
                SetColor(glow, HazardKit.WithAlpha(HazardKit.Gold, 0.16f * flicker));
                live = on;
                if (on && Sweeps && travel < SweepRange && !passed)
                {
                    float step = SweepSpeed * dt;
                    travel = Mathf.Min(SweepRange, travel + step);
                    mover.localPosition = new Vector3(0f, 0f, -travel);
                }
            }

            if (passed || hitDone) return;
            // o plano do feixe cruzou o corpo do jogador (ou passou entre dois frames)?
            float rel = CurrentZ - r.FeetPosition.z;
            bool crossing = Mathf.Abs(rel) < r.Radius + halfDepth || (prevRel > 0f && rel <= 0f);
            prevRel = rel;
            if (live && crossing && YOverlap(r, y0, y1))
            {
                Vector3 hit = new Vector3(r.FeetPosition.x, Mathf.Clamp(r.FeetPosition.y + 1f, y0, y1), CurrentZ);
                HitPlayer(r, hit);
                AngelFX.Burst(hit, Vector3.back, 16, AngelPalette.Holy.Glow, 3f, 9f, 1f);
            }
            if (rel < -(r.Radius + halfDepth + 0.5f)) passed = true;
        }
    }
}
