using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.Shared;
using Wrath.UI;

namespace Wrath.Act4
{
    /// <summary>
    /// Fluxo do Ato 4 "Up is Down" (referências 1-2: arquitetura branca de contorno escuro, céu pastel, espirais de
    /// blocos vermelho-escuro e azul-petróleo):
    ///  queda pelo céu claro enquanto a praça se monta embaixo → pouso → o abismo constrói pontes para onde se olha →
    ///  o Anjo aparece e absorve centenas de blocos: vira o Serafim Colosso Escalável (~50 m) e voa em volta →
    ///  luz da espada refletida nos olhos o provoca → ele mergulha e apoia a asa numa ilha (rampa) → escalar, achar os
    ///  Sigilos com a bússola de luz e cravar a espada (3 Sigilos; checkpoint em cada um) → buraco negro → epílogo.
    /// Implementa IGameFlow (pausa, Configurações, recomeçar do último Sigilo, voltar ao título).
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class Act4Director : MonoBehaviour, IGameFlow
    {
        public WrathPlayer player;
        public AbyssAtmosphere atmosphere;
        public Act4Tuning tuning = new Act4Tuning();
        [Tooltip("Cena do título (o lobby dos Atos 1-2), usada só se a build não tiver cenas.")]
        public string menuScenePath = "Assets/Level1_2_Core/Scenes/Level1_2.unity";
        [Tooltip("Começa já em pé na praça, com o Colosso formado (testes).")]
        public bool skipIntro;
        [Tooltip("Começa neste Sigilo, com o Colosso voando (testes: 0, 1 ou 2). -1 = normal.")]
        public int debugStartSigil = -1;
        [Tooltip("Pula direto para o fim (buraco negro + epílogo) para testar a sequência.")]
        public bool debugEnding;
        [SerializeField, HideInInspector] int tuningVersion;

        /// <summary>Sigilo onde recomeçar (-1 = do começo). Sobrevive ao recarregar a cena.</summary>
        public static int PendingCheckpoint = -1;

        public const string ScenePath = "Assets/_Wrath/Scenes/WRATH_Act4_UpIsDown.unity";
        public const string EpilogueScene = "WRATH_Epilogue_Valley";
        public const string EpilogueScenePath = "Assets/_Wrath/Scenes/WRATH_Epilogue_Valley.unity";
        public const string AngelName = "THE FIRST FALLEN";

        /// <summary>Onde o Anjo aparece e vira o Colosso (o núcleo do peito), de frente para a praça.</summary>
        public static readonly Vector3 FormationCore = new Vector3(0f, 34f, 64f);
        public static readonly Color White = new Color(0.98f, 0.96f, 0.92f);

        public bool IsPaused { get; private set; }
        public WrathPlayer Player => player;
        public ManifoldProceduralWorld World => world;
        public ColossusBossController Boss => boss;
        public ColossusClimbAndStamina Climb => climb;
        public SotCSwordController Sword => sword;
        public AbyssAudio Audio => abyssAudio;
        public Act4HUD Hud => hud;
        public AbyssAtmosphere Atmosphere => atmosphere;
        public MusicPlayer Music => music;

        ManifoldProceduralWorld world;
        ColossusBossController boss;
        ColossusClimbAndStamina climb;
        SotCSwordController sword;
        AbyssAudio abyssAudio;
        Act4HUD hud;
        WrathMenu menu;
        MusicPlayer music;
        bool running, dead, ended, arrivedFromAct3;
        bool hintRamp, hintClimb, hintAboard, hintStab, hintShake, hintCatch, hintBridge, hintRaise, hintReturn;
        float aboardTime, sessionPlayTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => PendingCheckpoint = -1;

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
            if (player == null) player = FindAnyObjectByType<WrathPlayer>();
            if (atmosphere == null) atmosphere = FindAnyObjectByType<AbyssAtmosphere>();
            if (atmosphere == null) atmosphere = gameObject.AddComponent<AbyssAtmosphere>();

            abyssAudio = AbyssAudio.Create(transform);
            world = new GameObject("[AbyssWorld]").AddComponent<ManifoldProceduralWorld>();
            boss = new GameObject("[SeraphColossus]").AddComponent<ColossusBossController>();
            climb = gameObject.AddComponent<ColossusClimbAndStamina>();
            sword = gameObject.AddComponent<SotCSwordController>();

            var whud = WrathHUD.Create();
            whud.SetWeaponPanelVisible(false);   // só a Espada do Éden: sem munição nem troca
            whud.SetCrosshairVisible(true);      // a mira é a da bússola de luz e da estocada
            whud.SetStaminaPipsVisible(false);   // sem dash: o anel de escalada substitui os traços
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
            int requested = debugStartSigil >= 0 ? debugStartSigil : PendingCheckpoint;
            bool fromCheckpoint = requested >= 0;

            // vida com que se atravessou a porta do templo (no mínimo meia vida: o Ato 4 começa num despertar)
            arrivedFromAct3 = LevelHandoff.TakeStashedPlayer(out float hp, out float hard);
            if (arrivedFromAct3 && player.Health != null)
                player.Health.SetHealth(Mathf.Max(hp, player.Health.maxHealth * 0.5f), Mathf.Min(hard, player.Health.maxHealth * 0.25f));

            world.Init(tuning);
            climb.Init(tuning);
            // o corpo é montado já no ponto da transformação (invisível e sem colisores até lá)
            Vector3 toPlaza = -FormationCore;
            toPlaza.y = 0f;
            var formRot = Quaternion.LookRotation(toPlaza.normalized, Vector3.up);
            boss.transform.SetPositionAndRotation(FormationCore - formRot * new Vector3(0f, 17.8f, 0.6f), formRot);
            boss.Init(tuning, world, climb, Vector3.zero);
            sword.Init(tuning, boss, climb);
            hud = Act4HUD.Create(climb, sword, boss);
            hud.FadeTo(1f, 0.01f, White);
            Subscribe();

            var save = SaveSystem.Active;
            if (!fromCheckpoint && !arrivedFromAct3) save.runs++;
            save.lastPlayed = SaveSystem.Now();
            if (string.IsNullOrEmpty(save.created)) save.created = save.lastPlayed;
            SaveSystem.SaveActive();

            yield return null;   // PlayerWeapons.Start já criou o arsenal
            ConfigurePlayer();

            if (debugEnding) yield return DebugEnding();
            else if (fromCheckpoint || skipIntro) yield return CheckpointStart(Mathf.Clamp(fromCheckpoint ? requested : 0, 0, 2));
            else yield return IntroFall();
        }

