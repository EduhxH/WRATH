using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wrath.Combat;
using Wrath.Core;
using Wrath.Weapons;

namespace Wrath.Player
{
    /// <summary>
    /// Todos os números do Air Combo, num lugar só (Inspector do AerialCombat, no jogador).
    /// Os JuggleBody dos inimigos leem estes valores; o peso e a gravidade de cada inimigo ficam no próprio JuggleBody.
    /// </summary>
    [Serializable]
    public class AirComboTuning
    {
        /// <summary>Valores padrão (quando não há jogador na cena).</summary>
        public static readonly AirComboTuning Default = new AirComboTuning();

        [Header("A. Lançador (High Time)")]
        [Tooltip("Trás (S / analógico para baixo) + ataque no chão = lançador.")]
        public bool launcherOnBackAttack = true;
        [Tooltip("Ataque durante o slide = lançador.")]
        public bool launcherOnSlideAttack = true;
        [Tooltip("Quanto o analógico/teclado precisa estar para trás (0-1) para contar como 'trás'.")]
        [Range(0.2f, 1f)] public float backInputThreshold = 0.5f;
        [Tooltip("Dano do lançador.")]
        public float launcherDamage = 20f;
        [Tooltip("Duração do golpe lançador (s). O acerto vale entre 20% e 60% dele.")]
        public float launcherDuration = 0.3f;
        [Tooltip("Velocidade vertical dada ao inimigo (m/s). Altura = v² / (2 × gravidade do inimigo): 17 m/s com g 30 ≈ 4,8 m.")]
        public float launchVelocityY = 17f;
        [Tooltip("Empurrão horizontal do lançador, para longe do jogador (m/s). Baixo = sobe quase reto.")]
        public float launchHorizontalPush = 1f;
        [Tooltip("Segurar o ataque por este tempo depois do acerto do lançador faz o jogador subir junto (s). Toque rápido = fica no chão.")]
        public float followHoldTime = 0.12f;
        [Tooltip("Subindo junto: os pés do jogador param este tanto abaixo dos pés do inimigo no topo (m), para ele ficar na altura da mira.")]
        public float followHeightBelow = 0.4f;
        [Tooltip("Distância horizontal que o jogador tenta manter do inimigo no combo aéreo (m). O alcance da espada é 3,4 m.")]
        public float comboDistance = 2.2f;
        [Tooltip("Hitstop do lançador ao conectar (s, tempo real).")]
        public float launcherHitstop = 0.09f;

        [Header("B. Ápice (Apex Freeze)")]
        [Tooltip("Quanto tempo o inimigo (e o jogador que subiu junto) fica parado no topo do voo (s).")]
        [Range(0f, 1f)] public float apexFreezeTime = 0.32f;
        [Tooltip("Gravidade no ápice (× gravidade normal). Quase zero = parado no ar.")]
        [Range(0f, 0.3f)] public float apexGravityScale = 0.03f;

        [Header("C. Juggle (gravidade reduzida e pops)")]
        [Tooltip("Gravidade durante a janela de juggle (× gravidade normal), para o jogador e o inimigo.")]
        [Range(0.05f, 1f)] public float aerialGravityScale = 0.2f;
        [Tooltip("Janela de flutuação depois de cada golpe aéreo (s). Reinicia a cada golpe que conecta.")]
        public float juggleWindow = 0.45f;
        [Tooltip("Altura do pop de cada golpe aéreo (m). Vira velocidade pela gravidade de cada corpo, então jogador e inimigo sobem o mesmo tanto.")]
        public float aerialPopHeight = 0.4f;
        [Tooltip("Cada golpe seguido sobe menos: altura × popFalloff^golpes.")]
        [Range(0.3f, 1f)] public float popFalloff = 0.8f;
        [Tooltip("Golpes aéreos que ainda seguram no ar. Depois disso os golpes só dão dano e os dois caem (volta a valer ao tocar o chão).")]
        public int maxSustainedHits = 4;
        [Tooltip("Empurrão horizontal do inimigo a cada golpe aéreo (m/s). Baixo = continua ao alcance.")]
        public float aerialPush = 1.2f;
        [Tooltip("Hitstop de cada golpe aéreo (s, tempo real). A espada já dá 0,045 s; vale o maior.")]
        public float aerialHitstop = 0.06f;
        [Tooltip("Câmera lenta local do inimigo depois de cada golpe aéreo (s): ele 'pesa' na lâmina.")]
        public float victimHitFreeze = 0.08f;
        [Tooltip("Escala de tempo do inimigo durante essa câmera lenta local.")]
        [Range(0f, 1f)] public float victimHitFreezeScale = 0.15f;
        [Tooltip("A cada golpe aéreo a velocidade horizontal do jogador vai para a do inimigo nesta fração (1 = gruda nele).")]
        [Range(0f, 1f)] public float momentumKill = 0.85f;
        [Tooltip("Aceleração (m/s²) que puxa o jogador para a distância do combo enquanto flutua. 0 = desliga.")]
        public float airAssistAccel = 30f;

