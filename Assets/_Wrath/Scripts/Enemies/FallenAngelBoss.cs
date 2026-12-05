using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Wrath.Combat;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;
using Wrath.Shared;
using Wrath.Weapons;
using Pose = Wrath.Enemies.AngelVisual.Pose;

namespace Wrath.Enemies
{
    /// <summary>
    /// BOSS DA DEMO: o anjo caído do 1º círculo (modelo low poly em Resources/Models/fallen_angel.glb).
    ///
    /// Fase 1 (100%–50%), combate à distância e controle de área, flutuando a meia altura:
    ///   • Chuva de Penas Douradas: abre as asas e dispara penas-lâmina em leque ou em espiral (dá pra aparar).
    ///   • Pilares de Luz: círculos luminosos se enchem no chão e um feixe cai do céu (perseguição, chuva, anel).
    ///   • Investida Celestial: recua, aponta a espada (linha de mira) e avança em linha reta deixando fogo.
    ///     Aparar no fim da mira ou durante a investida atordoa (GRACE REVOKED).
    ///   • Rajada da Coluna (se coverAnchors estiver preenchido): dispara rajadas de luz corrompida mirando no jogador;
    ///     as colunas servem de cobertura. Com canTeleport, antes se teleporta para o lado de fora de uma coluna e
    ///     também se teleporta entre as colunas ao reposicionar. Sem canTeleport (padrão, 1ª luta) só se move voando.
    ///   Ponto fraco: a auréola (WeakPoint) recebe dano x2,5 de tiros certeiros.
    /// Fim da fase 1 com endAfterPhase1 (Ato 2): aos 50% ele grita, fica invulnerável, dispara
    /// LevelEvents.OnBossPhase1Defeated (o chão da arena quebra) e some no alto. A perseguição continua no Ato 3.
    /// Fase 2 (&lt;50%), a auréola racha, as cores viram carmesim/violeta e ele desce ao chão:
    ///   • Combo da Lâmina Flamejante: 2 cortes horizontais + golpe vertical que solta uma onda de choque linear.
    ///   • Explosão da Auréola: recolhe as asas, flutua e solta anéis de energia rentes ao chão (pule por cima).
    ///   • Julgamento Divino (aos 35% e 12%): sobe bem alto, fica invulnerável e carrega uma esfera. Esconda-se
    ///     atrás dos pilares (a luz da esfera faz sombra: sombra = seguro) ou quebre os cristais para cancelar.
    ///   Ainda usa as penas, os pilares e a investida, mais rápido. Aos 25% invoca Cascas.
    /// Morte: chuva de sangue em câmera lenta, explode em gibs e deixa a relíquia (Fragmento da Auréola).
    ///
    /// Teste rápido: no Play Mode, botão direito no componente → "Testar: ..." força um ataque.
    /// </summary>
    [RequireComponent(typeof(EnemyHealth))]
    public class FallenAngelBoss : MonoBehaviour, IParryable
    {
        public enum Attack { FeatherRain, PillarsOfLight, CelestialDash, BladeCombo, HaloNova, DivineJudgement, CoverVolley }

        [Header("Identidade")]
        public string bossName = "THE FIRST FALLEN";
        public string bossSubtitle = "Seraph of the First Circle";
        public float maxHealth = 3500f;

        [Header("Arena")]
        public Transform arenaCenter;
        public float arenaRadius = 26f;
        [Tooltip("Pontos ao lado das colunas para onde ele se teleporta na fase 1 (o Level12World preenche em runtime).")]
        public Transform[] coverAnchors;
        [Tooltip("Ligado: ele se teleporta (para as colunas na fase 1, para perto do jogador na fase 2). " +
                 "Desligado (1ª luta, mais fácil): só se move voando, e a Rajada da Coluna sai de onde ele estiver.")]
        public bool canTeleport = false;

        [Header("Fluxo dos atos")]
        [Tooltip("Ligado (Ato 2): aos 50% ele grita, o chão quebra e o jogo segue para o Ato 3 (LevelEvents.OnBossPhase1Defeated). " +
                 "Desligado: segue para a fase 2 corpo a corpo, como na luta antiga.")]
        public bool endAfterPhase1 = true;
        [Tooltip("Multiplicador de dano na auréola (só tiros certeiros).")]
        public float weakPointMultiplier = 2.5f;

        [Header("Movimento")]
        public float hoverHeight = 6.5f;
        public float orbitDistance = 14f;
        public float moveSmoothTime = 0.55f;
        [Tooltip("Velocidade máxima no chão (fase 2).")]
        public float groundSpeed = 13f;
        [Tooltip("Altura do pivô acima do chão quando ele está de pé (o modelo tem os pés em y = -2).")]
        public float feetOffset = 2.05f;

        [Header("Fase 1: distância")]
        public float featherSpeed = 22f;
        public float featherDamage = 10f;
        public float pillarDamage = 28f;
        public float pillarRadius = 2.6f;
        [FormerlySerializedAs("spearDamage")] public float dashDamage = 35f;
        [FormerlySerializedAs("spearSpeed")] public float dashSpeed = 55f;
        public float fireTrailDamage = 8f;

        [Header("Fase 2: corpo a corpo")]
        public float slashDamage = 22f;
        public float heavyDamage = 30f;
        public float shockwaveDamage = 25f;
        public float novaDamage = 25f;

        [Header("Julgamento Divino")]
        public float judgementDamage = 80f;
        public float judgementChargeTime = 7.5f;
        public float judgementHeight = 10f;
        public int crystalCount = 4;
        public float crystalHealth = 110f;
        [Tooltip("Frações de vida (fase 2) em que o Julgamento Divino acontece.")]
        public float[] judgementThresholds = { 0.35f, 0.12f };

        [Header("Invocação")]
        public int summonCount = 3;

        public bool IsStarted { get; private set; }
        public int Phase { get; private set; }
        /// <summary>A 1ª barra acabou (Ato 2): ele está gritando ou já foi embora.</summary>
        public bool Phase1Over { get; private set; }
        public EnemyHealth Health => health;

        EnemyHealth health;
        AngelVisual visual;
        CapsuleCollider body;
        TrailRenderer dashTrail;
        Coroutine brain;
        Vector3 targetPos;
        Vector3 moveVel;
        bool manualMove;
        bool grounded;          // fase 2: anda no chão
        float airLift;          // fase 2: altura extra sobre o chão (flutuar durante alguns ataques)
        float speedMul = 1f;
        bool dashing;
        float parryFrom = -1f, parryTo = -1f;
        bool staggered;
        float lastFlinch = -10f;
        Attack lastAttack = Attack.DivineJudgement;
        bool summonedAt25;
        int judgementsDone;
        float groundY;
        int lastAnchor = -1;
        LineRenderer aimLine;
        JudgementOrbFX activeOrb;
        readonly List<JudgementCrystal> crystals = new List<JudgementCrystal>();
        SfxHandle aimSound, novaCharge, judgementCharge;   // sons longos que param se o ataque for interrompido

        public bool CanBeParried => !staggered && !health.IsDead && (dashing || (Time.time >= parryFrom && Time.time <= parryTo));

        public Vector3 ParryPoint
        {
            get
            {
                var p = WrathPlayer.Instance;
                return p != null && body != null && body.enabled ? body.ClosestPoint(p.EyePosition) : transform.position;
            }
        }

        AngelPalette Pal => visual != null ? visual.Palette : AngelPalette.Holy;

