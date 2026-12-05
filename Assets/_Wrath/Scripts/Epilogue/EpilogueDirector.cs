using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Player;
using Wrath.UI;

namespace Wrath.Epilogue
{
    /// <summary>
    /// Epílogo (referências 3-4). Depois do buraco negro, o jogador acorda deitado na grama de um vale ao entardecer,
    /// entre a trilha de terra e o riacho, olhando o céu através da copa de uma árvore grande. Senta, levanta e fica
    /// livre para andar (devagar, sem armas, sem HUD) enquanto os créditos sobem. Água, brisa e pássaros ao longe;
    /// nenhuma música. Quando os créditos terminam, ESC volta para o título (antes disso, ESC é a pausa normal).
    ///
    /// A cena é carregada em segundo plano pelo BlackHoleEndingSequence (Act4Director.LoadEpilogueAsync) e chega com
    /// o volume zerado: aqui ele volta pelas Configurações e o som do vale sobe junto com a imagem.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class EpilogueDirector : MonoBehaviour, IGameFlow
    {
        public const string SceneName = "WRATH_Epilogue_Valley";
        public const string ScenePath = "Assets/_Wrath/Scenes/WRATH_Epilogue_Valley.unity";

        public static EpilogueDirector Instance { get; private set; }

        public WrathPlayer player;
        public ValleyBuilder valley;
        public string menuScenePath = "Assets/Level1_2_Core/Scenes/Level1_2.unity";

        [Header("Ritmo")]
        [Tooltip("Velocidade de caminhada (m/s): sem pressa.")]
        public float walkSpeed = 4.6f;
        [Tooltip("Tela preta antes de abrir os olhos (s).")]
        public float blackHold = 1.4f;
        [Tooltip("Os créditos começam este tempo depois de os olhos começarem a abrir (s).")]
        public float creditsDelay = 7f;
        [Tooltip("Ao levantar, quanto o olhar vira da trilha para o sol (0 = trilha, 1 = sol).")]
        [Range(0f, 1f)] public float lookTowardsSun = 0.6f;
        [Tooltip("Pula o acordar (para testar o vale).")]
        public bool skipWakeUp;

        public bool IsPaused { get; private set; }

        WrathMenu menu;
        CreditsRoll credits;
        EpilogueAmbience ambience;
        RetroLensFlare flare;
        Image fade;
        bool running, wakingUp = true, leaving, creditsDone;
        float sessionPlayTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        // =====================================================================
        // Montagem
        // =====================================================================

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            TimeController.Paused = false;
            AudioListener.pause = false;

            if (player == null) player = FindAnyObjectByType<WrathPlayer>();
            if (player != null)
            {
                // antes do Start do PlayerWeapons: nada de arma na mão
                var weapons = player.GetComponentInChildren<PlayerWeapons>(true);
                if (weapons != null)
                {
                    weapons.startArmed = false;
                    weapons.switchingLocked = true;
                }
            }

            if (valley == null) valley = FindAnyObjectByType<ValleyBuilder>();
            if (valley == null) valley = new GameObject("[Valley]").AddComponent<ValleyBuilder>();
            if (!valley.Built) valley.Build();

            CreateFade();
            menu = WrathMenu.Create(this);
            ambience = EpilogueAmbience.Create(valley);
            ambience.Master = 0f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        IEnumerator Start()
        {
            GameSettings.Apply(true);   // como nos outros atos; o volume volta (o fim do Ato 4 deixou em zero)
            yield return null;      // o jogador termina o próprio Start (câmera, armas)
            ConfigurePlayer();
            if (player != null && player.Camera != null && player.Camera.Cam != null)
            {
                flare = RetroLensFlare.Attach(player.Camera.Cam, valley, player.transform);
                flare.Fade = 0f;
            }
            SetCursorLocked(true);
            var save = SaveSystem.Active;
            save.lastPlayed = SaveSystem.Now();
            SaveSystem.SaveActive();
            running = true;
            if (player == null) yield break;
            if (skipWakeUp) SkipWakeUp();
            else yield return WakeUp();
        }

        void ConfigurePlayer()
        {
            if (player == null) return;
            var m = player.Motor;
            if (m != null)
            {
                m.dashEnabled = false;
                m.runSpeed = walkSpeed;
                m.airMaxSpeed = walkSpeed;
                m.groundAccel = 32f;
                m.airAccel = 18f;
                m.jumpSpeed = 9f;
            }
            if (player.Health != null) player.Health.GodMode = true;
            if (player.Parry != null) player.Parry.enabled = false;
            if (player.Weapons != null) player.Weapons.switchingLocked = true;
            if (player.Camera != null)
            {
                player.Camera.HeadBobScale = 0.6f;
                if (player.Camera.Cam != null) player.Camera.Cam.farClipPlane = 1500f;
            }
        }

        void CreateFade()
        {
            var go = new GameObject("[EpilogueFade]");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;   // em cima dos créditos (60), embaixo do menu (200)
            fade = UIKit.Image(go.transform, "Fade", Color.black, UIKit.Stretch("Fade", go.transform));
        }

        void SetFade(float a) => fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));

        // =====================================================================
        // Acordar
        // =====================================================================

        float WakeYaw => Quaternion.LookRotation(valley.WakeForward).eulerAngles.y;

        /// <summary>Entre a trilha e o sol: o flare entra na tela sem esconder o caminho.</summary>
        float VistaYaw
        {
            get
            {
                Vector3 s = valley.SunDirection;
                s.y = 0f;
                float sunYaw = s.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(s).eulerAngles.y : WakeYaw;
                return Mathf.LerpAngle(WakeYaw, sunYaw, lookTowardsSun);
            }
        }

        IEnumerator WakeUp()
        {
            const float LieOffset = -1.38f, SitOffset = -0.78f, SkyPitch = -78f;
            wakingUp = true;
            Credits().StartMusic();   // a música dos créditos começa já, ainda no preto
            WrathInput.GameplayEnabled = false;
            var cam = player.Camera;
            var motor = player.Motor;
            float yaw = WakeYaw;
            if (motor != null)
            {
                motor.InputLocked = true;
                motor.Teleport(valley.WakePoint + Vector3.up * 0.05f, Quaternion.Euler(0f, yaw, 0f));
            }
            cam.SetLook(yaw, SkyPitch);
            cam.ExtraOffset = new Vector3(0f, LieOffset, 0f);
            cam.ExtraRoll = 6f;
            cam.HeadBobScale = 0f;
            SetFade(1f);

            yield return new WaitForSeconds(blackHold);
            StartCoroutine(RampAmbience(5f));
            StartCoroutine(StartCreditsLater(creditsDelay));

            // abre os olhos: clareia, pisca uma vez, abre de vez
            yield return FadeTo(0.4f, 1.8f);
            yield return FadeTo(0.88f, 0.35f);
            yield return FadeTo(0f, 2.4f);

            // fica um pouco olhando o céu e as folhas
            yield return new WaitForSeconds(2.4f);

            // senta
            yield return Pose(2.6f, yaw, yaw, SkyPitch, 14f, LieOffset, SitOffset, 6f, -2f, false);
            yield return new WaitForSeconds(0.7f);

            // levanta olhando a trilha até o sol
            yield return Pose(1.9f, yaw, VistaYaw, 14f, -3f, SitOffset, 0f, -2f, 0f, true);

            FinishWakeUp();
        }

        void SkipWakeUp()
        {
            if (player.Motor != null) player.Motor.Teleport(valley.WakePoint + Vector3.up * 0.05f, Quaternion.Euler(0f, VistaYaw, 0f));
            player.Camera.SetLook(VistaYaw, -3f);
            SetFade(0f);
            ambience.Master = 1f;
            if (flare != null) flare.Fade = 1f;
            Credits().StartMusic();
            StartCoroutine(StartCreditsLater(1f));
            FinishWakeUp();
        }

        void FinishWakeUp()
        {
            var cam = player.Camera;
            cam.ExtraOffset = Vector3.zero;
            cam.ExtraRoll = 0f;
            cam.HeadBobScale = 0.6f;
            if (player.Motor != null) player.Motor.InputLocked = false;
            wakingUp = false;
            if (!IsPaused) WrathInput.GameplayEnabled = true;
        }

        IEnumerator Pose(float dur, float yaw0, float yaw1, float pitch0, float pitch1, float off0, float off1, float roll0, float roll1, bool flareIn)
        {
            var cam = player.Camera;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                cam.SetLook(Mathf.LerpAngle(yaw0, yaw1, k), Mathf.Lerp(pitch0, pitch1, k));
                cam.ExtraOffset = new Vector3(0f, Mathf.Lerp(off0, off1, k), 0f);
                cam.ExtraRoll = Mathf.Lerp(roll0, roll1, k);
                if (flareIn && flare != null) flare.Fade = k;
                yield return null;
            }
        }

        IEnumerator FadeTo(float target, float dur)
        {
            float a0 = fade.color.a, t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                SetFade(Mathf.Lerp(a0, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur))));
                yield return null;
            }
            SetFade(target);
        }

        IEnumerator RampAmbience(float dur)
        {
            float t = 0f;
            while (t < dur && !leaving)
            {
                t += Time.deltaTime;
                ambience.Master = Mathf.Clamp01(t / dur);
                yield return null;
            }
        }

        /// <summary>O rolo de créditos, criado escondido: a música dele começa antes do rolo aparecer.</summary>
        CreditsRoll Credits()
        {
            if (credits == null)
            {
                credits = CreditsRoll.Create();
                credits.Completed += () => creditsDone = true;
            }
            return credits;
        }

        IEnumerator StartCreditsLater(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (leaving || (credits != null && credits.Running)) yield break;
            Credits().Begin();
        }

        // =====================================================================
        // Jogo
        // =====================================================================

        void Update()
        {
            if (running && !IsPaused && !leaving) sessionPlayTime += Time.unscaledDeltaTime;
            if (leaving) return;

            if (WrathInput.PausePressed)
            {
                if (creditsDone && !IsPaused) { StartCoroutine(Leave()); return; }
                if (!IsPaused) SetPaused(true);
                else if (!menu.Back()) SetPaused(false);
            }
            if (WrathInput.RestartPressed && IsPaused && !menu.InSubScreen) Restart();

            if (!IsPaused && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null
                && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            // rede de segurança: caiu por baixo do chão
            if (running && !wakingUp && player != null && valley != null)
            {
                Vector3 p = player.transform.position;
                if (p.y < valley.GroundHeight(p.x, p.z) - 25f || p.y < -120f)
                {
                    player.Motor.Teleport(valley.WakePoint + Vector3.up * 0.3f, Quaternion.Euler(0f, VistaYaw, 0f));
                    SetFade(1f);
                    StartCoroutine(FadeTo(0f, 0.8f));
                }
            }
        }

        /// <summary>Depois dos créditos: escurece, cala o vale e volta ao título.</summary>
        IEnumerator Leave()
        {
            leaving = true;
            WrathInput.GameplayEnabled = false;
            if (credits != null) credits.FadeOut();
            float a0 = fade.color.a, m0 = ambience.Master, t = 0f;
            const float Dur = 2.4f;
            while (t < Dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / Dur);
                SetFade(Mathf.Lerp(a0, 1f, k));
                ambience.Master = m0 * (1f - k);
                yield return null;
            }
            ambience.StopAll();
            yield return new WaitForSecondsRealtime(0.4f);
            ReturnToMenu();
        }

        // =====================================================================
        // IGameFlow
        // =====================================================================

        public void SetPaused(bool paused)
        {
            if (leaving) return;
            IsPaused = paused;
            TimeController.Paused = paused;
            WrathInput.GameplayEnabled = !paused && !wakingUp;
            AudioListener.pause = paused;
            menu.ShowPause(paused);
            SetCursorLocked(!paused);
            if (paused) FlushPlayTime();
            else GameSettings.Save();
        }

        /// <summary>Acorda de novo no vale.</summary>
        public void Restart() => LoadScene(SceneManager.GetActiveScene().path, SceneManager.GetActiveScene().buildIndex);

        public void ReturnToMenu()
        {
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

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