        [Header("Tiros no ar (armas de fogo)")]
        [Tooltip("Altura do pop de um tiro num inimigo no ar (m).")]
        public float shotPopHeight = 0.12f;
        [Tooltip("Janela de flutuação de um tiro (s).")]
        public float shotStallWindow = 0.2f;
        [Tooltip("Quanto do limite de golpes um tiro gasta (a espada gasta 1).")]
        public float shotStallCost = 0.25f;
        [Tooltip("Explosões (foguete) dão um pop este tanto maior.")]
        public float explosionPopScale = 3f;
        [Tooltip("Fração do knockback do tiro que vira empurrão horizontal no ar.")]
        public float shotPushScale = 0.15f;

        [Header("D. Aerial Slam (Helm Breaker)")]
        [Tooltip("Slam (Ctrl / C / B) perto de um inimigo no ar = Aerial Slam.")]
        public bool helmBreakerOnSlam = true;
        [Tooltip("Ataque mirando para baixo, no ar, perto de um inimigo no ar = Aerial Slam.")]
        public bool helmBreakerOnDownAttack = true;
        [Tooltip("Quanto a mira precisa apontar para baixo (0-1, componente vertical): 0,55 ≈ 33° abaixo do horizonte.")]
        [Range(0.2f, 0.95f)] public float downAttackAim = 0.55f;
        [Tooltip("Alcance horizontal do Aerial Slam (m) a partir do jogador.")]
        public float helmBreakerReach = 4.5f;
        [Tooltip("Até quantos metros abaixo e acima dos pés do jogador o Aerial Slam pega inimigos.")]
        public float helmBreakerReachBelow = 6f;
        public float helmBreakerReachAbove = 3f;
        [Tooltip("Dano do corte para baixo, ao começar o Aerial Slam.")]
        public float helmBreakerDamage = 30f;
        [Tooltip("Velocidade com que o inimigo é cravado no chão (m/s). O slam do jogador é 85.")]
        public float spikeSpeed = 70f;
        [Tooltip("Dano extra do impacto do inimigo no chão.")]
        public float spikeImpactDamage = 35f;
        [Tooltip("Raio (m) e dano da onda de choque do impacto nos outros inimigos.")]
        public float spikeShockwaveRadius = 4f;
        public float spikeShockwaveDamage = 20f;
        [Tooltip("Hitstop do corte para baixo e do impacto no chão (s, tempo real).")]
        public float spikeImpactHitstop = 0.1f;

        [Header("E. Estilo")]
        public int styleLauncher = 60;
        public int styleAirJuggle = 30;
        public int styleAerialSlam = 120;
    }