        void Awake()
        {
            health = GetComponent<EnemyHealth>();
            health.displayName = bossName;
            health.isBoss = true;
            health.healMultiplier = 0.3f;
            health.aimHeight = 0.3f;
            health.styleValue = 1500;
            health.ResetHealth(maxHealth * Difficulty.EnemyHealth);
            speedMul = Difficulty.EnemySpeed;

            body = GetComponent<CapsuleCollider>();
            if (body == null) body = gameObject.AddComponent<CapsuleCollider>();
            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;   // collider que se move por código
            rb.useGravity = false;
            body.height = 3.8f;
            body.radius = 0.95f;
            body.center = new Vector3(0f, -0.1f, 0f);

            visual = GetComponentInChildren<AngelVisual>();
            if (visual == null) visual = gameObject.AddComponent<AngelVisual>();
            WeakPoint.Create(health, 0.6f, weakPointMultiplier, () => visual.HaloPosition);

            var trailGo = new GameObject("DashTrail");
            trailGo.transform.SetParent(transform, false);
            trailGo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            dashTrail = trailGo.AddComponent<TrailRenderer>();
            dashTrail.sharedMaterial = WrathMaterials.Get(WrathMaterials.Trail);
            dashTrail.time = 0.3f;
            dashTrail.startWidth = 1.3f;
            dashTrail.endWidth = 0f;
            dashTrail.minVertexDistance = 0.2f;
            dashTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dashTrail.emitting = false;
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
            visual.SetPose(Pose.Judgement, 20f);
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
            visual.SetPose(Pose.Idle, 6f);
            visual.Flash(0.3f);
            AngelFX.Flash(visual.HaloPosition, 3f, Pal.Core, 0.35f, 12f);

            GameEvents.RaiseBigMessage(bossName, bossSubtitle);
            Speak(3.5f, "tongue_calm");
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
                if (Phase == 1 && health.Normalized <= 0.5f)
                {
                    if (endAfterPhase1) { yield return Phase1Shatter(); yield break; }
                    yield return PhaseTransition();
                }
                if (Phase == 2)
                {
                    if (judgementThresholds != null && judgementsDone < judgementThresholds.Length && health.Normalized <= judgementThresholds[judgementsDone])
                    {
                        judgementsDone++;
                        yield return DivineJudgement();
                        continue;
                    }
                    if (!summonedAt25 && health.Normalized <= 0.25f)
                    {
                        summonedAt25 = true;
                        yield return Summon(summonCount);
                    }
                }

                yield return NextAttack();
                if (health.IsDead) yield break;

                if (Phase == 1) yield return Reposition(Random.Range(0.7f, 1.3f));
                else yield return GroundPause(Random.Range(0.25f, 0.6f));
            }
        }

        IEnumerator NextAttack()
        {
            Attack pick;
            if (Phase == 1)
            {
                bool cover = HasCover;
                do
                {
                    int r = Random.Range(0, cover ? 4 : 3);
                    pick = r < 3 ? (Attack)r : Attack.CoverVolley;
                } while (pick == lastAttack);
            }
            else
            {
                float dist = PlayerDistance();
                if (canTeleport && dist > 16f && Random.value < 0.5f)
                {
                    yield return Blink();
                    pick = Attack.BladeCombo;
                }
                else
                {
                    // pesos: combo 3, nova 2, investida 1, pilares 1, penas 1
                    do
                    {
                        float r = Random.value * 8f;
                        pick = r < 3f ? Attack.BladeCombo : r < 5f ? Attack.HaloNova : r < 6f ? Attack.CelestialDash : r < 7f ? Attack.PillarsOfLight : Attack.FeatherRain;
                    } while (pick == lastAttack);
                }
            }
            lastAttack = pick;
            yield return Run(pick);
        }

        IEnumerator Run(Attack a)
        {
            switch (a)
            {
                case Attack.FeatherRain: yield return FeatherRain(); break;
                case Attack.PillarsOfLight: yield return PillarsOfLight(); break;
                case Attack.CelestialDash: yield return CelestialDash(); break;
                case Attack.BladeCombo: yield return BladeCombo(); break;
                case Attack.HaloNova: yield return HaloNova(); break;
                case Attack.DivineJudgement: yield return DivineJudgement(); break;
                case Attack.CoverVolley: yield return CoverVolley(); break;
            }
        }

        bool HasCover => coverAnchors != null && coverAnchors.Length > 0;

        /// <summary>
        /// Rajada da Coluna: teleporta para o lado de fora de uma coluna e dispara 3 rajadas de luz corrompida
        /// mirando no jogador. Atrás de uma coluna, o jogador fica protegido.
        /// </summary>
        IEnumerator CoverVolley()
        {
            if (canTeleport) yield return TeleportToCover();
            var pal = Pal;
            visual.SetPose(Pose.Cast, 10f);
            visual.SetFireBoost(1.2f);
            yield return new WaitForSeconds(0.45f / speedMul);
            for (int b = 0; b < 3; b++)
            {
                Vector3 origin = visual.ChestPosition;
                Vector3 aim = (PredictPlayer(0.25f) - origin).normalized;
                for (int i = 0; i < 5; i++)
                {
                    float spread = (i - 2) * 4f;
                    SpawnFeather(origin, Quaternion.AngleAxis(spread, Vector3.up) * aim, featherSpeed * 1.15f * speedMul);
                }
                visual.Flash(0.06f);
                AngelFX.Flash(origin, 1.6f, pal.Glow, 0.12f, 0f);
                yield return new WaitForSeconds(0.5f / speedMul);
            }
            visual.SetFireBoost(0f);
            visual.SetPose(IdlePose, 6f);
        }

        /// <summary>Some num clarão e reaparece ao lado de uma coluna longe do jogador (nunca a mesma da última vez).</summary>
        IEnumerator TeleportToCover()
        {
            if (!HasCover) yield break;
            var p = WrathPlayer.Instance;
            int pick = -1;
            for (int tries = 0; tries < 12; tries++)
            {
                int i = Random.Range(0, coverAnchors.Length);
                if (i == lastAnchor || coverAnchors[i] == null) continue;
                pick = i;
                if (p == null || Vector3.Distance(coverAnchors[i].position, p.transform.position) > 9f) break;
            }
            if (pick < 0) yield break;
            lastAnchor = pick;
            var pal = Pal;
            visual.Flash(0.15f);
            AngelFX.Flash(visual.ChestPosition, 2.5f, pal.Glow, 0.2f, 8f);
            AngelFX.Burst(transform.position, Vector3.up, 30, pal.Fire, 2f, 9f);
            Vector3 pos = coverAnchors[pick].position;
            transform.position = pos;
            targetPos = pos;
            moveVel = Vector3.zero;
            FacePlayer(9999f);
            AngelFX.Flash(visual.ChestPosition, 2.5f, pal.Glow, 0.2f, 8f);
            AngelFX.Burst(transform.position, Vector3.up, 30, pal.Fire, 2f, 9f);
            yield return new WaitForSeconds(0.25f);
        }

