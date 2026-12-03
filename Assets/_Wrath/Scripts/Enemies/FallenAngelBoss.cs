using System.Collections;
using UnityEngine;
using Wrath.Combat;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;
using Wrath.Weapons;

namespace Wrath.Enemies
{
    /// <summary>
    /// BOSS DA DEMO — o anjo caído do 1º círculo.
    ///
    /// Fase 1 (100%–50%): Rajada da Auréola (orbes apáveis), Mergulho da Lança (telegrafado, dá pra aparar
    ///                    e atordoar), Pilares do Juízo (círculos no chão).
    /// Fase 2 (&lt;50%):     mais rápido, auréola rachada vermelha, Tempestade de Penas, teleporte e invoca Cascas.
    /// Morte: chuva de sangue em câmera lenta, explode em gibs e deixa a relíquia (Fragmento da Auréola).
    ///
    /// Ele "fala", mas o humano não entende a língua dos anjos (legendas embaralhadas) — gancho da história.
    /// </summary>
    [RequireComponent(typeof(EnemyHealth))]
    public class FallenAngelBoss : MonoBehaviour, IParryable
    {
        [Header("Identidade")]
        public string bossName = "THE FIRST FALLEN";
        public string bossSubtitle = "Seraph of the First Circle";
        public float maxHealth = 3500f;

        [Header("Arena")]
        public Transform arenaCenter;
        public float arenaRadius = 26f;

        [Header("Movimento")]
        public float hoverHeight = 6.5f;
        public float orbitDistance = 14f;
        public float moveSmoothTime = 0.55f;

        [Header("Ataques")]
        public float orbSpeed = 24f;
        public float orbDamage = 15f;
        public float spearDamage = 35f;
        public float spearSpeed = 50f;
        public float pillarDamage = 28f;
        public float featherDamage = 10f;
        public int summonCount = 3;

        public bool IsStarted { get; private set; }
        public int Phase { get; private set; }
        public EnemyHealth Health => health;

        EnemyHealth health;
        AngelVisual visual;
        CapsuleCollider body;
        Coroutine brain;
        Vector3 targetPos;
        Vector3 moveVel;
        bool manualMove;
        float speedMul = 1f;
        bool diving;
        bool spearWindup;
        float spearWindupEnd;
        bool staggered;
        float lastFlinch = -10f;
        int lastAttack = -1;
        bool summonedAt25;
        float groundY;

        public bool CanBeParried => !staggered && (diving || (spearWindup && Time.time > spearWindupEnd - 0.35f));
        public Vector3 ParryPoint => transform.position;

        void Awake()
        {
            health = GetComponent<EnemyHealth>();
            health.displayName = bossName;
            health.isBoss = true;
            health.healMultiplier = 0.3f;
            health.aimHeight = 0.3f;
            health.styleValue = 1500;
            health.ResetHealth(maxHealth);

            body = GetComponent<CapsuleCollider>();
            if (body == null) body = gameObject.AddComponent<CapsuleCollider>();
            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;   // collider que se move por código
            rb.useGravity = false;
            body.height = 3.6f;
            body.radius = 0.95f;
            body.center = new Vector3(0f, -0.2f, 0f);

            visual = GetComponentInChildren<AngelVisual>();
            if (visual == null) visual = gameObject.AddComponent<AngelVisual>();
            targetPos = transform.position;
        }

        void Start()
        {
            health.CacheRenderers();
            groundY = arenaCenter != null ? arenaCenter.position.y : 0f;
        }

        void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        /// <summary>Começa a luta (chamado pelo GameDirector).</summary>
        public void Begin()
        {
            if (IsStarted) return;
            IsStarted = true;
            brain = StartCoroutine(IntroThenFight());
        }

        // =====================================================================
        // Cérebro
        // =====================================================================

