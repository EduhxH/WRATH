using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.Shared;
using Wrath.UI;

namespace Wrath.Act3
{
    /// <summary>
    /// Fluxo do Ato 3 "Run for Your Life":
    /// queda do céu noturno atravessando as nuvens → lá embaixo o caminho de mármore se monta a partir do ponto de pouso →
    /// aterrissa já correndo → o anjo mergulha atrás e o caminho começa a desmoronar atrás dele → 34 módulos (2 selos de
    /// checkpoint) → Up is Down nos últimos 50 m → atravessa a porta de luz do templo → tudo vira luz, giro de 180° →
    /// título do Ato 4.
    /// Implementa IGameFlow: o menu de pausa e as Configurações funcionam como na arena. R recomeça do último selo.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class Act3Director : MonoBehaviour, IGameFlow
    {
        public WrathPlayer player;
        public BossPursuitAI angel;
        public ChaseTuning tuning = new ChaseTuning();
        [Tooltip("Seed do caminho (cenário e padrões). O checkpoint recria o mesmo caminho.")]
        public int seed = 666;
        [Tooltip("Cena do título (o lobby dos Atos 1-2), usada só se a build não tiver cenas.")]
        public string menuScenePath = "Assets/Level1_2_Core/Scenes/Level1_2.unity";
        [Tooltip("Começa já correndo, sem a queda de entrada (testes).")]
        public bool skipIntro;
        [Tooltip("Começa neste módulo, já correndo (testes; 31 = Up is Down, 32 = antes do templo). -1 = normal.")]
        public int debugStartChunk = -1;
        [SerializeField, HideInInspector] int tuningVersion;

        /// <summary>Índice do selo onde recomeçar (-1 = do começo). Sobrevive ao recarregar a cena.</summary>
        public static int PendingCheckpoint = -1;

        public bool IsPaused { get; private set; }

        ChunkSpawner spawner;
        ObstacleTelegraphSystem telegraph;
        MeteorStrikeSpawner meteors;
        ChaseRunner runner;
        ChaseAtmosphere atmosphere;
        ChaseAudio chaseAudio;
        ChaseHUD hud;
        WrathMenu menu;
        Transform corridorSpace;
        GameObject clouds;
        bool running, dead, ended, exiting, templeAwake, upDownStarted, arrivedFromAct2;
        bool hintLane, hintJump, hintDash;
        readonly HashSet<HazardKind> hinted = new HashSet<HazardKind>();
        int lastSealPassed = -1;
        float sessionPlayTime;
        float defaultMaxFall = 75f;

        public const string ScenePath = "Assets/_Wrath/Scenes/WRATH_Act3_RunForYourLife.unity";
        static readonly Color NightBlack = new Color(0.01f, 0.012f, 0.02f);
        static readonly Color TempleWhite = new Color(0.97f, 0.95f, 0.9f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => PendingCheckpoint = -1;

        /// <summary>A cena do Ato 3 está na build (no editor basta o arquivo existir)?</summary>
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

        /// <summary>Menu principal → Ato 3, desde a queda de entrada.</summary>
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

        float L => tuning.chunkLength;

        /// <summary>Cenas salvas com o tuning antigo (corredor) voltam para os valores novos.</summary>
        void UpgradeTuning()
        {
            if (tuning != null && tuningVersion == ChaseTuning.Version) return;
            tuning = new ChaseTuning();
            tuningVersion = ChaseTuning.Version;
        }

        void OnValidate() => UpgradeTuning();

        void Awake()
        {
            UpgradeTuning();
            WrathInput.GameplayEnabled = true;
            if (player == null) player = FindAnyObjectByType<WrathPlayer>();
            if (angel == null) angel = FindAnyObjectByType<BossPursuitAI>();
            if (angel == null) angel = new GameObject("FallenAngel_Pursuer").AddComponent<BossPursuitAI>();

            corridorSpace = new GameObject("PathSpace").transform;
            corridorSpace.SetParent(transform, false);
            spawner = gameObject.AddComponent<ChunkSpawner>();
            telegraph = gameObject.AddComponent<ObstacleTelegraphSystem>();
            atmosphere = gameObject.AddComponent<ChaseAtmosphere>();
            runner = player.GetComponent<ChaseRunner>();
            if (runner == null) runner = player.gameObject.AddComponent<ChaseRunner>();
            var audioGo = new GameObject("[ChaseAudio]");
            audioGo.transform.SetParent(transform, false);
            chaseAudio = audioGo.AddComponent<ChaseAudio>();

            var whud = WrathHUD.Create();
            meteors = gameObject.AddComponent<MeteorStrikeSpawner>();
            whud.SetWeaponPanelVisible(true);   // armas na mão: os selos de luz quebram com um tiro no orbe
            whud.SetCrosshairVisible(true);   // selos com orbe: atirar correndo
            menu = WrathMenu.Create(this);
        }

        void OnEnable()
        {
            GameEvents.PlayerDied += OnPlayerDied;
            LevelEvents.OnLevel3Spawned += OnArrivedFromAct2;
            ChaseHazard.Woke += OnHazardWoke;
            ChaseHazard.Triggered += OnHazardTriggered;
        }

        /// <summary>LevelHandoff: o jogador caiu do chão da arena do Ato 2 (roda antes do Start).</summary>
        void OnArrivedFromAct2(Transform spawn) => arrivedFromAct2 = true;

        void OnDisable()
        {
            GameEvents.PlayerDied -= OnPlayerDied;
            LevelEvents.OnLevel3Spawned -= OnArrivedFromAct2;
            ChaseHazard.Woke -= OnHazardWoke;
            ChaseHazard.Triggered -= OnHazardTriggered;
            if (runner != null)
            {
                runner.Stumbled -= OnStumbled;
                runner.NearMissed -= OnNearMissed;
            }
            if (telegraph != null) telegraph.Telegraphed -= OnTelegraphed;
            AudioListener.pause = false;
            SetCursorLocked(false);
        }

        IEnumerator Start()
        {
            GameSettings.Apply(true);
            SetCursorLocked(true);
            int requested = debugStartChunk >= 0 ? debugStartChunk : PendingCheckpoint;
            int startIndex = Mathf.Clamp(requested, 0, ChunkPatterns.ExitIndex - 1);
            bool fromCheckpoint = requested >= 0;
            lastSealPassed = startIndex;
            defaultMaxFall = player.Motor.maxFallSpeed;

            telegraph.Init(tuning, runner, angel);
            spawner.Init(tuning, seed, startIndex, telegraph);
            meteors.Init(runner, spawner);
            runner.Configure(tuning, corridorSpace, spawner.DoorZ, spawner);
            angel.Init(tuning, runner, spawner);
            atmosphere.Init(runner, tuning);
            chaseAudio.Init(runner, angel, atmosphere);
            hud = ChaseHUD.Create(runner, angel, spawner);
            hud.FadeTo(1f, 0.01f, NightBlack);
            runner.Stumbled += OnStumbled;
            runner.NearMissed += OnNearMissed;
            telegraph.Telegraphed += OnTelegraphed;

            var save = SaveSystem.Active;
            if (!fromCheckpoint) save.runs++;
            save.lastPlayed = SaveSystem.Now();
            if (string.IsNullOrEmpty(save.created)) save.created = save.lastPlayed;
            SaveSystem.SaveActive();

            if (fromCheckpoint || skipIntro) yield return CheckpointStart(startIndex);
            else yield return IntroFall();
        }

        // =====================================================================
        // Entrada: queda do céu, o caminho se monta embaixo, aterrissagem correndo, anjo
        // =====================================================================

        IEnumerator IntroFall()
        {
            var motor = player.Motor;
            float landZ = TempleKit.LandingZ;
            // vindo da queda do Ato 2 o jogador já caiu um bom tanto: a queda aqui é mais curta e a tela já abre
            float height = arrivedFromAct2 ? TempleKit.SpawnHeight * 0.55f : TempleKit.SpawnHeight;
            motor.Teleport(new Vector3(0f, height, landZ), Quaternion.identity);
            player.Camera.SetLook(0f, 78f);
            motor.InputLocked = true;
            motor.GravityScale = 0.5f;
            motor.maxFallSpeed = 38f;
            runner.SetRunning(false);
            clouds = TempleKit.BuildIntroClouds(new Vector3(0f, 0f, landZ));
            spawner.BeginIntroAssembly(landZ);
            chaseAudio.WindLevel = 1f;
            chaseAudio.MusicLevel = 0.35f;
            chaseAudio.StartMusic();
            hud.ShowTracker = false;
            yield return null;
            hud.FadeTo(0f, arrivedFromAct2 ? 0.5f : 1.4f);
            running = true;

            float top = player.transform.position.y;
            float t = 0f;
            while (!motor.IsGrounded && t < 12f)
            {
                t += Time.deltaTime;
                float y = player.transform.position.y;
                float k = Mathf.InverseLerp(top, 0f, y);
                // olha para baixo (o caminho nascendo lá embaixo) e vai levantando o olhar perto do chão
                player.Camera.SetLook(0f, Mathf.Lerp(78f, 28f, k * k * k));
                // a montagem cresce do ponto de pouso para fora; no pouso já chegou na frente normal (assembleStart)
                float g = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.92f, k));
                spawner.SetIntroRadius(g * tuning.assembleStart);
                chaseAudio.WindLevel = Mathf.Lerp(1f, 0.6f, k);
                runner.AddTrauma(Time.deltaTime * 0.25f);
                yield return null;
            }
            spawner.SetIntroRadius(tuning.assembleStart);
            Land();
            StartCoroutine(AngelEntrance());
        }

