using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Gore;

namespace Wrath.Combat
{
    public enum ProjectileKind { HolyOrb, Feather, Nail, Rocket, RadiantWave }

    /// <summary>
    /// Projétil genérico (inimigos e jogador). Move-se com SphereCast a cada frame (sem Rigidbody).
    /// Projéteis de inimigos podem ser devolvidos com parry (F): ficam mais rápidos, mais fortes e explodem.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        public static readonly List<Projectile> Active = new List<Projectile>();

        public ProjectileKind Kind { get; private set; }
        public Vector3 Velocity { get => velocity; set => velocity = value; }
        public bool FromPlayer { get; private set; }
        public GameObject Owner { get; private set; }
        public bool HasBeenParried { get; private set; }

        public float radius = 0.25f;
        public float damage = 10f;
        public float lifetime = 6f;
        public bool parryable = true;
        public float explosionRadius;
        public float explosionDamage;
        public float knockback = 2f;
        public float gravity;
        public float homingDegreesPerSecond;
        public Transform homingTarget;
        public int pierce;                 // quantos inimigos atravessa
        public string weaponId = "projectile";

        Vector3 velocity;
        float age;
        Renderer body;
        TrailRenderer trail;
        readonly HashSet<IDamageable> pierced = new HashSet<IDamageable>();

        static readonly RaycastHit[] Hits = new RaycastHit[24];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active.Clear();

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        // =====================================================================
        // Criação
        // =====================================================================

        public static Projectile Spawn(ProjectileKind kind, Vector3 position, Vector3 direction, float speed, float damage, GameObject owner, bool fromPlayer)
        {
            var go = new GameObject("Projectile_" + kind);
            var p = go.AddComponent<Projectile>();
            p.Kind = kind;
            p.Owner = owner;
            p.FromPlayer = fromPlayer;
            p.damage = damage;
            p.velocity = direction.normalized * speed;
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(direction.normalized);
            p.BuildVisual();
            if (kind == ProjectileKind.Rocket) Sfx.Attach(go, "weapons/rocket_flight_loop", 1f, 30f);   // some junto com o foguete
            return p;
        }