        IEnumerator IntroThenFight()
        {
            health.Invulnerable = true;
            Vector3 center = Center();
            Vector3 start = center + Vector3.up * 35f;
            Vector3 end = center + Vector3.up * hoverHeight;
            transform.position = start;
            manualMove = true;
            visual.SetCharge(1f, new Color(1f, 0.85f, 0.5f));
            JudgementPillar.Spawn(GroundPoint(center), 3f, 2.4f, 0f, gameObject);

            float t = 0f;
            while (t < 2.6f)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 2.6f), 3f);
                transform.position = Vector3.Lerp(start, end, k);
                FacePlayer(180f);
                yield return null;
            }
            manualMove = false;
            targetPos = end;
            visual.SetCharge(0f, Color.white);
            visual.Flash(0.3f);

            GameEvents.RaiseBigMessage(bossName, bossSubtitle);
            Speak(3.5f);
            yield return new WaitForSeconds(2.2f);

            health.Invulnerable = false;
            Phase = 1;
            GameEvents.RaiseBossStarted(health);
            brain = StartCoroutine(FightLoop());
        }

        IEnumerator FightLoop()
        {
            while (!health.IsDead)
            {
                if (Phase == 1 && health.Normalized <= 0.5f) yield return PhaseTransition();
                if (Phase == 2 && !summonedAt25 && health.Normalized <= 0.25f)
                {
                    summonedAt25 = true;
                    yield return Summon(summonCount);
                }

                yield return NextAttack();
                if (health.IsDead) yield break;

                if (Phase == 2 && Random.value < 0.35f) yield return Blink();
                else yield return Reposition(Phase == 1 ? Random.Range(0.7f, 1.3f) : Random.Range(0.35f, 0.8f));
            }
        }

        IEnumerator NextAttack()
        {
            int count = Phase == 1 ? 3 : 4;
            int pick;
            do pick = Random.Range(0, count); while (pick == lastAttack && count > 1);
            lastAttack = pick;
            switch (pick)
            {
                case 0: yield return HaloVolley(); break;
                case 1: yield return SpearDive(); break;
                case 2: yield return Judgement(); break;
                default: yield return FeatherStorm(); break;
            }
        }

        IEnumerator PhaseTransition()
        {
            Phase = 2;
            speedMul = 1.3f;
            health.Invulnerable = true;
            visual.SetCorrupted();
            visual.CurrentPose = AngelVisual.Pose.ArmsUp;
            visual.Flash(0.4f);
            TimeController.SlowMotion(0.35f, 1.1f);
            Speak(3f);
            GameEvents.RaiseBigMessage("", "THE HALO CRACKS");

            // onda de choque empurra o jogador
            var p = WrathPlayer.Instance;
            if (p != null)
            {
                Vector3 d = p.transform.position - transform.position; d.y = 0f;
                if (d.magnitude < 16f) p.Motor.AddImpulse(d.normalized * 20f + Vector3.up * 9f);
                p.Camera.AddTrauma(0.6f);
            }
            GoreSystem.Blood(transform.position, Vector3.up, 120f, 0f);
            yield return new WaitForSeconds(1.6f);
            health.Invulnerable = false;
            visual.CurrentPose = AngelVisual.Pose.Idle;
            yield return Summon(summonCount);
        }

        // =====================================================================
        // Ataques
        // =====================================================================

        IEnumerator HaloVolley()
        {
            visual.CurrentPose = AngelVisual.Pose.ArmsUp;
            visual.SetCharge(1f, new Color(1f, 0.85f, 0.45f));
            yield return new WaitForSeconds(0.55f / speedMul);

            int bursts = Phase == 1 ? 3 : 4;
            int count = Phase == 1 ? 7 : 9;
            for (int b = 0; b < bursts; b++)
            {
                Vector3 origin = transform.position + transform.forward * 1.2f + Vector3.up * 1.5f;
                Vector3 aim = (PredictPlayer(0.25f) - origin).normalized;
                float spread = 60f;
                for (int i = 0; i < count; i++)
                {
                    float ang = Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1));
                    if (b % 2 == 1) ang += spread / (count - 1) * 0.5f;
                    Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * aim;
                    var proj = Projectile.Spawn(ProjectileKind.HolyOrb, origin, dir, orbSpeed * speedMul, orbDamage, gameObject, false);
                    proj.knockback = 4f;
                    proj.lifetime = 5f;
                }
                visual.Flash(0.06f);
                yield return new WaitForSeconds(0.38f / speedMul);
            }
            visual.SetCharge(0f, Color.white);
            visual.CurrentPose = AngelVisual.Pose.Idle;
        }

        IEnumerator SpearDive()
        {
            // preparação (aviso visual + sonoro futuramente). Os últimos 0.35s = janela de parry
            visual.CurrentPose = AngelVisual.Pose.SpearRaise;
            visual.SetCharge(1f, new Color(1f, 0.2f, 0.05f));
            targetPos = transform.position + Vector3.up * 2.5f;
            float wind = 0.9f / speedMul;
            spearWindup = true;
            spearWindupEnd = Time.time + wind;
            yield return new WaitForSeconds(Mathf.Max(0f, wind - 0.3f));
            visual.Flash(0.3f);
            GoreSystem.Sparks(visual.SpearTip, Vector3.up, 20, new Color(1f, 0.3f, 0.1f));
            yield return new WaitForSeconds(0.3f);
            spearWindup = false;

            // mergulho
            var p = WrathPlayer.Instance;
            Vector3 target = p != null ? p.Center : Center();
            Vector3 dir = (target - transform.position).normalized;
            visual.CurrentPose = AngelVisual.Pose.Dive;
            manualMove = true;
            diving = true;
            bool hitPlayer = false;
            float t = 0f;
            while (t < 0.75f)
            {
                float dt = Time.deltaTime;
                t += dt;
                transform.position += dir * spearSpeed * speedMul * dt;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z).normalized + Vector3.down * 0.01f), 10f * dt);

                if (!hitPlayer && p != null && !p.Health.IsDead && Vector3.Distance(p.Center, transform.position) < 2.4f)
                {
                    hitPlayer = true;
                    p.Health.TakeDamage(new DamageInfo(spearDamage, p.Center, dir, DamageType.Melee, gameObject, false, 22f, "spear"));
                }
                if (transform.position.y <= groundY + 1.6f || !InsideArena(transform.position, 1f))
                {
                    transform.position = new Vector3(transform.position.x, Mathf.Max(transform.position.y, groundY + 1.6f), transform.position.z);
                    GroundImpact();
                    break;
                }
                yield return null;
            }
            diving = false;

            // preso no chão um instante: janela para punir
            visual.CurrentPose = AngelVisual.Pose.Stagger;
            visual.SetCharge(0f, Color.white);
            health.DamageTakenMultiplier = 1.25f;
            targetPos = transform.position;
            manualMove = false;
            yield return new WaitForSeconds(1.0f / speedMul);
            health.DamageTakenMultiplier = 1f;
            visual.CurrentPose = AngelVisual.Pose.Idle;
        }

        void GroundImpact()
        {
            GoreSystem.Dust(new Vector3(transform.position.x, groundY, transform.position.z), 2.5f);
            var p = WrathPlayer.Instance;
            if (p == null) return;
            Vector3 d = p.transform.position - transform.position; d.y = 0f;
            if (d.magnitude < 5f && p.Motor.IsGrounded)
                p.Health.TakeDamage(new DamageInfo(spearDamage * 0.5f, p.Center, d + Vector3.up, DamageType.Explosion, gameObject, false, 12f, "spear_impact"));
            p.Camera.AddTrauma(Mathf.Clamp01(1f - d.magnitude / 25f) * 0.5f);
        }

        IEnumerator Judgement()
        {
            visual.CurrentPose = AngelVisual.Pose.ArmsUp;
            visual.SetCharge(1f, new Color(1f, 0.9f, 0.6f));
            yield return new WaitForSeconds(0.35f / speedMul);

            int waves = Phase == 1 ? 1 : 2;
            for (int w = 0; w < waves; w++)
            {
                var p = WrathPlayer.Instance;
                Vector3 c = p != null ? p.transform.position : Center();
                JudgementPillar.Spawn(GroundPoint(PredictPlayer(0.6f)), 2.6f, 1.0f / speedMul, pillarDamage, gameObject);
                int extra = Phase == 1 ? 4 : 6;
                for (int i = 0; i < extra; i++)
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(3f, 8f);
                    Vector3 pos = c + new Vector3(r.x, 0f, r.y);
                    if (InsideArena(pos, 1f)) JudgementPillar.Spawn(GroundPoint(pos), 2.6f, (1.0f + i * 0.08f) / speedMul, pillarDamage, gameObject);
                }
                yield return new WaitForSeconds(0.7f / speedMul);
            }
            yield return new WaitForSeconds(0.6f);
            visual.SetCharge(0f, Color.white);
            visual.CurrentPose = AngelVisual.Pose.Idle;
        }

        IEnumerator FeatherStorm()
        {
            visual.CurrentPose = AngelVisual.Pose.WingsSpread;
            visual.SetCharge(1f, new Color(1f, 0.3f, 0.1f));
            yield return new WaitForSeconds(0.45f / speedMul);

            var p = WrathPlayer.Instance;
            for (int ring = 0; ring < 3; ring++)
            {
                Vector3 origin = transform.position + Vector3.up * 0.8f;
                float playerY = p != null ? p.Center.y : groundY + 1f;
                const int n = 14;
                for (int i = 0; i < n; i++)
                {
                    float a = (i * 360f / n + ring * 12f) * Mathf.Deg2Rad;
                    Vector3 flat = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 dir = (flat + Vector3.up * ((playerY - origin.y) / 14f)).normalized;
                    Projectile.Spawn(ProjectileKind.Feather, origin + flat * 1.2f, dir, 19f * speedMul, featherDamage, gameObject, false);
                }
                if (p != null)
                {
                    var aimed = Projectile.Spawn(ProjectileKind.Feather, origin, (p.Center - origin).normalized, 26f, featherDamage * 1.5f, gameObject, false);
                    aimed.homingTarget = p.transform;
                    aimed.homingDegreesPerSecond = 35f;
                }
                visual.Flash(0.05f);
                yield return new WaitForSeconds(0.32f / speedMul);
            }
            visual.SetCharge(0f, Color.white);
            visual.CurrentPose = AngelVisual.Pose.Idle;
        }

        IEnumerator Summon(int count)
        {
            visual.CurrentPose = AngelVisual.Pose.ArmsUp;
            visual.SetCharge(1f, new Color(1f, 0.1f, 0.05f));
            Speak(2f);
            Vector3 c = Center();
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 pos = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(8f, Mathf.Max(9f, arenaRadius - 6f));
                pos = GroundPoint(pos);
                GoreSystem.Blood(pos + Vector3.up * 0.5f, Vector3.up, 40f, 0f);
                HuskEnemy.Spawn(pos, Quaternion.LookRotation(c - pos));
                yield return new WaitForSeconds(0.25f);
            }
            yield return new WaitForSeconds(0.6f);
            visual.SetCharge(0f, Color.white);
            visual.CurrentPose = AngelVisual.Pose.Idle;
        }

        IEnumerator Blink()
        {
            visual.Flash(0.15f);
            GoreSystem.Sparks(transform.position, Vector3.up, 25, new Color(1f, 0.3f, 0.1f));
            var p = WrathPlayer.Instance;
            Vector3 c = p != null ? p.transform.position : Center();
            for (int tries = 0; tries < 8; tries++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 pos = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbitDistance;
                pos.y = groundY + hoverHeight + Random.Range(-1f, 2f);
                if (!InsideArena(pos, 3f)) continue;
                transform.position = pos;
                targetPos = pos;
                moveVel = Vector3.zero;
                break;
            }
            GoreSystem.Sparks(transform.position, Vector3.up, 25, new Color(1f, 0.3f, 0.1f));
            visual.Flash(0.15f);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator Reposition(float duration)
        {
            var p = WrathPlayer.Instance;
            Vector3 c = p != null ? p.transform.position : Center();
            Vector3 from = transform.position - c; from.y = 0f;
            float baseAng = Mathf.Atan2(from.z, from.x) * Mathf.Rad2Deg;
            float ang = baseAng + Random.Range(40f, 110f) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 dir = Quaternion.Euler(0f, -ang, 0f) * Vector3.right;
            Vector3 pos = c + dir * (orbitDistance + Random.Range(-3f, 3f));
            pos.y = groundY + hoverHeight + Random.Range(-1.5f, 1.5f);
            targetPos = ClampToArena(pos, 3f);
            yield return new WaitForSeconds(duration);
        }

        // =====================================================================
        // Reações
        // =====================================================================

        public void OnParried(GameObject parrier)
        {
            if (!CanBeParried) return;
            GameEvents.RaiseStyle("GRACE REVOKED", 400);
            health.TakeDamage(new DamageInfo(140f, transform.position, transform.position - parrier.transform.position, DamageType.Melee | DamageType.Parried, parrier, true, 0f, "parry"));
            if (!health.IsDead) StartStagger(3f);
        }

        void OnDamaged(DamageInfo info)
        {
            // projétil devolvido acertou: tranco rápido (no máximo a cada 3s)
            if (info.Has(DamageType.Parried) && !staggered && !diving && Time.time - lastFlinch > 3f && !health.IsDead && Phase > 0)
            {
                lastFlinch = Time.time;
                StartStagger(0.6f);
            }
        }

        void StartStagger(float duration)
        {
            if (brain != null) StopCoroutine(brain);
            brain = StartCoroutine(StaggerRoutine(duration));
        }

        IEnumerator StaggerRoutine(float duration)
        {
            staggered = true;
            diving = false;
            spearWindup = false;
            manualMove = false;
            visual.CurrentPose = AngelVisual.Pose.Stagger;
            visual.SetCharge(0f, Color.white);
            health.DamageTakenMultiplier = 1.5f;
            if (duration > 1f) targetPos = new Vector3(transform.position.x, groundY + 1.8f, transform.position.z); // cai no chão
            yield return new WaitForSeconds(duration);
            health.DamageTakenMultiplier = 1f;
            staggered = false;
            visual.CurrentPose = AngelVisual.Pose.Idle;
            targetPos = transform.position + Vector3.up * hoverHeight * 0.5f;
            if (!health.IsDead) brain = StartCoroutine(FightLoop());
        }

        void OnDied(DamageInfo info)
        {
            if (brain != null) StopCoroutine(brain);
            StartCoroutine(DeathSequence());
        }

        IEnumerator DeathSequence()
        {
            manualMove = true;
            diving = false;
            visual.CurrentPose = AngelVisual.Pose.Stagger;
            TimeController.SlowMotion(0.3f, 2.4f);
            Speak(3f);
            GameEvents.RaiseStyle("DEICIDE", 2000);

            for (int i = 0; i < 9; i++)
            {
                GoreSystem.Blood(transform.position + Random.insideUnitSphere * 1.2f, Random.onUnitSphere + Vector3.up, 90f, 0f);
                visual.Flash(0.05f);
                transform.position += Random.insideUnitSphere * 0.15f;
                yield return new WaitForSecondsRealtime(0.16f);
            }

            // cai
            Vector3 start = transform.position;
            Vector3 ground = new Vector3(start.x, groundY + 1.2f, start.z);
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.unscaledDeltaTime;
                transform.position = Vector3.Lerp(start, ground, t / 0.5f);
                yield return null;
            }

            GoreSystem.Explode(transform.position, 2.2f, 36);
            ExplosionVisual.Spawn(transform.position, 4f);
            var p = WrathPlayer.Instance;
            if (p != null) p.Camera.AddTrauma(0.8f);

            // as Cascas viram pó junto
            foreach (var e in EnemyHealth.All.ToArray())
                if (e != null && e != health && !e.IsDead)
                    e.Kill(new DamageInfo(1f, e.AimPoint, Vector3.up, DamageType.Environment, gameObject, false));

            EnchantmentPickup.Spawn(GroundPoint(transform.position) + Vector3.up * 1.3f, SwordEnchantment.HaloFragment());
            GameEvents.RaiseBossDefeated(health);

            visual.CurrentPose = AngelVisual.Pose.Dead;
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            body.enabled = false;
        }

        // =====================================================================
        // Movimento / util
        // =====================================================================

        void Update()
        {
            if (!IsStarted || health.IsDead) return;
            if (!manualMove)
            {
                transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref moveVel, moveSmoothTime / speedMul, 40f);
                FacePlayer(240f);
            }
        }

        void FacePlayer(float degPerSec)
        {
            var p = WrathPlayer.Instance;
            if (p == null) return;
            Vector3 d = p.transform.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degPerSec * Time.deltaTime);
        }

        Vector3 PredictPlayer(float seconds)
        {
            var p = WrathPlayer.Instance;
            if (p == null) return Center();
            Vector3 v = p.Motor.Velocity; v.y *= 0.3f;
            return p.Center + v * seconds;
        }

        Vector3 Center() => arenaCenter != null ? arenaCenter.position : new Vector3(0f, groundY, 0f);

        bool InsideArena(Vector3 pos, float margin)
        {
            Vector3 d = pos - Center(); d.y = 0f;
            return d.magnitude <= arenaRadius - margin;
        }

        Vector3 ClampToArena(Vector3 pos, float margin)
        {
            Vector3 c = Center();
            Vector3 d = pos - c; float y = pos.y; d.y = 0f;
            d = Vector3.ClampMagnitude(d, arenaRadius - margin);
            return new Vector3(c.x + d.x, y, c.z + d.z);
        }

        Vector3 GroundPoint(Vector3 pos)
        {
            Vector3 origin = new Vector3(pos.x, groundY + 20f, pos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<EnemyHealth>() == null)
                return hit.point;
            return new Vector3(pos.x, groundY, pos.z);
        }

        void Speak(float duration) => GameEvents.RaiseSubtitle(bossName, Glossolalia.Line(), duration);
    }

    /// <summary>A língua dos anjos: o humano ouve, mas não entende.</summary>
    public static class Glossolalia
    {
        const string Glyphs = "ΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ";

        public static string Line()
        {
            int words = Random.Range(3, 7);
            var sb = new System.Text.StringBuilder();
            for (int w = 0; w < words; w++)
            {
                int len = Random.Range(2, 7);
                for (int i = 0; i < len; i++) sb.Append(Glyphs[Random.Range(0, Glyphs.Length)]);
                sb.Append(w < words - 1 ? " " : "...");
            }
            return sb.ToString();
        }
    }
}
