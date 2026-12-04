using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.Style;
using Wrath.UI;
using Wrath.Weapons;

namespace Wrath.Core
{
    /// <summary>
    /// Sessão de jogo, igual em qualquer nível (Atos 1-2 e o Ato 3 do parceiro): HUD, pausa (Esc), morte, reiniciar (R),
    /// voltar ao título, queda fora do mapa, cursor e save do slot ativo (partidas, mortes, vitórias, relíquias,
    /// melhor tempo/rank, tempo jogado).
    ///
    /// O fluxo de cada nível fica num script próprio (Atos 1-2: Level1_2_Core/Level12Flow), que usa esta API:
    ///   ShowTitle()   — título por cima do cenário, sem menu: qualquer tecla começa, Esc abre as Configurações.
    ///   BeginRun()    — a partida começa (jogador controla, HUD aparece).
    ///   Respawn, KillPlaneEnabled, PauseBlocked, MarkFightStart().
    /// Cena avulsa (ex.: o Ato 3 do parceiro): deixe autoStart ligado e a partida começa sozinha.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class GameDirector : MonoBehaviour, IGameFlow
    {
        public WrathPlayer player;
        public float killPlaneY = -40f;
        [Tooltip("Ligado = a partida começa sozinha ao abrir a cena (cenas avulsas, como o Ato 3). " +
                 "Desligado = o script de fluxo do nível chama ShowTitle()/BeginRun() (Atos 1-2).")]
        public bool autoStart = true;

        /// <summary>Pula o título na próxima vez que a cena carregar (Reiniciar / Tentar de novo).</summary>
        public static bool SkipTitleOnce;
        /// <summary>Avisa antes de recarregar a cena. true = reiniciar (sem título), false = voltar ao título.</summary>
        public static event Action<bool> Reloading;

        public bool IsPaused { get; private set; }
        /// <summary>Na tela de título (ou nas Configurações abertas a partir dela).</summary>
        public bool InMenu { get; private set; }
        /// <summary>A cena abriu por um Reiniciar: o fluxo do nível deve pular o título.</summary>
        public bool StartedFromRestart { get; private set; }
        /// <summary>Para onde a queda fora do mapa leva o jogador. Sem valor: onde ele começou.</summary>
        public Transform Respawn { get; set; }
        public bool KillPlaneEnabled { get; set; } = true;
        /// <summary>Bloqueia pausa e reinício (transições e troca de cena).</summary>
        public bool PauseBlocked { get; set; }

        float fightStartTime;
        bool ended;
        bool dead;
        bool relicClaimed;
        bool bossDown;
        bool running;
        bool restoringRelics;
        float sessionPlayTime;
        Vector3 startPos;
        Quaternion startRot;
        WrathMenu menu;
        MenuCamera menuCam;
        MusicPlayer music;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SkipTitleOnce = false;
            Reloading = null;
        }

        void Awake()
        {
            WrathInput.GameplayEnabled = true;
            if (GetComponent<StyleMeter>() == null) gameObject.AddComponent<StyleMeter>();
            WrathHUD.Create();
            menu = WrathMenu.Create(this);
            music = MusicPlayer.Create();
            GameAudio.Create();
            if (player == null) player = FindAnyObjectByType<WrathPlayer>();
            if (player != null)
            {
                startPos = player.transform.position;
                startRot = player.transform.rotation;
            }
            StartedFromRestart = SkipTitleOnce;
            SkipTitleOnce = false;
        }

        void OnEnable()
        {
            GameEvents.PlayerDied += OnPlayerDied;
            GameEvents.BossDefeated += OnBossDefeated;
            GameEvents.EnchantmentGained += OnRelic;
        }

        void OnDisable()
        {
            GameEvents.PlayerDied -= OnPlayerDied;
            GameEvents.BossDefeated -= OnBossDefeated;
            GameEvents.EnchantmentGained -= OnRelic;
            SetCursorLocked(false);
        }

        void OnDestroy() => FlushPlayTime();

        void Start()
        {
            GameSettings.Apply(true);
            if (autoStart) BeginRun();
        }

        // =====================================================================
        // Título → partida
        // =====================================================================

