using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.Shared;
using Wrath.UI;

namespace Wrath.Act4
{
    /// <summary>
    /// Fluxo do Ato 4 "Up is Down", o combate final, em tinta e papel (só preto e branco):
    ///  queda de entrada até a laje de partida → o Serafim Colosso desperta no centro do abismo →
    ///  Fase 1: subir a espiral de lajes brancas (pulos, vault, slide) enquanto ele varre e golpeia →
    ///  Fase 2: no corredor do meio da espiral a mão o agarra, chacoalha e vira 180° (segure Shift) →
    ///  Fase 3: no topo ele oferece a mão; subir pelo pelo negro do antebraço, aguentar o braço virado, ser erguido até
    ///          o rosto e acertar o ESPAÇO em câmera lenta (salto até a testa) →
    ///  Fase 4: cravar a espada martelando o botão direito → buraco negro → epílogo no vale (PS2).
    /// Morte só por queda no abismo (AbyssKillZone): volta rápido ao último checkpoint (C0..C4 nas lajes, C5 no braço).
    /// Sem barra de vida (GodMode) nem barra do chefe. Implementa IGameFlow (pausa, Configurações, recomeçar, título).
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class Act4Director : MonoBehaviour, IGameFlow
    {
        /// <summary>Onde começar (testes). None = queda de entrada (ou o checkpoint pendente depois de recomeçar).</summary>
        public enum DebugStart { None, C0_Start, C1, C2_BeforeCorridor, C3_AfterCorridor, C4_Top, C5_RaisedArm, Impale, Ending }

        public WrathPlayer player;
        public AbyssAtmosphere atmosphere;
        public Act4Tuning tuning = new Act4Tuning();
        [Tooltip("Cena do título (o lobby dos Atos 1-2), usada só se a build não tiver cenas.")]
        public string menuScenePath = "Assets/Level1_2_Core/Scenes/Level1_2.unity";
        [Tooltip("Começa já em pé na laje de partida, sem a queda de entrada (testes).")]
        public bool skipIntro;
        [Tooltip("Começa num ponto do ato (testes): checkpoints das lajes, o braço erguido (QTE), a espada já cravada ou o fim.")]
        public DebugStart debugStart = DebugStart.None;
        [SerializeField, HideInInspector] int tuningVersion;

        /// <summary>Checkpoint onde recomeçar a cena (-1 = do começo; 0..5). Sobrevive ao recarregar a cena.</summary>
        public static int PendingCheckpoint = -1;

        public const string ScenePath = "Assets/_Wrath/Scenes/WRATH_Act4_UpIsDown.unity";
        public const string EpilogueScene = "WRATH_Epilogue_Valley";
        public const string EpilogueScenePath = "Assets/_Wrath/Scenes/WRATH_Epilogue_Valley.unity";
        public const string AngelName = "THE FIRST FALLEN";
        public static readonly Color White = new Color(0.98f, 0.97f, 0.95f);

        public bool IsPaused { get; private set; }
        public WrathPlayer Player => player;
        public ManifoldProceduralWorld World => world;
        public ColossusBossController Boss => boss;
        public ColossusClimb Climb => climb;
        public MotionWarp Warp => warp;
        public HoldToSurvive Hold => hold;
        public AbyssKillZone Kill => kill;
        public SwordImpaleQTE Qte => qte;
        public AbyssAudio Audio => abyssAudio;
        public Act4HUD Hud => hud;
        public AbyssAtmosphere Atmosphere => atmosphere;
        public MusicPlayer Music => music;

        ManifoldProceduralWorld world;
        ColossusBossController boss;
        ColossusClimb climb;
        ParkourVault vault;
        MotionWarp warp;
        HoldToSurvive hold;
        AbyssKillZone kill;
        SwordImpaleQTE qte;
        AbyssAudio abyssAudio;
        Act4HUD hud;
        WrathMenu menu;
        MusicPlayer music;
        bool running, ended, arrivedFromAct3;
        bool hintGrip, hintFur, hintArm, hintMash;
        float sessionPlayTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PendingCheckpoint = -1;
            resumedAt = -10f;
        }

