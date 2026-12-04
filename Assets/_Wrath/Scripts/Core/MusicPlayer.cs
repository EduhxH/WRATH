using UnityEngine;

namespace Wrath.Core
{
    /// <summary>
    /// Música de fundo com troca suave (crossfade) entre faixas de Resources/Audio/music.
    /// MusicPlayer.Play("music_sad") / MusicPlayer.Stop(). O volume segue Configurações → Áudio → Música
    /// (o volume geral já vem do AudioListener). Um por cena: some junto com a cena.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        static MusicPlayer instance;

        readonly AudioSource[] sources = new AudioSource[2];
        readonly float[] targets = new float[2];
        int active;
        float fadeSpeed = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        static MusicPlayer Get()
        {
            if (instance != null) return instance;
            instance = new GameObject("[Music]").AddComponent<MusicPlayer>();
            return instance;
        }

        void Awake()
        {
            for (int i = 0; i < 2; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.loop = true;
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.volume = 0f;
                sources[i] = s;
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Toca a faixa (nome do arquivo em Resources/Audio/music, sem extensão). Se já estiver tocando, não reinicia.</summary>
        public static void Play(string track, float fadeSeconds = 1.5f)
        {
            var clip = Resources.Load<AudioClip>("Audio/music/" + track);
            if (clip == null)
            {
                Debug.LogWarning("[WRATH] Música não encontrada: Resources/Audio/music/" + track);
                return;
            }
            var m = Get();
            m.fadeSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
            if (m.sources[m.active].clip == clip && m.sources[m.active].isPlaying)
            {
                m.targets[m.active] = 1f;
                return;
            }
            m.targets[m.active] = 0f;
            m.active = 1 - m.active;
            var s = m.sources[m.active];
            s.clip = clip;
            s.volume = 0f;
            s.Play();
            m.targets[m.active] = 1f;
        }

        public static void Stop(float fadeSeconds = 1f)
        {
            if (instance == null) return;
            instance.fadeSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
            instance.targets[0] = instance.targets[1] = 0f;
        }

        void Update()
        {
            float music = Mathf.Clamp01(GameSettings.Current.musicVolume);
            for (int i = 0; i < 2; i++)
            {
                var s = sources[i];
                float v = Mathf.MoveTowards(s.volume, targets[i] * music, fadeSpeed * Time.unscaledDeltaTime);
                s.volume = v;
                if (v <= 0f && targets[i] <= 0f && s.isPlaying) s.Stop();
            }
        }
    }
}
