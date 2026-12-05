using UnityEngine;
using Wrath.Core;

namespace Wrath.Act3
{
    /// <summary>
    /// Som da perseguição, reativo à distância do anjo (proximidade = 1 − gap/25) e ao perigo d:
    /// - música (music_industrial) com passa-baixa de 22 kHz até 900 Hz por d^1,2 e volume 0,8 → 0,55 (audição de túnel);
    /// - batimento cardíaco de 75 a 170 bpm, volume smoothstep(0,1; 0,8; d), com pulso na vinheta;
    /// - coro do anjo em 3D na posição dele, volume proximidade²;
    /// - vento (queda, abismo, velocidade), atrito do slide (volume v/20, pitch 0,8 + v/40), passos;
    /// - efeitos 3D num pool (ronco, estouro, estilhaço, vidro, grito).
    /// Música × musicVolume e efeitos × sfxVolume das Configurações; o volume geral fica no AudioListener.
    /// </summary>
    public class ChaseAudio : MonoBehaviour
    {
        public static ChaseAudio Instance { get; private set; }

        /// <summary>Vento extra (0..1): queda de entrada e abismo.</summary>
        public float WindLevel { get; set; }
        /// <summary>Multiplicador da música (fade no fim).</summary>
        public float MusicLevel { get; set; } = 1f;

        AudioSource music, wind, slide, choir, oneShot;
        AudioLowPassFilter musicLowPass;
        readonly AudioSource[] pool = new AudioSource[10];
        int nextSource;
        ChaseRunner runner;
        BossPursuitAI angel;
        ChaseAtmosphere atmosphere;
        float heartTimer;
        float slideLevel;
        bool stepLeft;
        AudioClip thunderNear, thunderFar;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        // × VoiceLines.Duck: tudo abaixa enquanto o Anjo fala
        static float Sfx => Mathf.Clamp01(GameSettings.Current.sfxVolume) * VoiceLines.Duck;
        static float Music => Mathf.Clamp01(GameSettings.Current.musicVolume) * VoiceLines.Duck;

        public void Init(ChaseRunner r, BossPursuitAI a, ChaseAtmosphere atmos)
        {
            Instance = this;
            runner = r;
            angel = a;
            atmosphere = atmos;

            music = Source("Music", null, true);
            music.clip = Resources.Load<AudioClip>("Audio/music/music_industrial");
            musicLowPass = music.gameObject.AddComponent<AudioLowPassFilter>();
            musicLowPass.cutoffFrequency = 22000f;
            wind = Source("Wind", ChaseSynth.Wind, true);
            slide = Source("Slide", ChaseSynth.SlideLoop, true);
            oneShot = Source("OneShot2D", null, false);
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = Source("Sfx3D_" + i, null, false);
                pool[i].spatialBlend = 1f;
                pool[i].rolloffMode = AudioRolloffMode.Linear;
                pool[i].minDistance = 2f;
                pool[i].maxDistance = 55f;
                pool[i].dopplerLevel = 0f;
            }
            if (a != null)
            {
                var go = new GameObject("AngelChoir");
                go.transform.SetParent(a.transform, false);
                choir = go.AddComponent<AudioSource>();
                choir.clip = ChaseSynth.Choir;
                choir.loop = true;
                choir.playOnAwake = false;
                choir.spatialBlend = 1f;
                choir.rolloffMode = AudioRolloffMode.Linear;
                choir.minDistance = 4f;
                choir.maxDistance = 45f;
                choir.dopplerLevel = 0f;
                choir.volume = 0f;
                choir.Play();
            }
            wind.volume = 0f;
            wind.Play();
            slide.volume = 0f;
            slide.Play();
            thunderNear = Resources.Load<AudioClip>("Audio/ambience/thunder_near_01");
            thunderFar = Resources.Load<AudioClip>("Audio/ambience/thunder_far_01");

            if (r != null)
            {
                r.Footstep += OnFootstep;
                r.Stumbled += OnStumbled;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (runner != null)
            {
                runner.Footstep -= OnFootstep;
                runner.Stumbled -= OnStumbled;
            }
        }