    /// <summary>
    /// Air Combo da Espada do Éden (inspirado em Devil May Cry e no FlowSlayer), lado do jogador:
    ///   A. Lançador: trás + ataque (ou ataque no slide) joga o inimigo para cima; segurando o ataque o jogador sobe junto.
    ///   B. Ápice: no topo do voo o inimigo congela por apexFreezeTime (o JuggleBody detecta velocity.y ≤ 0).
    ///   C. Juggle: cada golpe aéreo reinicia uma janela de gravidade reduzida no jogador e no inimigo e dá um pop para
    ///      cima nos dois, até maxSustainedHits golpes; hitstop global curto + câmera lenta local no inimigo.
    ///   D. Aerial Slam: slam (Ctrl/C) ou ataque mirando para baixo perto de um inimigo no ar crava ele no chão.
    ///   E. Estilo: LAUNCHER, AIR JUGGLE e AERIAL SLAM (GameEvents.RaiseStyle → StyleMeter).
    /// Só funciona com a Espada na mão. Fica desligado no Ato 3/4 e no epílogo (cenas em disabledScenePrefixes),
    /// com PlayerMotor.ExternalControl ou autoRun e com a espada pilotada de fora (SwordOfEden.ExternallyDriven).
    /// O WrathPlayer adiciona este componente sozinho; o lado do inimigo é o JuggleBody.
    /// </summary>
    [DisallowMultipleComponent]
    public class AerialCombat : MonoBehaviour
    {
        /// <summary>Que golpe da espada conectou (a espada avisa cada acerto).</summary>
        public enum SwordHit { Combo, Launcher, Thrust }

        public AirComboTuning tuning = new AirComboTuning();

        [Tooltip("Cenas (início do nome) onde o Air Combo fica desligado: a perseguição do Ato 3, o Ato 4 e o epílogo têm sistemas próprios.")]
        public string[] disabledScenePrefixes = { "WRATH_Act3", "WRATH_Act4", "WRATH_Epilogue", "Level3_" };

        /// <summary>Último inimigo lançado ou acertado no ar.</summary>
        public JuggleBody Target => target != null && target.IsAirborne ? target : null;
        /// <summary>Golpes aéreos deste tempo no ar (zera ao tocar o chão).</summary>
        public int AirHits => airHits;
        /// <summary>O jogador está no ar sustentando um combo (ápice ou janela de juggle ativos).</summary>
        public bool IsFloating => motor != null && !motor.IsGrounded && (Time.time < apexUntil || Time.time < stallUntil);

        /// <summary>Lançou um inimigo (para HUD, áudio, tutorial).</summary>
        public event Action<JuggleBody> EnemyLaunched;
        /// <summary>Começou um Aerial Slam que pegou pelo menos um inimigo.</summary>
        public event Action HelmBreakerStarted;

        WrathPlayer player;
        PlayerMotor motor;
        bool sceneAllowed = true;
        Scene checkedScene;   // cena já conferida (evita comparar o nome todo frame)

        JuggleBody target;
        int airHits;
        float stallUntil, apexUntil;
        bool followRising;

        JuggleBody followTarget;
        float followCheckAt;
        int lastLaunchAttack = -1, lastStallAttack = -1;

        bool slamFromAttack;
        bool helmBreakerActive;
        int helmBreakerHits;
        float helmBreakerStart;
        readonly List<JuggleBody> spikeTargets = new List<JuggleBody>();

        void Awake()
        {
            player = GetComponent<WrathPlayer>();
            motor = GetComponent<PlayerMotor>();
            if (tuning == null) tuning = new AirComboTuning();
        }

        void OnEnable()
        {
            if (motor == null) return;
            motor.Landed += OnLanded;
            motor.SlamLanded += OnSlamLanded;
            motor.SlamStarted += OnSlamStarted;
            motor.Dashed += ReleaseAir;   // dash no ar sai da flutuação (não cai num "ápice" fora de hora depois)
        }

        void OnDisable()
        {
            if (motor == null) return;
            motor.Landed -= OnLanded;
            motor.SlamLanded -= OnSlamLanded;
            motor.SlamStarted -= OnSlamStarted;
            motor.Dashed -= ReleaseAir;
            EndAir();
        }

        /// <summary>
        /// O Air Combo vale agora? Espada na mão, fora do Ato 3/4 (cena e autoRun), sem controle externo do motor.
        /// </summary>
        public bool Allowed
        {
            get
            {
                if (!isActiveAndEnabled || player == null || motor == null) return false;
                if (!SceneAllowed() || motor.ExternalControl || motor.autoRun || !WrathInput.CombatEnabled) return false;
                var sword = player.Weapons != null ? player.Weapons.Current as SwordOfEden : null;
                return sword != null && !sword.ExternallyDriven;
            }
        }