        /// <summary>
        /// Fim da 1ª barra no Ato 2: grito que estilhaça a arena. Fica invulnerável, avisa o contrato
        /// (LevelEvents.OnBossPhase1Defeated: o chão começa a cair) e sobe até sumir.
        /// </summary>
        IEnumerator Phase1Shatter()
        {
            if (Phase1Over) yield break;
            Phase1Over = true;
            health.Invulnerable = true;
            staggered = false;
            ResetTransient();
            LevelEvents.RaiseBossPhase1Defeated();   // na hora do grito: o chão começa a rachar e o Ato 3 a carregar
            var pal = Pal;
            visual.SetPose(Pose.Judgement, 8f);
            visual.SetCorrupted();
            visual.Flash(0.5f);
            TimeController.SlowMotion(0.35f, 1.2f);
            Speak(3f, "tongue_rage_01");   // REALITY SHATTERS
            GameEvents.RaiseBigMessage("", "REALITY SHATTERS");
            AngelFX.Flash(visual.HaloPosition, 6f, pal.Core, 0.5f, 25f);
            AngelFX.Burst(visual.HaloPosition, Vector3.up, 90, pal.Glow, 4f, 18f, 1f, 0.1f, 0.4f, 0.5f, 1.2f);
            var p = WrathPlayer.Instance;
            if (p != null) p.Camera.AddTrauma(0.9f);
            yield return new WaitForSeconds(0.6f);

            manualMove = true;
            Vector3 start = transform.position, end = start + Vector3.up * 30f;
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                float k = t / 2f;
                transform.position = Vector3.Lerp(start, end, k * k);
                FacePlayer(90f);
                yield return null;
            }
            AngelFX.Flash(transform.position, 4f, pal.Core, 0.3f, 0f);
            gameObject.SetActive(false);
        }

        IEnumerator PhaseTransition()
        {
            Phase = 2;
            speedMul = 1.25f * Difficulty.EnemySpeed;
            health.Invulnerable = true;
            ResetTransient();
            visual.SetPose(Pose.Judgement, 8f);
            visual.SetCorrupted();
            visual.Flash(0.4f);
            TimeController.SlowMotion(0.35f, 1.1f);
            Speak(3f, "tongue_rage_02");   // THE HALO CRACKS
            Sfx.Play2D("boss/angel_halo_cracks", pitchJitter: 0f, priority: 0);
            GameEvents.RaiseBigMessage("", "THE HALO CRACKS");
            var pal = Pal;
            AngelFX.Flash(visual.HaloPosition, 4f, pal.Core, 0.4f, 20f);
            AngelFX.Burst(visual.HaloPosition, Vector3.up, 80, pal.Glow, 4f, 16f, 1f, 0.1f, 0.4f, 0.5f, 1.2f);
            GoreSystem.Blood(transform.position, Vector3.up, 120f, 0f);
            yield return new WaitForSeconds(1.1f);

            // desce ao chão com impacto
            manualMove = true;
            visual.SetPose(Pose.OverheadStrike, 12f);
            Vector3 start = transform.position;
            Vector3 land = GroundPoint(start) + Vector3.up * feetOffset;
            float t = 0f;
            while (t < 0.4f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 0.4f);
                transform.position = Vector3.Lerp(start, land, k * k);
                yield return null;
            }
            transform.position = land;
            Vector3 ground = GroundPoint(land);
            GoreSystem.Dust(ground, 3f);
            Sfx.Play("boss/angel_shockwave", ground, range: 80f, priority: 20);
            AngelFX.Flash(ground + Vector3.up, 4f, pal.Core, 0.3f, 18f);
            NovaRing.Spawn(ground, 22f, 18f, 0.9f, novaDamage * 0.6f, gameObject, pal);
            var p = WrathPlayer.Instance;
            if (p != null)
            {
                Vector3 d = p.transform.position - transform.position; d.y = 0f;
                if (d.magnitude < 16f) p.Motor.AddImpulse(d.normalized * 20f + Vector3.up * 9f);
                p.Camera.AddTrauma(0.6f);
            }

            grounded = true;
            manualMove = false;
            targetPos = transform.position;
            moveVel = Vector3.zero;
            visual.SetPose(Pose.GroundIdle, 6f);
            yield return new WaitForSeconds(0.9f);
            health.Invulnerable = false;
        }

        // =====================================================================
        // Fase 1: Chuva de Penas Douradas
        // =====================================================================

        IEnumerator FeatherRain()
        {
            var pal = Pal;
            visual.SetPose(Pose.WingsSpread, 8f);
            visual.SetCharge(1f, AngelPalette.Ldr(pal.Glow));
            if (grounded) airLift = 2.5f;

            float tele = 0.6f / speedMul;
            for (float t = 0f; t < tele; t += Time.deltaTime)
            {
                int side = Random.value < 0.5f ? -1 : 1;
                AngelFX.Burst(visual.WingPoint(side, Random.Range(0.3f, 1f)), Vector3.up, 2, pal.Glow, 0.5f, 2.5f, 0.6f, 0.08f, 0.2f);
                yield return null;
            }

            bool spiral = Random.value < (Phase == 1 ? 0.45f : 0.6f);
            if (spiral) yield return FeatherSpiral(pal);
            else yield return FeatherFan(pal);

            visual.SetCharge(0f, Color.white);
            airLift = 0f;
            visual.SetPose(IdlePose, 6f);
        }

        IEnumerator FeatherFan(AngelPalette pal)
        {
            int bursts = Phase == 1 ? 3 : 4;
            int count = Phase == 1 ? 10 : 12;
            const float spread = 70f;
            for (int b = 0; b < bursts; b++)
            {
                Vector3 target = PredictPlayer(0.3f);
                for (int i = 0; i < count; i++)
                {
                    int side = i < count / 2 ? -1 : 1;
                    float ang = Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1));
                    if (b % 2 == 1) ang += spread / (count - 1) * 0.5f;
                    Vector3 origin = visual.WingPoint(side, Random.Range(0.55f, 0.95f));
                    Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * (target - origin).normalized;
                    SpawnFeather(origin, dir, featherSpeed * speedMul);
                }
                visual.Flash(0.05f);
                Sound("angel_feather_volley", 0.9f);
                AngelFX.Flash(visual.ChestPosition, 1.6f, pal.Glow, 0.12f, 0f);
                yield return new WaitForSeconds(0.42f / speedMul);
            }
        }

        IEnumerator FeatherSpiral(AngelPalette pal)
        {
            float duration = Phase == 1 ? 2.2f : 2.8f;
            int arms = Phase == 1 ? 3 : 4;
            float step = 0.075f / speedMul;
            float rot = Random.value * 360f;
            float rotSpeed = (Random.value < 0.5f ? -1f : 1f) * 150f;
            float nextVolley = 0f;
            for (float t = 0f; t < duration && !health.IsDead; t += step)
            {
                if (t >= nextVolley) { nextVolley = t + 0.45f; Sound("angel_feather_volley", 0.7f); }
                var p = WrathPlayer.Instance;
                Vector3 origin = visual.ChestPosition;
                float playerY = p != null ? p.Center.y : groundY + 1f;
                for (int a = 0; a < arms; a++)
                {
                    Vector3 flat = Quaternion.Euler(0f, rot + a * 360f / arms, 0f) * Vector3.forward;
                    Vector3 dir = (flat + Vector3.up * ((playerY - origin.y) / 16f)).normalized;
                    SpawnFeather(origin + flat * 1.4f, dir, featherSpeed * 0.85f * speedMul);
                }
                rot += rotSpeed * step;
                yield return new WaitForSeconds(step);
            }
        }

        Projectile SpawnFeather(Vector3 origin, Vector3 dir, float speed)
        {
            var pr = Projectile.Spawn(ProjectileKind.Feather, origin, dir, speed, featherDamage, gameObject, false);
            pr.lifetime = 4.5f;
            pr.knockback = 3f;
            if (visual.Corrupted) pr.Recolor(WrathMaterials.WrathFeather, new Color(1f, 0.2f, 0.5f));
            return pr;
        }

        // =====================================================================
        // Fase 1: Pilares de Luz
        // =====================================================================

        IEnumerator PillarsOfLight()
        {
            var pal = Pal;
            visual.SetPose(Pose.Cast, 9f);
            visual.SetCharge(1f, AngelPalette.Ldr(pal.Core));
            Sound("angel_pillar_charge");
            for (float t = 0f; t < 0.5f / speedMul; t += Time.deltaTime)
            {
                AngelFX.Converge(visual.SwordTip, 2.5f, 2, pal.Glow, 0.3f);
                yield return null;
            }
            visual.Flash(0.2f);
            AngelFX.Flash(visual.SwordTip, 1.4f, pal.Core, 0.25f, 8f);

            int pattern = Random.Range(0, Phase == 1 ? 2 : 3);
            if (pattern == 0)
            {
                // perseguição: um pilar atrás do outro onde o jogador está
                int n = Phase == 1 ? 6 : 8;
                for (int i = 0; i < n; i++)
                {
                    JudgementPillar.Spawn(GroundPoint(PredictPlayer(0.25f)), pillarRadius, 0.95f / speedMul, pillarDamage, gameObject, pal);
                    yield return new WaitForSeconds(0.32f / speedMul);
                }
            }
            else if (pattern == 1)
            {
                // chuva espalhada em volta do jogador
                Vector3 c = PlayerGround();
                JudgementPillar.Spawn(GroundPoint(PredictPlayer(0.6f)), pillarRadius, 1.0f / speedMul, pillarDamage, gameObject, pal);
                int extra = Phase == 1 ? 9 : 12;
                for (int i = 0; i < extra; i++)
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(3f, 11f);
                    Vector3 pos = c + new Vector3(r.x, 0f, r.y);
                    if (InsideArena(pos, 1f))
                        JudgementPillar.Spawn(GroundPoint(pos), pillarRadius, (0.9f + i * 0.07f) / speedMul, pillarDamage, gameObject, pal);
                }
                yield return new WaitForSeconds(1.0f / speedMul);
            }
            else
            {
                // anel com brechas + pilar grande no centro: fique na faixa entre eles ou saia pelas brechas
                Vector3 c = PlayerGround();
                const int n = 7;
                float off = Random.value * 360f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 pos = c + Quaternion.Euler(0f, off + i * 360f / n, 0f) * Vector3.forward * 6f;
                    if (InsideArena(pos, 1f)) JudgementPillar.Spawn(GroundPoint(pos), 1.8f, 1.1f / speedMul, pillarDamage, gameObject, pal);
                }
                JudgementPillar.Spawn(GroundPoint(c), 3.2f, 1.25f / speedMul, pillarDamage, gameObject, pal);
                yield return new WaitForSeconds(1.25f / speedMul);
            }

            yield return new WaitForSeconds(0.4f);
            visual.SetCharge(0f, Color.white);
            visual.SetPose(IdlePose, 6f);
        }

        // =====================================================================
        // Fase 1: Investida Celestial
        // =====================================================================

        IEnumerator CelestialDash()
        {
            var pal = Pal;
            var p = WrathPlayer.Instance;
            if (p == null) yield break;

            // 1) recua no ar
            visual.SetPose(Pose.DashAim, 9f);
            visual.SetCharge(1f, AngelPalette.Ldr(pal.Fire));
            visual.SetFireBoost(1f);
            Sound("angel_dash_charge");
            manualMove = true;
            Vector3 away = transform.position - p.Center; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            Vector3 start = transform.position;
            Vector3 recoil = ClampToArena(start + away * 5f + Vector3.up * (grounded ? 3.5f : 1.5f), 3f);
            recoil.y = Mathf.Max(recoil.y, GroundTop(recoil) + feetOffset + 1.5f);
            float dur = 0.45f / speedMul;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = 1f - (1f - t / dur) * (1f - t / dur);
                transform.position = Vector3.Lerp(start, recoil, k);
                FacePoint(p.Center, 360f);
                yield return null;
            }

            // 2) aponta a espada: linha de mira (trava um pouco antes de sair)
            float aimTime = (Phase == 1 ? 0.65f : 0.45f) / speedMul;
            float lockTime = 0.22f / speedMul;
            parryFrom = Time.time + aimTime - 0.35f;
            parryTo = Time.time + aimTime;
            aimLine = CreateAimLine(pal);
            aimSound = Sound("angel_dash_aim", 1f, aimTime);   // termina quando ele sai em disparada
            Vector3 target = p.Center;
            for (float t = 0f; t < aimTime; t += Time.deltaTime)
            {
                bool locked = t >= aimTime - lockTime;
                if (!locked) target = PredictPlayer(0.15f);
                FacePoint(target, 720f);
                Vector3 from = visual.SwordTip;
                Vector3 dir = (target - transform.position).normalized;
                float len = 70f;
                if (Physics.Raycast(from, dir, out RaycastHit hit, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) len = hit.distance;
                aimLine.SetPosition(0, from);
                aimLine.SetPosition(1, from + dir * len);
                float k = t / aimTime;
                aimLine.widthMultiplier = (locked ? 0.16f : 0.05f + 0.06f * k) * (0.8f + Random.value * 0.4f);
                Color c = locked ? pal.Core : pal.Telegraph;
                aimLine.startColor = AngelPalette.WithAlpha(c, 0.9f);
                aimLine.endColor = AngelPalette.WithAlpha(c, 0.25f);
                AngelFX.Converge(visual.SwordTip, 1.5f, 1, pal.Fire, 0.25f, 0.15f);
                yield return null;
            }
            Destroy(aimLine.gameObject);
            aimLine = null;
            Sfx.Stop(aimSound, 0.03f);
            Sound("angel_dash_fire");

            // 3) investida em linha reta, deixando fogo
            visual.SetPose(Pose.Dash, 25f);
            visual.SetTrail(true);
            dashTrail.startColor = AngelPalette.WithAlpha(pal.Fire, 0.55f);
            dashTrail.endColor = AngelPalette.WithAlpha(pal.FireDark, 0f);
            dashTrail.Clear();
            dashTrail.emitting = true;
            dashing = true;
            Vector3 dashDir = (target - transform.position).normalized;
            float maxDist = Vector3.Distance(target, transform.position) + 7f;
            float speed = dashSpeed * speedMul;
            float traveled = 0f;
            bool hitPlayer = false, skidding = false, slammed = false;
            Vector3 lastFire = transform.position;
            AngelFX.Flash(transform.position, 2.2f, pal.Core, 0.15f, 8f);
            while (traveled < maxDist && !health.IsDead)
            {
                float step = speed * Time.deltaTime;
                Vector3 prev = transform.position;
                Vector3 next = prev + dashDir * step;
                float floor = GroundTop(next) + feetOffset - 0.2f;
                bool stop = false;
                if (next.y < floor)
                {
                    next.y = floor;
                    if (!skidding)
                    {
                        skidding = true;   // raspa no chão e segue na horizontal
                        GroundImpact(0.5f, false);
                        Vector3 flat = Vector3.ProjectOnPlane(dashDir, Vector3.up);
                        if (flat.sqrMagnitude < 0.05f) { stop = slammed = true; }
                        else
                        {
                            dashDir = flat.normalized;
                            maxDist = Mathf.Min(maxDist, traveled + 9f);
                        }
                    }
                }
                if (!InsideArena(next, 1.5f)) { stop = slammed = true; next = prev; }
                transform.position = next;
                traveled += step;
                transform.rotation = Quaternion.LookRotation(dashDir);

                // teste no segmento inteiro do quadro (não atravessa o jogador com FPS baixo)
                if (!hitPlayer && !p.Health.IsDead && DistanceToSegment(p.Center, prev, next) < 2.4f)
                {
                    hitPlayer = true;
                    p.Health.TakeDamage(new DamageInfo(dashDamage, p.Center, dashDir, DamageType.Melee, gameObject, false, 22f, "celestial_dash"));
                }
                if (stop) break;

                if (Vector3.Distance(lastFire, transform.position) >= 1.7f)
                {
                    lastFire = transform.position;
                    float aboveGround = transform.position.y - feetOffset - GroundTop(transform.position);
                    if (aboveGround < 1.5f)
                        FireTrailPatch.Spawn(GroundPoint(transform.position), 1.3f, 2.4f, fireTrailDamage, gameObject, pal, true);
                    else
                        FireTrailPatch.Spawn(transform.position + Vector3.up * 0.2f, 1.1f, 1.6f, fireTrailDamage, gameObject, pal, false);
                }
                yield return null;
            }
            // impacto no fim (só fere se a investida em si não acertou: não gasta a invulnerabilidade do jogador)
            if (slammed || skidding) GroundImpact(0.6f, !hitPlayer);
            dashing = false;
            dashTrail.emitting = false;
            visual.SetTrail(false);

            // 4) recuperação: janela para punir
            visual.SetPose(Pose.Recover, 8f);
            visual.SetCharge(0f, Color.white);
            visual.SetFireBoost(0f);
            health.DamageTakenMultiplier = 1.25f;
            targetPos = transform.position;
            moveVel = Vector3.zero;
            manualMove = false;
            yield return new WaitForSeconds(0.9f / speedMul);
            health.DamageTakenMultiplier = 1f;
            visual.SetPose(IdlePose, 6f);
        }

        LineRenderer CreateAimLine(AngelPalette pal)
        {
            var go = new GameObject("DashAimLine");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyGlow);
            lr.positionCount = 2;
            lr.numCapVertices = 2;
            lr.widthMultiplier = 0.05f;
            lr.startColor = pal.Telegraph;
            lr.endColor = AngelPalette.WithAlpha(pal.Telegraph, 0.2f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / len2) : 0f;
            return Vector3.Distance(point, a + ab * t);
        }

        void GroundImpact(float strength, bool damage)
        {
            Vector3 g = GroundPoint(transform.position);
            GoreSystem.Dust(g, 2.5f * strength + 0.5f);
            Sfx.Play("boss/angel_shockwave", g, 0.4f + 0.6f * strength, range: 70f, maxInstances: 2, priority: 30);
            AngelFX.Burst(g, Vector3.up, Mathf.RoundToInt(30 * strength), Pal.Fire, 3f, 11f);
            var p = WrathPlayer.Instance;
            if (p == null) return;
            Vector3 d = p.transform.position - g; d.y = 0f;
            if (damage && d.magnitude < 4.5f && p.Motor.IsGrounded)
                p.Health.TakeDamage(new DamageInfo(dashDamage * 0.4f * strength, p.Center, d + Vector3.up, DamageType.Explosion, gameObject, false, 12f, "dash_impact"));
            p.Camera.AddTrauma(Mathf.Clamp01(1f - d.magnitude / 25f) * 0.5f * strength);
        }

        // =====================================================================
        // Fase 2: Combo da Lâmina Flamejante
        // =====================================================================

        IEnumerator BladeCombo()
        {
            yield return ApproachPlayer(3.4f, 1.3f);
            yield return Slash(Pose.SlashWindupR, Pose.SlashR, 0.38f / speedMul, -1f);
            yield return Slash(Pose.SlashWindupL, Pose.SlashL, 0.2f / speedMul, 1f);
            yield return HeavyStrike();
            visual.SetPose(Pose.Recover, 6f);
            health.DamageTakenMultiplier = 1.25f;
            yield return new WaitForSeconds(0.75f / speedMul);
            health.DamageTakenMultiplier = 1f;
            visual.SetPose(IdlePose, 6f);
        }

        IEnumerator ApproachPlayer(float distance, float timeout)
        {
            visual.SetPose(IdlePose, 8f);
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                var p = WrathPlayer.Instance;
                if (p == null) yield break;
                Vector3 d = p.transform.position - transform.position; d.y = 0f;
                if (d.magnitude <= distance + 0.3f) yield break;
                targetPos = ClampToArena(p.transform.position - d.normalized * distance, 2f);
                yield return null;
            }
            // longe demais: avança de uma vez
            var pl = WrathPlayer.Instance;
            if (pl != null && PlayerDistance() > distance + 2f)
            {
                Vector3 d = pl.transform.position - transform.position; d.y = 0f;
                Vector3 to = ClampToArena(pl.transform.position - d.normalized * distance, 2f);
                to.y = GroundTop(to) + feetOffset;
                AngelFX.Burst(transform.position, d, 20, Pal.Fire, 3f, 10f);
                manualMove = true;
                Vector3 from = transform.position;
                for (float t = 0f; t < 0.18f; t += Time.deltaTime)
                {
                    transform.position = Vector3.Lerp(from, to, t / 0.18f);
                    FacePlayer(900f);
                    yield return null;
                }
                transform.position = to;
                targetPos = to;
                moveVel = Vector3.zero;
                manualMove = false;
            }
        }

        IEnumerator Slash(Pose windup, Pose strike, float windTime, float sweep)
        {
            var pal = Pal;
            visual.SetPose(windup, 14f);
            visual.SetFireBoost(0.6f);
            parryFrom = Time.time + windTime - 0.25f;
            parryTo = Time.time + windTime;
            for (float t = 0f; t < windTime; t += Time.deltaTime)
            {
                FacePlayer(500f);
                var p = WrathPlayer.Instance;
                if (p != null)
                {
                    Vector3 d = p.transform.position - transform.position; d.y = 0f;
                    if (d.magnitude > 3.6f) targetPos = ClampToArena(p.transform.position - d.normalized * 3.2f, 2f);
                }
                yield return null;
            }

            visual.SetPose(strike, 34f);
            visual.SetTrail(true);
            Vector3 fwd = FlatForward();
            targetPos = ClampToArena(transform.position + fwd * 2.2f, 2f);
            yield return new WaitForSeconds(0.06f);
            Vector3 arcCenter = transform.position + Vector3.up * -0.45f + fwd * 0.4f;
            SlashArcFX.Spawn(arcCenter, Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, sweep * 12f), 4.4f, pal);
            Sound(sweep < 0f ? "angel_sword_swing_01" : "angel_sword_swing_02");
            AngelFX.Burst(visual.SwordTip, fwd, 14, pal.Fire, 3f, 10f);
            MeleeHit(5.2f, 80f, slashDamage, "flaming_blade");
            yield return new WaitForSeconds(0.16f);
            visual.SetTrail(false);
            visual.SetFireBoost(0f);
        }

        IEnumerator HeavyStrike()
        {
            var pal = Pal;
            visual.SetPose(Pose.OverheadWindup, 10f);
            visual.SetFireBoost(1.5f);
            Sound("angel_dash_charge", 0.8f, 0f, 0.85f);
            visual.SetCharge(1f, AngelPalette.Ldr(pal.Fire));
            float wind = 0.6f / speedMul;
            parryFrom = Time.time + wind - 0.3f;
            parryTo = Time.time + wind;
            airLift = 0.6f;
            for (float t = 0f; t < wind; t += Time.deltaTime)
            {
                FacePlayer(300f);
                AngelFX.Converge(visual.SwordTip, 1.6f, 1, pal.Fire, 0.3f, 0.15f);
                yield return null;
            }
            airLift = 0f;
            visual.SetPose(Pose.OverheadStrike, 40f);
            visual.SetTrail(true);
            Vector3 fwd = FlatForward();
            targetPos = ClampToArena(transform.position + fwd * 1.5f, 2f);
            yield return new WaitForSeconds(0.09f);

            Vector3 impact = GroundPoint(transform.position + fwd * 3.3f);
            AngelFX.Flash(impact + Vector3.up * 0.3f, 2.6f, pal.Core, 0.25f, 12f);
            AngelFX.Burst(impact, Vector3.up, 40, pal.Fire, 4f, 14f, 0.6f);
            GoreSystem.Dust(impact, 2f);
            Sfx.Play("boss/angel_shockwave", impact, range: 80f, priority: 20);
            var p = WrathPlayer.Instance;
            if (p != null)
            {
                Vector3 d = p.transform.position - impact; float up = d.y; d.y = 0f;
                if (d.magnitude < 2.8f && up < 2.5f && !p.Health.IsDead)
                    p.Health.TakeDamage(new DamageInfo(heavyDamage, p.Center, d.normalized + Vector3.up, DamageType.Melee, gameObject, false, 16f, "flaming_blade_heavy"));
                p.Camera.AddTrauma(Mathf.Clamp01(1f - d.magnitude / 25f) * 0.55f);
            }
            ShockwaveLine.Spawn(impact, fwd, 30f, 26f, 2.6f, 1.3f, shockwaveDamage, gameObject, pal);
            if (health.Normalized < 0.25f)
            {
                ShockwaveLine.Spawn(impact, Quaternion.Euler(0f, 25f, 0f) * fwd, 26f, 24f, 2.2f, 1.3f, shockwaveDamage, gameObject, pal);
                ShockwaveLine.Spawn(impact, Quaternion.Euler(0f, -25f, 0f) * fwd, 26f, 24f, 2.2f, 1.3f, shockwaveDamage, gameObject, pal);
            }
            yield return new WaitForSeconds(0.2f);
            visual.SetTrail(false);
            visual.SetFireBoost(0f);
            visual.SetCharge(0f, Color.white);
        }

        void MeleeHit(float range, float halfAngle, float damage, string id)
        {
            var p = WrathPlayer.Instance;
            if (p == null || p.Health.IsDead) return;
            Vector3 d = p.transform.position - transform.position;
            float feet = p.transform.position.y - (transform.position.y - feetOffset);
            d.y = 0f;
            if (d.magnitude > range || feet < -1f || feet > 3.2f) return;
            if (Vector3.Angle(FlatForward(), d) > halfAngle) return;
            p.Health.TakeDamage(new DamageInfo(damage, p.Center, d.normalized + Vector3.up * 0.3f, DamageType.Melee, gameObject, false, 14f, id));
        }

        // =====================================================================
        // Fase 2: Explosão da Auréola
        // =====================================================================

        IEnumerator HaloNova()
        {
            var pal = Pal;
            visual.SetPose(Pose.NovaGather, 9f);
            visual.SetHaloBoost(1f);
            visual.SetCharge(1f, AngelPalette.Ldr(pal.Glow));
            airLift = 1.6f;

            var tele = AngelFX.MeshObject("NovaWarning", AngelFX.ThinAnnulus, WrathMaterials.HolyGlow);
            float gather = 0.85f / speedMul;
            novaCharge = Sound("angel_halo_nova_charge", 1f, gather);
            for (float t = 0f; t < gather; t += Time.deltaTime)
            {
                Vector3 g = GroundPoint(transform.position);
                tele.transform.position = g + Vector3.up * 0.05f;
                tele.transform.localScale = Vector3.one * Mathf.Lerp(4f, 1.5f, t / gather);
                AngelFX.SetColor(tele, AngelPalette.WithAlpha(pal.Telegraph, 0.4f + 0.5f * (t / gather)));
                AngelFX.Converge(visual.HaloPosition, 4f, 3, pal.Glow, 0.35f, 0.2f);
                yield return null;
            }
            Destroy(tele.gameObject);

            int rings = health.Normalized < 0.3f ? 3 : 2;
            for (int r = 0; r < rings; r++)
            {
                visual.SetPose(Pose.NovaRelease, 30f);
                visual.Flash(0.25f);
                Sfx.Stop(novaCharge, 0.03f);
                Sound("angel_halo_nova");
                Vector3 c = GroundPoint(transform.position);
                NovaRing.Spawn(c, 15f * speedMul, arenaRadius * 1.3f, 1.05f, novaDamage, gameObject, pal);
                AngelFX.Flash(visual.ChestPosition, 3.2f, pal.Core, 0.25f, 15f);
                AngelFX.Burst(visual.HaloPosition, Vector3.up, 30, pal.Glow, 4f, 14f, 1f);
                var p = WrathPlayer.Instance;
                if (p != null) p.Camera.AddTrauma(Mathf.Clamp01(1f - PlayerDistance() / 30f) * 0.35f);
                if (r < rings - 1)
                {
                    novaCharge = Sound("angel_halo_nova_charge", 0.85f, 0.18f + 0.45f / speedMul);
                    yield return new WaitForSeconds(0.18f);
                    visual.SetPose(Pose.NovaGather, 20f);
                    yield return new WaitForSeconds(0.45f / speedMul);
                }
            }
            visual.SetHaloBoost(0f);
            visual.SetCharge(0f, Color.white);
            yield return new WaitForSeconds(0.5f);
            airLift = 0f;
            visual.SetPose(IdlePose, 6f);
        }

        // =====================================================================
        // Fase 2: Julgamento Divino (ataque supremo)
        // =====================================================================

        IEnumerator DivineJudgement()
        {
            var pal = Pal;
            health.Invulnerable = true;
            visual.SetShield(true);
            visual.SetPose(Pose.Judgement, 6f);
            Speak(3f, "tongue_judgement");
            GameEvents.RaiseBigMessage("DIVINE JUDGEMENT", "HIDE BEHIND THE PILLARS - OR SHATTER THE CRYSTALS");

            // sobe bem alto sobre o centro
            manualMove = true;
            Vector3 start = transform.position;
            Vector3 top = Center() + Vector3.up * judgementHeight;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.6f);
                transform.position = Vector3.Lerp(start, top, k);
                FacePlayer(180f);
                yield return null;
            }

            activeOrb = JudgementOrbFX.Create(top + Vector3.up * 3.4f, pal);
            crystals.Clear();
            float baseAng = Random.value * 360f;
            for (int i = 0; i < crystalCount; i++)
            {
                float a = baseAng + i * 360f / Mathf.Max(1, crystalCount) + Random.Range(-12f, 12f);
                Vector3 pos = Center() + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Random.Range(13f, 17f);
                pos = GroundPoint(pos) + Vector3.up * Random.Range(3.5f, 6f);
                crystals.Add(JudgementCrystal.Spawn(pos, crystalHealth, activeOrb.transform, pal));
            }

            float charge = 0f;
            float T = judgementChargeTime * Difficulty.JudgementTime;
            // o som da carga termina exatamente na detonação (o arquivo tem 11 s: pula o começo)
            judgementCharge = Sfx.Play2D("boss/angel_judgement_charge", fitTo: T, pitchJitter: 0f, maxInstances: 1, priority: 0);
            while (charge < T)
            {
                charge += Time.deltaTime;
                activeOrb.SetCharge(charge / T);
                transform.position = top + Vector3.up * Mathf.Sin(charge * 2f) * 0.25f;
                FacePlayer(120f);
                var p = WrathPlayer.Instance;
                if (p != null) p.Camera.AddTrauma(Time.deltaTime * 0.25f * (charge / T));
                if (AliveCrystals() == 0) break;
                yield return null;
            }

            int alive = AliveCrystals();
            if (alive == 0)
            {
                // cancelado: a esfera implode e ele cai atordoado
                Sfx.Stop(judgementCharge, 0.05f);
                Sfx.Play2D("boss/angel_judgement_shatter", 1f, 0.8f, pitchJitter: 0f, priority: 0);
                activeOrb.Implode();
                activeOrb = null;
                crystals.Clear();
                GameEvents.RaiseStyle("JUDGEMENT DENIED", 600);
                GameEvents.RaiseBigMessage("", "JUDGEMENT DENIED");
                health.Invulnerable = false;
                visual.SetShield(false);
                manualMove = false;
                StartStagger(4f);
                yield break;
            }

            foreach (var c in crystals) if (c != null) c.Dissolve();
            crystals.Clear();
            visual.Flash(0.4f);
            Vector3 orbPos = activeOrb.transform.position;
            bool exposed = PlayerExposed(orbPos);
            activeOrb.Detonate();
            Sfx.Stop(judgementCharge, 0.02f);
            Sfx.Play2D("boss/angel_judgement_blast", exposed ? 1f : 0.75f, pitchJitter: 0f, priority: 0);
            activeOrb = null;
            var pl = WrathPlayer.Instance;
            if (pl != null && !pl.Health.IsDead)
            {
                ScreenFlashFX.Show(exposed ? pal.Core : AngelPalette.WithAlpha(pal.Glow, 0.5f), exposed ? 0.9f : 0.5f);
                pl.Camera.AddTrauma(exposed ? 0.9f : 0.45f);
                if (exposed)
                {
                    float dmg = judgementDamage * (0.4f + 0.6f * alive / Mathf.Max(1f, crystalCount));
                    pl.Health.TakeDamage(new DamageInfo(dmg, pl.Center, (pl.Center - orbPos).normalized, DamageType.Explosion, gameObject, false, 10f, "divine_judgement"));
                }
                else GameEvents.RaiseStyle("SHELTERED", 200);
            }
            yield return new WaitForSeconds(1.0f);

            health.Invulnerable = false;
            visual.SetShield(false);
            manualMove = false;
            targetPos = GroundPoint(Center() + Random.insideUnitSphere.normalized * 4f) + Vector3.up * feetOffset;
            visual.SetPose(IdlePose, 4f);
            yield return new WaitForSeconds(1.0f);
        }

        int AliveCrystals()
        {
            int n = 0;
            foreach (var c in crystals) if (c != null && !c.IsDead) n++;
            return n;
        }

        static readonly RaycastHit[] LosHits = new RaycastHit[16];

        /// <summary>O jogador está à vista da esfera? (cobertura = qualquer coisa que não seja inimigo nem cristal)</summary>
        bool PlayerExposed(Vector3 from)
        {
            var p = WrathPlayer.Instance;
            if (p == null) return false;
            return Clear(from, p.Center) && Clear(from, p.Center + Vector3.up * 0.55f);
        }

        static bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            int n = Physics.RaycastNonAlloc(from, d.normalized, LosHits, d.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (LosHits[i].collider != null && LosHits[i].collider.GetComponentInParent<IDamageable>() == null) return false;
            return true;
        }

        // =====================================================================
        // Invocação, teleporte, reposicionamento
        // =====================================================================

        IEnumerator Summon(int count)
        {
            visual.SetPose(Pose.Cast, 8f);
            visual.SetCharge(1f, new Color(1f, 0.1f, 0.05f));
            Speak(2f, "tongue_summon");
            Sound("angel_summon");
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
            visual.SetPose(IdlePose, 6f);
        }

        IEnumerator Blink()
        {
            var pal = Pal;
            visual.Flash(0.15f);
            Sfx.Play("boss/angel_teleport", transform.position, 0.6f, range: 60f, spatial: 0.7f, priority: 40);
            AngelFX.Flash(visual.ChestPosition, 2.5f, pal.Glow, 0.2f, 8f);
            AngelFX.Burst(transform.position, Vector3.up, 30, pal.Fire, 2f, 9f);
            var p = WrathPlayer.Instance;
            Vector3 c = p != null ? p.transform.position : Center();
            for (int tries = 0; tries < 10; tries++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 pos = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (grounded ? Random.Range(5f, 7f) : orbitDistance);
                if (!InsideArena(pos, 3f)) continue;
                pos.y = grounded ? GroundTop(pos) + feetOffset : groundY + hoverHeight + Random.Range(-1f, 2f);
                transform.position = pos;
                targetPos = pos;
                moveVel = Vector3.zero;
                break;
            }
            FacePlayer(9999f);
            Sound("angel_teleport");
            AngelFX.Flash(visual.ChestPosition, 2.5f, pal.Glow, 0.2f, 8f);
            AngelFX.Burst(transform.position, Vector3.up, 30, pal.Fire, 2f, 9f);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator Reposition(float duration)
        {
            // fase 1 com colunas: às vezes se teleporta para outra coluna em vez de deslizar
            if (canTeleport && Phase == 1 && HasCover && Random.value < 0.4f)
            {
                yield return TeleportToCover();
                yield return new WaitForSeconds(duration * 0.5f);
                yield break;
            }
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

        IEnumerator GroundPause(float duration)
        {
            visual.SetPose(IdlePose, 6f);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                var p = WrathPlayer.Instance;
                if (p != null)
                {
                    Vector3 d = p.transform.position - transform.position; d.y = 0f;
                    if (d.magnitude > 7f) targetPos = ClampToArena(p.transform.position - d.normalized * 6f, 2f);
                }
                yield return null;
            }
        }

        // =====================================================================
        // Reações
        // =====================================================================

        public void OnParried(GameObject parrier)
        {
            if (!CanBeParried) return;
            GameEvents.RaiseStyle("GRACE REVOKED", 400);
            health.TakeDamage(new DamageInfo(140f, transform.position, transform.position - parrier.transform.position, DamageType.Melee | DamageType.Parried, parrier, true, 0f, "parry"));
            if (!health.IsDead) StartStagger(dashing ? 3f : 2.5f);
        }

        void OnDamaged(DamageInfo info)
        {
            // Ato 2: a 1ª barra acabou → grita na hora (não espera o ataque atual terminar)
            if (endAfterPhase1 && Phase == 1 && !Phase1Over && !health.IsDead && health.Normalized <= 0.5f)
            {
                if (brain != null) StopCoroutine(brain);
                brain = StartCoroutine(Phase1Shatter());
                return;
            }
            // projétil devolvido acertou: tranco rápido (no máximo a cada 3s)
            if (info.Has(DamageType.Parried) && !staggered && !dashing && Time.time - lastFlinch > 3f && !health.IsDead && Phase > 0 && !health.Invulnerable)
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
            ResetTransient();
            visual.SetPose(Pose.Stagger, 12f);
            health.DamageTakenMultiplier = 1.5f;
            if (duration > 1f) targetPos = GroundPoint(transform.position) + Vector3.up * feetOffset * 0.9f;   // cai no chão
            yield return new WaitForSeconds(duration);
            health.DamageTakenMultiplier = 1f;
            staggered = false;
            visual.SetPose(IdlePose, 6f);
            if (!grounded) targetPos = transform.position + Vector3.up * hoverHeight * 0.5f;
            if (!health.IsDead) brain = StartCoroutine(FightLoop());
        }

        /// <summary>Desfaz o estado temporário de um ataque interrompido (atordoamento, troca de fase).</summary>
        void ResetTransient()
        {
            dashing = false;
            parryFrom = parryTo = -1f;
            manualMove = false;
            airLift = 0f;
            moveVel = Vector3.zero;
            health.DamageTakenMultiplier = 1f;
            visual.SetTrail(false);
            visual.SetFireBoost(0f);
            visual.SetHaloBoost(0f);
            visual.SetCharge(0f, Color.white);
            visual.SetShield(false);
            if (dashTrail != null) dashTrail.emitting = false;
            if (aimLine != null) { Destroy(aimLine.gameObject); aimLine = null; }
            if (activeOrb != null) { activeOrb.Implode(); activeOrb = null; }
            Sfx.Stop(aimSound);
            Sfx.Stop(novaCharge);
            Sfx.Stop(judgementCharge, 0.1f);
            foreach (var c in crystals) if (c != null) c.Dissolve();
            crystals.Clear();
            transform.rotation = Quaternion.LookRotation(FlatForward());
        }

        void OnDied(DamageInfo info)
        {
            if (brain != null) StopCoroutine(brain);
            StartCoroutine(DeathSequence());
        }

        IEnumerator DeathSequence()
        {
            ResetTransient();
            manualMove = true;
            visual.SetPose(Pose.Stagger, 12f);
            TimeController.SlowMotion(0.3f, 2.4f);
            Speak(3f, null, false);   // o grito está no próprio som da morte
            Sfx.Play2D("boss/angel_death", pitchJitter: 0f, priority: 0);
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
            Vector3 ground = GroundPoint(start) + Vector3.up * 1.2f;
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.unscaledDeltaTime;
                transform.position = Vector3.Lerp(start, ground, t / 0.5f);
                yield return null;
            }

            GoreSystem.Explode(transform.position, 2.2f, 36);
            ExplosionVisual.Spawn(transform.position, 4f);
            Sfx.Play("weapons/explosion", transform.position, 1f, 0.8f, 90f, priority: 10);
            AngelFX.Flash(transform.position, 6f, Pal.Core, 0.5f, 25f);
            var p = WrathPlayer.Instance;
            if (p != null) p.Camera.AddTrauma(0.8f);

            // as Cascas viram pó junto
            foreach (var e in EnemyHealth.All.ToArray())
                if (e != null && e != health && !e.IsDead)
                    e.Kill(new DamageInfo(1f, e.AimPoint, Vector3.up, DamageType.Environment, gameObject, false));

            EnchantmentPickup.Spawn(GroundPoint(transform.position) + Vector3.up * 1.3f, SwordEnchantment.HaloFragment());
            GameEvents.RaiseBossDefeated(health);

            visual.SetPose(Pose.Dead, 12f);
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            body.enabled = false;
        }

        // =====================================================================
        // Movimento / util
        // =====================================================================

        Pose IdlePose => grounded ? Pose.GroundIdle : Pose.Idle;

        void Update()
        {
            if (!IsStarted || health.IsDead) return;
            if (manualMove) return;
            Vector3 goal = targetPos;
            if (grounded)
            {
                Vector3 ahead = transform.position + moveVel * 0.3f;
                goal.y = Mathf.Max(GroundTop(transform.position), GroundTop(ahead), GroundTop(goal)) + feetOffset + airLift;
                transform.position = Vector3.SmoothDamp(transform.position, goal, ref moveVel, moveSmoothTime * 0.55f, groundSpeed * speedMul);
                FacePlayer(staggered ? 60f : 420f);
            }
            else
            {
                transform.position = Vector3.SmoothDamp(transform.position, goal, ref moveVel, moveSmoothTime / speedMul, 40f);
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

        /// <summary>Gira inclusive para cima/baixo (mirar a investida).</summary>
        void FacePoint(Vector3 point, float degPerSec)
        {
            Vector3 d = point - transform.position;
            if (d.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degPerSec * Time.deltaTime);
        }

        Vector3 FlatForward()
        {
            Vector3 f = transform.forward; f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
        }

        float PlayerDistance()
        {
            var p = WrathPlayer.Instance;
            if (p == null) return 0f;
            Vector3 d = p.transform.position - transform.position; d.y = 0f;
            return d.magnitude;
        }

        Vector3 PredictPlayer(float seconds)
        {
            var p = WrathPlayer.Instance;
            if (p == null) return Center();
            Vector3 v = p.Motor.Velocity; v.y *= 0.3f;
            return p.Center + v * seconds;
        }

        Vector3 PlayerGround()
        {
            var p = WrathPlayer.Instance;
            return p != null ? p.transform.position : Center();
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

        /// <summary>Altura do chão (ou do topo de um pilar/plataforma) naquele ponto.</summary>
        float GroundTop(Vector3 pos)
        {
            return AngelFX.GroundBelow(new Vector3(pos.x, groundY + 25f, pos.z), 60f, out RaycastHit hit) ? hit.point.y : groundY;
        }

        Vector3 GroundPoint(Vector3 pos) => new Vector3(pos.x, GroundTop(pos), pos.z);

        /// <summary>Fala na língua dos anjos: a frase gravada (VoiceLines.SayTongue) ou, sem ela, o som antigo.</summary>
        void Speak(float duration, string line = null, bool voice = true)
        {
            string text = Glossolalia.Line();
            if (voice && line != null && VoiceLines.SayTongue(line, bossName, text) > 0f) return;
            GameEvents.RaiseSubtitle(bossName, text, duration);
            if (voice) Sound("angel_voice");
        }

        /// <summary>Som do anjo: acompanha o corpo e é meio 3D (dá para ouvir de qualquer canto da arena, com direção).</summary>
        SfxHandle Sound(string key, float volume = 1f, float fitTo = 0f, float pitch = 1f)
            => Sfx.Play("boss/" + key, transform.position, volume, pitch, 80f, 0.7f, transform, fitTo: fitTo, priority: 20);

        // =====================================================================
        // Testes no editor (botão direito no componente durante o Play Mode)
        // =====================================================================

        /// <summary>Interrompe o que estiver fazendo e executa um ataque (testes). Na fase 1, o Combo e a Nova descem ao chão antes.</summary>
        public void ForceAttack(Attack attack)
        {
            if (!Application.isPlaying || health.IsDead) return;
            if (!IsStarted)
            {
                IsStarted = true;
                Phase = 1;
                health.Invulnerable = false;
                targetPos = transform.position;
                moveVel = Vector3.zero;
            }
            if (brain != null) StopCoroutine(brain);
            ResetTransient();
            staggered = false;
            brain = StartCoroutine(ForcedRoutine(attack));
        }

        /// <summary>Pula para a fase 2 (testes).</summary>
        public void ForcePhase2()
        {
            if (!Application.isPlaying || health.IsDead || Phase == 2) return;
            if (brain != null) StopCoroutine(brain);
            IsStarted = true;
            brain = StartCoroutine(ForcedPhase2());
        }

        IEnumerator ForcedRoutine(Attack attack)
        {
            if (!grounded && (attack == Attack.BladeCombo || attack == Attack.HaloNova)) yield return PhaseTransition();
            yield return Run(attack);
            brain = StartCoroutine(FightLoop());
        }

        IEnumerator ForcedPhase2()
        {
            ResetTransient();
            yield return PhaseTransition();
            brain = StartCoroutine(FightLoop());
        }

        [ContextMenu("Testar: Chuva de Penas")] void TestFeathers() => ForceAttack(Attack.FeatherRain);
        [ContextMenu("Testar: Pilares de Luz")] void TestPillars() => ForceAttack(Attack.PillarsOfLight);
        [ContextMenu("Testar: Investida Celestial")] void TestDash() => ForceAttack(Attack.CelestialDash);
        [ContextMenu("Testar: Combo da Lâmina")] void TestCombo() => ForceAttack(Attack.BladeCombo);
        [ContextMenu("Testar: Explosão da Auréola")] void TestNova() => ForceAttack(Attack.HaloNova);
        [ContextMenu("Testar: Julgamento Divino")] void TestJudgement() => ForceAttack(Attack.DivineJudgement);
        [ContextMenu("Testar: Ir para a Fase 2")] void TestPhase2() => ForcePhase2();
        [ContextMenu("Testar: Rajada da Coluna")] void TestCoverVolley() => ForceAttack(Attack.CoverVolley);
        [ContextMenu("Testar: Fim da Fase 1 (quebra o chão)")] void TestPhase1End()
        {
            if (!Application.isPlaying || health.IsDead || Phase1Over) return;
            if (brain != null) StopCoroutine(brain);
            IsStarted = true;
            Phase = 1;
            brain = StartCoroutine(Phase1Shatter());
        }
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
