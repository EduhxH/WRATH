using UnityEngine;
using Wrath.Core;

namespace Wrath.Act4
{
    /// <summary>
    /// Som do Ato 4:
    /// - loops com nível ajustável (suavizado): vento do abismo, zumbido do núcleo do Colosso (3D, preso ao peito),
    ///   tremor, fundo de acorde e o brilho da bússola de luz;
    /// - efeitos 3D num pool (At) e 2D (Play2D);
    /// - as notas de sino da montagem (Chime), com limite de ~18 notas por segundo e corte por distância,
    ///   para a onda de dominó soar como um arpejo e não como ruído;
    /// - filtro em TODO o som (passa-baixa + distorção no AudioListener) para o buraco negro afundar o mundo até o silêncio.
    /// Efeitos × sfxVolume das Configurações (o volume geral fica no AudioListener). Na pausa tudo congela
    /// (AudioListener.pause, como no resto do jogo). MasterLevel apaga tudo no fim.
    /// </summary>
    public class AbyssAudio : MonoBehaviour
    {
        public static AbyssAudio Instance { get; private set; }

        /// <summary>Vento do abismo (0..1).</summary>
        public float WindLevel { get; set; } = 0.25f;
        public float WindPitch { get; set; } = 1f;
        /// <summary>Zumbido do núcleo do Colosso (3D).</summary>
        public float HumLevel { get; set; }
        public float HumPitch { get; set; } = 1f;
        /// <summary>Tremor do Colosso (2D: sente-se no corpo).</summary>
        public float RumbleLevel { get; set; }
        /// <summary>Acorde de fundo (intro e fim, quando a música cala).</summary>
        public float DroneLevel { get; set; }
        /// <summary>Brilho da bússola de luz da espada.</summary>
        public float BeamLevel { get; set; }
        public float BeamPitch { get; set; } = 1f;
        /// <summary>Multiplica tudo deste componente (o buraco negro leva ao silêncio).</summary>
        public float MasterLevel { get; set; } = 1f;

        AudioSource wind, hum, rumble, drone, beam;
        readonly AudioSource[] pool = new AudioSource[14];
        readonly AudioSource[] chimePool = new AudioSource[10];
        int nextSource, nextChime;
        float chimeTokens = ChimeBurst;
        float sWind, sHum, sRumble, sDrone, sBeam;
        Transform listener;
        float listenerSearch;
        AudioLowPassFilter lowPass;
        AudioDistortionFilter distortion;

        const float ChimeRate = 18f;
        const float ChimeBurst = 4f;
        const float ChimeMaxDistance = 75f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        static float SfxVolume => Mathf.Clamp01(GameSettings.Current.sfxVolume) * VoiceLines.Duck;   // abaixa quando o Colosso fala

        public static AbyssAudio Create(Transform parent = null)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("[AbyssAudio]");
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<AbyssAudio>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            AbyssSynth.Warmup(false);