        bool SceneAllowed()
        {
            var sc = gameObject.scene;
            if (sc != checkedScene)
            {
                checkedScene = sc;
                string scene = sc.name;
                sceneAllowed = true;
                if (disabledScenePrefixes != null)
                    foreach (var prefix in disabledScenePrefixes)
                        if (!string.IsNullOrEmpty(prefix) && scene != null && scene.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            sceneAllowed = false;
            }
            return sceneAllowed;
        }

        // =====================================================================
        // Perguntas da espada
        // =====================================================================

        /// <summary>O próximo ataque deve ser o lançador? (no chão: trás + ataque, ou ataque no slide)</summary>
        public bool WantsLauncher()
        {
            if (!Allowed || !motor.IsGrounded) return false;
            if (tuning.launcherOnSlideAttack && motor.IsSliding) return true;
            Vector2 mv = motor.MoveInput;
            return tuning.launcherOnBackAttack && mv.y <= -tuning.backInputThreshold && Mathf.Abs(mv.x) < -mv.y;
        }

        /// <summary>
        /// Ataque mirando para baixo no ar, com um inimigo no ar ao alcance: começa o Aerial Slam (o motor entra em slam
        /// e a espada recebe PlayHelmBreaker). false = segue o golpe normal.
        /// </summary>
        public bool TryHelmBreakerFromAttack()
        {
            if (!Allowed || !tuning.helmBreakerOnDownAttack || motor.IsGrounded) return false;
            if (player.AimDirection.y > -tuning.downAttackAim) return false;
            if (CollectSpikeTargets() == 0) return false;
            slamFromAttack = true;
            bool ok = motor.TrySlam();
            slamFromAttack = false;
            return ok && helmBreakerActive;
        }

        /// <summary>A espada avisa cada acerto (uma vez por inimigo por golpe). attackId muda a cada golpe novo.</summary>
        public void OnSwordHit(IDamageable d, SwordHit kind, int attackId, Vector3 hitDir)
        {
            if (!Allowed || d == null) return;
            var body = JuggleBody.Of(d);
            if (body == null) return;   // chefe, cristais, estátuas: só o dano e o hitstop normais da espada

            Vector3 flat = hitDir;
            flat.y = 0f;
            flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;

            if (kind == SwordHit.Launcher) { if (!d.IsDead) Launch(body, flat, attackId); return; }
            if (!body.IsJuggled) return;

            // golpe num inimigo no ar: o inimigo flutua (também acertado do chão, com o mesmo limite de golpes).
            // Se o golpe o matou, o jogador ainda flutua (pode seguir para outro inimigo no ar).
            if (!d.IsDead)
            {
                body.Stall(tuning.aerialPopHeight, tuning.juggleWindow, 1f, flat * tuning.aerialPush, tuning.victimHitFreeze);
                target = body;
            }
            TimeController.Hitstop(tuning.aerialHitstop);

            // o jogador só flutua com golpes do combo, no ar, uma vez por golpe (vários inimigos no mesmo corte contam 1)
            if (kind != SwordHit.Combo || motor.IsGrounded || attackId == lastStallAttack) return;
            lastStallAttack = attackId;
            PlayerStall(body);
            GameEvents.RaiseStyle("AIR JUGGLE", tuning.styleAirJuggle);
        }

        // =====================================================================
        // A. Lançador
        // =====================================================================

        void Launch(JuggleBody body, Vector3 away, int attackId)
        {
            if (!body.Launch(tuning.launchVelocityY, away * tuning.launchHorizontalPush)) return;
            target = body;
            if (attackId == lastLaunchAttack) return;   // vários inimigos no mesmo lançador: efeitos uma vez só
            lastLaunchAttack = attackId;

            TimeController.Hitstop(tuning.launcherHitstop);
            if (player.Camera != null) { player.Camera.AddTrauma(0.15f); player.Camera.Kick(4f); }
            Sfx.Play2D("weapons/sword_thrust_release", 0.55f, 1.35f, priority: 40);
            GameEvents.RaiseStyle("LAUNCHER", tuning.styleLauncher);
            EnemyLaunched?.Invoke(body);

            // segurar o ataque = subir junto (decide depois de followHoldTime: um toque rápido fica no chão)
            followTarget = body;
            followCheckAt = Time.time + tuning.followHoldTime;
        }

        void Follow(JuggleBody body)
        {
            if (body == null || !body.IsJuggled || body.Health.IsDead) return;
            float g = motor.gravity * motor.GravityScale;
            float feetY = body.PredictedApexY - tuning.followHeightBelow;
            float h = Mathf.Max(1f, feetY - transform.position.y);
            float vy = Mathf.Sqrt(2f * g * h);
            if (!motor.TryJump(vy)) return;

            // velocidade horizontal: acompanha o inimigo e chega na distância do combo quando os dois estiverem no topo
            float tApex = vy / Mathf.Max(0.01f, g);
            Vector3 to = body.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 hv = new Vector3(body.Velocity.x, 0f, body.Velocity.z);
            if (dist > 0.01f) hv += to / dist * ((dist - tuning.comboDistance) / Mathf.Max(0.2f, tApex));
            motor.SetHorizontalVelocity(Vector3.ClampMagnitude(hv, 14f));

            followRising = true;
            target = body;
            if (player.Camera != null) player.Camera.Kick(6f);
        }

        // =====================================================================
        // C. Juggle (lado do jogador)
        // =====================================================================

        void PlayerStall(JuggleBody body)
        {
            // ainda subindo junto: não corta a subida nem gasta o limite (o ápice segura logo em seguida)
            if (followRising && motor.Velocity.y > 0f) return;
            int index = airHits++;
            if (index >= tuning.maxSustainedHits) return;   // acabou o fôlego: os golpes só dão dano e ele cai

            stallUntil = Time.time + tuning.juggleWindow;
            followRising = false;
            apexUntil = 0f;

            // pop: mesma altura que o inimigo sobe (velocidade calculada pela gravidade reduzida do jogador)
            float g = motor.gravity * motor.GravityScale * Mathf.Max(0.01f, tuning.aerialGravityScale);
            float height = tuning.aerialPopHeight * Mathf.Pow(Mathf.Clamp01(tuning.popFalloff), index);
            motor.SetVerticalSpeed(Mathf.Sqrt(2f * g * height));

            // freia o momento: o jogador "pendura" junto do inimigo
            Vector3 h = new Vector3(motor.Velocity.x, 0f, motor.Velocity.z);
            Vector3 th = new Vector3(body.Velocity.x, 0f, body.Velocity.z);
            motor.SetHorizontalVelocity(Vector3.Lerp(h, th, tuning.momentumKill));
        }

        void Update()
        {
            if (motor == null) return;
            if (!Allowed)
            {
                // trocou de arma, Ato 3/4, controle externo: gravidade normal. O limite de golpes só volta ao tocar o chão.
                if (motor.ComboGravityScale != 1f || followRising || followTarget != null) ReleaseAir();
                return;
            }

            float now = Time.time;

            // lançador: segurou o ataque? sobe junto
            if (followTarget != null && now >= followCheckAt)
            {
                var body = followTarget;
                followTarget = null;
                if (WrathInput.FireHeld && motor.IsGrounded) Follow(body);
            }

            // subindo junto: no topo, o jogador também congela
            if (followRising && !motor.IsGrounded && motor.Velocity.y <= 0f && motor.State == MoveState.Normal)
            {
                followRising = false;
                apexUntil = now + tuning.apexFreezeTime;
                motor.SetVerticalSpeed(0f);
            }

            // gravidade do jogador
            float scale = 1f;
            if (!motor.IsGrounded && !followRising)
            {
                if (now < apexUntil) scale = tuning.apexGravityScale;
                else if (now < stallUntil) scale = tuning.aerialGravityScale;
            }
            motor.ComboGravityScale = scale;

            // flutuando: puxa de leve para a distância do combo (soltar o analógico para trás desliga)
            if (scale < 1f) AirAssist(Time.deltaTime);

            // o slam do Aerial Slam foi cancelado (dash): não conta como Aerial Slam ao aterrissar depois
            if (helmBreakerActive && now - helmBreakerStart > 0.1f && !motor.IsSlamming) helmBreakerActive = false;
        }

        void AirAssist(float dt)
        {
            var body = Target;
            if (body == null || tuning.airAssistAccel <= 0f || dt <= 0f) return;
            if (motor.State != MoveState.Normal || motor.MoveInput.y < -0.3f) return;
            Vector3 to = body.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.01f || dist > tuning.helmBreakerReach + 2f) return;
            Vector3 desired = new Vector3(body.Velocity.x, 0f, body.Velocity.z)
                            + to / dist * Mathf.Clamp((dist - tuning.comboDistance) * 4f, -6f, 6f);
            Vector3 h = new Vector3(motor.Velocity.x, 0f, motor.Velocity.z);
            motor.SetHorizontalVelocity(Vector3.MoveTowards(h, desired, tuning.airAssistAccel * dt));
        }