        void BuildVisual()
        {
            PrimitiveType shape = PrimitiveType.Sphere;
            Vector3 scale = Vector3.one * 0.5f;
            string mat = WrathMaterials.HolyOrb;
            float trailWidth = 0.3f, trailTime = 0.15f;
            Color trailColor = new Color(1f, 0.85f, 0.5f);

            switch (Kind)
            {
                case ProjectileKind.HolyOrb:
                    radius = 0.35f; parryable = true; scale = Vector3.one * 0.7f; weaponId = "holy_orb";
                    break;
                case ProjectileKind.Feather:
                    // pena-lâmina dourada (triângulos brilhantes) com rastro luminoso
                    radius = 0.24f; parryable = true; scale = new Vector3(1.5f, 1.5f, 1.5f);
                    mat = WrathMaterials.GoldFeather; trailWidth = 0.22f; trailTime = 0.22f; trailColor = new Color(1f, 0.8f, 0.35f); weaponId = "feather";
                    break;
                case ProjectileKind.Nail:
                    radius = 0.12f; parryable = false; shape = PrimitiveType.Cube; scale = new Vector3(0.05f, 0.05f, 0.45f);
                    mat = WrathMaterials.Nail; trailWidth = 0.05f; trailTime = 0.05f; trailColor = new Color(1f, 0.6f, 0.3f); weaponId = "nailgun";
                    break;
                case ProjectileKind.Rocket:
                    radius = 0.25f; parryable = false; shape = PrimitiveType.Capsule; scale = new Vector3(0.22f, 0.4f, 0.22f);
                    mat = WrathMaterials.Rocket; trailWidth = 0.35f; trailTime = 0.35f; trailColor = new Color(0.6f, 0.55f, 0.5f); weaponId = "rocket";
                    break;
                case ProjectileKind.RadiantWave:
                    radius = 1.1f; parryable = false; shape = PrimitiveType.Cube; scale = new Vector3(3.2f, 0.12f, 0.5f);
                    pierce = 8; weaponId = "radiant_wave"; trailWidth = 2.5f; trailTime = 0.12f;
                    break;
            }

            GameObject vis;
            if (Kind == ProjectileKind.Feather)
            {
                vis = new GameObject("Visual");
                vis.AddComponent<MeshFilter>().sharedMesh = Enemies.AngelFX.FeatherBlade;
                vis.AddComponent<MeshRenderer>();
            }
            else
            {
                vis = GameObject.CreatePrimitive(shape);
                DestroyImmediate(vis.GetComponent<Collider>());
            }
            vis.name = "Visual";
            vis.transform.SetParent(transform, false);
            vis.transform.localScale = scale;
            if (Kind == ProjectileKind.Rocket) vis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body = vis.GetComponent<Renderer>();
            body.sharedMaterial = WrathMaterials.Get(mat);
            body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = WrathMaterials.Get(WrathMaterials.Trail);
            trail.time = trailTime;
            trail.startWidth = trailWidth;
            trail.endWidth = 0f;
            trail.startColor = trailColor;
            trail.endColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // =====================================================================
        // Simulação
        // =====================================================================

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            age += dt;
            if (age >= lifetime) { Expire(); return; }

            if (homingTarget != null && homingDegreesPerSecond > 0f && !HasBeenParried)
            {
                Vector3 to = homingTarget.position + Vector3.up * 1f - transform.position;
                velocity = Vector3.RotateTowards(velocity, to.normalized * velocity.magnitude, homingDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
            }
            if (gravity > 0f) velocity += Vector3.down * gravity * dt;

            Vector3 pos = transform.position;
            Vector3 step = velocity * dt;
            float dist = step.magnitude;
            if (dist < 0.0001f) return;
            Vector3 dir = step / dist;

            int n = Physics.SphereCastNonAlloc(pos, radius, dir, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            // ordena por distância (inserção simples, n é pequeno)
            for (int i = 1; i < n; i++)
            {
                var key = Hits[i]; int j = i - 1;
                while (j >= 0 && Hits[j].distance > key.distance) { Hits[j + 1] = Hits[j]; j--; }
                Hits[j + 1] = key;
            }

            for (int i = 0; i < n; i++)
            {
                var hit = Hits[i];
                if (ShouldIgnore(hit.collider)) continue;
                bool overlappingAtStart = hit.distance <= 0f && hit.point == Vector3.zero;
                Vector3 point = overlappingAtStart ? pos : hit.point;
                Vector3 normal = overlappingAtStart ? -dir : hit.normal;

                var target = DamageUtil.Find(hit.collider);
                if (target != null && pierce > 0 && !target.IsDead)
                {
                    if (pierced.Contains(target)) continue;
                    pierced.Add(target);
                    ApplyDamage(target, point, dir);
                    pierce--;
                    continue;
                }
                Impact(target, point, normal, dir);
                return;
            }

            transform.position = pos + step;
            transform.rotation = Quaternion.LookRotation(dir);
            if (Kind == ProjectileKind.HolyOrb && body != null)
                body.transform.localScale = Vector3.one * (0.7f + Mathf.Sin(age * 30f) * 0.08f);
        }

        bool ShouldIgnore(Collider c)
        {
            if (c == null || c.isTrigger) return true;
            if (c.GetComponent<Gib>() != null) return true;
            if (Owner != null && c.transform.IsChildOf(Owner.transform)) return true;
            if (FromPlayer)
            {
                if (c.GetComponentInParent<Player.WrathPlayer>() != null) return true;
            }
            else
            {
                // inimigos não se acertam entre si
                if (c.GetComponentInParent<Enemies.EnemyHealth>() != null) return true;
            }
            if (pierce > 0)
            {
                var t = DamageUtil.Find(c);
                if (t != null && pierced.Contains(t)) return true;
            }
            return false;
        }

        void ApplyDamage(IDamageable target, Vector3 point, Vector3 dir)
        {
            var type = DamageType.Projectile;
            if (HasBeenParried) type |= DamageType.Parried;
            else if (FromPlayer && Kind != ProjectileKind.Rocket) ImpactAudio.Target(target, point, damage);   // foguete e devolvido: a explosão já soa
            target.TakeDamage(new DamageInfo(damage, point, dir, type, Owner, FromPlayer, knockback, weaponId));
        }

        void Impact(IDamageable target, Vector3 point, Vector3 normal, Vector3 dir)
        {
            if (target != null && !target.IsDead) ApplyDamage(target, point, dir);
            else if (target == null)
            {
                GoreSystem.Sparks(point, normal, Kind == ProjectileKind.Nail ? 4 : 10);
                if (Kind == ProjectileKind.Nail) ImpactAudio.Surface(point, 0.55f, 1.25f);
                else if (Kind == ProjectileKind.Feather) ImpactAudio.Surface(point, 0.35f, 1.6f, 0f, 0.08f);   // pena-lâmina de metal
            }

            if (explosionRadius > 0f)
                Explosion.Create(point + normal * 0.2f, explosionRadius, explosionDamage, Owner, FromPlayer, Kind == ProjectileKind.Rocket ? 24f : 14f, weaponId);
            Destroy(gameObject);
        }

        void Expire()
        {
            if (explosionRadius > 0f && (Kind == ProjectileKind.Rocket || HasBeenParried))
                Explosion.Create(transform.position, explosionRadius, explosionDamage, Owner, FromPlayer, 18f, weaponId);
            Destroy(gameObject);
        }

        // =====================================================================
        // Parry
        // =====================================================================

        /// <summary>Devolve o projétil: agora é do jogador, mais rápido, mais forte e explode.</summary>
        public void Parry(Vector3 newDirection, GameObject newOwner, float speedMultiplier, float damageMultiplier)
        {
            HasBeenParried = true;
            FromPlayer = true;
            Owner = newOwner;
            homingTarget = null;
            homingDegreesPerSecond = 0f;
            gravity = 0f;
            age = 0f;
            lifetime = 4f;
            pierced.Clear();
            float speed = Mathf.Max(velocity.magnitude * speedMultiplier, 70f);
            velocity = newDirection.normalized * speed;
            damage *= damageMultiplier;
            explosionRadius = Mathf.Max(explosionRadius, 3f);
            explosionDamage = Mathf.Max(explosionDamage, damage * 0.5f);
            weaponId = "parry";
            if (body != null) body.sharedMaterial = WrathMaterials.Get(WrathMaterials.ParriedOrb);
            if (trail != null)
            {
                trail.startColor = new Color(1f, 0.4f, 0.1f);
                trail.endColor = new Color(1f, 0.2f, 0f, 0f);
                trail.startWidth *= 1.5f;
            }
            transform.rotation = Quaternion.LookRotation(newDirection);
        }

        /// <summary>Troca o material do corpo e a cor do rastro (ex.: penas carmesim na fase 2 do anjo).</summary>
        public void Recolor(string materialName, Color trailColor)
        {
            if (HasBeenParried) return;
            if (body != null) body.sharedMaterial = WrathMaterials.Get(materialName);
            if (trail != null)
            {
                trail.startColor = trailColor;
                trail.endColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
            }
        }

        /// <summary>A espada corta o projétil no ar (sem devolver).</summary>
        public void Cut()
        {
            Sfx.Play("weapons/sword_cut_projectile", transform.position, range: 30f, maxInstances: 3, priority: 60);
            GoreSystem.Sparks(transform.position, -velocity.normalized, 12, new Color(1f, 0.9f, 0.6f));
            Destroy(gameObject);
        }
    }
}