        /// <summary>
        /// Título por cima do cenário (sem menu tradicional): a câmera mostra o nível de camPosition e o título aparece.
        /// Qualquer tecla/clique começa (a câmera voa até os olhos do jogador); Esc abre as Configurações.
        /// onCamera recebe a câmera do título (para o nível ajustar fundo/névoa nela).
        /// </summary>
        public void ShowTitle(Vector3 camPosition, Vector3 camTarget, Action<Camera> onCamera = null)
        {
            InMenu = true;
            WrathInput.GameplayEnabled = false;
            SetCursorLocked(false);
            WrathHUD.Instance?.SetVisible(false);
            var cam = PlayerCam();
            if (cam != null) cam.enabled = false;
            menuCam = MenuCamera.Create(camPosition, camTarget);
            onCamera?.Invoke(menuCam.Cam);
            menu.OpenTitle();
            music.PlayMenu();
        }

        void StartFromTitle()
        {
            if (!InMenu || running) return;
            running = true;
            menu.Close();
            if (menuCam != null) menuCam.FlyTo(PlayerCam(), 1.3f, OnArrived);
            else OnArrived();
        }

        void OnArrived()
        {
            InMenu = false;
            menuCam = null;
            BeginRun();
        }

        /// <summary>A partida começa: jogador no controle, HUD visível, save conta mais uma partida.</summary>
        public void BeginRun()
        {
            InMenu = false;
            var cam = PlayerCam();
            if (cam != null) cam.enabled = true;
            WrathHUD.Instance?.SetVisible(true);
            WrathInput.GameplayEnabled = true;
            SetCursorLocked(true);
            GameSettings.Apply();
            running = true;
            var save = SaveSystem.Active;
            save.runs++;
            save.lastPlayed = SaveSystem.Now();
            if (string.IsNullOrEmpty(save.created)) save.created = save.lastPlayed;
            SaveSystem.SaveActive();
            RestoreRelics(save);
            // a faixa (menu, luta...) é escolhida pelo fluxo de cada nível: MusicPlayer.Instance.PlayMenu/PlayFight/Play
        }

        /// <summary>Marca o começo da luta (o melhor tempo conta daqui).</summary>
        public void MarkFightStart() => fightStartTime = Time.time;

        Camera PlayerCam() => player != null && player.Camera != null ? player.Camera.Cam : null;

