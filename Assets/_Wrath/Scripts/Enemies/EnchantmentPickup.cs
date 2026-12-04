using UnityEngine;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;
using Wrath.Weapons;

namespace Wrath.Enemies
{
    /// <summary>Relíquia que o anjo deixa ao morrer. Encosta para encantar a Espada do Éden.</summary>
    public class EnchantmentPickup : MonoBehaviour
    {
        public SwordEnchantment enchantment = SwordEnchantment.HaloFragment();
        public float pickupRadius = 2f;

        Transform gem;
        Vector3 basePos;
        float t;

        public static EnchantmentPickup Spawn(Vector3 position, SwordEnchantment e)
        {
            var go = new GameObject("Relic_" + e.name);
            go.transform.position = position;
            var p = go.AddComponent<EnchantmentPickup>();
            p.enchantment = e;
            return p;
        }

        void Start()
        {
            basePos = transform.position;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            g.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
            g.GetComponent<Renderer>().sharedMaterial = WrathMaterials.Get(WrathMaterials.Relic);
            gem = g.transform;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.localPosition = new Vector3(0f, 15f, 0f);
            beam.transform.localScale = new Vector3(0.25f, 15f, 0.25f);
            var br = beam.GetComponent<Renderer>();
            br.sharedMaterial = WrathMaterials.Get(WrathMaterials.Beam);
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.type = LightType.Point;
            l.color = enchantment.color;
            l.range = 8f;
            l.intensity = 4f;
            l.shadows = LightShadows.None;
        }

        void Update()
        {
            t += Time.deltaTime;
            transform.position = basePos + Vector3.up * Mathf.Sin(t * 2f) * 0.2f;
            if (gem != null) gem.localRotation = Quaternion.Euler(45f, t * 120f, 45f);

            var p = WrathPlayer.Instance;
            if (p == null || p.Health.IsDead) return;
            if (Vector3.Distance(p.Center, transform.position) > pickupRadius) return;

            var sword = p.Weapons != null ? p.Weapons.Sword : null;
            if (sword != null) sword.AddEnchantment(enchantment);
            else GameEvents.RaiseEnchantmentGained(enchantment);

            p.Health.Heal(100f);
            p.Health.RestoreHardDamage(100f);
            GameEvents.RaiseStyle("RELIC CLAIMED", 500);
            GameEvents.RaiseBigMessage("RELIC: " + enchantment.name, enchantment.description);
            Sfx.Play2D("boss/angel_teleport", 1f, 1.2f, pitchJitter: 0f, priority: 10);   // brilho da relíquia
            GoreSystem.Sparks(transform.position, Vector3.up, 40, enchantment.color);
            Destroy(gameObject);
        }
    }
}
