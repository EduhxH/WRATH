using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.Style;
using Wrath.UI;
using Wrath.Weapons;

namespace Wrath.Core
{
    /// <summary>
    /// Fluxo da demo: menu principal (câmera girando pela arena) → título → anjo desce → luta → relíquia → tela final.
    /// Esc: pausa (menu de pausa) / volta um nível nos menus / na morte e no fim, volta ao menu principal.
    /// R: tenta de novo (sem passar pelo menu). Também cuida da queda fora do mapa, do cursor e do save do slot
    /// ativo (partidas, mortes, vitórias, relíquias, melhor tempo/rank, tempo jogado).
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class GameDirector : MonoBehaviour
    {
        public WrathPlayer player;
        public FallenAngelBoss boss;
        public Transform playerSpawn;
        public float bossIntroDelay = 3f;
        public float killPlaneY = -40f;
        [Tooltip("Abre o menu principal ao entrar na cena. Desligado = a luta começa direto (testes).")]
        public bool showMainMenu = true;

        /// <summary>Pula o menu na próxima vez que a cena carregar (Reiniciar / Tentar de novo).</summary>
        public static bool SkipMenuOnce;

        public bool IsPaused { get; private set; }
        public bool InMenu { get; private set; }

        float startTime;
        bool ended;
        bool dead;
        bool relicClaimed;
        bool bossDown;
        bool running;
        bool restoringRelics;
        float sessionPlayTime;
        WrathMenu menu;
        MenuCamera menuCam;
        MusicPlayer music;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => SkipMenuOnce = false;

        void Awake()
        {
            WrathInput.GameplayEnabled = true;
            if (GetComponent<StyleMeter>() == null) gameObject.AddComponent<StyleMeter>();
            WrathHUD.Create();
            menu = WrathMenu.Create(this);
            music = MusicPlayer.Create();
            GameAudio.Create();
            if (player == null) player = FindAnyObjectByType<WrathPlayer>();
            if (boss == null) boss = FindAnyObjectByType<FallenAngelBoss>();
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

        IEnumerator Start()
        {
            GameSettings.Apply(true);
            HellSky.Install();
            HellSky.UseSkyOn(PlayerCam());
            if (showMainMenu && !SkipMenuOnce)
            {
                EnterMainMenu();
                yield break;
            }
            SkipMenuOnce = false;
            SetCursorLocked(true);
            BeginRun();
            yield return Intro();
        }

        // =====================================================================
        // Menu principal → partida
        // =====================================================================

        void EnterMainMenu()
        {
            InMenu = true;
            WrathInput.GameplayEnabled = false;
            SetCursorLocked(false);
            WrathHUD.Instance?.SetVisible(false);
            var cam = PlayerCam();
            if (cam != null) cam.enabled = false;
            Vector3 center = boss != null && boss.arenaCenter != null ? boss.arenaCenter.position : Vector3.zero;
            menuCam = MenuCamera.Create(center, true);
            menu.OpenMain();
            music.PlayMenu();
        }

        /// <summary>Botão JOGAR/CONTINUAR: a câmera voa até o jogador e a luta começa.</summary>
        public void StartRun()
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
            var cam = PlayerCam();
            if (cam != null) cam.enabled = true;
            WrathHUD.Instance?.SetVisible(true);
            WrathInput.GameplayEnabled = true;
            SetCursorLocked(true);
            GameSettings.Apply();
            BeginRun();
            StartCoroutine(Intro());
        }

        Camera PlayerCam() => player != null && player.Camera != null ? player.Camera.Cam : null;

        void BeginRun()
        {
            running = true;
            if (HellSky.Instance != null) HellSky.Instance.SetFrequency(16f, 32f);   // na luta, relâmpagos raros
            startTime = Time.time;
            var save = SaveSystem.Active;
            save.runs++;
            save.lastPlayed = SaveSystem.Now();
            if (string.IsNullOrEmpty(save.created)) save.created = save.lastPlayed;
            SaveSystem.SaveActive();
            RestoreRelics(save);
            music.PlayFight(boss);
        }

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

        IEnumerator Intro()
        {
            GameEvents.RaiseBigMessage("WRATH", "ADAPT OR DIE");
            yield return new WaitForSeconds(bossIntroDelay);
            GameEvents.RaiseBigMessage("CIRCLE I", "LIMBO");
            yield return new WaitForSeconds(1.5f);
            if (boss != null) boss.Begin();
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (InMenu)
            {
                if (WrathInput.PausePressed) menu.Back();
                return;
            }

            if (WrathInput.PausePressed)
            {
                if (dead || ended) { ReturnToMenu(); return; }
                if (!IsPaused) SetPaused(true);
                else if (!menu.Back()) SetPaused(false);
            }
            if (WrathInput.RestartPressed && (dead || ended || (IsPaused && !menu.InSubScreen))) Restart();

            if (running && !IsPaused && !dead && !ended) sessionPlayTime += Time.unscaledDeltaTime;

            // clique na janela recaptura o mouse (o editor solta o cursor com Esc)
            if (!IsPaused && !dead && !ended && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null
                && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            if (player != null && !dead && player.transform.position.y < killPlaneY)
            {
                var spawn = playerSpawn != null ? playerSpawn : transform;
                player.Motor.Teleport(spawn.position, spawn.rotation);
                player.Camera.SetLook(spawn.eulerAngles.y, 0f);
                player.Health.TakeDamage(new DamageInfo(20f, player.Center, Vector3.up, DamageType.Environment, null, false));
            }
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

        IEnumerator ShowDeathLater()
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
            float time = Time.time - startTime;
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

        IEnumerator RelicReminder()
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

        IEnumerator EndLater()
        {
            yield return new WaitForSecondsRealtime(4f);
            if (dead) yield break;
            ended = true;
            WrathInput.GameplayEnabled = false;
            var s = StyleMeter.Instance;
            WrathHUD.Instance?.ShowEnd(Time.time - startTime, s != null ? s.Kills : 0, s != null ? s.TotalScore : 0, s != null ? s.HighestRank : -1, s != null ? s.DamageTaken : 0f);
            Sfx.Play2D("ui/ui_title_card", 0.8f, pitchJitter: 0f, priority: 10);
            WrathHUD.Instance?.SetCrosshairVisible(false);
            SetCursorLocked(false);
        }

        /// <summary>Soma o tempo jogado desta sessão ao save e grava.</summary>
        void FlushPlayTime()
        {
            if (!running) return;
            var save = SaveSystem.Active;
            save.playTime += sessionPlayTime;
            sessionPlayTime = 0f;
            SaveSystem.SaveActive();
        }

        void OnApplicationQuit() => FlushPlayTime();

        // =====================================================================
        // Reiniciar / menu / sair
        // =====================================================================

        public void Restart()
        {
            SkipMenuOnce = true;
            ReloadScene();
        }

        public void ReturnToMenu()
        {
            SkipMenuOnce = false;
            ReloadScene();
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

        void ReloadScene()
        {
            FlushPlayTime();
            TimeController.Paused = false;
            Time.timeScale = 1f;
            WrathInput.GameplayEnabled = true;
            var scene = SceneManager.GetActiveScene();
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