        /// <summary>Só a Espada do Éden, sem dash (Shift = agarrar) e sem parry (RB = agarrar no controle).</summary>
        void ConfigurePlayer()
        {
            player.Motor.dashEnabled = false;
            if (player.Parry != null) player.Parry.enabled = false;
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

        void Subscribe()
        {
            boss.TransformationFinished += OnTransformationFinished;
            boss.Provoked += OnProvoked;
            boss.PlantedRamp += OnPlantedRamp;
            boss.SigilBroken += OnSigilBroken;
            boss.AllSigilsBroken += OnAllSigilsBroken;
            boss.ShakeStarted += OnShakeStarted;
            climb.Gripped += OnGripped;
            climb.StaminaEmpty += OnStaminaEmpty;
            climb.Flung += OnFlung;
            climb.Returned += OnReturned;
            sword.StabHit += OnStabHit;
            world.BridgeBuilt += OnBridgeBuilt;
            world.CatchSpawned += OnCatchSpawned;
        }

        void Unsubscribe()
        {
            if (boss != null)
            {
                boss.TransformationFinished -= OnTransformationFinished;
                boss.Provoked -= OnProvoked;
                boss.PlantedRamp -= OnPlantedRamp;
                boss.SigilBroken -= OnSigilBroken;
                boss.AllSigilsBroken -= OnAllSigilsBroken;
                boss.ShakeStarted -= OnShakeStarted;
            }
            if (climb != null)
            {
                climb.Gripped -= OnGripped;
                climb.StaminaEmpty -= OnStaminaEmpty;
                climb.Flung -= OnFlung;
                climb.Returned -= OnReturned;
            }
            if (sword != null) sword.StabHit -= OnStabHit;
            if (world != null)
            {
                world.BridgeBuilt -= OnBridgeBuilt;
                world.CatchSpawned -= OnCatchSpawned;
            }
        }

        // =====================================================================
        // Entrada: queda pelo céu claro, a praça se monta embaixo
        // =====================================================================

        IEnumerator IntroFall()
        {
            var motor = player.Motor;
            float defaultMaxFall = motor.maxFallSpeed;
            world.Frozen = true;   // sem rede de segurança nem ponte do olhar durante a queda
            motor.Teleport(new Vector3(0f, 64f, -2f), Quaternion.identity);
            player.Camera.SetLook(0f, 82f);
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
            while (!motor.IsGrounded && t < 12f && !dead)
            {
                t += Time.deltaTime;
                float k = Mathf.InverseLerp(top, 0f, player.transform.position.y);
                // olha a praça nascendo lá embaixo e vai levantando o olhar perto do chão
                player.Camera.SetLook(0f, Mathf.Lerp(82f, 20f, k * k * k));
                abyssAudio.WindLevel = Mathf.Lerp(1f, 0.4f, k);
                abyssAudio.WindPitch = Mathf.Lerp(1.25f, 1f, k);
                yield return null;
            }

            motor.GravityScale = 1f;
            motor.maxFallSpeed = defaultMaxFall;
            motor.InputLocked = false;
            world.Frozen = false;
            player.Camera.Kick(8f);
            player.Camera.Dip(5f);
            player.Camera.AddTrauma(0.45f);
            AbyssAudio.Play2D(AbyssSfx.Impact, 0.9f, 0.85f);
            AngelFX.RingBurst(player.transform.position + Vector3.up * 0.1f, 1.2f, 40, AbyssKit.MoteColor, 1.5f, 7f, 0.25f, 0.8f);
            abyssAudio.WindLevel = 0.25f;
            abyssAudio.WindPitch = 1f;
            abyssAudio.DroneLevel = 0.45f;
            hud.ShowGameplay = true;
            StartCoroutine(EaseLook(4f, 0.7f));
            if (!arrivedFromAct3) GameEvents.RaiseBigMessage("ACT IV", "UP IS DOWN");

            yield return new WaitForSeconds(tuning.bridgeHintDelay);
            if (!dead && !hintBridge) hud.Hint("WALK TO AN EDGE AND LOOK OUT  —  THE ABYSS BUILDS YOU A PATH", 5f);
            yield return new WaitForSeconds(tuning.angelDelay);
            if (!dead) yield return AngelArrives();
        }

        /// <summary>O Anjo surge no céu e puxa os blocos das espirais e das ilhas distantes até virar o Colosso.</summary>
        IEnumerator AngelArrives()
        {
            boss.BeginTransformation(FormationCore, player.transform.position, tuning.transformTime);
            VoiceLines.Say("angel_look_at_me", speaker: AngelName);
            hud.Hint("IT IS GATHERING THE ABYSS  —  LOOK UP", 4f);
            abyssAudio.DroneLevel = 1f;
            music.Play("music_epic");
            while (boss.Current == ColossusBossController.State.Transforming) yield return null;
        }

        /// <summary>Recomeço: em pé na praça já montada, o Colosso voando em volta, Sigilos anteriores quebrados.</summary>
        IEnumerator CheckpointStart(int index)
        {
            world.Frozen = false;
            player.Motor.Teleport(new Vector3(0f, 0.05f, -4f), Quaternion.identity);
            world.AssembleAllInstant(player.transform.position);
            float a = 90f * Mathf.Deg2Rad;   // na frente do jogador (+Z)
            Vector3 core = new Vector3(Mathf.Cos(a) * tuning.circleRadius, tuning.circleHeight + 17.8f, Mathf.Sin(a) * tuning.circleRadius);
            boss.RestoreAtSigil(index, core);
            LookAt(boss.EyePosition);
            abyssAudio.DroneLevel = 1f;
            music.Play(index >= 2 ? "music_wrath" : "music_epic");
            yield return null;
            hud.FadeTo(0f, 0.8f);
            running = true;
            GameEvents.RaiseBigMessage("SIGIL " + Roman(index), index == 0 ? "REFLECT THE LIGHT INTO ITS EYES" : "CLIMB AGAIN");
            if (index == 0) StartCoroutine(TeachGlare(2.5f));
        }

        IEnumerator DebugEnding()
        {
            player.Motor.Teleport(new Vector3(0f, 0.05f, -4f), Quaternion.identity);
            world.AssembleAllInstant(player.transform.position);
            boss.RestoreAtSigil(2, new Vector3(0f, tuning.circleHeight + 17.8f, 45f));
            LookAt(boss.EyePosition);
            yield return null;
            hud.FadeTo(0f, 0.5f);
            running = true;
            yield return new WaitForSeconds(1.5f);
            OnAllSigilsBroken();
        }

        void LookAt(Vector3 target)
        {
            Vector3 d = target - player.EyePosition;
            if (d.sqrMagnitude < 0.01f) return;
            d.Normalize();
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
            player.Camera.SetLook(yaw, Mathf.Clamp(pitch, -60f, 60f));
        }

        IEnumerator EaseLook(float target, float seconds)
        {
            float p0 = player.Camera.Pitch, t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                player.Camera.SetLook(player.Camera.Yaw, Mathf.Lerp(p0, target, k));
                yield return null;
            }
        }