        static float resumedAt = -10f;
        /// <summary>
        /// Acabou de sair da pausa: os "segure o Shift" (pelo, corredor virado, braço girando) dão meio segundo para o
        /// jogador voltar a segurar, em vez de soltar na hora porque a tecla foi largada no menu.
        /// </summary>
        public static bool JustResumed => Time.unscaledTime - resumedAt < 0.5f;

        /// <summary>A cena do Ato 4 está na build (no editor basta o arquivo existir)?</summary>
        public static bool Available
        {
            get
            {
                if (SceneUtility.GetBuildIndexByScenePath(ScenePath) >= 0) return true;
#if UNITY_EDITOR
                return System.IO.File.Exists(ScenePath);
#else
                return false;
#endif
            }
        }

        /// <summary>Abre o Ato 4 desde a queda de entrada (menus de teste).</summary>
        public static void Launch()
        {
            PendingCheckpoint = -1;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            WrathInput.GameplayEnabled = true;
            int index = SceneUtility.GetBuildIndexByScenePath(ScenePath);
            if (index >= 0) { SceneManager.LoadScene(index); return; }
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        }

        /// <summary>
        /// Carrega o epílogo em segundo plano (allowSceneActivation fica com quem chamou). null = a cena não existe
        /// (nem na build nem, no editor, como arquivo).
        /// </summary>
        public static AsyncOperation LoadEpilogueAsync()
        {
            int index = -1;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
                if (System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)) == EpilogueScene) { index = i; break; }
            if (index >= 0) return SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
