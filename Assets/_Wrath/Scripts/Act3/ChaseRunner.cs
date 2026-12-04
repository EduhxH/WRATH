using System;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act3
{
    /// <summary>
    /// Camada de perseguição em cima do jogador normal (PlayerMotor/PlayerCamera/PlayerHealth):
    /// - corrida automática com a curva de velocidade do nível (W acelera um pouco, S segura);
    /// - vault: pular perto de um obstáculo baixo ignora a colisão dele e mantém o momento;
    /// - tropeço em vez de morte: perde velocidade e vida (a barra do HUD vira o contador de erros), regenera depois;
    /// - "preso" (parado) e "condenado" (2º erro perto do 1º) fazem o anjo alcançar;
    /// - câmera: olhar para trás (Q), balanço da passada, inclinação na troca de faixa, FOV pela velocidade e pelo perigo.
    /// Fórmulas em docs/ACT3_RUN_FOR_YOUR_LIFE.md, seção 2.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    [RequireComponent(typeof(WrathPlayer))]
    public class ChaseRunner : MonoBehaviour
    {
        public static ChaseRunner Instance { get; private set; }

        public ChaseTuning Tuning { get; private set; }
        public WrathPlayer Player { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public PlayerCamera Cam { get; private set; }
        public PlayerHealth Health { get; private set; }
        public CharacterController Controller { get; private set; }

        public bool Running { get; private set; }
        /// <summary>O anjo pegou o jogador (sem controle, câmera virada para ele).</summary>
        public bool Caught { get; private set; }
        /// <summary>Errou de novo antes de se recuperar: o anjo vai dar o bote.</summary>
        public bool Doomed { get; private set; }
        public bool IsStuck { get; private set; }
        /// <summary>Perigo d (0..1): vida perdida + pulso do último tropeço.</summary>
        public float Danger { get; private set; }
        public float Pulse { get; private set; }
        /// <summary>Velocidade-base do nível neste ponto, v_base(p), sem W/S.</summary>
        public float BaseSpeed { get; private set; }
        public float RunLength { get; private set; } = 810f;
        public float Progress => Mathf.Clamp01(transform.position.z / Mathf.Max(1f, RunLength));
        public SummonedObstacle Vaulting => vaults.Count > 0 ? vaults[0].obstacle : null;
        public float LookBack { get; private set; }

        public Vector3 Forward => corridor != null ? corridor.forward : Vector3.forward;
        public Vector3 Right => corridor != null ? corridor.right : Vector3.right;
        public Vector3 FeetPosition => transform.position;
        public float Radius => Controller != null ? Controller.radius : 0.4f;
        public float Height => Controller != null ? Controller.height : 1.9f;
        public float FrontZ => transform.position.z + Radius;
        public float ForwardSpeed => Motor != null ? Motor.ForwardSpeed : 0f;

        // ---- controle externo da câmera (entrada, Up is Down, abismo) ----
        /// <summary>Balanço da zona Up is Down (0..1).</summary>
        public float Wobble { get; set; }
        /// <summary>Rolagem extra em graus (o giro de 180° no abismo).</summary>
        public float RollOverride { get; set; }
        public float FovOverride { get; set; }
        public float PitchOverride { get; set; }

        // ---- perigos novos (GravityFlipZone) ----
        /// <summary>Gravidade das zonas de gravidade baixa (o Act3Director multiplica no PlayerMotor.GravityScale).</summary>
        public float GravityMultiplier { get; private set; } = 1f;
        /// <summary>Passou pelo portal da inversão: a câmera gira 180° e A/D e o mouse espelham até o fim do ato.</summary>
        public bool Inverted { get; private set; }
        float lowGravTimer, lowGravScale = 1f, invertK;

        public void ApplyLowGravity(float seconds, float scale)
        {
            lowGravTimer = Mathf.Max(lowGravTimer, seconds);
            lowGravScale = scale;
        }

        public void SetInverted(bool on) => Inverted = on;

        public event Action<SummonedObstacle, bool> Stumbled;   // obstáculo, condenado
        public event Action<SummonedObstacle> Vaulted;
        public event Action<SummonedObstacle> NearMissed;
        public event Action<float> Footstep;                    // intensidade 0..1
        public event Action<bool> SlideChanged;

        struct VaultEntry { public SummonedObstacle obstacle; public bool ignored; }

        readonly List<VaultEntry> vaults = new List<VaultEntry>();
        Transform corridor;
        ChunkSpawner spawner;
        float stumbleT = 10f;
        float stuckTimer;
        float stridePhase;
        float bobAmount;
        float rollSpring, rollSpringVel;
        float laneRoll;
        float shakeSeed;
        bool wasSliding;
        bool configured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            Player = GetComponent<WrathPlayer>();
            Motor = GetComponent<PlayerMotor>();
            Cam = GetComponent<PlayerCamera>();
            Health = GetComponent<PlayerHealth>();
            Controller = GetComponent<CharacterController>();
            shakeSeed = UnityEngine.Random.value * 50f;
        }

        void OnEnable()
        {
            Motor.Jumped += OnJumped;
            Motor.Landed += OnLanded;
        }

        void OnDisable()
        {
            Motor.Jumped -= OnJumped;
            Motor.Landed -= OnLanded;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            WrathInput.CombatEnabled = true;
            WrathInput.MirrorX = false;
        }

        /// <summary>Liga o modo perseguição no jogador. corridorSpace = eixo do corredor (frente +Z).</summary>
        public void Configure(ChaseTuning tuning, Transform corridorSpace, float runLength, ChunkSpawner chunkSpawner)
        {
            Tuning = tuning;
            corridor = corridorSpace;
            RunLength = Mathf.Max(1f, runLength);
            spawner = chunkSpawner;
            configured = true;

            Motor.MoveSpace = corridorSpace;
            Motor.autoRun = true;
            Motor.autoRunSpeed = 0f;
            Motor.runSpeed = tuning.runSpeedStart;
            Motor.strafeSpeed = tuning.strafeSpeed;
            Motor.strafeAccel = tuning.strafeAccel;
            Motor.forwardAccel = tuning.forwardAccel;
            Motor.forwardDecel = tuning.forwardDecel;
            Motor.airStrafeAccel = tuning.airStrafeAccel;
            Motor.slideStrafeControl = tuning.slideStrafeControl;
            Motor.jumpSpeed = tuning.jumpSpeed;
            Motor.slideBoost = tuning.slideBoost;
            Motor.slideDecay = tuning.slideDecay;
            Motor.slideMaxTime = tuning.slideMaxTime;
            Motor.slideMinTime = tuning.slideMinTime;
            Motor.slideNeedsPress = true;
            Motor.slideCooldown = tuning.slideCooldown;
            Motor.ForceSlide = false;
            if (Controller != null) Controller.stepOffset = tuning.stepOffset;   // o caminho é plano: degrau baixo (a cápsula não "sobe" nas quinas)

            Cam.HeadBobScale = 0f;      // o balanço da passada é feito aqui (ligado aos passos)
            Cam.speedFovScale = 0f;     // o FOV pela velocidade é feito aqui (relativo à velocidade-base)
            Cam.strafeTilt = 0f;        // a inclinação de faixa vem da velocidade lateral, não da tecla
            Cam.LimitYaw(0f, tuning.yawLimit);

            // armas na mão: os selos de luz (DestructibleBarrier) quebram com um tiro no orbe. Sem parry (nada para devolver).
            WrathInput.CombatEnabled = true;
            if (Player.Weapons != null) Player.Weapons.enabled = true;
            if (Player.Parry != null) Player.Parry.enabled = false;
        }

        public void SetRunning(bool run) => Running = run;

        public void AddTrauma(float amount) { if (Cam != null) Cam.AddTrauma(amount); }

        /// <summary>Recomeço do checkpoint: zera o estado de tropeço.</summary>
        public void ResetChase()
        {
            Caught = false;
            Doomed = false;
            IsStuck = false;
            stuckTimer = 0f;
            stumbleT = 10f;
            Pulse = 0f;
            Motor.SpeedScale = 1f;
            ClearVaults();
            lowGravTimer = 0f;
            GravityMultiplier = 1f;
            Inverted = false;
            invertK = 0f;
            WrathInput.MirrorX = false;
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (!configured) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float z = transform.position.z;
            BaseSpeed = Tuning.RunSpeedAt(z / RunLength);

            // W acelera um pouco, S segura (o anjo chega mais perto)
            float y = Motor.InputLocked ? 0f : WrathInput.Move.y;
            float mul = 1f + (y > 0f ? y * Tuning.sprintBonus : y * Tuning.brakeFactor);
            Motor.autoRunSpeed = Running && !Caught ? BaseSpeed * mul : 0f;

            // recuperação do tropeço: v × lerp(0,38; 1; smoothstep)
            if (stumbleT < Tuning.stumbleRecovery)
            {
                stumbleT += dt;
                float s = Mathf.Clamp01(stumbleT / Tuning.stumbleRecovery);
                Motor.SpeedScale = Mathf.Lerp(Tuning.stumbleSpeedScale, 1f, s * s * (3f - 2f * s));
            }
            else Motor.SpeedScale = 1f;

            // vida regenera depois de um tempo sem bater
            if (!Doomed && !Health.IsDead && Time.time - Health.LastHitTime > Tuning.regenDelay)
                Health.Regenerate(Tuning.regenRate * dt);

            // gravidade baixa (GravityFlipZone): entra e sai em ~0,25 s
            if (lowGravTimer > 0f) lowGravTimer -= dt;
            GravityMultiplier = Mathf.MoveTowards(GravityMultiplier, lowGravTimer > 0f ? lowGravScale : 1f, dt * 3f);

            Pulse = Mathf.Max(0f, Pulse - 0.45f * dt);
            float lost = 1f - Health.Health / Mathf.Max(1f, Health.maxHealth);
            Danger = Doomed ? 1f : Mathf.Clamp01(1.15f * lost + Pulse);

            // preso: parado por tempo demais
            if (Running && !Caught && !Health.IsDead && Motor.ForwardSpeed < Tuning.stuckSpeed) stuckTimer += dt;
            else stuckTimer = 0f;
            IsStuck = stuckTimer > Tuning.stuckTime;

            UpdateVaults();
            if (ChaseTuning.AutoVault && Running && !Caught && Motor.IsGrounded) TryAutoVault();

            bool sliding = Motor.IsSliding;
            if (sliding != wasSliding)
            {
                wasSliding = sliding;
                if (sliding) Cam.Kick(6f);
                SlideChanged?.Invoke(sliding);
            }

            UpdateCamera(dt);
        }

        // =====================================================================
        // Vault
        // =====================================================================

        void OnJumped()
        {
            if (!Running || Caught) return;
            float reach = Mathf.Max(4f, Motor.ForwardSpeed) * Tuning.vaultReach;
            var target = FindVaultTarget(reach);
            if (target != null) BeginVault(target);
        }

        /// <summary>PILGRIM: faz o vault sozinho e pula sozinho os buracos abertos na faixa.</summary>
        void TryAutoVault()
        {
            float v = Mathf.Max(4f, Motor.ForwardSpeed);
            var target = FindVaultTarget(v * Tuning.vaultReach * 0.75f);
            if (target != null && (target.State == ObstacleState.Emerging || target.State == ObstacleState.Active))
            {
                Motor.TryJump(Tuning.jumpSpeed);   // dispara o Jumped → OnJumped → vault
                return;
            }
            if (HoleAhead(v * Tuning.autoJumpReach + Radius)) Motor.TryJump(Tuning.jumpSpeed);
        }

        /// <summary>Há um buraco aberto na faixa do jogador começando a menos de 'reach' metros?</summary>
        public bool HoleAhead(float reach)
        {
            if (spawner == null) return false;
            Vector3 p = transform.position;
            foreach (var c in spawner.Active)
            {
                if (c == null || c.EndZ < p.z - 2f || c.StartZ > p.z + reach + 6f) continue;
                foreach (var o in c.obstacles)
                {
                    if (o == null || !o.IsHole || o.State != ObstacleState.Active) continue;
                    Bounds b = o.EmergedBounds;
                    if (p.x < b.min.x || p.x > b.max.x) continue;
                    float d = b.min.z - p.z;
                    if (d > -0.5f && d < reach) return true;
                }
            }
            return false;
        }

        static bool Vaultable(SummonedObstacle o) =>
            o != null && o.IsVaultable && !o.WasHit && !o.Vaulted &&
            (o.State == ObstacleState.Emerging || o.State == ObstacleState.Active);

        SummonedObstacle FindVaultTarget(float reach)
        {
            if (spawner == null) return null;
            Vector3 p = transform.position;
            float r = Radius;
            SummonedObstacle best = null;
            float bestZ = float.MaxValue;
            foreach (var c in spawner.Active)
            {
                if (c == null || c.EndZ < p.z - 2f || c.StartZ > p.z + reach + 2f) continue;
                foreach (var o in c.obstacles)
                {
                    if (!Vaultable(o)) continue;
                    Bounds b = o.EmergedBounds;
                    if (b.max.z < p.z - r || b.min.z - (p.z + r) > reach) continue;
                    if (p.x + r < b.min.x + 0.1f || p.x - r > b.max.x - 0.1f) continue;   // fora do caminho
                    if (b.min.z < bestZ) { bestZ = b.min.z; best = o; }
                }
            }
            return best;
        }

        void BeginVault(SummonedObstacle target)
        {
            // a fileira inteira de obstáculos baixos (ex.: o chão subindo nas três faixas) deixa de colidir
            foreach (var c in spawner.Active)
            {
                if (c == null) continue;
                foreach (var o in c.obstacles)
                    if (Vaultable(o) && Mathf.Abs(o.NearZ - target.NearZ) < 0.6f)
                    {
                        o.MarkVaulted();
                        vaults.Add(new VaultEntry { obstacle = o });
                    }
            }
            UpdateVaults();

            // v_y = √(2g · (topo + folga − pés))
            float g = Motor.gravity * Mathf.Max(0.1f, Motor.GravityScale);
            float need = Mathf.Max(0.3f, target.VaultTopY + Tuning.vaultClearance - transform.position.y);
            Motor.SetVerticalSpeed(Mathf.Sqrt(2f * g * need));
            Vector3 v = Motor.Velocity;
            Vector3 h = new Vector3(v.x, 0f, v.z) + Forward * Tuning.vaultBoost;
            Motor.SetHorizontalVelocity(h);

            Cam.Dip(2.5f);
            Cam.Kick(4f);
            rollSpringVel += (transform.position.x > target.Center.x ? -1f : 1f) * 40f;
            Vector3 hand = new Vector3(Mathf.Clamp(transform.position.x, target.WorldBounds.min.x, target.WorldBounds.max.x), target.VaultTopY, target.NearZ + 0.2f);
            ChaseFx.Dust(hand, Vector3.up, 6, new Color(0.5f, 0.45f, 0.42f, 0.5f), 1.2f, 0.8f, 0.3f);
            ChaseAudio.Play2D(ChaseSfx.Whoosh, 0.55f, UnityEngine.Random.Range(1.05f, 1.25f));
            Vaulted?.Invoke(target);
        }

        void UpdateVaults()
        {
            if (vaults.Count == 0) return;
            float back = transform.position.z - Radius;
            for (int i = vaults.Count - 1; i >= 0; i--)
            {
                var e = vaults[i];
                var o = e.obstacle;
                bool colliderLive = o != null && o.Solid != null && o.Solid.enabled && o.Solid.gameObject.activeInHierarchy;
                if (o == null || back > o.FarZ + 0.25f || o.State == ObstacleState.Broken)
                {
                    if (e.ignored && colliderLive) Physics.IgnoreCollision(Controller, o.Solid, false);
                    vaults.RemoveAt(i);
                    continue;
                }
                if (!e.ignored && colliderLive)
                {
                    Physics.IgnoreCollision(Controller, o.Solid, true);
                    e.ignored = true;
                    vaults[i] = e;
                }
            }
        }

        /// <summary>O obstáculo vai sumir (quebrou ou voltou ao pool): devolve a colisão.</summary>
        public void ForgetObstacle(SummonedObstacle o)
        {
            for (int i = vaults.Count - 1; i >= 0; i--)
            {
                if (vaults[i].obstacle != o) continue;
                if (vaults[i].ignored && o.Solid != null && o.Solid.enabled && o.Solid.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(Controller, o.Solid, false);
                vaults.RemoveAt(i);
            }
        }

        void ClearVaults()
        {
            for (int i = vaults.Count - 1; i >= 0; i--) ForgetObstacle(vaults[i].obstacle);
            vaults.Clear();
        }

        // =====================================================================
        // Tropeço, near miss, captura
        // =====================================================================

        /// <summary>
        /// Bateu num obstáculo: ele quebra, o jogador tropeça (×0,38 de velocidade, volta em 1,15 s) e perde vida.
        /// Nunca mata direto: a vida para em 1. Se já estava ferido e a pancada mataria, fica "condenado" e o anjo dá o bote.
        /// </summary>
        public void HitObstacle(SummonedObstacle o, Vector3 point)
        {
            if (!Running || Caught || Health.IsDead) return;
            if (o != null) o.Shatter(point - Forward * 0.6f, true);

            float dmg = Tuning.stumbleDamage * Difficulty.DamageTaken;
            float hp = Health.Health;
            bool wounded = hp < Health.maxHealth - 0.5f;
            bool lethal = !Health.GodMode && wounded && hp - dmg <= 0f;
            float applied = Mathf.Min(dmg, hp - 1f);
            if (applied > 0f) Health.TakeDirectDamage(applied);
            else GameEvents.RaisePlayerDamaged(1f);
            if (lethal) Doomed = true;

            stumbleT = 0f;
            Motor.SpeedScale = Tuning.stumbleSpeedScale;
            Vector3 v = Motor.Velocity;
            float lateral = Vector3.Dot(v, Right);
            Motor.SetHorizontalVelocity(Forward * BaseSpeed * Tuning.stumbleSpeedScale + Right * lateral * 0.4f);
            if (o != null && o.IsHole) Motor.SetVerticalSpeed(Tuning.holeRescueSpeed);   // a pedra do fundo devolve para cima
            else if (v.y > 0f) Motor.SetVerticalSpeed(0f);

            Cam.AddTrauma(Tuning.stumbleTrauma);
            Cam.Kick(-8f);
            Cam.Dip(3f);
            rollSpringVel += (UnityEngine.Random.value < 0.5f ? -1f : 1f) * 70f;
            TimeController.Hitstop(0.05f);
            Pulse = Mathf.Min(1f, Pulse + 0.35f);
            Gore.GoreSystem.Blood(point, -Forward + Vector3.up * 0.5f, 6f, 0f);
            ChaseAudio.Play2D(ChaseSfx.Thud, 1f, 0.75f);
            ChaseAudio.Play2D(ChaseSfx.Ring, 0.4f, 1f);
            Stumbled?.Invoke(o, lethal);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // reserva para a colisão analítica: só batida bem de frente numa caixa de obstáculo
            if (!Running || Caught) return;
            Vector3 n = hit.normal;
            if (n.y > 0.6f || n.y < -0.6f) return;
            if (Vector3.Dot(n, -Forward) < 0.7f) return;
            var o = hit.collider.GetComponentInParent<SummonedObstacle>();
            if (o == null || o.WasHit || o.Vaulted || !o.IsLive) return;
            HitObstacle(o, hit.point);
        }

        /// <summary>Caiu de novo no mesmo buraco: só devolve para cima (o tropeço já foi contado).</summary>
        public void RescueFromHole()
        {
            if (!Running || Caught || Health.IsDead) return;
            if (Motor.Velocity.y < 1f) Motor.SetVerticalSpeed(Tuning.holeRescueSpeed);
        }

        public void OnNearMiss(SummonedObstacle o)
        {
            if (!Running || Caught) return;
            ChaseAudio.Play2D(ChaseSfx.Whoosh, 0.8f, UnityEngine.Random.Range(0.85f, 1f));
            Cam.Kick(3f);
            NearMissed?.Invoke(o);
        }

        /// <summary>O anjo alcançou: trava o controle e vira a câmera para ele.</summary>
        public void BeginCaught()
        {
            if (Caught) return;
            Caught = true;
            Motor.InputLocked = true;
            Cam.AddTrauma(0.6f);
        }

        /// <summary>O golpe do anjo acertou.</summary>
        public void KillByAngel()
        {
            Cam.AddTrauma(1f);
            Gore.GoreSystem.Blood(Player.Center, Vector3.up + Forward, 40f, 0f);
            Health.GodMode = false;
            Health.Kill();
        }

        void OnLanded(float impact)
        {
            if (!Running) return;
            float k = Mathf.Clamp01((impact - 4f) / 20f);
            if (k > 0.05f) ChaseAudio.Play2D(ChaseSfx.Land, 0.3f + 0.5f * k, UnityEngine.Random.Range(0.9f, 1.05f));
            Footstep?.Invoke(0.6f + 0.4f * k);
        }

        // =====================================================================
        // Câmera
        // =====================================================================

        void UpdateCamera(float dt)
        {
            var t = Tuning;
            Vector3 vel = Motor.Velocity;
            float v = Mathf.Max(0f, Motor.ForwardSpeed);
            float vLat = Vector3.Dot(vel, Right);

            // olhar para trás (segurar Q): 180° em lookBackTime, suavizado
            bool wantBack = Caught || (WrathInput.LookBackHeld && !Motor.InputLocked);
            float rate = Caught ? 1f / 0.35f : 1f / Mathf.Max(0.05f, t.lookBackTime);
            LookBack = Mathf.MoveTowards(LookBack, wantBack ? 1f : 0f, rate * dt);
            float lb = LookBack * LookBack * (3f - 2f * LookBack);

            // passada: f = v / comprimento do passo; um passo a cada π de fase
            bool striding = Running && Motor.IsGrounded && !Motor.IsSliding && v > 2f && !Caught;
            bobAmount = Mathf.MoveTowards(bobAmount, striding ? 1f : 0f, dt * 6f);
            if (striding)
            {
                float before = stridePhase;
                stridePhase += Mathf.PI * (v / Mathf.Max(0.5f, t.strideLength)) * dt;
                if (Mathf.Floor(before / Mathf.PI) != Mathf.Floor(stridePhase / Mathf.PI))
                    Footstep?.Invoke(Mathf.Clamp01(v / t.runSpeedEnd));
                if (stridePhase > Mathf.PI * 64f) stridePhase -= Mathf.PI * 64f;
            }
            float bobY = t.bobVertical * (2f * Mathf.Abs(Mathf.Sin(stridePhase)) - 1f) * bobAmount;
            float bobX = t.bobLateral * Mathf.Cos(stridePhase) * bobAmount;
            float bobRoll = t.bobRoll * Mathf.Cos(stridePhase) * bobAmount;

            // inclinação na troca de faixa e mola dos solavancos (vault, tropeço)
            laneRoll = Mathf.Lerp(laneRoll, -(vLat / Mathf.Max(0.1f, t.strafeSpeed)) * t.laneTilt, 1f - Mathf.Exp(-10f * dt));
            rollSpringVel += (-120f * rollSpring - 14f * rollSpringVel) * dt;
            rollSpring += rollSpringVel * dt;

            // tremor contínuo com o anjo perto (Perlin; o trauma do PlayerCamera cuida dos impactos)
            float d = Danger;
            float tt = Time.time * 9f;
            float shakeRoll = (Mathf.PerlinNoise(shakeSeed, tt) * 2f - 1f) * 0.9f * d;
            Vector3 shakeOff = new Vector3(Mathf.PerlinNoise(shakeSeed + 1f, tt) * 2f - 1f, Mathf.PerlinNoise(shakeSeed + 2f, tt) * 2f - 1f, 0f) * 0.03f * d;

            // Up is Down: a câmera balança devagar
            float wob = Mathf.Sin(Time.time * 1.3f) * 4f * Wobble;
            float wobPitch = Mathf.Sin(Time.time * 0.9f) * 1.5f * Wobble;

            Cam.ExtraYaw = 180f * lb;
            Cam.ExtraOffset = new Vector3(bobX, bobY, 0f) + shakeOff;
            // inversão: gira 180° em 0,9 s; os controles espelham quando a tela passa de 90° (o que é esquerda na tela continua sendo A)
            invertK = Mathf.MoveTowards(invertK, Inverted ? 1f : 0f, dt / 0.9f);
            float invertRoll = 180f * Mathf.SmoothStep(0f, 1f, invertK);
            WrathInput.MirrorX = invertK > 0.5f;
            float flip = Mathf.Cos(invertRoll * Mathf.Deg2Rad);   // de cabeça para baixo a inclinação da faixa inverte

            Cam.ExtraRoll = (bobRoll + laneRoll + rollSpring + shakeRoll + wob) * (1f - 2f * lb) * flip + RollOverride + invertRoll;
            Cam.ExtraPitch = wobPitch + PitchOverride;

            // FOV = config + clamp(0,9·(v − v_base), −6, +10) − 7·d (+ kicks do PlayerCamera)
            float speedFov = Mathf.Clamp(t.fovSpeedGain * (v - BaseSpeed), -6f, 10f);
            Cam.ExtraFov = (Running ? speedFov : 0f) - t.fovDangerSqueeze * d + FovOverride;
        }
    }
}
