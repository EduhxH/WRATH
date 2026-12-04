using UnityEngine;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Enemies
{
    /// <summary>
    /// PILAR DE LUZ (ataque em área do anjo): um círculo luminoso aparece no chão e se preenche do centro para a
    /// borda; um fio de luz desce do céu como aviso. Quando o círculo enche, um feixe vertical cai do céu e fere
    /// quem estiver dentro (em qualquer altura). Depois fica um anel de choque que se espalha e some.
    /// </summary>
    public class JudgementPillar : MonoBehaviour
    {
        const float BeamHeight = 60f;
        const float StrikeDuration = 0.45f;
        const float DamageWindow = 0.22f;

        float radius, delay, damage;
        GameObject owner;
        AngelPalette pal;
        float age;
        bool struck, hitPlayer;
        MeshRenderer ring, fill, guide, core, glow;
        Light beamLight;

        public float Delay => delay;

        public static JudgementPillar Spawn(Vector3 groundPos, float radius, float delay, float damage, GameObject owner)
            => Spawn(groundPos, radius, delay, damage, owner, AngelPalette.Holy);

        public static JudgementPillar Spawn(Vector3 groundPos, float radius, float delay, float damage, GameObject owner, AngelPalette pal)
        {
            var go = new GameObject("PillarOfLight");
            go.transform.position = groundPos;
            var p = go.AddComponent<JudgementPillar>();
            p.radius = radius; p.delay = Mathf.Max(0.05f, delay); p.damage = damage; p.owner = owner; p.pal = pal;

            p.ring = AngelFX.MeshObject("Ring", AngelFX.Annulus, WrathMaterials.HolyGlow, go.transform);
            p.ring.transform.localPosition = Vector3.up * 0.05f;
            p.ring.transform.localScale = Vector3.one * radius;
            p.fill = AngelFX.MeshObject("Fill", AngelFX.Disc, WrathMaterials.HolyGlow, go.transform);
            p.fill.transform.localPosition = Vector3.up * 0.04f;
            p.fill.transform.localScale = Vector3.zero;
            p.guide = AngelFX.MeshObject("Guide", AngelFX.Column, WrathMaterials.HolyGlow, go.transform);
            p.guide.transform.localScale = new Vector3(0.05f, BeamHeight, 0.05f);
            p.core = AngelFX.MeshObject("BeamCore", AngelFX.Column, WrathMaterials.HolyGlow, go.transform);
            p.glow = AngelFX.MeshObject("BeamGlow", AngelFX.Column, WrathMaterials.HolyGlow, go.transform);
            p.core.enabled = false;
            p.glow.enabled = false;

            p.beamLight = AngelFX.PointLight(go.transform, Vector3.up * 1.5f, pal.Glow, radius * 5f, 0f);
            p.UpdateTelegraph(0f);
            // aviso que cresce enquanto o círculo enche e termina quando o feixe cai
            Sfx.Play("boss/angel_pillar_mark", groundPos, range: 45f, fitTo: p.delay, maxInstances: 4, priority: 60, minInterval: 0.05f);
            return p;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (!struck)
            {
                UpdateTelegraph(Mathf.Clamp01(age / delay));
                if (age >= delay) Strike();
                return;
            }

            float s = age - delay;
            float drop = Mathf.Clamp01(s / 0.06f);                               // o feixe desce do céu
            float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - 0.08f) / (StrikeDuration - 0.08f)));
            float h = BeamHeight * drop;
            core.transform.localPosition = Vector3.up * (BeamHeight - h);
            core.transform.localScale = new Vector3(radius * 0.3f * w, h, radius * 0.3f * w);
            glow.transform.localPosition = core.transform.localPosition;
            glow.transform.localScale = new Vector3(radius * (0.85f + s * 0.4f), h, radius * (0.85f + s * 0.4f));
            AngelFX.SetColor(core, AngelPalette.WithAlpha(pal.Core * 0.6f, 0.85f * w));
            AngelFX.SetColor(glow, AngelPalette.WithAlpha(pal.Glow, 0.14f * w));

            // anel de choque que se espalha
            float k = Mathf.Clamp01(s / StrikeDuration);
            ring.transform.localScale = Vector3.one * radius * (1f + k * 1.6f);
            AngelFX.SetColor(ring, AngelPalette.WithAlpha(pal.Glow, 0.9f * (1f - k)));
            beamLight.intensity = 14f * w;

            if (s < DamageWindow) TryHit();
            if (s >= StrikeDuration + 0.05f) Destroy(gameObject);
        }

        void UpdateTelegraph(float k)
        {
            float ease = 1f - (1f - k) * (1f - k);
            float pulse = 1f + Mathf.Sin(age * 28f) * 0.05f * k;
            fill.transform.localScale = new Vector3(radius * ease, 1f, radius * ease);
            AngelFX.SetColor(fill, AngelPalette.WithAlpha(pal.Telegraph, 0.08f + 0.3f * k));
            ring.transform.localScale = Vector3.one * radius * pulse;
            AngelFX.SetColor(ring, AngelPalette.WithAlpha(pal.Telegraph * (1.2f + k), 0.65f + 0.35f * k));
            float gw = 0.03f + 0.13f * k;
            guide.transform.localScale = new Vector3(gw, BeamHeight, gw);
            AngelFX.SetColor(guide, AngelPalette.WithAlpha(pal.Glow, 0.06f + 0.35f * k * k));
            beamLight.intensity = k * 2.5f;
            if (Random.value < 0.35f) AngelFX.RingBurst(transform.position, radius * ease, 1, pal.Glow, 1.5f, 0f, 0.12f, 0.4f);
        }

        void Strike()
        {
            struck = true;
            fill.enabled = false;
            guide.enabled = false;
            core.enabled = true;
            glow.enabled = true;
            Vector3 pos = transform.position;
            AngelFX.Flash(pos + Vector3.up * 0.5f, radius * 1.2f, pal.Glow, 0.18f, 0f);
            AngelFX.Burst(pos + Vector3.up * 0.2f, Vector3.up, 26, pal.Glow, 4f, 14f, 0.55f, 0.08f, 0.28f, 0.3f, 0.9f, radius * 0.6f);
            AngelFX.RingBurst(pos, radius, 22, pal.Fire, 1.5f, 6f, 0.2f, 0.45f);
            GoreSystem.Dust(pos, radius * 0.7f);
            Sfx.Play("boss/angel_pillar_strike", pos, range: 70f, maxInstances: 4, priority: 30, minInterval: 0.05f);
            TryHit();

            var p = WrathPlayer.Instance;
            if (p != null)
            {
                float dist = Vector3.Distance(p.transform.position, pos);
                p.Camera.AddTrauma(Mathf.Clamp01(1f - dist / 25f) * 0.35f);
            }
        }

        void TryHit()
        {
            if (hitPlayer) return;
            var p = WrathPlayer.Instance;
            if (p == null || p.Health.IsDead) return;
            Vector3 d = p.transform.position - transform.position;
            float vertical = d.y;
            d.y = 0f;
            if (d.magnitude > radius + 0.35f || vertical < -1.5f) return;
            hitPlayer = true;
            p.Health.TakeDamage(new DamageInfo(damage, p.Center, Vector3.up + d.normalized * 0.3f, DamageType.Projectile, owner, false, 12f, "pillar_of_light"));
        }
    }
}
