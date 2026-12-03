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
    /// Fluxo da demo: título → anjo desce → luta → relíquia → tela final. Também cuida de pausa (Esc),
    /// morte (tela ADAPT OR DIE + R reinicia), queda fora do mapa e trava do cursor.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class GameDirector : MonoBehaviour
    {
        public WrathPlayer player;
        public FallenAngelBoss boss;
        public Transform playerSpawn;
        public float bossIntroDelay = 3f;
        public float killPlaneY = -40f;

        public bool IsPaused { get; private set; }
        float startTime;
        bool ended;
        bool dead;
        bool relicClaimed;
        bool bossDown;

        void Awake()
        {
            WrathInput.GameplayEnabled = true;
            if (GetComponent<StyleMeter>() == null) gameObject.AddComponent<StyleMeter>();
            WrathHUD.Create();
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
            startTime = Time.time;
            SetCursorLocked(true);
            GameEvents.RaiseBigMessage("WRATH", "ADAPT OR DIE");
            yield return new WaitForSeconds(bossIntroDelay);
            GameEvents.RaiseBigMessage("CIRCLE I", "LIMBO");
            yield return new WaitForSeconds(1.5f);
            if (boss != null) boss.Begin();
        }

        void Update()
        {
            if (WrathInput.PausePressed && !dead && !ended) SetPaused(!IsPaused);
            if (WrathInput.RestartPressed && (dead || ended || IsPaused)) Restart();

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
            IsPaused = paused;
            TimeController.Paused = paused;
            WrathInput.GameplayEnabled = !paused;
            WrathHUD.Instance?.ShowPause(paused);
            SetCursorLocked(!paused);
        }

        void OnPlayerDied()
        {
            dead = true;
            WrathInput.GameplayEnabled = false;
            StartCoroutine(ShowDeathLater());
        }

        IEnumerator ShowDeathLater()
        {
            TimeController.SlowMotion(0.3f, 1f);
            yield return new WaitForSecondsRealtime(1.1f);
            WrathHUD.Instance?.ShowDeath(true);
            WrathHUD.Instance?.SetCrosshairVisible(false);
            SetCursorLocked(false);
        }

        void OnBossDefeated(EnemyHealth b)
        {
            bossDown = true;
            StartCoroutine(RelicReminder());
        }

        IEnumerator RelicReminder()
        {
            yield return new WaitForSecondsRealtime(4f);
            if (!relicClaimed && !dead) GameEvents.RaiseBigMessage("", "CLAIM THE RELIC");
        }

        void OnRelic(SwordEnchantment e)
        {
            relicClaimed = true;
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
            WrathHUD.Instance?.SetCrosshairVisible(false);
            SetCursorLocked(false);
        }

        public void Restart()
        {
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