        static string Roman(int index) => index <= 0 ? "I" : index == 1 ? "II" : "III";

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (!ended && WrathInput.PausePressed)
            {
                if (dead) { ReturnToMenu(); return; }
                if (!IsPaused) SetPaused(true);
                else if (!menu.Back()) SetPaused(false);
            }
            if (WrathInput.RestartPressed && (dead || (IsPaused && !menu.InSubScreen))) Restart();

            if (running && !IsPaused && !dead && !ended) sessionPlayTime += Time.unscaledDeltaTime;

            if (!IsPaused && !dead && !ended && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null
                && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            if (!running || player == null || dead || ended) return;
            UpdateHints();

            // último recurso: caiu fundo demais sem a rede pegar (rede desligada, ilha de resgate longe)
            if (player.transform.position.y < -320f && !climb.InFrame)
            {
                player.Motor.Teleport(new Vector3(0f, 0.1f, 0f), player.transform.rotation);
                player.Health.TakeDirectDamage(10f);
                hud.FadeTo(1f, 0.01f, White);
                hud.FadeTo(0f, 0.8f);
            }
        }

        void UpdateHints()
        {
            bool aboard = climb.OnColossus;
            aboardTime = aboard ? aboardTime + Time.deltaTime : 0f;
            if (!hintAboard && aboardTime > 1.5f)
            {
                hintAboard = true;
                hud.Hint("RAISE THE SWORD  —  THE LIGHT POINTS TO THE SIGIL", 5f);
            }
            var s = boss.CurrentSigil;
            if (!hintStab && aboard && s != null && s.Active && Vector3.Distance(player.EyePosition, s.Center) < 5f)
            {
                hintStab = true;
                hud.Hint("HOLD  LMB  —  CHARGE   ·   RELEASE  —  STAB THE SIGIL", 5f);
            }
            if (!hintRaise && sword.Raising) hintRaise = true;
        }

