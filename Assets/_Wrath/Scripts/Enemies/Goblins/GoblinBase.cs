using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// Base dos goblins servos do Anjo (Ato 2, fase dos servos): CharacterController, vida, gravidade, empurrão,
    /// virar para o jogador, separação e a Bênção do Turíbulo (o mago só fortalece: mais rápido, mais forte e
    /// mais resistente por alguns segundos, com aura dourada).
    /// Valores (Penitente, a dificuldade normal; a vida escala com Difficulty.EnemyHealth):
    ///   Acólito 60 de vida · Lanceiro 75 · Turiferário 90 · Ossário 600.  Anjo: 3500 (1750 no Ato 2).
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(EnemyHealth))]
    public abstract class GoblinBase : MonoBehaviour
    {
        public static readonly List<GoblinBase> All = new List<GoblinBase>();

        public float gravity = 30f;
        [Tooltip("Bênção: multiplicadores enquanto dura.")]
        public float blessSpeed = 1.35f, blessDamage = 1.5f, blessDamageTaken = 0.6f;

        protected CharacterController cc;
        protected EnemyHealth health;
        protected GoblinRig rig;
        protected Vector3 velocity, knock;
        protected float walkPhase;
        float blessedUntil;
        Light aura;

        public EnemyHealth Health => health;
        public bool IsDead => health == null || health.IsDead;
        public bool Blessed => Time.time < blessedUntil;
        protected float SpeedMul => (Blessed ? blessSpeed : 1f) * Difficulty.EnemySpeed;
        protected float DamageMul => Blessed ? blessDamage : 1f;
        /// <summary>Altura do ponto que recebe a bênção (o raio dourado do mago mira aqui).</summary>
        public virtual float ChestHeight => 0.8f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        protected virtual void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = GetComponent<EnemyHealth>();
        }

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        protected void SetupHealth(string displayName, float maxHealth, int style, float aimHeight, int gibs, float gibScale)
        {
            health.displayName = displayName;
            health.ResetHealth(maxHealth * Difficulty.EnemyHealth);
            health.styleValue = style;
            health.aimHeight = aimHeight;
            health.gibCount = gibs;
            health.gibScale = gibScale;
        }

        /// <summary>A Bênção do Turíbulo (só o mago chama). Renovar estende o tempo.</summary>
        public virtual void Bless(float seconds)
        {
            if (IsDead) return;
            blessedUntil = Mathf.Max(blessedUntil, Time.time + seconds);
            if (aura == null) aura = AngelFX.PointLight(transform, Vector3.up * ChestHeight, GoblinRig.Gold, 4f, 0f);
            AngelFX.Flash(transform.position + Vector3.up * ChestHeight, 1.2f, GoblinRig.Gold, 0.3f, 6f);
            Sfx.Play("boss/angel_pillar_mark", transform.position, 0.7f, 1.5f, 30f, follow: transform, maxInstances: 3, priority: 100);
        }

        protected virtual void LateUpdate()
        {
            bool b = Blessed && !IsDead;
            health.DamageTakenMultiplier = BaseDamageTaken() * (b ? blessDamageTaken : 1f);
            if (aura != null) aura.intensity = Mathf.MoveTowards(aura.intensity, b ? 3f + Mathf.Sin(Time.time * 9f) : 0f, 12f * Time.deltaTime);
        }

        /// <summary>Multiplicador de dano recebido sem a bênção (ex.: 2 quando atordoado).</summary>
        protected virtual float BaseDamageTaken() => 1f;

        protected static WrathPlayer Target(out bool alive)
        {
            var p = WrathPlayer.Instance;
            alive = p != null && !p.Health.IsDead;
            return p;
        }

        protected Vector3 FlatTo(Vector3 point, out float dist)
        {
            Vector3 d = point - transform.position; d.y = 0f;
            dist = d.magnitude;
            return dist > 0.01f ? d / dist : transform.forward;
        }

        protected void Face(Vector3 dir, float degPerSec)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degPerSec * Time.deltaTime);
        }

        protected Vector3 Separation(float radius = 1.6f)
        {
            Vector3 push = Vector3.zero;
            foreach (var e in EnemyHealth.All)
            {
                if (e == null || e == health || e.IsDead) continue;
                Vector3 d = transform.position - e.transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m < radius && m > 0.01f) push += d / m * (radius - m) * 0.6f;
            }
            return push;
        }

        /// <summary>Move com gravidade e empurrão (knockback que se dissipa).</summary>
        protected void Move(Vector3 move, float dt)
        {
            velocity.x = move.x + knock.x;
            velocity.z = move.z + knock.z;
            velocity.y = cc.isGrounded ? -2f : velocity.y - gravity * dt;
            knock = Vector3.MoveTowards(knock, Vector3.zero, 40f * dt);
            cc.Move(velocity * dt);
        }

        protected float HorizontalSpeed => new Vector3(velocity.x, 0f, velocity.z).magnitude;

        /// <summary>Dano corpo a corpo no jogador se ele estiver a até reach do ponto. Devolve true se acertou.</summary>
        protected bool HitPlayer(Vector3 point, float reach, float damage, Vector3 dir, float knockback, string id)
        {
            var p = Target(out bool alive);
            if (!alive || Vector3.Distance(p.Center, point) > reach) return false;
            p.Health.TakeDamage(new DamageInfo(damage * DamageMul, p.Center, dir, DamageType.Melee, gameObject, false, knockback, id));
            return true;
        }

        /// <summary>Sai do chão: o corpo sobe de baixo da terra em `duration` segundos. Devolve true quando terminou.</summary>
        protected bool Rise(float t, float duration, float depth)
        {
            if (rig?.Visual == null) return t >= duration;
            float k = Mathf.Clamp01(t / duration);
            rig.Visual.localPosition = new Vector3(0f, Mathf.Lerp(-depth, 0f, 1f - (1f - k) * (1f - k)), 0f);
            return k >= 1f;
        }
    }
}
