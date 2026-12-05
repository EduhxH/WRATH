using System;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Combat
{
    /// <summary>
    /// Corpo "malabarizável" de um inimigo (Air Combo). Enquanto o inimigo está no ar, este componente é o dono do
    /// movimento do CharacterController: o dono (HuskEnemy) para de se mover e de atacar até ele aterrissar.
    ///
    /// Fases: Rising (subindo pelo lançador) → Apex (congela no topo: velocity.y chegou a 0) → Floating (gravidade
    /// reduzida enquanto apanha; cada golpe reinicia a janela e dá um pop para cima) → Falling (gravidade normal) → chão.
    /// Spiked = cravado no chão pelo Aerial Slam: cai em linha reta e, ao tocar o solo, toma dano e solta uma onda de choque.
    /// Tiros e explosões do jogador também seguram o inimigo no ar (pop menor e janela mais curta).
    ///
    /// Imunes ao lançamento: inimigos sem este componente (o anjo), com launchable desligado (pesados) ou com isBoss.
    /// Os números do combo ficam em AirComboTuning (Inspector do AerialCombat, no jogador); aqui só o corpo (peso e gravidade).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(EnemyHealth))]
    public class JuggleBody : MonoBehaviour
    {
        public enum Phase { Grounded, Rising, Apex, Floating, Falling, Spiked }

        /// <summary>Todos os corpos ativos (o Aerial Slam procura alvos aqui).</summary>
        public static readonly List<JuggleBody> All = new List<JuggleBody>();

        [Tooltip("Desligado = imune ao lançamento (inimigos pesados): toma dano e hitstop normais, mas nunca sai do chão.")]
        public bool launchable = true;
        [Tooltip("Peso: multiplica a velocidade do lançamento e a altura dos pops (1 = Husk; menor = mais pesado, sobe menos).")]
        [Range(0.2f, 1.5f)] public float launchScale = 1f;
        [Tooltip("Gravidade própria no ar, em m/s² (o Husk usa a mesma, 30). As escalas do combo multiplicam este valor.")]
        public float gravity = 30f;
        [Tooltip("Velocidade máxima de queda em m/s (o Aerial Slam ignora este limite).")]
        public float maxFallSpeed = 40f;
        [Tooltip("Freio do deslocamento horizontal no ar, em m/s perdidos por segundo (mantém o inimigo perto do jogador).")]
        public float airDrag = 5f;
        [Tooltip("Velocidade horizontal máxima no ar (m/s): empurrões somados de vários golpes não o jogam longe.")]
        public float maxAirHorizontalSpeed = 6f;

        public Phase State => phase;
        public bool IsAirborne => phase != Phase.Grounded;
        /// <summary>No ar e ainda "malabarizável" (não está sendo cravado no chão).</summary>
        public bool IsJuggled => phase != Phase.Grounded && phase != Phase.Spiked;
        public bool IsSpiked => phase == Phase.Spiked;
        public Vector3 Velocity => velocity;
        public EnemyHealth Health => health;
        public Vector3 Center => transform.position + Vector3.up * (cc != null ? cc.center.y : 1f);
        /// <summary>Quantos golpes de sustentação já gastou neste voo (tiros contam fração).</summary>
        public float StallSpent => stallSpent;

        /// <summary>Bloqueia o lançamento (o Husk liga enquanto sai do chão).</summary>
        public bool LaunchBlocked { get; set; }

        /// <summary>Pode ser lançado agora: no chão ou já caindo (relançar no fim de um combo vale).</summary>
        public bool CanBeLaunched => launchable && !LaunchBlocked && isActiveAndEnabled && health != null && !health.IsDead
                                     && !health.isBoss && (phase == Phase.Grounded || phase == Phase.Falling);

        /// <summary>Y dos pés no topo do voo (subindo pelo lançador); fora dele, a altura atual.</summary>
        public float PredictedApexY
        {
            get
            {
                if (phase != Phase.Rising || velocity.y <= 0f) return transform.position.y;
                return transform.position.y + velocity.y * velocity.y / (2f * Mathf.Max(0.01f, gravity));
            }
        }

        /// <summary>Saiu do chão pelo lançador.</summary>
        public event Action Launched;
        /// <summary>Aterrissou. true = veio cravado pelo Aerial Slam.</summary>
        public event Action<bool> Landed;

        CharacterController cc;
        EnemyHealth health;
        Phase phase = Phase.Grounded;
        Vector3 velocity;
        float apexUntil, stallUntil, hitFreezeUntil;
        float stallSpent;
        GameObject spikeSource;
        float spikeDamage, spikeShockRadius, spikeShockDamage;

        static readonly IDamageable[] ShockBuffer = new IDamageable[32];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        /// <summary>Números do combo: os do jogador (AerialCombat) ou os padrões.</summary>
        static AirComboTuning Tuning
        {
            get
            {
                var p = WrathPlayer.Instance;
                return p != null && p.Aerial != null ? p.Aerial.tuning : AirComboTuning.Default;
            }
        }

        /// <summary>O corpo de quem tomou o golpe (null = imune: chefe, cristal, estátua...).</summary>
        public static JuggleBody Of(IDamageable d)
        {
            var c = d as Component;
            return c != null ? c.GetComponent<JuggleBody>() : null;
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = GetComponent<EnemyHealth>();
        }

        void OnEnable()
        {
            All.Add(this);
            if (health != null) health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            All.Remove(this);
            if (health != null) health.Damaged -= OnDamaged;
            // desligado no ar: devolve o corpo ao dono (que tem a própria gravidade)
            phase = Phase.Grounded;
            velocity = Vector3.zero;
        }

        // =====================================================================
        // API (chamada pelo AerialCombat)
        // =====================================================================

        /// <summary>Lança para cima (golpe lançador). false = imune ou não pode agora.</summary>
        public bool Launch(float velocityY, Vector3 horizontal)
        {
            if (!CanBeLaunched) return false;
            phase = Phase.Rising;
            velocity = horizontal * launchScale + Vector3.up * (velocityY * launchScale);
            stallSpent = 0f;
            stallUntil = 0f;
            apexUntil = 0f;
            Launched?.Invoke();
            return true;
        }

        /// <summary>
        /// Golpe no ar: segura o inimigo flutuando (gravidade reduzida por 'window' segundos) e dá um pop de 'popHeight'
        /// metros. cost = quanto do limite de sustentação (AirComboTuning.maxSustainedHits) o golpe gasta; cada golpe
        /// sobe menos que o anterior (popFalloff). 'freeze' = segundos de câmera lenta local (o inimigo "pesa" na lâmina).
        /// false = não segurou (no chão, cravado ou o limite acabou: ele só cai).
        /// </summary>
        public bool Stall(float popHeight, float window, float cost, Vector3 push, float freeze)
        {
            if (!IsJuggled || health.IsDead) return false;
            var t = Tuning;
            if (freeze > 0f) hitFreezeUntil = Mathf.Max(hitFreezeUntil, Time.time + freeze);

            Vector3 h = new Vector3(velocity.x + push.x, 0f, velocity.z + push.z);
            h = Vector3.ClampMagnitude(h, maxAirHorizontalSpeed);
            velocity.x = h.x;
            velocity.z = h.z;

            if (stallSpent >= t.maxSustainedHits) return false;
            stallUntil = Mathf.Max(stallUntil, Time.time + window);
            // ainda subindo pelo lançador: não corta a subida nem gasta o limite, só garante a janela depois do topo
            if (phase == Phase.Rising) return true;

            float strength = Mathf.Pow(Mathf.Clamp01(t.popFalloff), stallSpent);
            stallSpent += Mathf.Max(0f, cost);
            float g = gravity * Mathf.Max(0.01f, t.aerialGravityScale);
            velocity.y = Mathf.Sqrt(2f * g * Mathf.Max(0f, popHeight * strength * launchScale));
            phase = Phase.Floating;
            return true;
        }

        /// <summary>
        /// Aerial Slam: crava o inimigo no chão em linha reta. Ao tocar o solo ele toma 'impactDamage' e solta uma onda de
        /// choque ('shockDamage' em 'shockRadius' metros) nos inimigos em volta.
        /// </summary>
        public bool Spike(float speed, float impactDamage, float shockRadius, float shockDamage, GameObject source)
        {
            if (!IsAirborne || health.IsDead) return false;
            phase = Phase.Spiked;
            velocity = Vector3.down * Mathf.Max(1f, speed);
            spikeSource = source;
            spikeDamage = impactDamage;
            spikeShockRadius = shockRadius;
            spikeShockDamage = shockDamage;
            hitFreezeUntil = 0f;
            return true;
        }

        // =====================================================================

        void OnDamaged(DamageInfo info)
        {
            // tiros e explosões do jogador seguram o inimigo no ar; a espada (Melee) passa pelo AerialCombat e o slam crava
            if (!IsJuggled || !info.FromPlayer) return;
            if (info.Has(DamageType.Melee) || info.Has(DamageType.Slam)) return;
            var t = Tuning;
            float pop = t.shotPopHeight * (info.Has(DamageType.Explosion) ? t.explosionPopScale : 1f);
            Vector3 push = info.Direction;
            push.y = 0f;
            push = push.sqrMagnitude > 0.0001f ? push.normalized * Mathf.Min(info.Knockback * t.shotPushScale, 4f) : Vector3.zero;
            Stall(pop, t.shotStallWindow, t.shotStallCost, push, 0f);
        }

        void Update()
        {
            if (phase == Phase.Grounded) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (health.IsDead) return;   // explode no fim do frame

            var t = Tuning;
            float now = Time.time;
            // hitstop local (como o FlowSlayer): logo depois de um golpe o inimigo quase para no ar
            if (now < hitFreezeUntil) dt *= Mathf.Clamp01(t.victimHitFreezeScale);

            switch (phase)
            {
                case Phase.Rising:
                    velocity.y -= gravity * dt;
                    if (velocity.y <= 0f)
                    {
                        // ÁPICE: congela no topo para abrir o combo
                        phase = Phase.Apex;
                        velocity.y = 0f;
                        apexUntil = now + t.apexFreezeTime;
                    }
                    break;

                case Phase.Apex:
                    velocity.y -= gravity * t.apexGravityScale * dt;
                    if (now >= apexUntil) phase = now < stallUntil ? Phase.Floating : Phase.Falling;
                    break;

                case Phase.Floating:
                    velocity.y -= gravity * t.aerialGravityScale * dt;
                    if (now >= stallUntil) phase = Phase.Falling;
                    break;

                case Phase.Falling:
                    velocity.y -= gravity * dt;
                    break;

                case Phase.Spiked:
                    velocity.x = 0f;
                    velocity.z = 0f;
                    break;
            }

            if (phase != Phase.Spiked)
            {
                velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
                Vector3 h = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), Vector3.zero, airDrag * dt);
                velocity.x = h.x;
                velocity.z = h.z;
            }

            CollisionFlags flags = cc.Move(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
            if (velocity.y <= 0f && phase != Phase.Rising && ((flags & CollisionFlags.Below) != 0 || cc.isGrounded)) Land();
        }

        void Land()
        {
            bool spiked = phase == Phase.Spiked;
            phase = Phase.Grounded;
            velocity = Vector3.zero;
            stallSpent = 0f;
            stallUntil = 0f;
            apexUntil = 0f;
            hitFreezeUntil = 0f;
            if (spiked) SpikeImpact();
            Landed?.Invoke(spiked);
        }

        void SpikeImpact()
        {
            Vector3 pos = transform.position;
            var t = Tuning;
            GoreSystem.Dust(pos, 2.6f);
            Sfx.Play("player/slam_impact", pos, 1f, 0.85f, range: 45f, maxInstances: 2, priority: 30);
            TimeController.Hitstop(t.spikeImpactHitstop);
            var player = WrathPlayer.Instance;
            if (player != null && player.Camera != null) player.Camera.AddTrauma(0.3f);

            var source = spikeSource;
            spikeSource = null;
            // onda de choque nos outros (antes do dano em si: se ele morrer, o collider some no fim do frame de qualquer jeito)
            if (spikeShockRadius > 0f && spikeShockDamage > 0f)
            {
                int n = DamageUtil.OverlapDamageables(pos + Vector3.up * 0.5f, spikeShockRadius, ShockBuffer);
                for (int i = 0; i < n; i++)
                {
                    var d = ShockBuffer[i];
                    ShockBuffer[i] = null;
                    if (d == null || d.IsDead || ReferenceEquals(d, health) || d is PlayerHealth) continue;
                    Vector3 p = DamageUtil.PositionOf(d);
                    Vector3 dir = p - pos;
                    dir.y = 0f;
                    d.TakeDamage(new DamageInfo(spikeShockDamage, p + Vector3.up, dir + Vector3.up * 0.5f, DamageType.Slam, source, true, 10f, "slam"));
                }
            }
            if (spikeDamage > 0f)
                health.TakeDamage(new DamageInfo(spikeDamage, Center, Vector3.down, DamageType.Slam, source, true, 0f, "slam"));
        }
    }
}