            wind = LoopSource("Wind", AbyssSynth.WindLoop);
            rumble = LoopSource("Rumble", AbyssSynth.RumbleLoop);
            drone = LoopSource("Drone", AbyssSynth.DroneLoop);
            beam = LoopSource("Beam", AbyssSynth.BeamLoop);
            hum = LoopSource("Hum", AbyssSynth.HumLoop);
            hum.spatialBlend = 1f;
            hum.rolloffMode = AudioRolloffMode.Linear;
            hum.minDistance = 14f;
            hum.maxDistance = 260f;
            hum.dopplerLevel = 0f;

            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = Source("Sfx3D_" + i, null, false);
                pool[i].spatialBlend = 1f;
                pool[i].rolloffMode = AudioRolloffMode.Linear;
                pool[i].dopplerLevel = 0f;
            }
            for (int i = 0; i < chimePool.Length; i++)
            {
                // um pouco 2D: a onda distante ainda se ouve de leve, como o eco de um salão
                chimePool[i] = Source("Chime_" + i, null, false);
                chimePool[i].spatialBlend = 0.8f;
                chimePool[i].rolloffMode = AudioRolloffMode.Linear;
                chimePool[i].minDistance = 5f;
                chimePool[i].maxDistance = ChimeMaxDistance;
                chimePool[i].dopplerLevel = 0f;
            }
        }

        void OnDestroy()
        {
            ClearListenerFilter();
            if (Instance == this) Instance = null;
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

        AudioSource LoopSource(string name, AudioClip clip)
        {
            var s = Source(name, clip, true);
            s.volume = 0f;
            s.Play();
            return s;
        }

        /// <summary>Prende o zumbido 3D ao núcleo do Colosso.</summary>
        public void AttachHum(Transform target)
        {
            if (hum == null) return;
            hum.transform.SetParent(target != null ? target : transform, false);
            hum.transform.localPosition = Vector3.zero;
        }

        // =====================================================================
        // API estática (sem instância: não faz nada)
        // =====================================================================

        /// <summary>Efeito 3D. maxDistance: até onde se ouve (o Colosso é grande: rugidos e asas vão longe).</summary>
        public static void At(AbyssSfx s, Vector3 pos, float volume = 1f, float pitch = 1f, float maxDistance = 90f)
        {
            if (Instance != null) Instance.PlayAt(AbyssSynth.Get(s), pos, volume, pitch, maxDistance, false);
        }

        public static void Play2D(AbyssSfx s, float volume = 1f, float pitch = 1f)
        {
            if (Instance != null) Instance.PlayAt(AbyssSynth.Get(s), Vector3.zero, volume, pitch, 10f, true);
        }

        /// <summary>Nota de sino da montagem (0..9). Ignorada se longe demais ou se já tocaram notas demais agora.</summary>
        public static void Chime(Vector3 pos, int note, float volume)
        {
            if (Instance != null) Instance.PlayChime(pos, note, volume);
        }

        void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch, float maxDistance, bool flat)
        {
            if (clip == null) return;
            var src = pool[nextSource];
            nextSource = (nextSource + 1) % pool.Length;
            src.Stop();
            src.spatialBlend = flat ? 0f : 1f;
            src.minDistance = Mathf.Max(1f, maxDistance * 0.08f);
            src.maxDistance = Mathf.Max(src.minDistance + 1f, maxDistance);
            src.transform.position = pos;
            src.clip = clip;
            src.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            src.volume = Mathf.Clamp01(volume) * SfxVolume * Mathf.Clamp01(MasterLevel);
            src.Play();
        }

        void PlayChime(Vector3 pos, int note, float volume)
        {
            if (chimeTokens < 1f) return;
            var lis = Listener();
            if (lis != null && (pos - lis.position).sqrMagnitude > ChimeMaxDistance * ChimeMaxDistance) return;
            chimeTokens -= 1f;
            var src = chimePool[nextChime];
            nextChime = (nextChime + 1) % chimePool.Length;
            src.Stop();
            src.transform.position = pos;
            src.clip = AbyssSynth.Chime(note);
            src.pitch = 1f;
            src.volume = Mathf.Clamp01(volume) * SfxVolume * Mathf.Clamp01(MasterLevel);
            src.Play();
        }

        Transform Listener()
        {
            if (listener != null) return listener;
            if (Time.unscaledTime < listenerSearch) return null;
            listenerSearch = Time.unscaledTime + 1f;
            var l = FindAnyObjectByType<AudioListener>();
            listener = l != null ? l.transform : null;
            return listener;
        }

        // =====================================================================
        // Filtro do buraco negro
        // =====================================================================

        /// <summary>Passa-baixa (Hz) e distorção (0..1) em todo o som do jogo (filtros no objeto do AudioListener).</summary>
        public void SetListenerFilter(float cutoff, float distortionLevel)
        {
            var lis = Listener();
            if (lis == null) return;
            if (lowPass == null && !lis.TryGetComponent(out lowPass)) lowPass = lis.gameObject.AddComponent<AudioLowPassFilter>();
            if (distortion == null && !lis.TryGetComponent(out distortion)) distortion = lis.gameObject.AddComponent<AudioDistortionFilter>();
            lowPass.cutoffFrequency = Mathf.Clamp(cutoff, 10f, 22000f);
            lowPass.lowpassResonanceQ = 1.3f;
            distortion.distortionLevel = Mathf.Clamp01(distortionLevel);
        }

        public void ClearListenerFilter()
        {
            if (lowPass != null) Destroy(lowPass);
            if (distortion != null) Destroy(distortion);
            lowPass = null;
            distortion = null;
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float vol = SfxVolume * Mathf.Clamp01(MasterLevel);
            chimeTokens = Mathf.Min(ChimeBurst, chimeTokens + dt * ChimeRate);

            sWind = Mathf.MoveTowards(sWind, Mathf.Clamp01(WindLevel), dt * 1.2f);
            sHum = Mathf.MoveTowards(sHum, Mathf.Clamp01(HumLevel), dt * 0.8f);
            sRumble = Mathf.MoveTowards(sRumble, Mathf.Clamp01(RumbleLevel), dt * 3f);
            sDrone = Mathf.MoveTowards(sDrone, Mathf.Clamp01(DroneLevel), dt * 0.35f);
            sBeam = Mathf.MoveTowards(sBeam, Mathf.Clamp01(BeamLevel), dt * 3f);

            Set(wind, sWind * 0.75f * vol, WindPitch);
            Set(hum, sHum * 0.9f * vol, HumPitch);
            Set(rumble, sRumble * 0.85f * vol, 1f);
            Set(drone, sDrone * 0.35f * vol, 1f);
            Set(beam, sBeam * 0.4f * vol, BeamPitch);
        }

        static void Set(AudioSource s, float volume, float pitch)
        {
            if (s == null) return;
            s.volume = volume;
            s.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
        }
    }
}
