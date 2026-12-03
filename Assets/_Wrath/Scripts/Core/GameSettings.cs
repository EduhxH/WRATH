using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Core
{
    /// <summary>
    /// Configurações do jogador (tela, iluminação, controles, áudio, jogo e dificuldade).
    /// Ficam em &lt;persistentDataPath&gt;/settings.json. Apply() aplica tudo no que estiver na cena.
    /// </summary>
    [Serializable]
    public class GameSettings
    {
        // ---- tela ----
        public int resolutionWidth;          // 0 = manter a atual
        public int resolutionHeight;
        public int windowMode = 1;           // 0 tela cheia exclusiva, 1 janela sem borda, 2 janela
        public bool vSync = true;
        public int fpsLimit;                 // 0 = sem limite
        public float fov = 105f;             // FOV horizontal
        public float renderScale = 0.5f;     // resolução interna (pixelado PS1)
        public bool pixelated = true;

        // ---- iluminação ----
        public float brightness;             // EV somado à exposição (-1..1)
        public float bloom = 1f;             // multiplicador do bloom (0..2)
        public int shadows = 2;              // 0 desligadas, 1 baixas, 2 altas
        public bool fog = true;
        public bool vignette = true;

        // ---- controles ----
        public float mouseSensitivity = 0.1f;
        public float gamepadSensitivity = 220f;
        public bool invertY;

        // ---- áudio (o jogo ainda não tem som: os valores já ficam salvos) ----
        public float masterVolume = 1f;
        public float musicVolume = 0.8f;
        public float sfxVolume = 1f;

        // ---- jogo ----
        public float screenShake = 1f;
        public float gore = 1f;
        public bool subtitles = true;
        public int difficulty = 1;

        public static readonly int[] FpsOptions = { 0, 30, 60, 120, 144, 165, 240 };
        public static readonly string[] WindowModes = { "FULLSCREEN", "BORDERLESS", "WINDOWED" };
        public static readonly string[] ShadowModes = { "OFF", "LOW", "HIGH" };

        static GameSettings current;
        static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");

        public static GameSettings Current
        {
            get
            {
                if (current == null) current = Load();
                return current;
            }
        }

        public static GameSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonUtility.FromJson<GameSettings>(File.ReadAllText(FilePath));
                    if (s != null) return s;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WRATH] settings.json inválido, usando o padrão: " + e.Message);
            }
            return new GameSettings();
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Current, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WRATH] não deu para salvar settings.json: " + e.Message);
            }
        }

        public static void ResetToDefaults()
        {
            // copia os valores padrão para o MESMO objeto (os menus guardam referência a ele)
            int diff = Current.difficulty;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new GameSettings()), current);
            current.difficulty = diff;
            Apply(true);
            Save();
        }

        // =====================================================================
        // Aplicar
        // =====================================================================

        /// <summary>Aplica as configurações. display = também muda resolução/modo de janela.</summary>
        public static void Apply(bool display = false)
        {
            var s = Current;
            if (display) ApplyDisplay();
            QualitySettings.vSyncCount = s.vSync ? 1 : 0;
            Application.targetFrameRate = s.fpsLimit > 0 ? s.fpsLimit : -1;

            WrathInput.MouseSensitivity = s.mouseSensitivity;
            WrathInput.GamepadLookSpeed = s.gamepadSensitivity;
            WrathInput.InvertY = s.invertY;

            AudioListener.volume = Mathf.Clamp01(s.masterVolume);
            GoreSystem.GoreMultiplier = 1.5f * Mathf.Max(0f, s.gore);
            PlayerCamera.ShakeScale = Mathf.Max(0f, s.screenShake);

            var p = WrathPlayer.Instance;
            if (p != null && p.Camera != null) p.Camera.horizontalFov = s.fov;

            var retro = UnityEngine.Object.FindAnyObjectByType<RetroRenderSettings>();
            if (retro != null) retro.ApplySettings(s.renderScale, s.pixelated, s.fog, s.shadows);
            ApplyLightShadows(s.shadows);
            ApplyPostFx(s);
        }

        public static void ApplyDisplay()
        {
            var s = Current;
            var mode = s.windowMode == 0 ? FullScreenMode.ExclusiveFullScreen : s.windowMode == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            int w = s.resolutionWidth > 0 ? s.resolutionWidth : Screen.currentResolution.width;
            int h = s.resolutionHeight > 0 ? s.resolutionHeight : Screen.currentResolution.height;
            if (Screen.width != w || Screen.height != h || Screen.fullScreenMode != mode)
                Screen.SetResolution(w, h, mode);
        }

        /// <summary>Resoluções disponíveis (sem repetir taxa de atualização), da maior para a menor.</summary>
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!list.Contains(v)) list.Add(v);
            }
            var cur = new Vector2Int(Screen.width, Screen.height);
            if (!list.Contains(cur)) list.Add(cur);
            list.Sort((a, b) => (b.x * b.y).CompareTo(a.x * a.y));
            return list;
        }

        // ---- sombras: guarda o tipo original de cada luz para poder voltar ----
        static readonly Dictionary<Light, LightShadows> OriginalShadows = new Dictionary<Light, LightShadows>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OriginalShadows.Clear();
            cachedProfile = null;
        }

        static void ApplyLightShadows(int mode)
        {
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!OriginalShadows.TryGetValue(l, out var original))
                {
                    original = l.shadows;
                    OriginalShadows[l] = original;
                }
                if (original == LightShadows.None) continue;
                l.shadows = mode == 0 ? LightShadows.None : mode == 1 ? LightShadows.Hard : original;
            }
        }

        // ---- pós-processamento: guarda os valores da cena e aplica por cima ----
        static VolumeProfile cachedProfile;
        static float baseBloom, baseExposure;
        static bool baseVignette;

        static void ApplyPostFx(GameSettings s)
        {
            Volume vol = null;
            foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.isGlobal) { vol = v; break; }
            if (vol == null || !Application.isPlaying) return;
            var prof = vol.profile;   // em Play Mode isto é uma cópia: não mexe no asset
            if (prof == null) return;
            if (prof != cachedProfile)
            {
                cachedProfile = prof;
                baseBloom = prof.TryGet(out Bloom b0) ? b0.intensity.value : 1f;
                baseExposure = prof.TryGet(out ColorAdjustments c0) ? c0.postExposure.value : 0f;
                baseVignette = prof.TryGet(out Vignette v0) && v0.active;
            }
            if (prof.TryGet(out Bloom bloom)) bloom.intensity.Override(baseBloom * Mathf.Max(0f, s.bloom));
            if (prof.TryGet(out ColorAdjustments color)) color.postExposure.Override(baseExposure + s.brightness);
            if (prof.TryGet(out Vignette vig)) vig.active = baseVignette && s.vignette;
        }
    }

    /// <summary>Níveis de dificuldade e os multiplicadores que cada sistema lê.</summary>
    public static class Difficulty
    {
        public static readonly string[] Names = { "PILGRIM", "PENITENT", "DAMNED", "WRATH" };
        public static readonly string[] Descriptions =
        {
            "For those who seek the story. Half damage taken, more healing, a slower angel.",
            "The intended pilgrimage. Adapt or die.",
            "Hell remembers you. More damage taken, less healing, a faster and tougher angel.",
            "Every sin is counted. Double damage, scarce healing, the angel at full fury.",
        };

        static readonly float[] DamageTakenTable = { 0.5f, 1f, 1.35f, 2f };
        static readonly float[] HealingTable = { 1.4f, 1f, 0.85f, 0.65f };
        static readonly float[] EnemyHealthTable = { 0.75f, 1f, 1.2f, 1.45f };
        static readonly float[] EnemySpeedTable = { 0.85f, 1f, 1.12f, 1.25f };
        static readonly float[] JudgementTimeTable = { 1.4f, 1f, 0.9f, 0.8f };

        public static int Level => Mathf.Clamp(GameSettings.Current.difficulty, 0, Names.Length - 1);
        public static string Name => Names[Level];
        /// <summary>Multiplica o dano que o jogador recebe dos inimigos.</summary>
        public static float DamageTaken => DamageTakenTable[Level];
        /// <summary>Multiplica a cura (sangue e parry).</summary>
        public static float Healing => HealingTable[Level];
        /// <summary>Multiplica a vida do chefe.</summary>
        public static float EnemyHealth => EnemyHealthTable[Level];
        /// <summary>Multiplica a velocidade dos ataques do chefe.</summary>
        public static float EnemySpeed => EnemySpeedTable[Level];
        /// <summary>Multiplica o tempo de carga do Julgamento Divino.</summary>
        public static float JudgementTime => JudgementTimeTable[Level];
    }
}
