using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Gore;

namespace Wrath.Enemies
{
    /// <summary>
    /// Cristal que alimenta o JULGAMENTO DIVINO (um fio de luz liga o cristal à esfera). Quebre todos antes da
    /// carga terminar e o ataque é cancelado (o anjo cai atordoado). Só o jogador fere os cristais.
    /// </summary>
    public class JudgementCrystal : MonoBehaviour, IDamageable
    {
        public static readonly List<JudgementCrystal> Active = new List<JudgementCrystal>();

        float health;
        bool dead;
        Transform visual;
        MeshRenderer shell;
        Light glow;
        LineRenderer tether;
        Transform orb;
        AngelPalette pal;
        Vector3 basePos;
        float t, flashUntil, spawnAge;

        public bool IsDead => dead;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active.Clear();

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        public static JudgementCrystal Spawn(Vector3 pos, float health, Transform orb, AngelPalette pal)
        {
            var go = new GameObject("JudgementCrystal");
            go.transform.position = pos;
            var c = go.AddComponent<JudgementCrystal>();
            c.health = health; c.orb = orb; c.pal = pal; c.basePos = pos; c.t = Random.value * 10f;

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.95f;

            c.visual = new GameObject("Visual").transform;
            c.visual.SetParent(go.transform, false);
            var body = AngelFX.MeshObject("Body", AngelFX.Octahedron, WrathMaterials.Crystal, c.visual);
            body.transform.localScale = new Vector3(0.75f, 1.25f, 0.75f);
            body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            c.shell = AngelFX.MeshObject("Shell", AngelFX.Octahedron, WrathMaterials.HolyGlow, c.visual);
            c.shell.transform.localScale = new Vector3(1.05f, 1.6f, 1.05f);
            c.glow = AngelFX.PointLight(go.transform, Vector3.zero, pal.Glow, 9f, 3f);

            var lg = new GameObject("Tether");
            lg.transform.SetParent(go.transform, false);
            c.tether = lg.AddComponent<LineRenderer>();
            c.tether.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyGlow);
            c.tether.positionCount = 2;
            c.tether.widthMultiplier = 0.08f;
            c.tether.startColor = AngelPalette.WithAlpha(pal.Glow, 0.8f);
            c.tether.endColor = AngelPalette.WithAlpha(pal.Core, 0.5f);
            c.tether.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            AngelFX.Burst(pos, Vector3.up, 30, pal.Glow, 3f, 10f);
            AngelFX.Flash(pos, 1.6f, pal.Core, 0.25f, 6f);
            return c;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            spawnAge += dt;
            float appear = Mathf.Clamp01(spawnAge / 0.35f);
            transform.position = basePos + Vector3.up * Mathf.Sin(t * 1.8f) * 0.35f;
            visual.localScale = Vector3.one * appear;
            visual.localRotation = Quaternion.Euler(0f, t * 90f, Mathf.Sin(t * 1.3f) * 10f);

            bool flash = Time.time < flashUntil;
            AngelFX.SetColor(shell, AngelPalette.WithAlpha(flash ? pal.Core * 2f : pal.Glow, flash ? 0.9f : 0.22f + Mathf.Sin(t * 6f) * 0.06f));
            glow.intensity = flash ? 9f : 2.5f + Mathf.Sin(t * 6f) * 0.6f;

            if (orb != null)
            {
                tether.enabled = true;
                tether.SetPosition(0, transform.position);
                tether.SetPosition(1, orb.position);
                tether.widthMultiplier = 0.05f + Mathf.PerlinNoise(t * 12f, 0f) * 0.1f;
                if (Random.value < 0.25f) AngelFX.Burst(Vector3.Lerp(transform.position, orb.position, Random.value), Vector3.up, 1, pal.Glow, 0.5f, 2f);
            }
            else tether.enabled = false;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (dead || !info.FromPlayer) return;
            health -= Mathf.Max(0f, info.Amount);
            flashUntil = Time.time + 0.06f;
            GoreSystem.Sparks(info.Point, -info.Direction, 10, AngelPalette.Ldr(pal.Glow));
            GameEvents.RaiseHitConfirmed();
            if (health <= 0f) Shatter();
        }

        void Shatter()
        {
            dead = true;
            Vector3 pos = transform.position;
            Sfx.Play("boss/angel_judgement_shatter", pos, range: 70f, priority: 30);
            AngelFX.Flash(pos, 3f, pal.Core, 0.3f, 12f);
            AngelFX.Burst(pos, Vector3.up, 45, pal.Glow, 5f, 18f, 1f, 0.1f, 0.35f, 0.4f, 1f);
            for (int i = 0; i < 6; i++) GroundSpike.Spawn(pos, Random.rotation, new Vector3(0.3f, Random.Range(0.6f, 1.1f), 0.3f), pal.Core);
            GameEvents.RaiseStyle("SHATTERED", 150);
            Destroy(gameObject);
        }

        /// <summary>O ataque terminou sem que o cristal fosse quebrado: some sem recompensa.</summary>
        public void Dissolve()
        {
            if (dead) return;
            dead = true;
            AngelFX.Burst(transform.position, Vector3.up, 15, pal.Glow, 1f, 5f);
            Destroy(gameObject);
        }
    }
}
