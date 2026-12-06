using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Combat
{
    /// <summary>Explosões: dano em área com queda por distância, empurrão (rocket jump!) e efeito visual.</summary>
    public static class Explosion
    {
        static readonly IDamageable[] Buffer = new IDamageable[48];
        static readonly Collider[] RbBuffer = new Collider[96];

        public static void Create(Vector3 pos, float radius, float damage, GameObject source, bool fromPlayer, float knockback = 22f, string weaponId = "explosion")
        {
            Sfx.Play("weapons/explosion", pos, Mathf.Clamp(0.55f + radius / 10f, 0.6f, 1f), range: 70f, maxInstances: 3, priority: 20, minInterval: 0.02f);
            ExplosionVisual.Spawn(pos, radius);
            GoreSystem.Sparks(pos, Vector3.up, 30, new Color(1f, 0.6f, 0.2f));
            GoreSystem.Dust(pos, radius * 0.4f);

            int n = DamageUtil.OverlapDamageables(pos, radius, Buffer);
            for (int i = 0; i < n; i++)
            {
                var d = Buffer[i];
                if (d == null || d.IsDead) continue;

                if (d is PlayerHealth ph)
                {
                    var p = ph.GetComponent<WrathPlayer>();
                    Vector3 c = p != null ? p.Center : ph.transform.position;
                    float t = 1f - Mathf.Clamp01(Vector3.Distance(c, pos) / radius);
                    Vector3 dir = (c - pos);
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.up;
                    dir.Normalize();
                    dir.y += 0.35f;
                    if (p != null) p.Motor.AddImpulse(dir.normalized * knockback * (0.45f + 0.55f * t));
                    float dmg = fromPlayer ? Mathf.Min(damage * 0.2f * t, 12f) : damage * (0.4f + 0.6f * t);
                    if (dmg > 0.5f) ph.TakeDamage(new DamageInfo(dmg, c, dir, DamageType.Explosion, source, fromPlayer, 0f, weaponId));
                    continue;
                }

                if (!fromPlayer) continue; // explosões inimigas não ferem inimigos
                if (source != null && d is Component comp && comp.transform.IsChildOf(source.transform)) continue;

                Vector3 tp = DamageUtil.PositionOf(d) + Vector3.up;
                float tt = 1f - Mathf.Clamp01(Vector3.Distance(tp, pos) / (radius + 1f));
                d.TakeDamage(new DamageInfo(damage * (0.35f + 0.65f * tt), tp, tp - pos, DamageType.Explosion, source, true, knockback * 0.4f, weaponId));
            }

            // empurra gibs e outros rigidbodies
            int m = Physics.OverlapSphereNonAlloc(pos, radius * 1.5f, RbBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < m; i++)
            {
                var rb = RbBuffer[i].attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                    rb.AddExplosionForce(knockback * 0.8f, pos, radius * 1.5f, 0.6f, ForceMode.VelocityChange);
            }

            var player = WrathPlayer.Instance;
            if (player != null)
            {
                float dist = Vector3.Distance(player.Center, pos);
                player.Camera.AddTrauma(Mathf.Clamp01(1f - dist / (radius * 4f)) * 0.6f);
            }
        }
    }

    /// <summary>Sons de impacto de tiros, pregos e penas: pedra (às vezes com ricochete), carne e cristal.</summary>
    public static class ImpactAudio
    {
        /// <summary>Bala/prego/pena batendo numa superfície (parede, chão, pilar).</summary>
        public static void Surface(Vector3 point, float volume = 0.8f, float pitch = 1f, float delay = 0f, float minInterval = 0f) =>
            Sfx.Play("weapons/impact_stone", point, volume, pitch, 30f, delay: delay, pitchJitter: 0.08f, maxInstances: 6, priority: 150, minInterval: minInterval);

        /// <summary>Tiro acertando um alvo: carne nos inimigos, estalo de vidro nos cristais (o jogador já tem o próprio som).</summary>
        public static void Target(IDamageable target, Vector3 point, float damage)
        {
            if (target is Enemies.EnemyHealth eh && !eh.stone)
                Sfx.Play("weapons/impact_flesh", point, Mathf.Clamp(0.45f + damage / 60f, 0.45f, 1f), range: 30f, pitchJitter: 0.08f, maxInstances: 4, priority: 90, minInterval: 0.04f);
            else if (!(target is PlayerHealth))
                Surface(point, 0.9f, 1.4f);
        }
    }

    /// <summary>Bola de fogo que expande e some + flash de luz.</summary>
    public class ExplosionVisual : MonoBehaviour
    {
        float age;
        float radius;
        float duration = 0.35f;
        Renderer rend;
        Light flash;
        MaterialPropertyBlock mpb;
        Color baseColor;

        public static void Spawn(Vector3 pos, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Explosion";
            go.transform.position = pos;
            var v = go.AddComponent<ExplosionVisual>();
            v.radius = radius;
            v.rend = go.GetComponent<Renderer>();
            v.rend.sharedMaterial = WrathMaterials.Get(WrathMaterials.Explosion);
            v.rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.baseColor = v.rend.sharedMaterial.HasProperty("_BaseColor") ? v.rend.sharedMaterial.GetColor("_BaseColor") : Color.white;
            v.mpb = new MaterialPropertyBlock();

            var lightGo = new GameObject("Flash");
            lightGo.transform.SetParent(go.transform, false);
            v.flash = lightGo.AddComponent<Light>();
            v.flash.type = LightType.Point;
            v.flash.color = new Color(1f, 0.55f, 0.2f);
            v.flash.range = radius * 4f;
            v.flash.intensity = 8f;
            v.flash.shadows = LightShadows.None;
            go.transform.localScale = Vector3.one * radius * 0.3f;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            float s = Mathf.Lerp(0.3f, 2.1f, 1f - (1f - t) * (1f - t)) * radius;
            transform.localScale = Vector3.one * s;
            Color c = baseColor; c.a = baseColor.a * (1f - t);
            mpb.SetColor("_BaseColor", c);
            rend.SetPropertyBlock(mpb);
            if (flash != null) flash.intensity = Mathf.Lerp(8f, 0f, t * 1.5f);
            if (age >= duration) Destroy(gameObject);
        }
    }

    /// <summary>Rastro de tiro hitscan (linha brilhante que some rápido). Usa pool.</summary>
    public class TracerFX : MonoBehaviour
    {
        static readonly List<TracerFX> Pool = new List<TracerFX>();
        LineRenderer line;
        float age;
        const float Duration = 0.09f;
        float width;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Pool.Clear();

        public static void Spawn(Vector3 from, Vector3 to, float width = 0.05f)
        {
            TracerFX fx = null;
            for (int i = 0; i < Pool.Count; i++)
            {
                if (Pool[i] == null) { Pool.RemoveAt(i); i--; continue; }
                if (!Pool[i].gameObject.activeSelf) { fx = Pool[i]; break; }
            }
            if (fx == null)
            {
                var go = new GameObject("Tracer");
                fx = go.AddComponent<TracerFX>();
                fx.line = go.AddComponent<LineRenderer>();
                fx.line.sharedMaterial = WrathMaterials.Get(WrathMaterials.Tracer);
                fx.line.positionCount = 2;
                fx.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fx.line.receiveShadows = false;
                fx.line.numCapVertices = 0;
                Pool.Add(fx);
            }
            fx.gameObject.SetActive(true);
            fx.age = 0f;
            fx.width = width;
            fx.line.SetPosition(0, from);
            fx.line.SetPosition(1, to);
            fx.line.startWidth = width;
            fx.line.endWidth = width * 0.5f;
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = 1f - age / Duration;
            line.startWidth = width * k;
            line.endWidth = width * 0.5f * k;
            if (age >= Duration) gameObject.SetActive(false);
        }
    }

    /// <summary>Flash de boca do cano: esfera brilhante + luz por alguns milissegundos.</summary>
    public class MuzzleFlash : MonoBehaviour
    {
        Light lightComp;
        Transform ball;
        float until;

        public static MuzzleFlash Create(Transform muzzle, Color color)
        {
            var go = new GameObject("MuzzleFlash");
            go.transform.SetParent(muzzle, false);
            var mf = go.AddComponent<MuzzleFlash>();
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(go.transform, false);
            b.transform.localScale = Vector3.one * 0.18f;
            var r = b.GetComponent<Renderer>();
            r.sharedMaterial = WrathMaterials.Get(WrathMaterials.ParriedOrb);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mf.ball = b.transform;
            mf.lightComp = go.AddComponent<Light>();
            mf.lightComp.type = LightType.Point;
            mf.lightComp.color = color;
            mf.lightComp.range = 7f;
            mf.lightComp.intensity = 5f;
            mf.lightComp.shadows = LightShadows.None;
            mf.Hide();
            return mf;
        }

        public void Fire(float duration = 0.05f)
        {
            until = Time.time + duration;
            ball.gameObject.SetActive(true);
            ball.localScale = Vector3.one * Random.Range(0.14f, 0.24f);
            ball.localRotation = Random.rotation;
            lightComp.enabled = true;
        }

        void Update()
        {
            if (ball.gameObject.activeSelf && Time.time >= until) Hide();
        }

        void Hide()
        {
            ball.gameObject.SetActive(false);
            lightComp.enabled = false;
        }
    }
}
