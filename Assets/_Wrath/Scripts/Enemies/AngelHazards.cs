using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Enemies
{
    /// <summary>Fogo que fica no caminho da Investida Celestial. Queima quem passar por ele.</summary>
    public class FireTrailPatch : MonoBehaviour
    {
        float radius, duration, damage, age, nextTick;
        bool grounded;
        GameObject owner;
        ParticleSystem fire;
        Light glow;
        MeshRenderer scorch;
        Color scorchColor;

        public static FireTrailPatch Spawn(Vector3 pos, float radius, float duration, float damage, GameObject owner, AngelPalette pal, bool grounded)
        {
            var go = new GameObject("FireTrail");
            go.transform.position = pos;
            var f = go.AddComponent<FireTrailPatch>();
            f.radius = radius; f.duration = duration; f.damage = damage; f.owner = owner; f.grounded = grounded;
            Vector3 box = grounded ? new Vector3(radius * 1.6f, 0.1f, radius * 1.6f) : Vector3.one * radius * 1.1f;
            f.fire = AngelFX.FireEmitter(go.transform, Vector3.zero, box, grounded ? 70f : 50f, pal, grounded ? 1.1f : 0.8f, grounded ? 0.9f : 0.7f);
            f.glow = AngelFX.PointLight(go.transform, Vector3.up * 0.6f, pal.Fire, radius * 4f, 2.2f);
            if (grounded)
            {
                f.scorch = AngelFX.MeshObject("Scorch", AngelFX.Disc, WrathMaterials.HolyGlow, go.transform);
                f.scorch.transform.localPosition = Vector3.up * 0.06f;
                f.scorch.transform.localScale = Vector3.one * radius * 1.1f;
                f.scorchColor = pal.Fire;
            }
            return f;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (scorch != null)
                AngelFX.SetColor(scorch, AngelPalette.WithAlpha(scorchColor, 0.35f * Mathf.Clamp01(1f - (age - duration + 0.3f) / 0.8f) * (0.8f + Mathf.PerlinNoise(age * 6f, 0f) * 0.4f)));
            if (age >= duration)
            {
                if (fire != null && fire.isEmitting) fire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                glow.intensity = Mathf.MoveTowards(glow.intensity, 0f, Time.deltaTime * 6f);
                if (age >= duration + 0.8f) Destroy(gameObject);
                return;
            }
            glow.intensity = 1.8f + Mathf.PerlinNoise(age * 9f, transform.position.x) * 1.4f;

            var p = WrathPlayer.Instance;
            if (p == null || p.Health.IsDead || Time.time < nextTick) return;
            bool inside;
            if (grounded)
            {
                Vector3 d = p.transform.position - transform.position;
                float up = d.y; d.y = 0f;
                inside = d.magnitude <= radius && up > -0.5f && up < 1.6f;
            }
            else inside = Vector3.Distance(p.Center, transform.position) <= radius + 0.4f;
            if (!inside) return;
            nextTick = Time.time + 0.5f;
            p.Health.TakeDamage(new DamageInfo(damage, p.Center, p.Center - transform.position, DamageType.Projectile, owner, false, 3f, "holy_fire"));
        }
    }

    /// <summary>
    /// EXPLOSÃO DA AURÉOLA: anel de energia rente ao chão que se expande. Pule por cima (os pés acima da altura do anel)
    /// ou saia de perto. O dash do jogador também atravessa (invulnerável).
    /// </summary>
    public class NovaRing : MonoBehaviour
    {
        const float Thickness = 0.9f;
        float speed, maxRadius, height, damage, radius = 0.8f;
        bool hitPlayer;
        GameObject owner;
        AngelPalette pal;
        MeshRenderer wall, crest, floorRing;
        Light glow;

        public static NovaRing Spawn(Vector3 groundCenter, float speed, float maxRadius, float height, float damage, GameObject owner, AngelPalette pal)
        {
            var go = new GameObject("HaloNova");
            go.transform.position = groundCenter;
            var n = go.AddComponent<NovaRing>();
            n.speed = speed; n.maxRadius = maxRadius; n.height = height; n.damage = damage; n.owner = owner; n.pal = pal;
            n.wall = AngelFX.MeshObject("Wall", AngelFX.Band, WrathMaterials.HolyGlow, go.transform);
            n.crest = AngelFX.MeshObject("Crest", AngelFX.Band, WrathMaterials.HolyGlow, go.transform);
            n.floorRing = AngelFX.MeshObject("Floor", AngelFX.ThinAnnulus, WrathMaterials.HolyGlow, go.transform);
            n.floorRing.transform.localPosition = Vector3.up * 0.06f;
            n.glow = AngelFX.PointLight(go.transform, Vector3.up, pal.Glow, 10f, 6f);
            n.Refresh(0f);
            return n;
        }

        void Update()
        {
            float prev = radius;
            radius += speed * Time.deltaTime;
            float k = radius / maxRadius;
            Refresh(k);
            AngelFX.RingBurst(transform.position, radius, 5, pal.Fire, 3f, speed * 0.25f, 0.22f, 0.4f);

            var p = WrathPlayer.Instance;
            if (!hitPlayer && p != null && !p.Health.IsDead)
            {
                Vector3 d = p.transform.position - transform.position;
                float feet = d.y; d.y = 0f;
                float dist = d.magnitude;
                if (dist >= prev - Thickness && dist <= radius + Thickness * 0.5f && feet < height - 0.1f && feet > -1f)
                {
                    hitPlayer = true;
                    p.Health.TakeDamage(new DamageInfo(damage, p.Center, d.normalized + Vector3.up * 0.6f, DamageType.Explosion, owner, false, 16f, "halo_nova"));
                }
            }
            if (radius >= maxRadius) Destroy(gameObject);
        }

        void Refresh(float k)
        {
            float fade = 1f - Mathf.SmoothStep(0.7f, 1f, k);
            wall.transform.localScale = new Vector3(radius, height * 1.6f, radius);
            AngelFX.SetColor(wall, AngelPalette.WithAlpha(pal.Glow * 1.4f, fade));
            crest.transform.localScale = new Vector3(radius, height * 0.55f, radius);
            AngelFX.SetColor(crest, AngelPalette.WithAlpha(pal.Core, 0.9f * fade));
            floorRing.transform.localScale = Vector3.one * radius * 1.03f;
            AngelFX.SetColor(floorRing, AngelPalette.WithAlpha(pal.Core, fade));
            glow.range = radius + 6f;
            glow.intensity = 6f * fade;
        }
    }

    /// <summary>
    /// ONDA DE CHOQUE LINEAR do golpe vertical pesado: uma fileira de espinhos de luz irrompe do chão e avança em linha
    /// reta. Pule por cima ou saia da linha. Para em paredes e no fim da arena.
    /// </summary>
    public class ShockwaveLine : MonoBehaviour
    {
        Vector3 dir;
        float length, speed, halfWidth, height, damage, traveled, nextSpike;
        bool hitPlayer;
        GameObject owner;
        AngelPalette pal;

        public static ShockwaveLine Spawn(Vector3 start, Vector3 direction, float length, float speed, float width, float height, float damage, GameObject owner, AngelPalette pal)
        {
            direction.y = 0f;
            var go = new GameObject("Shockwave");
            go.transform.position = start;
            var s = go.AddComponent<ShockwaveLine>();
            s.dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward;
            s.length = length; s.speed = speed; s.halfWidth = width * 0.5f; s.height = height; s.damage = damage; s.owner = owner; s.pal = pal;
            s.nextSpike = 0.6f;
            return s;
        }

        void Update()
        {
            float prev = traveled;
            traveled += speed * Time.deltaTime;

            // bateu numa parede/pilar? para ali
            Vector3 from = transform.position + dir * prev + Vector3.up * 0.6f;
            if (Physics.Raycast(from, dir, out RaycastHit wall, traveled - prev + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && wall.collider.GetComponentInParent<IDamageable>() == null)
            {
                length = Mathf.Min(length, prev + wall.distance);
                AngelFX.Burst(wall.point, wall.normal + Vector3.up, 20, pal.Fire, 3f, 10f);
                GoreSystem.Dust(wall.point, 1f);
            }

            while (nextSpike <= traveled && nextSpike <= length)
            {
                SpawnSpikes(transform.position + dir * nextSpike);
                nextSpike += 0.85f;
            }

            var p = WrathPlayer.Instance;
            if (!hitPlayer && p != null && !p.Health.IsDead)
            {
                Vector3 d = p.transform.position - transform.position;
                float feet = d.y; d.y = 0f;
                float along = Vector3.Dot(d, dir);
                float side = Vector3.Cross(dir, d).magnitude;
                if (along >= prev - 0.7f && along <= Mathf.Min(traveled, length) + 0.7f && side <= halfWidth + 0.4f && feet < height && feet > -1f)
                {
                    hitPlayer = true;
                    p.Health.TakeDamage(new DamageInfo(damage, p.Center, dir + Vector3.up * 0.8f, DamageType.Explosion, owner, false, 15f, "shockwave"));
                }
            }
            if (traveled >= length + 0.5f) Destroy(gameObject);
        }

        void SpawnSpikes(Vector3 pos)
        {
            if (!AngelFX.GroundBelow(pos + Vector3.up * 2.5f, 6f, out RaycastHit ground)) return;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = ground.point + side * Random.Range(-halfWidth * 0.7f, halfWidth * 0.7f) + dir * Random.Range(-0.3f, 0.3f);
                float h = Random.Range(0.9f, 1.8f) * (i == 1 ? 1.25f : 1f);
                GroundSpike.Spawn(p, Quaternion.AngleAxis(Random.Range(-22f, 22f), dir) * Quaternion.AngleAxis(Random.Range(-15f, 15f), side),
                                  new Vector3(Random.Range(0.35f, 0.6f), h, Random.Range(0.35f, 0.6f)), i == 1 ? pal.Core : pal.Glow);
            }
            AngelFX.Burst(ground.point, Vector3.up + dir * 0.3f, 7, pal.Fire, 3f, 9f, 0.5f, 0.1f, 0.3f, 0.25f, 0.6f, halfWidth * 0.5f);
            GoreSystem.Dust(ground.point, 0.5f);
        }
    }

    /// <summary>Espinho de luz que irrompe do chão e afunda.</summary>
    public class GroundSpike : MonoBehaviour
    {
        Vector3 size;
        Color color;
        float age;
        MeshRenderer rend;

        public static void Spawn(Vector3 pos, Quaternion rot, Vector3 size, Color color)
        {
            var r = AngelFX.MeshObject("Spike", AngelFX.Spike, WrathMaterials.HolyGlow);
            r.transform.SetPositionAndRotation(pos, rot);
            r.transform.localScale = new Vector3(size.x, 0.01f, size.z);
            var s = r.gameObject.AddComponent<GroundSpike>();
            s.size = size; s.color = color; s.rend = r;
        }

        void Update()
        {
            age += Time.deltaTime;
            float rise = Mathf.Clamp01(age / 0.07f);
            float sink = Mathf.Clamp01((age - 0.25f) / 0.35f);
            float h = size.y * rise * (1f - sink * sink);
            transform.localScale = new Vector3(size.x, Mathf.Max(0.01f, h), size.z);
            AngelFX.SetColor(rend, AngelPalette.WithAlpha(color, 1f - sink));
            if (age >= 0.6f) Destroy(gameObject);
        }
    }

    /// <summary>Arco de luz/fogo de um golpe de espada (meia-lua que abre e some).</summary>
    public class SlashArcFX : MonoBehaviour
    {
        float radius, duration, age;
        Color outer, inner;
        MeshRenderer a, b;

        public static void Spawn(Vector3 center, Quaternion rotation, float radius, AngelPalette pal, float duration = 0.26f)
        {
            var go = new GameObject("SlashArc");
            go.transform.SetPositionAndRotation(center, rotation);
            var s = go.AddComponent<SlashArcFX>();
            s.radius = radius; s.duration = duration; s.outer = pal.Fire; s.inner = pal.Core;
            s.a = AngelFX.MeshObject("Outer", AngelFX.Crescent, WrathMaterials.HolyGlow, go.transform);
            s.b = AngelFX.MeshObject("Inner", AngelFX.Crescent, WrathMaterials.HolyGlow, go.transform);
            s.Update();
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            float grow = Mathf.Lerp(0.8f, 1.15f, 1f - (1f - t) * (1f - t));
            a.transform.localScale = new Vector3(radius * grow, 1f, radius * grow);
            b.transform.localScale = new Vector3(radius * grow * 0.93f, 1f, radius * grow * 0.93f);
            AngelFX.SetColor(a, AngelPalette.WithAlpha(outer * 1.5f, 1f - t));
            AngelFX.SetColor(b, AngelPalette.WithAlpha(inner, (1f - t) * (1f - t)));
            if (age >= duration) Destroy(gameObject);
        }
    }

    /// <summary>
    /// A esfera do JULGAMENTO DIVINO: cresce enquanto carrega e ilumina a arena com uma luz que projeta sombras
    /// (a sombra dos pilares mostra onde é seguro). Na detonação, raios saem dela e param no primeiro obstáculo.
    /// </summary>
    public class JudgementOrbFX : MonoBehaviour
    {
        MeshRenderer core, shell, halo;
        Light lightSrc;
        AngelPalette pal;
        float charge, spin;
        readonly List<LineRenderer> rays = new List<LineRenderer>();
        float rayAge = -1f;
        bool ending;

        public float Radius => 0.4f + 2.6f * charge;

        public static JudgementOrbFX Create(Vector3 pos, AngelPalette pal)
        {
            var go = new GameObject("DivineJudgementOrb");
            go.transform.position = pos;
            var o = go.AddComponent<JudgementOrbFX>();
            o.pal = pal;
            o.core = AngelFX.MeshObject("Core", AngelFX.Sphere, WrathMaterials.HolyGlow, go.transform);
            o.shell = AngelFX.MeshObject("Shell", AngelFX.Sphere, WrathMaterials.HolyGlow, go.transform);
            o.halo = AngelFX.MeshObject("Ring", AngelFX.ThinAnnulus, WrathMaterials.HolyGlow, go.transform);
            o.lightSrc = AngelFX.PointLight(go.transform, Vector3.zero, pal.Glow, 90f, 0f, GameSettings.Current.shadows > 0);
            o.lightSrc.shadowStrength = 1f;
            o.SetCharge(0f);
            return o;
        }

        public void SetCharge(float k)
        {
            charge = Mathf.Clamp01(k);
            float r = Radius;
            core.transform.localScale = Vector3.one * r;
            AngelFX.SetColor(core, AngelPalette.WithAlpha(pal.Core, 1f));
            AngelFX.SetColor(shell, AngelPalette.WithAlpha(pal.Glow, 0.25f + 0.3f * charge));
            AngelFX.SetColor(halo, AngelPalette.WithAlpha(pal.Glow, 0.5f + 0.5f * charge));
            lightSrc.intensity = 30f + 900f * charge * charge;   // forte: a sombra dos pilares mostra onde é seguro
        }

        void Update()
        {
            if (rayAge >= 0f)
            {
                rayAge += Time.deltaTime;
                float w = 1f - Mathf.Clamp01(rayAge / 0.6f);
                foreach (var lr in rays) if (lr != null) lr.widthMultiplier = w;
                lightSrc.intensity = Mathf.MoveTowards(lightSrc.intensity, 0f, Time.deltaTime * 4000f);
                core.transform.localScale = Vector3.one * Radius * Mathf.Max(0.05f, 1f - rayAge * 3f);
                AngelFX.SetColor(core, AngelPalette.WithAlpha(pal.Core, w));
                shell.enabled = false;   // sem casca crescendo (virava um polígono gigante); os raios e o clarão bastam
                halo.enabled = false;
                if (rayAge >= 0.65f) Destroy(gameObject);
                return;
            }
            if (ending) return;
            spin += Time.deltaTime * (60f + 300f * charge);
            float r = Radius;
            float jitter = 1f + Mathf.Sin(Time.time * 40f) * 0.03f * charge;
            shell.transform.localScale = Vector3.one * r * 1.45f * jitter;
            shell.transform.localRotation = Quaternion.Euler(spin * 0.7f, spin, 0f);
            halo.transform.localScale = Vector3.one * r * 2.2f;
            halo.transform.localRotation = Quaternion.Euler(70f, spin * 0.5f, 0f);
            if (Random.value < 0.6f + charge) AngelFX.Converge(transform.position, r * 3.5f + 2f, 2, pal.Glow, 0.45f, 0.25f);
        }

        /// <summary>Os cristais quebraram: a esfera implode.</summary>
        public void Implode()
        {
            ending = true;
            AngelFX.Flash(transform.position, Radius * 3f, pal.Core, 0.35f, 20f);
            AngelFX.Burst(transform.position, Vector3.up, 60, pal.Glow, 6f, 22f, 1f, 0.15f, 0.45f, 0.4f, 1.1f);
            Destroy(gameObject, 0.05f);
        }

        /// <summary>Explode: raios em todas as direções (param no primeiro obstáculo) e um clarão.</summary>
        public void Detonate()
        {
            ending = true;
            rayAge = 0f;
            lightSrc.intensity = 2500f;
            Vector3 c = transform.position;
            for (int i = 0; i < 28; i++)
            {
                Vector3 d = (Random.onUnitSphere + Vector3.down * 1.3f).normalized;
                float len = 80f;
                if (Physics.Raycast(c, d, out RaycastHit hit, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) len = hit.distance;
                var go = new GameObject("Ray");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyGlow);
                lr.positionCount = 2;
                lr.SetPosition(0, c);
                lr.SetPosition(1, c + d * len);
                lr.startWidth = 1.2f;
                lr.endWidth = 0.25f;
                lr.startColor = pal.Core;
                lr.endColor = AngelPalette.WithAlpha(pal.Glow, 0.6f);
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                rays.Add(lr);
                if (len < 80f) AngelFX.Burst(c + d * len, -d + Vector3.up, 6, pal.Fire, 2f, 8f);
            }
        }
    }

    /// <summary>Clarão de tela: uma esfera aditiva colada na câmera do jogador.</summary>
    public class ScreenFlashFX : MonoBehaviour
    {
        float duration, age;
        Color color;
        MeshRenderer rend;

        public static void Show(Color color, float duration)
        {
            var p = WrathPlayer.Instance;
            if (p == null || p.Camera == null || p.Camera.Cam == null) return;
            var r = AngelFX.MeshObject("ScreenFlash", AngelFX.Sphere, WrathMaterials.HolyGlow, p.Camera.Cam.transform);
            r.transform.localPosition = Vector3.zero;
            r.transform.localScale = Vector3.one * 0.6f;
            var f = r.gameObject.AddComponent<ScreenFlashFX>();
            f.duration = duration; f.color = color; f.rend = r;
            f.Update();
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / duration);
            AngelFX.SetColor(rend, AngelPalette.WithAlpha(color, (1f - t) * (1f - t)));
            if (age >= duration) Destroy(gameObject);
        }
    }
}