        AudioSource Source(string name, AudioClip clip, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        public void StartMusic()
        {
            if (music != null && music.clip != null && !music.isPlaying) music.Play();
        }

        // =====================================================================
        // API estática (sem instância: não faz nada)
        // =====================================================================

        public static void At(ChaseSfx s, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (Instance != null) Instance.PlayAt(ChaseSynth.Get(s), pos, volume, pitch);
        }

        public static void Play2D(ChaseSfx s, float volume = 1f, float pitch = 1f)
        {
            if (Instance == null || Instance.oneShot == null) return;
            var src = Instance.oneShot;
            src.pitch = 1f;
            // PlayOneShot não muda o pitch por chamada: usa uma fonte do pool sem espacialização
            if (Mathf.Abs(pitch - 1f) > 0.01f) Instance.PlayAt(ChaseSynth.Get(s), Vector3.zero, volume, pitch, true);
            else src.PlayOneShot(ChaseSynth.Get(s), Mathf.Clamp01(volume) * Sfx);
        }

        /// <summary>Trovão (arquivo do jogo): pouso do anjo, porta EXIT.</summary>
        public static void Thunder(bool near, float volume)
        {
            if (Instance == null) return;
            var clip = near ? Instance.thunderNear : Instance.thunderFar;
            if (clip != null) Instance.oneShot.PlayOneShot(clip, Mathf.Clamp01(volume) * Sfx);
        }

        void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch, bool flat = false)
        {
            if (clip == null) return;
            var src = pool[nextSource];
            nextSource = (nextSource + 1) % pool.Length;
            src.Stop();
            src.spatialBlend = flat ? 0f : 1f;
            src.transform.position = pos;
            src.clip = clip;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(volume) * Sfx;
            src.Play();
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            float dt = Time.deltaTime;
            float d = runner != null ? runner.Danger : 0f;
            float sfx = Sfx;

            if (musicLowPass != null) musicLowPass.cutoffFrequency = Mathf.Lerp(22000f, 900f, Mathf.Pow(d, 1.2f));
            if (music != null) music.volume = Mathf.Lerp(0.8f, 0.55f, d) * Music * Mathf.Clamp01(MusicLevel);

            // batimento cardíaco
            if (dt > 0f && d > 0.1f && runner != null && !runner.Health.IsDead)
            {
                heartTimer -= dt;
                if (heartTimer <= 0f)
                {
                    float bpm = Mathf.Lerp(75f, 170f, d);
                    heartTimer = 60f / bpm;
                    float x = Mathf.Clamp01((d - 0.1f) / 0.7f);
                    float vol = x * x * (3f - 2f * x);
                    oneShot.PlayOneShot(ChaseSynth.Get(ChaseSfx.Heartbeat), vol * sfx);
                    if (atmosphere != null) atmosphere.HeartBeat(vol);
                }
            }

            // coro do anjo
            if (choir != null)
            {
                float c = angel != null ? angel.Closeness : 0f;
                choir.volume = (angel != null && angel.Visible ? 0.25f + 0.75f * c * c : 0f) * sfx;
            }

            // atrito do slide
            float v = runner != null ? Mathf.Max(0f, runner.ForwardSpeed) : 0f;
            bool sliding = runner != null && runner.Motor.IsSliding && runner.Motor.IsGrounded;
            slideLevel = Mathf.MoveTowards(slideLevel, sliding ? Mathf.Clamp01(v / 20f) : 0f, Time.unscaledDeltaTime * 8f);
            if (slide != null)
            {
                slide.volume = slideLevel * 0.7f * sfx;
                slide.pitch = 0.8f + v / 40f;
            }

            // vento: queda/abismo + um pouco pela velocidade
            if (wind != null)
            {
                float speedWind = 0.12f * Mathf.Clamp01(v / 18f);
                wind.volume = Mathf.Max(WindLevel, speedWind) * sfx;
                wind.pitch = 0.85f + 0.3f * Mathf.Max(WindLevel, v / 18f);
            }
        }

        void OnFootstep(float intensity)
        {
            stepLeft = !stepLeft;
            PlayAt(ChaseSynth.Get(ChaseSfx.Step), Vector3.zero, 0.2f + 0.25f * intensity, (stepLeft ? 0.95f : 1.05f) * Random.Range(0.94f, 1.06f), true);
        }

        void OnStumbled(SummonedObstacle o, bool doomed)
        {
            if (doomed) Thunder(true, 0.8f);
        }
    }
}