        /// <summary>Depois da transformação: ensina a erguer a espada e a mirar nos olhos.</summary>
        IEnumerator TeachGlare(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (dead || ended) yield break;
            hud.Hint("HOLD  RMB  —  RAISE THE SWORD TO THE LIGHT", 5f);
            float t = 0f;
            while (t < 12f && !hintRaise && !dead) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(1f);
            if (dead || ended || boss.Current != ColossusBossController.State.Circling) yield break;
            hud.Hint("REFLECT THE LIGHT INTO ITS EYES", 5f);
        }

        // =====================================================================
        // Eventos
        // =====================================================================

        void OnTransformationFinished()
        {
            GameEvents.RaiseBigMessage("THE COLOSSAL SERAPH", "IT BECAME THE SKY");
            VoiceLines.Say("angel_sky_now", speaker: AngelName);
            PendingCheckpoint = 0;
            StartCoroutine(TeachGlare(tuning.glareHintDelay));
        }

        void OnProvoked()
        {
            hud.Pop("IT SEES YOU", UIKit.Crimson, 1.2f);
            VoiceLines.Say("angel_blind", true, 20f, AngelName);   // a luz da espada nos olhos: ele mergulha
        }

        void OnPlantedRamp()
        {
            hud.Pop("IT CAME DOWN", Act4HUD.Gold, 1.1f);
            if (hintRamp) return;
            hintRamp = true;
            hud.Hint(tuning.holdToGrip ? "RUN UP THE WING   ·   HOLD  SHIFT  —  GRAB THE GOLDEN RUNES"
                                       : "RUN UP THE WING   ·   WALK INTO THE GOLDEN RUNES TO CLIMB", 5.5f);
        }