        // =====================================================================
        // D. Aerial Slam (Helm Breaker)
        // =====================================================================

        void OnSlamStarted()
        {
            if (!Allowed) return;
            if (!slamFromAttack && !tuning.helmBreakerOnSlam) return;
            if (CollectSpikeTargets() == 0) return;   // ninguém no ar por perto: slam normal

            var sword = player.Weapons.Current as SwordOfEden;
            float mult = sword != null ? sword.DamageMultiplier : 1f;
            helmBreakerActive = true;
            helmBreakerStart = Time.time;
            helmBreakerHits = 0;
            ReleaseAir();   // o slam ignora a gravidade; o limite de golpes volta ao tocar o chão

            foreach (var body in spikeTargets)
            {
                if (body == null || body.Health.IsDead) continue;
                body.Health.TakeDamage(new DamageInfo(tuning.helmBreakerDamage * mult, body.Center, Vector3.down,
                    DamageType.Melee | DamageType.Slam, gameObject, true, 0f, "sword"));
                helmBreakerHits++;
                if (!body.Health.IsDead)
                    body.Spike(tuning.spikeSpeed, tuning.spikeImpactDamage * mult, tuning.spikeShockwaveRadius, tuning.spikeShockwaveDamage * mult, gameObject);
            }
            spikeTargets.Clear();

            if (sword != null) sword.PlayHelmBreaker();
            TimeController.Hitstop(tuning.spikeImpactHitstop);
            if (player.Camera != null) { player.Camera.AddTrauma(0.2f); player.Camera.Kick(-6f); }
            Sfx.Play2D("weapons/sword_hit_flesh", 1f, 0.7f, priority: 30);
            HelmBreakerStarted?.Invoke();
        }

