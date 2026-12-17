using UnityEngine;
using Wrath.Core;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// Aviso de que um goblin vai nascer ali (eles são pequenos e passavam despercebidos):
    ///   • um pilar vermelho alto (visível de qualquer ponto da arena) e um círculo no chão que se fecha até o ponto;
    ///   • um som que sobe; no fim o goblin sai da terra com flash, terra voando e um estalo;
    ///   • o pilar fica mais 1,2 s e some (dá para ver para onde ir).
    /// Vermelho de propósito: o dourado é dos pilares do Anjo, que machucam; este não machuca.
    /// Uso: GoblinSpawnBeacon.Create(pos, segundos, () => GoblinWarrior.Spawn(...)).
    /// </summary>
    public class GoblinSpawnBeacon : MonoBehaviour
    {
        public static readonly Color Red = new Color(1f, 0.22f, 0.12f);
        const float Linger = 1.2f;

        System.Action spawn;
        float warn, t;
        bool spawned;
        float height;
        MeshRenderer pillar, core, ring;
        Light glow;

        public static GoblinSpawnBeacon Create(Vector3 groundPos, float warnSeconds, System.Action spawn, bool big = false)
        {
            var go = new GameObject("Goblin Spawn Beacon");
            go.transform.position = groundPos;
            var b = go.AddComponent<GoblinSpawnBeacon>();
            b.spawn = spawn;
            b.warn = warnSeconds;
            b.height = big ? 40f : 28f;
            b.pillar = AngelFX.MeshObject("Pillar", AngelFX.Column, WrathMaterials.HolyGlow, go.transform);
            b.core = AngelFX.MeshObject("Core", AngelFX.Column, WrathMaterials.HolyGlow, go.transform);
            b.ring = AngelFX.MeshObject("Ring", AngelFX.ThinAnnulus, WrathMaterials.HolyGlow, go.transform);
            b.ring.transform.localPosition = Vector3.up * 0.06f;
            b.glow = AngelFX.PointLight(go.transform, Vector3.up * 1.5f, Red, 9f, 0f);
            Sfx.Play("boss/angel_pillar_charge", groundPos, 0.8f, 1.35f, 90f, fitTo: warnSeconds, maxInstances: 6, priority: 60, minInterval: 0f);
            return b;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (!spawned && t >= warn) Emerge();

            float k = Mathf.Clamp01(t / warn);
            float grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.35f), 3f);           // o pilar sobe rápido
            float fade = spawned ? Mathf.Clamp01(1f - (t - warn) / Linger) : 1f;
            float flicker = 0.8f + 0.2f * Mathf.Sin(t * 30f);
            float w = Mathf.Lerp(0.35f, 0.75f, k) * (spawned ? 1f + (t - warn) * 0.6f : 1f);

            pillar.transform.localScale = new Vector3(w, height * grow, w);
            AngelFX.SetColor(pillar, AngelPalette.WithAlpha(Red * 2f, 0.35f * fade * flicker));
            core.transform.localScale = new Vector3(w * 0.3f, height * grow, w * 0.3f);
            AngelFX.SetColor(core, AngelPalette.WithAlpha(new Color(1f, 0.75f, 0.6f) * 2.5f, 0.8f * fade));

            // o círculo se fecha até o ponto exato do nascimento
            ring.transform.localScale = Vector3.one * (spawned ? 0.9f + (t - warn) * 4f : Mathf.Lerp(3.2f, 0.9f, k * k));
            ring.transform.localRotation = Quaternion.Euler(0f, t * 120f, 0f);
            AngelFX.SetColor(ring, AngelPalette.WithAlpha(Red * 2f, 0.9f * fade));

            glow.intensity = (spawned ? 6f : 2f + 4f * k) * fade * flicker;

            if (!spawned && Random.value < Time.deltaTime * 12f)
                AngelFX.Converge(transform.position + Vector3.up * 0.6f, 1.6f, 1, Red, 0.4f, 0.1f);

            if (spawned && t >= warn + Linger) Destroy(gameObject);
        }

        void Emerge()
        {
            spawned = true;
            Vector3 p = transform.position;
            AngelFX.Flash(p + Vector3.up * 0.8f, 2f, Red, 0.3f, 10f);
            AngelFX.Burst(p + Vector3.up * 0.2f, Vector3.up, 22, new Color(0.35f, 0.27f, 0.2f), 3f, 8f, 0.9f, 0.08f, 0.22f, 0.4f, 0.9f, 0.4f);
            AngelFX.RingBurst(p + Vector3.up * 0.1f, 0.6f, 24, Red, 1.5f, 5f, 0.14f, 0.5f);
            Sfx.Play("weapons/impact_stone", p, 1f, 0.8f, 60f, maxInstances: 6, priority: 70, minInterval: 0f);
            Sfx.Play("enemies/husk_growl", p, 0.8f, 1.5f, 60f, maxInstances: 4, priority: 80, minInterval: 0.05f);
            spawn?.Invoke();
            spawn = null;
        }
    }
}