        void Land()
        {
            var motor = player.Motor;
            motor.GravityScale = 1f;
            motor.maxFallSpeed = defaultMaxFall;
            motor.InputLocked = false;
            spawner.EndIntroAssembly();
            runner.SetRunning(true);
            motor.SetHorizontalVelocity(Vector3.forward * tuning.RunSpeedAt(0f));
            runner.AddTrauma(0.55f);
            player.Camera.Kick(10f);
            player.Camera.Dip(6f);
            atmosphere.LensKick(0.8f);
            TimeController.SlowMotion(0.4f, 0.15f);
            Vector3 feet = player.transform.position;
            ChaseFx.Dust(feet, Vector3.up, 22, TempleKit.DustColor, 3f, 1f, 0.9f);
            ChaseFx.Shards(feet, Vector3.up, 10, 5f, TempleKit.ShardColor, 0.12f, new Vector3(1f, 0f, 1f));
            ChaseAudio.Play2D(ChaseSfx.Land, 1f, 0.8f);
            ChaseAudio.Play2D(ChaseSfx.Thud, 0.8f, 0.6f);
            chaseAudio.WindLevel = 0f;
            chaseAudio.MusicLevel = 1f;
            hud.ShowTracker = true;
            if (clouds != null) StartCoroutine(FadeClouds(clouds, 2f));
            clouds = null;
            StartCoroutine(EaseLook(3f, 0.4f));
        }

