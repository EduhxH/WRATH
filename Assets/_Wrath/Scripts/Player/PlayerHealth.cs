using UnityEngine;
using Wrath.Core;

namespace Wrath.Player
{
    /// <summary>
    /// Vida do jogador com "dano duro": parte do dano recebido limita quanto dá pra curar até
    /// você ficar um tempo sem apanhar. A cura vem do sangue dos inimigos (ver GoreSystem) e do parry.
    /// ADAPT OR DIE: quem foge do combate não cura.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        public float maxHealth = 100f;
        [Range(0f, 1f)] public float hardDamageFraction = 0.35f;
        public float hardDamageRecoveryDelay = 2.5f;
        public float hardDamageRecoveryRate = 10f;
        public float hitInvulnerability = 0.15f;

        public float Health { get; private set; }
        public float HardDamage { get; private set; }
        public float MaxHealable => maxHealth - HardDamage;
        public bool IsDead { get; private set; }
        public float LastHitTime { get; private set; } = -10f;
        public bool GodMode { get; set; }

        /// <summary>Como veio o último dano: um ataque (TakeDamage), dano de cenário (TakeDirectDamage) ou morte imediata (Kill).</summary>
        public enum HitKind { Attack, Direct, Instant }

        // último dano recebido (a tela de morte escolhe as falas pela causa)
        public HitKind LastHitKind { get; private set; }
        public DamageType LastDamageType { get; private set; }
        public GameObject LastDamageSource { get; private set; }
        public string LastDamageId { get; private set; }
        public bool LastDamageFromPlayer { get; private set; }

        PlayerMotor motor;
        PlayerCamera cam;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            cam = GetComponent<PlayerCamera>();
            Health = maxHealth;
        }

        void Update()
        {
            if (IsDead) return;
            if (Time.time - LastHitTime > hardDamageRecoveryDelay && HardDamage > 0f)
                HardDamage = Mathf.Max(0f, HardDamage - hardDamageRecoveryRate * Time.deltaTime);
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || GodMode) return;
            if (motor != null && motor.IsInvulnerable) return;              // i-frames do dash
            if (Time.time - LastHitTime < hitInvulnerability) return;

            float amount = Mathf.Max(0f, info.Amount);
            if (!info.FromPlayer) amount *= Difficulty.DamageTaken;   // o próprio foguete não muda com a dificuldade
            if (amount <= 0f) return;

            LastHitTime = Time.time;
            Remember(HitKind.Attack, info.Type, info.Source, info.WeaponId, info.FromPlayer);
            Health -= amount;
            HardDamage = Mathf.Min(HardDamage + amount * hardDamageFraction, Mathf.Max(0f, maxHealth - Health));

            if (motor != null && info.Knockback > 0f)
            {
                Vector3 kb = info.Direction; kb.y = Mathf.Max(kb.y, 0.25f);
                motor.AddImpulse(kb.normalized * info.Knockback);
            }
            if (cam != null) cam.AddTrauma(Mathf.Clamp(amount / 40f, 0.15f, 0.6f));

            GameEvents.RaisePlayerDamaged(amount);
            if (Health <= 0f) Die();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            amount *= Difficulty.Healing;
            float before = Health;
            Health = Mathf.Min(Health + amount, MaxHealable);
            if (Health > before + 0.01f) GameEvents.RaisePlayerHealed(Health - before);
        }

        /// <summary>
        /// Dano "de cenário" já calculado por quem chama: ignora os i-frames do dash e o multiplicador de dificuldade.
        /// Usado pelos tropeços do Ato 3 (obstáculo é parede, não um ataque que o dash atravessa).
        /// </summary>
        public void TakeDirectDamage(float amount)
        {
            if (IsDead || GodMode || amount <= 0f) return;
            LastHitTime = Time.time;
            Remember(HitKind.Direct, DamageType.Environment, null, null, false);
            Health -= amount;
            HardDamage = Mathf.Min(HardDamage + amount * hardDamageFraction, Mathf.Max(0f, maxHealth - Health));
            GameEvents.RaisePlayerDamaged(amount);
            if (Health <= 0f) Die();
        }

        /// <summary>Cura contínua sem avisar o HUD (regeneração do Ato 3: o flash de cura piscaria todo frame).</summary>
        public void Regenerate(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Health = Mathf.Min(Health + amount * Difficulty.Healing, Mathf.Max(Health, MaxHealable));
        }

        /// <summary>Morte imediata (o anjo alcança o jogador no Ato 3). Respeita o GodMode.</summary>
        public void Kill()
        {
            if (IsDead || GodMode) return;
            LastHitTime = Time.time;
            Remember(HitKind.Instant, DamageType.None, null, null, false);
            GameEvents.RaisePlayerDamaged(Mathf.Max(1f, Health));
            Die();
        }

        /// <summary>Define a vida (passagem entre cenas: a vida continua a mesma no nível seguinte).</summary>
        public void SetHealth(float health, float hardDamage = 0f)
        {
            if (IsDead) return;
            Health = Mathf.Clamp(health, 1f, maxHealth);
            HardDamage = Mathf.Clamp(hardDamage, 0f, maxHealth - Health);
        }

        /// <summary>Remove parte do dano duro (ex.: parry perfeito).</summary>
        public void RestoreHardDamage(float amount) => HardDamage = Mathf.Max(0f, HardDamage - amount);

        public void Revive()
        {
            IsDead = false;
            Health = maxHealth;
            HardDamage = 0f;
            if (cam != null) cam.SetDead(false);
            if (motor != null) motor.InputLocked = false;
        }

        void Remember(HitKind kind, DamageType type, GameObject source, string id, bool fromPlayer)
        {
            LastHitKind = kind;
            LastDamageType = type;
            LastDamageSource = source;
            LastDamageId = id;
            LastDamageFromPlayer = fromPlayer;
        }

        void Die()
        {
            Health = 0f;
            IsDead = true;
            if (cam != null) cam.SetDead(true);
            if (motor != null) motor.InputLocked = true;
            Gore.GoreSystem.Blood(transform.position + Vector3.up, Vector3.up, 60f, 0f);
            GameEvents.RaisePlayerDied();
        }
    }
}