        /// <summary>Inimigos no ar ao alcance do Aerial Slam (à frente ou bem perto). Preenche spikeTargets.</summary>
        int CollectSpikeTargets()
        {
            spikeTargets.Clear();
            Vector3 pos = transform.position;
            Vector3 aim = player.AimDirection;
            aim.y = 0f;
            aim = aim.sqrMagnitude > 0.0001f ? aim.normalized : transform.forward;
            float reachSq = tuning.helmBreakerReach * tuning.helmBreakerReach;
            foreach (var body in JuggleBody.All)
            {
                if (body == null || !body.IsJuggled || body.Health == null || body.Health.IsDead) continue;
                Vector3 off = body.transform.position - pos;
                if (off.y < -tuning.helmBreakerReachBelow || off.y > tuning.helmBreakerReachAbove) continue;
                Vector3 flat = new Vector3(off.x, 0f, off.z);
                float sq = flat.sqrMagnitude;
                if (sq > reachSq) continue;
                if (sq > 2.25f && Vector3.Dot(aim, flat / Mathf.Sqrt(sq)) < -0.2f) continue;   // atrás e longe: não
                spikeTargets.Add(body);
            }
            return spikeTargets.Count;
        }

        // =====================================================================

        void OnLanded(float impact)
        {
            helmBreakerActive = false;
            EndAir();
        }

        void OnSlamLanded(float height)
        {
            if (helmBreakerActive && helmBreakerHits > 0) GameEvents.RaiseStyle("AERIAL SLAM", tuning.styleAerialSlam);
            helmBreakerActive = false;
            EndAir();
        }

        /// <summary>Tocou o chão: tudo volta, inclusive o limite de golpes.</summary>
        void EndAir()
        {
            airHits = 0;
            ReleaseAir();
        }

        /// <summary>Para de flutuar (gravidade normal), sem devolver os golpes de sustentação já gastos.</summary>
        void ReleaseAir()
        {
            stallUntil = 0f;
            apexUntil = 0f;
            followRising = false;
            followTarget = null;
            if (motor != null) motor.ComboGravityScale = 1f;
        }
    }
}
