using UnityEngine;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Enemies
{
    /// <summary>
    /// Ataque de área: um círculo vermelho avisa no chão e, após o atraso, um pilar de luz desce do céu.
    /// </summary>
    public class JudgementPillar : MonoBehaviour
    {
        float radius, delay, damage;
        GameObject owner;
        float age;
        bool struck;
        Transform marker, beam;
        Light beamLight;

        public static void Spawn(Vector3 groundPos, float radius, float delay, float damage, GameObject owner)
        {
            var go = new GameObject("JudgementPillar");
            go.transform.position = groundPos;
            var p = go.AddComponent<JudgementPillar>();
            p.radius = radius; p.delay = delay; p.damage = damage; p.owner = owner;

            p.marker = MakeCylinder(go.transform, WrathMaterials.Telegraph, new Vector3(0f, 0.05f, 0f), new Vector3(radius * 2f, 0.02f, radius * 2f));
            p.beam = MakeCylinder(go.transform, WrathMaterials.Beam, new Vector3(0f, 30f, 0f), new Vector3(radius * 1.6f, 30f, radius * 1.6f));
            p.beam.gameObject.SetActive(false);

            var lg = new GameObject("BeamLight");
            lg.transform.SetParent(go.transform, false);
            lg.transform.localPosition = Vector3.up * 2f;
            p.beamLight = lg.AddComponent<Light>();
            p.beamLight.type = LightType.Point;
            p.beamLight.color = new Color(1f, 0.85f, 0.6f);
            p.beamLight.range = radius * 5f;
            p.beamLight.intensity = 0f;
            p.beamLight.shadows = LightShadows.None;
        }

        static Transform MakeCylinder(Transform parent, string mat, Vector3 pos, Vector3 scale)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = pos;
            c.transform.localScale = scale;
            var r = c.GetComponent<Renderer>();
            r.sharedMaterial = WrathMaterials.Get(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return c.transform;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (!struck)
            {
                float k = Mathf.Clamp01(age / delay);
                float pulse = 1f + Mathf.Sin(age * 30f) * 0.04f * k;
                marker.localScale = new Vector3(radius * 2f * Mathf.Lerp(0.3f, 1f, k) * pulse, 0.02f, radius * 2f * Mathf.Lerp(0.3f, 1f, k) * pulse);
                beamLight.intensity = k * 2f;
                if (age >= delay) Strike();
            }
            else
            {
                float s = age - delay;
                float w = Mathf.Lerp(1f, 0f, s / 0.35f);
                beam.localScale = new Vector3(radius * 1.6f * w, 30f, radius * 1.6f * w);
                beamLight.intensity = 12f * w;
                if (s >= 0.4f) Destroy(gameObject);
            }
        }

        void Strike()
        {
            struck = true;
            marker.gameObject.SetActive(false);
            beam.gameObject.SetActive(true);
            GoreSystem.Dust(transform.position, 2f);
            GoreSystem.Sparks(transform.position + Vector3.up * 0.2f, Vector3.up, 30, new Color(1f, 0.9f, 0.6f));

            var p = WrathPlayer.Instance;
            if (p == null) return;
            Vector3 d = p.transform.position - transform.position;
            float vertical = d.y;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist <= radius && vertical < 12f)
            {
                p.Health.TakeDamage(new DamageInfo(damage, p.Center, Vector3.up + d.normalized * 0.3f, DamageType.Projectile, owner, false, 14f, "judgement"));
            }
            p.Camera.AddTrauma(Mathf.Clamp01(1f - dist / 25f) * 0.4f);
        }
    }
}