#if UNITY_EDITOR
            if (System.IO.File.Exists(EpilogueScenePath))
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(EpilogueScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            return null;
        }

        void UpgradeTuning()
        {
            if (tuning != null && tuningVersion == Act4Tuning.Version) return;
            tuning = new Act4Tuning();
            tuningVersion = Act4Tuning.Version;
        }

        void OnValidate() => UpgradeTuning();

        // =====================================================================
        // Montagem
        // =====================================================================

        void Awake()
        {
            UpgradeTuning();
            WrathInput.GameplayEnabled = true;
            WrathInput.CombatEnabled = true;
            if (player == null) player = FindAnyObjectByType<WrathPlayer>();
            if (atmosphere == null) atmosphere = FindAnyObjectByType<AbyssAtmosphere>();
            if (atmosphere == null) atmosphere = gameObject.AddComponent<AbyssAtmosphere>();

            abyssAudio = AbyssAudio.Create(transform);
            world = new GameObject("[AbyssWorld]").AddComponent<ManifoldProceduralWorld>();
            boss = new GameObject("[SeraphColossus]").AddComponent<ColossusBossController>();
            climb = gameObject.AddComponent<ColossusClimb>();
            warp = gameObject.AddComponent<MotionWarp>();
            vault = gameObject.AddComponent<ParkourVault>();
            hold = gameObject.AddComponent<HoldToSurvive>();
            kill = gameObject.AddComponent<AbyssKillZone>();
            qte = gameObject.AddComponent<SwordImpaleQTE>();

            var whud = WrathHUD.Create();
            whud.SetWeaponPanelVisible(false);   // só a Espada do Éden: sem munição nem troca
            whud.SetPlayerPanelVisible(false);   // sem barra de vida: só a queda mata
            whud.SetStaminaPipsVisible(false);   // sem dash: Shift é agarrar / deslizar
            whud.SetCrosshairVisible(true);
            menu = WrathMenu.Create(this);
            music = MusicPlayer.Create();
            music.victoryTrack = "";   // o fim é o buraco negro (silêncio), não a faixa de vitória
        }

        void OnEnable()
        {
            GameEvents.PlayerDied += OnPlayerDied;
        }

        void OnDisable()
        {
            GameEvents.PlayerDied -= OnPlayerDied;
            Unsubscribe();
            AudioListener.pause = false;
            SetCursorLocked(false);
        }

        IEnumerator Start()
        {
            GameSettings.Apply(true);
            SetCursorLocked(true);
            ApplyInkGrade();
            arrivedFromAct3 = LevelHandoff.TakeStashedPlayer(out _, out _);

            world.Build(tuning);
            climb.Init(tuning);
            vault.Init(tuning, climb, warp);
            hold.Init(tuning, world, climb);
            qte.Init(tuning, climb, warp);
            kill.Init(tuning, world, climb, warp, hold, qte, boss);
            boss.Init(tuning, world, climb, hold, qte, kill, vault);
            hud = Act4HUD.Create(climb, hold, boss, qte, kill);
            hud.FadeTo(1f, 0.01f, White);
            Subscribe();

            var save = SaveSystem.Active;
            bool fromCheckpoint = debugStart != DebugStart.None || PendingCheckpoint >= 0;
            if (!fromCheckpoint && !arrivedFromAct3) save.runs++;
            save.lastPlayed = SaveSystem.Now();
            if (string.IsNullOrEmpty(save.created)) save.created = save.lastPlayed;
            SaveSystem.SaveActive();

            yield return null;   // PlayerWeapons.Start já criou o arsenal
            ConfigurePlayer();

            switch (debugStart)
            {
                case DebugStart.None:
                    if (PendingCheckpoint >= 0) yield return CheckpointStart(PendingCheckpoint);
                    else if (skipIntro) yield return CheckpointStart(0);
                    else yield return IntroFall();
                    break;
                case DebugStart.Impale:
                    yield return ImpaleStart();
                    break;
                case DebugStart.Ending:
                    yield return DebugEnding();
                    break;
                default:
                    yield return CheckpointStart((int)debugStart - (int)DebugStart.C0_Start);
                    break;
            }
        }

        /// <summary>Só a Espada do Éden (pilotada pelo QTE), sem dash (Shift = agarrar/deslizar), sem parry, sem vida.</summary>
        void ConfigurePlayer()
        {
            player.Motor.dashEnabled = false;
            if (player.Parry != null) player.Parry.enabled = false;
            if (player.Health != null) player.Health.GodMode = true;
            var w = player.Weapons;
            if (w != null)
            {
                if (!w.IsArmed) w.Arm();
                if (w.Sword != null)
                {
                    int i = w.Weapons.IndexOf(w.Sword);
                    if (i >= 0 && w.CurrentIndex != i) w.Equip(i, true);
                }
                w.switchingLocked = true;
            }
            if (player.Camera != null && player.Camera.Cam != null) player.Camera.Cam.farClipPlane = 2400f;
        }

        /// <summary>
        /// Tinta e papel: tira toda a cor da imagem (saturação −100) e sobe o contraste no Volume global (cópia do perfil
        /// em Play Mode). Sem Volume na cena, cria um só com isso.
        /// </summary>
        void ApplyInkGrade()
        {
            Volume vol = null;
            foreach (var v in FindObjectsByType<Volume>())
                if (v.isGlobal && !Wrath.UI.MenuGrade.IsMenuVolume(v)) { vol = v; break; }
            if (vol == null)
            {
                vol = new GameObject("[InkGrade]").AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 10f;
                vol.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            }
            var prof = vol.profile;
            if (prof == null) return;
            if (!prof.TryGet(out ColorAdjustments color)) color = prof.Add<ColorAdjustments>(false);
            color.active = true;
            color.saturation.Override(-100f);
            color.contrast.Override(22f);
            if (prof.TryGet(out Vignette vignette))
            {
                vignette.color.Override(Color.black);
                vignette.intensity.Override(Mathf.Max(0.28f, vignette.intensity.value));
            }
        }

        void Subscribe()
        {
            boss.Awakened += OnAwakened;
            boss.OfferStarted += OnOfferStarted;
            boss.Inverted += OnArmInverted;
            boss.RaiseStarted += OnRaiseStarted;
            boss.ShookOff += OnShookOff;
            boss.ImpaleStarted += OnImpaleStarted;
            boss.Died += OnBossDied;
            hold.Inverted += OnCorridorInverted;
            hold.Survived += OnCorridorSurvived;
            climb.Gripped += OnGripped;
            kill.CheckpointReached += OnCheckpointReached;
            kill.Respawned += OnRespawned;
        }

        void Unsubscribe()
        {
            if (boss != null)
            {
                boss.Awakened -= OnAwakened;
                boss.OfferStarted -= OnOfferStarted;
                boss.Inverted -= OnArmInverted;
                boss.RaiseStarted -= OnRaiseStarted;
                boss.ShookOff -= OnShookOff;
                boss.ImpaleStarted -= OnImpaleStarted;
                boss.Died -= OnBossDied;
            }
            if (hold != null)
            {
                hold.Inverted -= OnCorridorInverted;
                hold.Survived -= OnCorridorSurvived;
            }
            if (climb != null) climb.Gripped -= OnGripped;
            if (kill != null)
            {
                kill.CheckpointReached -= OnCheckpointReached;
                kill.Respawned -= OnRespawned;
            }
        }

        // =====================================================================
        // Entrada e começos
        // =====================================================================

        IEnumerator IntroFall()
        {
            var motor = player.Motor;
            float defaultMaxFall = motor.maxFallSpeed;
            world.CheckpointPose(0, out Vector3 feet, out Quaternion facing);
            motor.Teleport(feet + Vector3.up * tuning.introFallHeight, Quaternion.Euler(0f, facing.eulerAngles.y, 0f));
            player.Camera.SetLook(facing.eulerAngles.y, 82f);
            motor.InputLocked = true;
            motor.GravityScale = 0.42f;
            motor.maxFallSpeed = 26f;
            abyssAudio.WindLevel = 1f;
            abyssAudio.WindPitch = 1.25f;
            abyssAudio.DroneLevel = 0.7f;
            hud.ShowGameplay = false;
            yield return null;
            hud.FadeTo(0f, arrivedFromAct3 ? 1.2f : 2f);
            running = true;

            float top = player.transform.position.y, t = 0f;
            while (!motor.IsGrounded && t < 12f)
            {
                t += Time.deltaTime;
                float k = Mathf.InverseLerp(top, feet.y, player.transform.position.y);
                // olha a espiral e o Colosso adormecido lá embaixo, levanta o olhar perto da laje
                player.Camera.SetLook(player.Camera.Yaw, Mathf.Lerp(82f, 8f, k * k * k));
                abyssAudio.WindLevel = Mathf.Lerp(1f, 0.4f, k);
                abyssAudio.WindPitch = Mathf.Lerp(1.25f, 1f, k);
                yield return null;
            }
            if (!motor.IsGrounded)
            {
                // não pousou (nunca deveria): põe na laje
                motor.Teleport(feet + Vector3.up * 0.05f, Quaternion.Euler(0f, facing.eulerAngles.y, 0f));
            }

            motor.GravityScale = 1f;
            motor.maxFallSpeed = defaultMaxFall;
            motor.InputLocked = false;
            player.Camera.Kick(8f);
            player.Camera.Dip(5f);
            player.Camera.AddTrauma(0.45f);
            AbyssAudio.Play2D(AbyssSfx.Impact, 0.9f, 0.85f);
            AbyssKit.InkBurst(player.transform.position + Vector3.up * 0.1f, Vector3.up, 40, 2f, 7f, 1f, 0.1f, 0.3f, 0.8f);
            abyssAudio.WindLevel = 0.25f;
            abyssAudio.WindPitch = 1f;
            abyssAudio.DroneLevel = 0.45f;
            hud.ShowGameplay = true;
            kill.SetCheckpoint(0);
            kill.Armed = true;
            PendingCheckpoint = 0;
            if (!arrivedFromAct3) GameEvents.RaiseBigMessage("ACT IV", "UP IS DOWN");

            yield return new WaitForSeconds(tuning.awakenDelay);
            boss.Awaken();
            hud.Hint("RUN  ·  [SPACE|A]  JUMP THE GAPS  ·  [SHIFT|RB]  SLIDE", 5f);
        }

        /// <summary>Recomeço num checkpoint: 0..4 nas lajes (o corredor já sobrevivido a partir do 3), 5 no braço erguido.</summary>
        IEnumerator CheckpointStart(int index)
        {
            index = Mathf.Clamp(index, 0, AbyssKillZone.ArmCheckpoint);
            if (index >= 3) hold.MarkCompleted();
            kill.SetCheckpoint(index);
            if (index >= AbyssKillZone.ArmCheckpoint)
            {
                boss.StartRaised();
                Physics.SyncTransforms();
                if (!boss.TryRespawnOnArm()) index = 4;
            }
            if (index < AbyssKillZone.ArmCheckpoint)
            {
                world.CheckpointPose(index, out Vector3 feet, out Quaternion facing);
                player.Motor.Teleport(feet + Vector3.up * 0.05f, Quaternion.Euler(0f, facing.eulerAngles.y, 0f));
                player.Camera.SetLook(facing.eulerAngles.y, 4f);
                if (index == 4) boss.StartOffering(true);
                else boss.StartHunting();
            }
            else LookAt(boss.Body.Forehead.position);
            PendingCheckpoint = index;
            abyssAudio.DroneLevel = 0.8f;
            music.Play(index >= 4 ? "music_wrath" : "music_epic");
            yield return null;
            kill.Armed = true;
            hud.FadeTo(0f, 0.8f);
            running = true;
            ShowColossusBar();
            GameEvents.RaiseBigMessage("ACT IV", index >= 5 ? "FACE TO FACE" : index == 4 ? "THE HAND" : "CHECKPOINT " + index);
            if (index == 4) OnOfferStarted();
        }

        IEnumerator ImpaleStart()
        {
            kill.SetCheckpoint(AbyssKillZone.ArmCheckpoint);
            hold.MarkCompleted();
            boss.StartRaised();
            Physics.SyncTransforms();
            boss.TryRespawnOnArm();
            yield return null;
            qte.BeginAtForehead(boss.Body);
            LookAt(boss.Body.Forehead.position);
            music.Play("music_wrath");
            kill.Armed = true;
            hud.FadeTo(0f, 0.5f);
            running = true;
        }

        IEnumerator DebugEnding()
        {
            world.CheckpointPose(4, out Vector3 feet, out Quaternion facing);
            player.Motor.Teleport(feet + Vector3.up * 0.05f, Quaternion.Euler(0f, facing.eulerAngles.y, 0f));
            boss.StartHunting();
            LookAt(boss.EyePosition);
            yield return null;
            hud.FadeTo(0f, 0.5f);
            running = true;
            yield return new WaitForSeconds(1.5f);
            OnBossDied();
        }

        void LookAt(Vector3 target)
        {
            Vector3 d = target - player.EyePosition;
            if (d.sqrMagnitude < 0.01f) return;
            d.Normalize();
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
            player.Camera.SetLook(yaw, Mathf.Clamp(pitch, -70f, 70f));
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (!ended && WrathInput.PausePressed)
            {
                if (!IsPaused) SetPaused(true);
                else if (!menu.Back()) SetPaused(false);
            }
            if (WrathInput.RestartPressed)
            {
                if (IsPaused && !menu.InSubScreen) Restart();
                else if (running && !IsPaused && !ended && kill.Armed) kill.RespawnNow();   // R no jogo: volta ao checkpoint
            }

            if (running && !IsPaused && !ended) sessionPlayTime += Time.unscaledDeltaTime;

            if (!IsPaused && !ended && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null
                && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            if (!running || player == null || ended) return;
            UpdateHints();
        }

        void UpdateHints()
        {
            // primeira vez com pelo ao alcance (o muro de pelo depois do corredor)
            if (!hintFur && climb.GrabAvailable && !climb.IsGripping)
            {
                hintFur = true;
                hud.Hint("BLACK FUR  ·  HOLD  [SHIFT|RB]  TO GRAB IT", 4f);
            }
        }

        // =====================================================================
        // Eventos
        // =====================================================================

        float colossusLife = 1f;

        /// <summary>
        /// Barra de chefe do Colosso (a mesma barra dos chefes na HUD). Ele não tem vida: a barra esvazia a cada etapa vencida
        /// (corredor, mão, braço, rosto) e zera enquanto a espada é cravada. Some nos fades e nas cenas.
        /// </summary>
        void ShowColossusBar()
        {
            colossusLife = 1f;
            WrathHUD.Instance?.ShowBossBar("THE COLOSSAL SERAPH", ColossusLife,
                () => ended || boss == null || boss.Current == ColossusBossController.State.Dying,
                () => boss != null && boss.ArmRaised,
                () => hud == null || !hud.ShowGameplay || hud.FadeAlpha > 0.5f);
        }

        float ColossusLife()
        {
            if (boss == null) return 0f;
            float v = 1f;
            if (hold != null && hold.Completed) v = 0.78f;
            if (boss.Current >= ColossusBossController.State.Offering) v = Mathf.Min(v, 0.7f);
            if (boss.OnArm) v = Mathf.Min(v, 0.7f - 0.28f * boss.ArmProgress);
            if (boss.ArmRaised) v = Mathf.Min(v, 0.42f);
            if (qte != null && qte.Committed) v = Mathf.Min(v, 0.42f * (1f - qte.Mash01));
            colossusLife = Mathf.Min(colossusLife, v);
            return colossusLife;
        }

        void OnAwakened()
        {
            ShowColossusBar();
            GameEvents.RaiseBigMessage("THE COLOSSAL SERAPH", "IT WAKES");
            VoiceLines.Say("angel_look_at_me", speaker: AngelName);
            music.Play("music_epic");
            abyssAudio.DroneLevel = 0.9f;
        }

        void OnCheckpointReached(int index)
        {
            PendingCheckpoint = Mathf.Max(PendingCheckpoint, index);
            hud.Pop(index >= AbyssKillZone.ArmCheckpoint ? "CHECKPOINT  ·  THE ARM" : "CHECKPOINT", 1.1f);
            if (index == 1) VoiceLines.Say("angel_sky_now", false, 600f, AngelName);   // uma vez, no começo da espiral
        }

        void OnRespawned(int index)
        {
            if (index == 2 && !hold.Completed) hud.Hint("IN THE CORRIDOR, WHEN IT GRABS YOU  ·  HOLD  [SHIFT|RB]  UNTIL IT LETS GO", 4f);
            else if (index == 4 && !boss.ArmRaised) hud.Hint("UP ITS HAND  ·  HOLD  [SHIFT|RB]  ON THE FUR  ·  DON'T LET GO WHEN IT TURNS", 4.5f);
            else if (index >= AbyssKillZone.ArmCheckpoint) hud.Hint("WAIT FOR ITS GAZE  ·  [SPACE|A]  LEAP", 3.5f);
        }

        void OnCorridorInverted()
        {
            hud.Pop("UP IS DOWN", 1.4f);
            VoiceLines.Say("angel_laughing", true, 30f, AngelName);
        }

        void OnCorridorSurvived()
        {
            hud.Pop("IT LET GO", 1.1f);
            VoiceLines.Say("angel_cling", true, 30f, AngelName);
        }

        void OnGripped()
        {
            if (hintGrip) return;
            hintGrip = true;
            hud.Hint("[WASD|LS]  CLIMB  ·  [SPACE|A] + DIRECTION  LUNGE  ·  RELEASE  [SHIFT|RB]  LET GO", 5f);
        }

        void OnOfferStarted()
        {
            if (hintArm) return;
            hintArm = true;
            hud.Pop("IT OFFERS ITS HAND", 1.4f);
            hud.Hint("RUN UP ITS HAND  ·  HOLD  [SHIFT|RB]  ON THE FUR OF ITS ARM AND CLIMB", 5f);
            music.Play("music_wrath");
        }

        void OnArmInverted() => hud.Pop("UP IS DOWN", 1.2f);

        void OnRaiseStarted()
        {
            if (!boss.ArmRaised) return;
            hud.Pop("IT LIFTS YOU TO ITS FACE", 1.6f);
            VoiceLines.Say("angel_off_me", true, 20f, AngelName);
        }

        void OnShookOff() => hud.Pop("SHAKEN OFF", 0.9f);

        void OnImpaleStarted()
        {
            VoiceLines.Say("angel_blind", true, 20f, AngelName);   // a luz da espada na testa
            if (hintMash) return;
            hintMash = true;
            hud.Hint("MASH  [M2|LT]  ·  DRIVE THE SWORD IN", 4f);
        }

        void OnBossDied()
        {
            if (ended) return;
            ended = true;
            PendingCheckpoint = -1;
            kill.Armed = false;
            hud.ShowGameplay = false;
            hud.ClearHint();
            boss.Freeze();
            VoiceLines.Say("angel_nine", speaker: AngelName);   // as últimas palavras, antes do buraco negro
            music.FadeOut();
            FlushPlayTime();
            var seq = gameObject.AddComponent<BlackHoleEndingSequence>();
            seq.Begin(this);
        }

        void OnPlayerDied()
        {
            // a vida está em GodMode: só por segurança (algum dano que escape) volta ao checkpoint
            if (ended) return;
            if (player.Health != null) player.Health.Revive();
            kill.RespawnNow();
        }

        // =====================================================================
        // IGameFlow
        // =====================================================================

        public void SetPaused(bool paused)
        {
            if (ended) return;
            IsPaused = paused;
            TimeController.Paused = paused;
            WrathInput.GameplayEnabled = !paused;
            if (!paused) resumedAt = Time.unscaledTime;
            AudioListener.pause = paused;
            if (music != null) music.SetPaused(paused);
            menu.ShowPause(paused);
            SetCursorLocked(!paused);
            if (paused) FlushPlayTime();
            else GameSettings.Save();
        }

        /// <summary>Recarrega a cena no último checkpoint (o mundo é o mesmo: mesma seed).</summary>
        public void Restart()
        {
            if (kill != null && PendingCheckpoint >= 0) PendingCheckpoint = Mathf.Max(PendingCheckpoint, kill.Checkpoint);
            LoadScene(SceneManager.GetActiveScene().path, SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToMenu()
        {
            PendingCheckpoint = -1;
            GameDirector.SkipTitleOnce = false;
            if (SceneManager.sceneCountInBuildSettings > 0 && SceneManager.GetActiveScene().buildIndex != 0) { LoadScene(null, 0); return; }
            LoadScene(menuScenePath, SceneUtility.GetBuildIndexByScenePath(menuScenePath));
        }

        public void Quit()
        {
            FlushPlayTime();
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void LoadScene(string path, int buildIndex)
        {
            FlushPlayTime();
            TimeController.Paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            WrathInput.GameplayEnabled = true;
            if (buildIndex >= 0)
            {
                SceneManager.LoadScene(buildIndex);
                return;
            }
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(path))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void FlushPlayTime()
        {
            if (sessionPlayTime <= 0f) return;
            var save = SaveSystem.Active;
            save.playTime += sessionPlayTime;
            sessionPlayTime = 0f;
            SaveSystem.SaveActive();
        }

        void OnApplicationQuit() => FlushPlayTime();

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