        void OnGripped()
        {
            if (hintClimb) return;
            hintClimb = true;
            hud.Hint(tuning.holdToGrip ? "W A S D  —  CLIMB   ·   SPACE  —  LEAP   ·   WATCH THE RING"
                                       : "W A S D  —  CLIMB   ·   SPACE  —  LEAP   ·   SHIFT  —  LET GO", 5f);
        }

        void OnShakeStarted()
        {
            if (!climb.OnColossus) return;
            hud.Pop("HOLD ON", Act4HUD.Gold, 1.2f);
            VoiceLines.SayOneOf(AngelName, false, 18f, "angel_off_me", "angel_cling");
            if (hintShake) return;
            hintShake = true;
            hud.Hint(tuning.holdToGrip ? "HOLD  SHIFT  —  DON'T LET GO   ·   STANDING, IT THROWS YOU OFF"
                   : tuning.restIsSafe ? "STAY ON THE RUNES OR A CREAM PLATE  —  ANYWHERE ELSE IT THROWS YOU OFF"
                   : "STAY ON THE RUNES  —  STANDING, IT THROWS YOU OFF", 4.5f);
        }

        void OnStaminaEmpty() => hud.Pop("YOUR GRIP FAILS", UIKit.Crimson, 1.1f);

        void OnFlung() => hud.Pop("THROWN OFF", UIKit.Crimson, 1f);

        /// <summary>O resgate da escalada devolveu o jogador à última placa de descanso: flash branco curto.</summary>
        void OnReturned()
        {
            hud.FadeTo(0.85f, 0.05f, White);
            StartCoroutine(FadeOutLater(0.1f, 0.45f));
            hud.Pop("CAUGHT", Act4HUD.Cyan, 0.9f);
            if (hintReturn) return;
            hintReturn = true;
            hud.Hint("FALLING OFF BRINGS YOU BACK TO THE LAST CREAM PLATE", 4f);
        }

        IEnumerator FadeOutLater(float delay, float seconds)
        {
            yield return new WaitForSeconds(delay);
            if (!ended) hud.FadeTo(0f, seconds);
        }