        static IEnumerator FadeClouds(GameObject root, float seconds)
        {
            var rends = root.GetComponentsInChildren<Renderer>();
            var mpb = new MaterialPropertyBlock();
            int colorId = Shader.PropertyToID("_BaseColor");
            Color baseColor = TempleKit.Mat(TempleKit.Cloud).GetColor(colorId);
            float t = 0f;
            while (t < seconds && root != null)
            {
                t += Time.deltaTime;
                float a = 1f - Mathf.Clamp01(t / seconds);
                mpb.SetColor(colorId, new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * a));
                foreach (var r in rends) if (r != null) r.SetPropertyBlock(mpb);
                yield return null;
            }
            if (root != null) Destroy(root);
        }

        /// <summary>Leva o pitch até 'target' em 'seconds' (depois da queda o olhar volta para o caminho).</summary>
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

        IEnumerator AngelEntrance()
        {
            yield return new WaitForSeconds(1.1f);
            float z = player.transform.position.z;
            float gap = tuning.gapFar * ChaseTuning.GapScale;
            // mergulha do céu atrás do jogador (de onde a lua está)
            angel.Dive(new Vector3(-6f, 70f, z - 55f), new Vector3(0f, tuning.angelHeight, z + runner.BaseSpeed * 1.0f - gap), 1.0f);
            yield return new WaitForSeconds(1.0f);
            ChaseAudio.Thunder(true, 0.9f);
            GameEvents.RaiseBigMessage("ACT III", "RUN FOR YOUR LIFE");
            VoiceLines.Say("angel_run_pilgrim");   // calmo, depois o titã: "RUN... PILGRIM!"
            yield return new WaitForSeconds(3f);
            if (!dead) hud.Hint("HOLD  [Q|RS]  TO LOOK BACK", 3.5f);
        }

        /// <summary>Recomeço no selo: já correndo, o caminho perto já montado, o anjo aparece atrás.</summary>
        IEnumerator CheckpointStart(int index)
        {
            float z = index * L + 2f;
            player.Motor.Teleport(new Vector3(0f, 0.05f, z), Quaternion.identity);
            player.Camera.SetLook(0f, 3f);
            spawner.SnapAround(z, 60f, tuning.assembleEnd);
            spawner.StartAssembly(z);
            runner.SetRunning(true);
            player.Motor.SetHorizontalVelocity(Vector3.forward * tuning.RunSpeedAt(z / spawner.DoorZ));
            chaseAudio.StartMusic();
            hud.ShowTracker = true;
            yield return null;
            hud.FadeTo(0f, 0.6f);
            running = true;
            angel.Appear(new Vector3(0f, tuning.angelHeight, z - tuning.gapFar * ChaseTuning.GapScale));
            int sealNumber = 0;
            for (int i = 0; i <= index && i < ChunkPatterns.Script.Length; i++)
                if (ChunkPatterns.Script[i] == ChaseBeat.Seal) sealNumber++;
            if (sealNumber > 0) GameEvents.RaiseBigMessage("SEAL " + (sealNumber <= 1 ? "I" : "II"), "DON'T STOP");
            else GameEvents.RaiseBigMessage("ACT III", "RUN FOR YOUR LIFE");
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (WrathInput.PausePressed)
            {
                if (dead || ended) { ReturnToMenu(); return; }
                if (!IsPaused) SetPaused(true);
                else if (!menu.Back()) SetPaused(false);
            }
            if (WrathInput.RestartPressed && (dead || (IsPaused && !menu.InSubScreen))) Restart();

            if (running && !IsPaused && !dead && !ended) sessionPlayTime += Time.unscaledDeltaTime;

            if (!IsPaused && !dead && !ended && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null
                && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            if (!running || player == null) return;
            Vector3 p = player.transform.position;
            float az = angel != null && angel.Visible ? angel.PursuitZ : p.z - 30f;

            // o caminho desmorona logo atrás do anjo (para enquanto ele segura o jogador)
            if (angel != null && angel.Pursuing && !runner.Caught && !exiting)
            {
                // na chegada do anjo a onda de desmoronamento varre o caminho de trás até ele (70 m/s), depois o segue
                float cz = Mathf.Min(angel.PursuitZ - tuning.collapseBehindAngel, p.z - 3f);
                float cur = spawner.CollapseZ;
                if (float.IsNegativeInfinity(cur)) cur = cz - 60f;
                spawner.CollapseZ = Mathf.Max(cur, Mathf.MoveTowards(cur, cz, 70f * Time.deltaTime));
            }
            spawner.Tick(p.z, az);
            if (exiting) return;

            // o anjo colado nas costas fala (sem cortar outra fala, no máximo a cada 16 s)
            if (angel != null && angel.Pursuing && !runner.Caught && angel.Closeness > 0.65f)
                VoiceLines.SayOneOf(false, 16f, "angel_hear_heart", "angel_every_road", "angel_closer");

            int index = Mathf.FloorToInt(p.z / L);
            CheckSeal(index, p.z);
            if (!hintDash && index >= 12 && runner.Running) { hintDash = true; hud.Hint("[SHIFT|LB]  DASH      [CTRL|B]  SLIDE", 3f); }

            // Up is Down: nos últimos 50 m a gravidade falha, a câmera balança e a luz do templo cresce
            float toDoor = spawner.DoorZ - p.z;
            float u = Mathf.Clamp01(1f - toDoor / 50f);
            if (runner.Running) player.Motor.GravityScale = Mathf.Lerp(1f, 0.6f, u) * runner.GravityMultiplier;   // na queda de entrada a gravidade é outra
            runner.Wobble = u;
            atmosphere.ExitBlend = 0.3f * u;
            // nos últimos metros a luz da porta já começa a engolir a tela: a travessia não é um corte seco
            float pre = Mathf.Clamp01(1f - toDoor / 9f);
            atmosphere.Whiteout = 0.35f * pre * pre;
            if (u > 0f && !upDownStarted)
            {
                upDownStarted = true;
                ChaseAudio.Play2D(ChaseSfx.Swell, 0.9f, 0.9f);
            }
            if (!templeAwake && toDoor < 32f) TempleAwakens();
            if (p.z > spawner.DoorZ + 0.6f && !dead && !runner.Caught) StartCoroutine(ExitSequence());

            // rede de segurança: caiu do caminho antes do templo → volta numa faixa inteira, um pouco à frente
            if (p.y < -6f && p.z < spawner.DoorZ - 1f && !dead)
            {
                float z = p.z + 3f;
                int lane = 0;
                for (int i = 0; i < 3; i++)
                {
                    int l = i == 0 ? 0 : (i == 1 ? -1 : 1);
                    if (spawner.LaneSolidAt(l, z)) { lane = l; break; }
                }
                player.Motor.Teleport(new Vector3(tuning.LaneX(lane), 0.1f, z), Quaternion.identity);
                player.Motor.SetHorizontalVelocity(Vector3.forward * runner.BaseSpeed);
            }
        }

        void CheckSeal(int index, float z)
        {
            if (index <= lastSealPassed || ChunkPatterns.BeatAt(index) != ChaseBeat.Seal) return;
            if (z < index * L + 12f) return;   // passou pelo portal
            lastSealPassed = index;
            PendingCheckpoint = index;
            hud.Pop("SEAL", new Color(0.95f, 0.86f, 0.62f), 1.1f);
            var chunk = spawner.ChunkAt(z);
            if (chunk != null) chunk.Ignite();
            Vector3 gate = new Vector3(0f, 5f, index * L + 12f);
            AngelFX.Burst(gate, Vector3.back, 40, AngelPalette.Holy.Glow, 3f, 10f);
            AngelFX.Flash(gate, 4f, AngelPalette.Holy.Glow, 0.3f, 8f);
            ChaseAudio.Play2D(ChaseSfx.Ring, 0.25f, 0.5f);
            if (angel != null) angel.Repel();
        }

        /// <summary>Primeira vez que cada tipo de obstáculo avisa: a dica do controle certo.</summary>
        void OnTelegraphed(SummonedObstacle o)
        {
            if (!hintLane && (o.FallsOver || o.kind == ObstacleKind.RisingColumn))
            {
                hintLane = true;
                hud.Hint("[A D|LS]  CHANGE LANE", 3f);
            }
            else if (!hintJump && (o.IsHole || o.kind == ObstacleKind.RisingSlab))
            {
                hintJump = true;
                hud.Hint("[SPACE|A]  JUMP", 3f);
            }
        }

        /// <summary>Perto do templo: a porta clareia, o anjo grita (ele não pode entrar).</summary>
        void TempleAwakens()
        {
            templeAwake = true;
            // a sala de luz atrás da porta (a cela por dentro): depois de atravessar só existe branco
            var temple = spawner.ChunkAt(spawner.DoorZ);
            var room = temple != null ? temple.transform.Find(TempleKit.LightRoomPath) : null;
            if (room != null) room.gameObject.SetActive(true);
            Vector3 door = new Vector3(0f, TempleKit.TempleFloorY + 4f, spawner.DoorZ);
            AngelFX.Flash(door, 6f, AngelPalette.Holy.Glow, 0.5f, 12f);
            ChaseAudio.Play2D(ChaseSfx.Swell, 0.8f, 1.2f);
            if (angel != null && angel.Visible) ChaseAudio.At(ChaseSfx.Scream, angel.transform.position, 1f, 0.85f);
        }

        /// <summary>Atravessou a porta: o anjo para fora, tudo vira luz, a câmera gira 180° e o Ato 4 começa.</summary>
        IEnumerator ExitSequence()
        {
            exiting = true;
            PendingCheckpoint = -1;
            VoiceLines.Say("angel_go_then");   // fica para trás: "I will wait for you... where the sky ends"
            angel.StopAt(spawner.DoorZ - 16f);
            meteors.Stop();
            runner.SetRunning(false);
            var motor = player.Motor;
            motor.InputLocked = true;
            motor.GravityScale = 0.6f;
            float v0 = Mathf.Max(motor.ForwardSpeed, 4f);
            hud.ShowTracker = false;
            WrathHUD.Instance?.SetPlayerPanelVisible(false);   // vida/estamina não aparecem por cima do branco e do título
            chaseAudio.WindLevel = 0.5f;
            atmosphere.LensKick(0.8f);
            ChaseAudio.Play2D(ChaseSfx.Swell, 1f, 1.1f);
            hud.FadeTo(1f, 1.2f, TempleWhite);

            // dentro da cela: freia curto (a sala de luz tem ~13 m) enquanto tudo vira branco e a câmera gira
            float p0 = player.Camera.Pitch, t = 0f, e0 = atmosphere.ExitBlend, w0 = atmosphere.Whiteout;
            float exitRoll = runner.Inverted ? 90f : 180f;   // já de cabeça para baixo: mais 90° (270° no total)
            const float T = 2.2f;
            while (t < T)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / T);
                motor.SetHorizontalVelocity(Vector3.forward * Mathf.Lerp(v0, 1.5f, Mathf.SmoothStep(0f, 1f, t / 0.8f)));
                runner.RollOverride = exitRoll * k;
                runner.FovOverride = 14f * k;
                player.Camera.SetLook(0f, Mathf.Lerp(p0, -12f, k));
                atmosphere.ExitBlend = Mathf.Lerp(e0, 1f, k);
                atmosphere.Whiteout = Mathf.Lerp(w0, 1f, Mathf.SmoothStep(0f, 1f, t / 1.2f));
                chaseAudio.MusicLevel = 1f - k;
                yield return null;
            }

            ended = true;
            motor.GravityScale = 0f;   // tudo branco: o jogador para no ar
            motor.SetVerticalSpeed(0f);
            motor.SetHorizontalVelocity(Vector3.zero);
            yield return new WaitForSeconds(0.5f);
            hud.FadeTo(1f, 1.4f, Color.black);   // da luz para o escuro: o título do Ato 4 aparece no preto
            yield return new WaitForSeconds(1.4f);
            GameEvents.RaiseBigMessage("ACT IV", "UP IS DOWN");
            FlushPlayTime();
            WrathInput.GameplayEnabled = false;
            yield return new WaitForSecondsRealtime(5f);
            GoToAct4();
        }

        // =====================================================================
        // Eventos
        // =====================================================================

        void OnStumbled(SummonedObstacle o, bool doomed)
        {
            atmosphere.Pulse(0.6f);
            hud.Pop(doomed ? "IT HAS YOU" : "DON'T STOP", UIKit.Crimson, doomed ? 1.4f : 0.8f);
            VoiceLines.Say("angel_kneel", doomed, 12f);
        }

        void OnNearMissed(SummonedObstacle o) => hud.Pop("CLOSE CALL", UIKit.Ember, 0.6f);

        /// <summary>Primeira vez que cada perigo novo acorda: a dica do controle certo.</summary>
        void OnHazardWoke(ChaseHazard h)
        {
            if (hud == null || dead || ended) return;
            var key = h.kind == HazardKind.SweepLaser && h.Param == 1 ? HazardKind.LaserHigh : h.kind;
            if (!hinted.Add(key)) return;
            switch (key)
            {
                case HazardKind.Barrier: hud.Hint("[M1|RT]  SHOOT THE ORB  ·  BREAK THE SEAL", 3.5f); break;
                case HazardKind.StoneBeam: hud.Hint("[CTRL|B]  SLIDE UNDER", 3f); break;
                case HazardKind.LaserHigh: hud.Hint("[CTRL|B]  SLIDE UNDER THE LIGHT", 3f); break;
                case HazardKind.LaserLow: hud.Hint("[SPACE|A]  JUMP THE LIGHT", 3f); break;
                case HazardKind.SweepLaser: hud.Hint("IT SWEEPS TOWARD YOU  ·  [SPACE|A]  JUMP", 3f); break;
                case HazardKind.LowGravity: hud.Hint("THE GROUND FAILS  ·  [SPACE|A]  JUMP AND FLOAT  ·  [A D|LS]  STEER", 3.5f); break;
            }
        }

        /// <summary>Orbe quebrado, gravidade baixa, inversão.</summary>
        void OnHazardTriggered(ChaseHazard h)
        {
            if (hud == null || dead || ended) return;
            var gold = new Color(0.95f, 0.86f, 0.62f);
            switch (h.kind)
            {
                case HazardKind.Barrier: hud.Pop("SEAL BROKEN", gold, 0.8f); break;
                case HazardKind.LowGravity: hud.Pop("WEIGHTLESS", gold, 1f); atmosphere.LensKick(0.4f); break;
                case HazardKind.Invert: hud.Pop("UP IS DOWN", gold, 1.6f); atmosphere.LensKick(0.8f); VoiceLines.Say("angel_up_is_down"); break;
            }
        }

        void OnPlayerDied()
        {
            if (dead) return;
            dead = true;
            VoiceLines.Say("angel_rest");   // "Rest. The deceiver will not have you tonight."
            WrathInput.GameplayEnabled = false;
            hud.ShowTracker = false;
            var save = SaveSystem.Active;
            save.deaths++;
            FlushPlayTime();
            StartCoroutine(ShowDeathLater());
        }

        IEnumerator ShowDeathLater()
        {
            TimeController.SlowMotion(0.3f, 1f);
            yield return new WaitForSecondsRealtime(1.2f);
            // corte para o preto: alma, falas e música (DeathScreen); R recomeça do último selo a qualquer momento
            WrathHUD.Instance?.ShowDeath(DeathContext.For(player, DeathAct.Chase), this);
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
            menu.ShowPause(paused);
            SetCursorLocked(!paused);
            if (paused) FlushPlayTime();
            else GameSettings.Save();
        }

        /// <summary>Tenta de novo a partir do último selo (o caminho é o mesmo: mesma seed).</summary>
        public void Restart() => LoadScene(SceneManager.GetActiveScene().path, SceneManager.GetActiveScene().buildIndex);

        /// <summary>Nome da cena do Ato 4 "Up is Down". Enquanto ela não estiver na build, o fim do Ato 3 volta ao título.</summary>
        public const string Act4Scene = "WRATH_Act4_UpIsDown";

        /// <summary>Depois do card ACT IV: carrega o Ato 4 se a cena existir na build; senão, volta ao título.</summary>
        void GoToAct4()
        {
            PendingCheckpoint = -1;
            int act4 = -1;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
                if (System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)) == Act4Scene) { act4 = i; break; }
            if (act4 >= 0)
            {
                LevelHandoff.StashPlayer(player);   // o Ato 4 começa com a vida com que se atravessou a porta
                LoadScene(null, act4);
            }
            else ReturnToMenu();
        }

        public void ReturnToMenu()
        {
            PendingCheckpoint = -1;
            GameDirector.SkipTitleOnce = false;
            // o título é a cena 0 da build (o lobby dos Atos 1-2); fora da build, a cena configurada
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

        void FlushPlayTime()
        {
            if (sessionPlayTime <= 0f) return;
            var save = SaveSystem.Active;
            save.playTime += sessionPlayTime;
            sessionPlayTime = 0f;
            SaveSystem.SaveActive();
        }

        void OnApplicationQuit() => FlushPlayTime();

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