        /// <summary>Relíquias já conquistadas neste save voltam para a espada no começo da partida.</summary>
        void RestoreRelics(SaveData save)
        {
            var sword = player != null && player.Weapons != null ? player.Weapons.Sword : null;
            if (sword == null) return;
            restoringRelics = true;
            foreach (int circle in save.relics)
            {
                var e = SwordEnchantment.ForCircle(circle);
                if (e != null) sword.AddEnchantment(e);
            }
            restoringRelics = false;
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (InMenu)
            {
                if (WrathInput.PausePressed)
                {
                    if (menu.OnTitle) menu.OpenSettings();
                    else menu.Back();
                }
                else if (menu.OnTitle && menu.ScreenAge > 0.3f && AnyStartInput()) StartFromTitle();
                return;
            }

            if (WrathInput.PausePressed && !PauseBlocked)
            {
                if (dead || ended) { ReturnToMenu(); return; }
                if (!IsPaused) SetPaused(true);
                else if (!menu.Back()) SetPaused(false);
            }
            if (WrathInput.RestartPressed && !PauseBlocked && (dead || ended || (IsPaused && !menu.InSubScreen))) Restart();

            if (running && !IsPaused && !dead && !ended) sessionPlayTime += Time.unscaledDeltaTime;

            // clique na janela recaptura o mouse (o editor solta o cursor com Esc)
            if (!IsPaused && !dead && !ended && Cursor.lockState != CursorLockMode.Locked && Mouse.current != null
                && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            if (KillPlaneEnabled && player != null && !dead && player.transform.position.y < killPlaneY)
            {
                Vector3 pos = Respawn != null ? Respawn.position : startPos;
                Quaternion rot = Respawn != null ? Respawn.rotation : startRot;
                player.Motor.Teleport(pos, rot);
                player.Camera.SetLook(rot.eulerAngles.y, 0f);
                player.Health.TakeDamage(new DamageInfo(20f, player.Center, Vector3.up, DamageType.Environment, null, false));
            }
        }

        /// <summary>Qualquer tecla (menos Esc), clique ou A no controle.</summary>
        static bool AnyStartInput()
        {
            var k = Keyboard.current;
            if (k != null && k.anyKey.wasPressedThisFrame && !k.escapeKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
            var g = Gamepad.current;
            return g != null && g.buttonSouth.wasPressedThisFrame;
        }

        public void SetPaused(bool paused)
        {
            if (InMenu || dead || ended) return;
            IsPaused = paused;
            TimeController.Paused = paused;
            WrathInput.GameplayEnabled = !paused;
            menu.ShowPause(paused);
            music.SetPaused(paused);
            if (paused) Sfx.Play2D("ui/ui_pause");
            SetCursorLocked(!paused);
            if (paused) FlushPlayTime();
            else GameSettings.Save();
        }

        // =====================================================================
        // Eventos de jogo → save
        // =====================================================================

        void OnPlayerDied()
        {
            dead = true;
            WrathInput.GameplayEnabled = false;
            var save = SaveSystem.Active;
            save.deaths++;
            FlushPlayTime();
            StartCoroutine(ShowDeathLater());
        }

        System.Collections.IEnumerator ShowDeathLater()
        {
            TimeController.SlowMotion(0.3f, 1f);
            yield return new WaitForSecondsRealtime(1.1f);
            WrathHUD.Instance?.ShowDeath(true);
            Sfx.Play2D("ui/ui_death_screen", pitchJitter: 0f, priority: 0);
            WrathHUD.Instance?.SetCrosshairVisible(false);
            SetCursorLocked(false);
        }

        void OnBossDefeated(EnemyHealth b)
        {
            bossDown = true;
            var save = SaveSystem.Active;
            var s = StyleMeter.Instance;
            float time = Time.time - fightStartTime;
            save.clears++;
            if (save.bestTime < 0f || time < save.bestTime) save.bestTime = time;
            if (s != null)
            {
                save.bestScore = Mathf.Max(save.bestScore, s.TotalScore);
                save.bestRank = Mathf.Max(save.bestRank, s.HighestRank);
            }
            save.bestDifficulty = Mathf.Max(save.bestDifficulty, Difficulty.Level);
            FlushPlayTime();
            StartCoroutine(RelicReminder());
        }

        System.Collections.IEnumerator RelicReminder()
        {
            yield return new WaitForSecondsRealtime(4f);
            if (!relicClaimed && !dead) GameEvents.RaiseBigMessage("", "CLAIM THE RELIC");
        }

        void OnRelic(SwordEnchantment e)
        {
            if (restoringRelics) return;   // relíquia vinda do save, não uma conquista nova
            relicClaimed = true;
            var save = SaveSystem.Active;
            if (!save.relics.Contains(e.circle)) save.relics.Add(e.circle);
            FlushPlayTime();
            if (bossDown) StartCoroutine(EndLater());
        }

        System.Collections.IEnumerator EndLater()
        {
            yield return new WaitForSecondsRealtime(4f);
            if (dead) yield break;
            ended = true;
            WrathInput.GameplayEnabled = false;
            var s = StyleMeter.Instance;
            WrathHUD.Instance?.ShowEnd(Time.time - fightStartTime, s != null ? s.Kills : 0, s != null ? s.TotalScore : 0, s != null ? s.HighestRank : -1, s != null ? s.DamageTaken : 0f);
            Sfx.Play2D("ui/ui_title_card", 0.8f, pitchJitter: 0f, priority: 10);
            WrathHUD.Instance?.SetCrosshairVisible(false);
            SetCursorLocked(false);
        }

        /// <summary>Soma o tempo jogado desta sessão ao save e grava (chame antes de trocar de cena).</summary>
        public void FlushPlayTime()
        {
            if (!running || sessionPlayTime <= 0f) return;
            var save = SaveSystem.Active;
            save.playTime += sessionPlayTime;
            sessionPlayTime = 0f;
            SaveSystem.SaveActive();
        }

        void OnApplicationQuit() => FlushPlayTime();

        // =====================================================================
        // Reiniciar / título / sair
        // =====================================================================

        /// <summary>Recarrega este nível sem passar pelo título.</summary>
        public void Restart()
        {
            Reloading?.Invoke(true);
            SkipTitleOnce = true;
            LoadScene(SceneManager.GetActiveScene());
        }

        /// <summary>Volta à tela de título (a primeira cena do Build Profile).</summary>
        public void ReturnToMenu()
        {
            Reloading?.Invoke(false);
            SkipTitleOnce = false;
            if (SceneManager.sceneCountInBuildSettings > 0 && SceneManager.GetActiveScene().buildIndex != 0)
            {
                PrepareLoad();
                SceneManager.LoadScene(0);
                return;
            }
            LoadScene(SceneManager.GetActiveScene());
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

        void PrepareLoad()
        {
            FlushPlayTime();
            TimeController.Paused = false;
            Time.timeScale = 1f;
            WrathInput.GameplayEnabled = true;
        }

        void LoadScene(Scene scene)
        {
            PrepareLoad();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.name);
#endif
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