        void OnStabHit(Sigil s, bool broke)
        {
            if (broke) return;
            int left = Mathf.CeilToInt(s.Health / Mathf.Max(1f, tuning.stabDamage));
            hud.Pop(left <= 1 ? "ONE MORE" : "DEEPER", Act4HUD.Gold, 0.7f);
        }

        void OnSigilBroken(int index)
        {
            PendingCheckpoint = Mathf.Min(index + 1, 2);
            player.Health.Heal(tuning.sigilHeal);
            player.Health.RestoreHardDamage(tuning.sigilHeal);
            climb.Refill();
            if (index >= 2) return;   // o último leva ao fim
            hud.Pop("SIGIL " + Roman(index) + " BROKEN", Act4HUD.Gold, 1.8f);
            VoiceLines.Say(index == 0 ? "angel_older_light" : "angel_laughing", speaker: AngelName);
            if (index == 0) StartCoroutine(HintLater("NEXT SIGIL: ITS BACK  —  CLIMB ONTO THE PLATE ABOVE, THEN DOWN THE STEPS BEHIND IT", 3f, 6f));
            else
            {
                music.Play("music_wrath");
                StartCoroutine(HintLater("THE WAY OPENED  —  CLIMB THE RUNES ON YOUR RIGHT UP TO ITS CROWN", 3f, 6f));
            }
        }

        IEnumerator HintLater(string text, float delay, float duration)
        {
            yield return new WaitForSeconds(delay);
            if (!dead && !ended) hud.Hint(text, duration);
        }

        void OnBridgeBuilt(Vector3 at)
        {
            if (hintBridge) return;
            hintBridge = true;
            hud.Pop("A PATH", Act4HUD.Cyan, 0.9f);
        }

        void OnCatchSpawned(Vector3 at)
        {
            if (hintCatch) return;
            hintCatch = true;
            hud.Hint("FALLING IS NOT THE END  —  THE ABYSS CATCHES YOU", 4f);
        }

        void OnAllSigilsBroken()
        {
            if (ended) return;
            ended = true;
            PendingCheckpoint = -1;
            hud.ShowGameplay = false;
            hud.ClearHint();
            VoiceLines.Say("angel_nine", speaker: AngelName);   // as últimas palavras, antes do buraco negro
            sword.Locked = true;
            if (boss.Proxy != null) GameEvents.RaiseBossDefeated(boss.Proxy);
            music.FadeOut();
            FlushPlayTime();
            var seq = gameObject.AddComponent<BlackHoleEndingSequence>();
            seq.Begin(this);
        }

        void OnPlayerDied()
        {
            if (dead || ended) return;
            dead = true;
            WrathInput.GameplayEnabled = false;
            var save = SaveSystem.Active;
            save.deaths++;
            FlushPlayTime();
            StartCoroutine(ShowDeathLater());
        }

        IEnumerator ShowDeathLater()
        {
            TimeController.SlowMotion(0.3f, 1f);
            yield return new WaitForSecondsRealtime(1.2f);
            WrathHUD.Instance?.ShowDeath(true);
            SetCursorLocked(false);
        }

        // =====================================================================
        // IGameFlow
        // =====================================================================

        public void SetPaused(bool paused)
        {
            if (dead || ended) return;
            IsPaused = paused;
            TimeController.Paused = paused;
            WrathInput.GameplayEnabled = !paused;
            AudioListener.pause = paused;
            if (music != null) music.SetPaused(paused);
            menu.ShowPause(paused);
            SetCursorLocked(!paused);
            if (paused) FlushPlayTime();
            else GameSettings.Save();
        }

        /// <summary>Tenta de novo a partir do último Sigilo (o mundo é o mesmo: mesma seed).</summary>
        public void Restart() => LoadScene(SceneManager.GetActiveScene().path, SceneManager.GetActiveScene().buildIndex);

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
