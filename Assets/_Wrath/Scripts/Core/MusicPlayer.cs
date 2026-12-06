using System.Collections;
using UnityEngine;
using Wrath.Enemies;

namespace Wrath.Core
{
    /// <summary>
    /// Música da demo com crossfade: menu → luta (fase 1) → fase 2 do anjo → vitória.
    /// Os clipes vêm de Resources/Audio/music/ pelo nome (troque os nomes no Inspector para testar outra ordem).
    /// Volume = GameSettings.musicVolume (lido a cada frame, então o slider do menu vale na hora);
    /// o master já é o AudioListener.volume. Na pausa a música abaixa, na morte some.
    /// Criado pelo GameDirector; ouve GameEvents (BossDefeated, PlayerDied) e a fase do boss.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        public const string Folder = "Audio/music/";

        public string menuTrack = "music_sad";
        public string fightTrack = "music_act2";           // Ato 2: música nossa (ArtSource/music/make_act2.py)
        public string phase2Track = "music_wrath";
        public string victoryTrack = "music_sad";
        [Tooltip("Segundos do crossfade entre faixas.")]
        public float fadeTime = 1.5f;
        [Range(0f, 1f)] public float pausedLevel = 0.35f;

        public static MusicPlayer Instance { get; private set; }

        readonly AudioSource[] sources = new AudioSource[2];
        readonly float[] weights = new float[2];
        int active;
        string current;
        float level = 1f, targetLevel = 1f;   // pausa / morte
        bool fighting;
        FallenAngelBoss boss;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public static MusicPlayer Create()
        {
            if (Instance != null) return Instance;
            return new GameObject("WRATH Music").AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < 2; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = true;
                s.spatialBlend = 0f;
                s.ignoreListenerPause = true;
                s.reverbZoneMix = 0f;   // sem o eco da arena
                s.volume = 0f;
                sources[i] = s;
            }
        }

        void OnEnable()
        {
            GameEvents.BossDefeated += OnBossDefeated;
            GameEvents.PlayerDied += OnPlayerDied;
        }

        void OnDisable()
        {
            GameEvents.BossDefeated -= OnBossDefeated;
            GameEvents.PlayerDied -= OnPlayerDied;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // API (GameDirector)
        // =====================================================================

        public void PlayMenu()
        {
            fighting = false;
            targetLevel = 1f;
            Play(menuTrack);
        }

        public void PlayFight(FallenAngelBoss b)
        {
            boss = b;
            fighting = true;
            targetLevel = 1f;
            Play(boss != null && boss.Phase >= 2 ? phase2Track : fightTrack);
            rise = 0f;   // a luta entra subindo: do silêncio ao volume cheio
        }

        [Tooltip("Segundos da música da luta subindo do silêncio ao volume cheio.")]
        public float riseTime = 4f;
        float rise = 1f;
        static AudioClip scratchClip;

        /// <summary>Fim do Ato 2: o disco pula, a agulha arranha e a música para seca.</summary>
        public void ScratchStop()
        {
            fighting = false;
            StartCoroutine(Scratch());
        }

        IEnumerator Scratch()
        {
            var s = sources[active];
            if (s.isPlaying)
            {
                for (int i = 0; i < 3; i++)   // disco pulando: o mesmo pedacinho três vezes
                {
                    float back = s.time;
                    yield return new WaitForSecondsRealtime(0.12f);
                    if (s.clip != null) s.time = Mathf.Clamp(back, 0f, s.clip.length - 0.01f);
                }
                var fx = gameObject.AddComponent<AudioSource>();
                fx.spatialBlend = 0f;
                fx.ignoreListenerPause = true;
                fx.PlayOneShot(ScratchClip(), Mathf.Clamp01(GameSettings.Current.musicVolume));
                float t = 0f;
                while (t < 0.42f)   // a agulha vai e volta
                {
                    t += Time.unscaledDeltaTime;
                    s.pitch = Mathf.Max(0.05f, 1f + 0.85f * Mathf.Sin(t * 2f * Mathf.PI * 7f));
                    yield return null;
                }
                t = 0f;
                while (t < 0.3f)   // freia até parar
                {
                    t += Time.unscaledDeltaTime;
                    s.pitch = Mathf.Lerp(1f, 0.05f, t / 0.3f);
                    yield return null;
                }
            }
            level = targetLevel = 0f;
            foreach (var src in sources) { src.Stop(); src.pitch = 1f; }
            current = null;
        }

        /// <summary>Arranhão de vinil sintetizado: ruído filtrado com a agulha indo e voltando.</summary>
        static AudioClip ScratchClip()
        {
            if (scratchClip != null) return scratchClip;
            const int Rate = 44100;
            int n = (int)(0.5f * Rate);
            var d = new float[n];
            var rng = new System.Random(7);
            float lp = 0f, ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float sweep = Mathf.Sin(t * 2f * Mathf.PI * 7f);
                float f = 300f + 2600f * Mathf.Abs(sweep);
                ph += f / Rate;
                float tone = (ph % 1f) * 2f - 1f;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += (noise - lp) * Mathf.Clamp01(f / Rate * 6f);
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((0.5f - t) / 0.08f);
                d[i] = (lp * 0.9f + tone * 0.25f) * env * (0.4f + 0.6f * Mathf.Abs(sweep));
            }
            scratchClip = AudioClip.Create("record_scratch", n, 1, Rate, false);
            scratchClip.SetData(d, 0);
            return scratchClip;
        }

        public void SetPaused(bool paused) => targetLevel = paused ? pausedLevel : 1f;

        /// <summary>Some aos poucos e fica em silêncio (Ato 2: o chão quebrando antes do Ato 3).</summary>
        public void FadeOut()
        {
            fighting = false;
            targetLevel = 0f;
        }

        /// <summary>Troca de faixa com crossfade. Mesma faixa = não reinicia.</summary>
        public void Play(string track)
        {
            if (string.IsNullOrEmpty(track) || track == current) return;
            var clip = Resources.Load<AudioClip>(Folder + track);
            if (clip == null)
            {
                Debug.LogWarning("[WRATH] música não encontrada: Resources/" + Folder + track);
                return;
            }
            current = track;
            active = 1 - active;
            var s = sources[active];
            s.clip = clip;
            s.time = 0f;
            s.Play();
        }

        // =====================================================================
        // Eventos
        // =====================================================================

        void OnBossDefeated(EnemyHealth b)
        {
            fighting = false;
            Play(victoryTrack);
        }

        void OnPlayerDied()
        {
            fighting = false;
            targetLevel = 0f;
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (fighting && boss != null && boss.Phase >= 2) Play(phase2Track);

            float dt = Time.unscaledDeltaTime;
            float step = fadeTime > 0f ? dt / fadeTime : 1f;
            level = Mathf.MoveTowards(level, targetLevel, step);
            rise = riseTime > 0f ? Mathf.MoveTowards(rise, 1f, dt / riseTime) : 1f;
            float music = Mathf.Clamp01(GameSettings.Current.musicVolume) * VoiceLines.Duck;   // abaixa quando alguém fala
            for (int i = 0; i < 2; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == active ? 1f : 0f, step);
                var s = sources[i];
                s.volume = weights[i] * level * music * (i == active ? rise * rise : 1f);
                if (i != active && weights[i] <= 0f && s.isPlaying) s.Stop();
            }
        }
    }
}
