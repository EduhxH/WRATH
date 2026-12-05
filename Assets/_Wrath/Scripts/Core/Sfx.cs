using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Wrath.Core
{
    /// <summary>Um som tocando no Sfx (para parar depois). default = nenhum.</summary>
    public struct SfxHandle
    {
        internal int voice;
        internal int id;
        public bool IsValid => id != 0;
    }

    /// <summary>
    /// Efeitos sonoros. Os clipes vêm de Resources/Audio/&lt;categoria&gt;/ pelo nome SEM o número da variação:
    /// Sfx.Play("player/footstep", pos) sorteia entre footstep_01..04 sem repetir a última; o nome completo
    /// ("weapons/sword_swing_02") toca exatamente aquela variação.
    /// Um pool de AudioSources toca tudo: no mundo em 3D (Play) e os sons do jogador/UI em 2D (Play2D).
    /// Volume final = volume pedido × Mix (tabela abaixo) × GameSettings.sfxVolume (o master é o AudioListener).
    /// Na pausa os sons do jogo congelam (AudioListener.pause); UI, ambiente e música continuam (ignorePause).
    /// fitTo: pula o começo do clipe para ele TERMINAR em fitTo segundos (avisos que crescem até o golpe).
    /// Criado sob demanda: não precisa estar na cena. Os arquivos são gerados por ArtSource/sfx/make_game_sfx.py.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public const string Folder = "Audio/";
        const int VoiceCount = 28;   // o projeto tem 32 vozes reais: sobram vozes para a música e os loops presos a objetos

        /// <summary>Mixagem: volume base de cada som (1 = como está no arquivo). Ajuste o equilíbrio aqui, não nas chamadas.</summary>
        static readonly Dictionary<string, float> Mix = new Dictionary<string, float>
        {
            { "player/footstep", 0.3f }, { "player/jump", 0.45f }, { "player/land", 0.7f }, { "player/wall_jump", 0.6f },
            { "player/dash", 0.6f }, { "player/slide_loop", 0.4f }, { "player/slam_impact", 0.9f }, { "player/hurt", 0.8f },
            { "player/heal", 0.45f }, { "player/death", 1f }, { "player/heartbeat_loop", 0.8f },
            { "player/parry_deflect", 0.9f }, { "player/parry_punch", 0.8f }, { "player/parry_stun", 0.6f },

            { "weapons/sword_swing", 0.6f }, { "weapons/sword_hit_flesh", 0.8f }, { "weapons/sword_cut_projectile", 0.6f },
            { "weapons/sword_thrust_charge", 0.55f }, { "weapons/sword_thrust_release", 0.8f }, { "weapons/sword_radiant_wave", 0.8f },
            { "weapons/shotgun_fire", 0.9f }, { "weapons/nailgun_fire", 0.4f }, { "weapons/rocket_fire", 0.8f },
            { "weapons/rocket_flight_loop", 0.5f }, { "weapons/explosion", 1f },
            { "weapons/impact_stone", 0.35f }, { "weapons/impact_flesh", 0.55f },
            { "weapons/sword_draw", 0.5f }, { "weapons/shotgun_draw", 0.6f }, { "weapons/nailgun_draw", 0.5f }, { "weapons/rocket_draw", 0.6f },

            { "enemies/husk_growl", 0.6f }, { "enemies/husk_windup", 0.9f }, { "enemies/husk_lunge", 0.7f }, { "enemies/husk_death", 0.8f },

            { "boss/angel_voice", 0.8f }, { "boss/angel_feather_volley", 0.6f }, { "boss/angel_pillar_charge", 0.6f },
            { "boss/angel_pillar_mark", 0.45f }, { "boss/angel_pillar_strike", 0.75f }, { "boss/angel_dash_aim", 0.8f },
            { "boss/angel_dash_charge", 0.7f }, { "boss/angel_dash_fire", 0.8f }, { "boss/angel_sword_swing", 0.8f },
            { "boss/angel_shockwave", 0.9f }, { "boss/angel_halo_nova_charge", 0.7f }, { "boss/angel_halo_nova", 0.9f },
            { "boss/angel_judgement_charge", 0.85f }, { "boss/angel_judgement_shatter", 0.8f }, { "boss/angel_judgement_blast", 1f },
            { "boss/angel_summon", 0.8f }, { "boss/angel_teleport", 0.6f }, { "boss/angel_halo_cracks", 1f }, { "boss/angel_death", 1f },

            { "gore/blood_spray", 0.45f }, { "gore/gib_burst", 0.8f }, { "gore/gib_bounce", 0.35f },

            { "ui/ui_hitmarker", 0.35f }, { "ui/ui_kill", 0.6f }, { "ui/ui_rank_up", 0.55f }, { "ui/ui_adapted", 0.7f },
            { "ui/ui_title_card", 0.7f }, { "ui/ui_pause", 0.5f }, { "ui/ui_death_screen", 0.8f },

            { "ambience/limbo_ambience", 0.35f }, { "ambience/fire_crackle", 0.5f },
            { "ambience/thunder_near", 0.7f }, { "ambience/thunder_far", 0.5f },
        };

        class Voice
        {
            public AudioSource src;
            public string key;           // chave sem número (Mix e limite de instâncias)
            public int id;
            public bool active, waiting;
            public float startTime;      // tempo real (unscaled) em que começa / começou
            public float startAt;        // posição inicial no clipe (fitTo)
            public float volume;         // pedido × Mix
            public bool isVoice;         // fala (voice/...): não abaixa no ducking
            public float fade = 1f, fadeSpeed;
            public bool stopping;
            public Transform follow;
            public bool hasFollow;
            public int priority;
        }

        static Sfx instance;
        static bool quitting;
        static int nextId = 1;
        static readonly Dictionary<string, AudioClip[]> Groups = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, AudioClip> Exact = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> Missing = new HashSet<string>();
        static readonly Dictionary<string, int> LastPick = new Dictionary<string, int>();
        static readonly Dictionary<string, float> LastPlay = new Dictionary<string, float>();
        static readonly Regex Variation = new Regex(@"_\d+$");

        readonly Voice[] voices = new Voice[VoiceCount];
        readonly List<AudioSource> attached = new List<AudioSource>();
        readonly List<float> attachedVolume = new List<float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            quitting = false;
            nextId = 1;
            Groups.Clear(); Exact.Clear(); Missing.Clear(); LastPick.Clear(); LastPlay.Clear();
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
        }

        static void OnQuit() => quitting = true;

        static float Volume => Mathf.Clamp01(GameSettings.Current.sfxVolume);

        static Sfx Get()
        {
            if (instance == null)
            {
                if (quitting || !Application.isPlaying) return null;
                instance = new GameObject("[WRATH SFX]").AddComponent<Sfx>();
            }
            return instance;
        }

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.dopplerLevel = 0f;   // dash a 50 m/s distorceria tudo
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                voices[i] = new Voice { src = s };
            }
            AudioListener.pause = false;
        }

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            AudioListener.pause = false;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>
        /// Toca um som no mundo. range = distância máxima (atenuação logarítmica); spatial 0 = 2D, 1 = 3D;
        /// follow = acompanha um objeto; fitTo = termina em fitTo segundos; maxInstances = cópias simultâneas do mesmo som
        /// (a mais antiga é cortada); minInterval = ignora o mesmo som repetido mais rápido que isso.
        /// </summary>
        public static SfxHandle Play(string key, Vector3 position, float volume = 1f, float pitch = 1f, float range = 35f,
            float spatial = 1f, Transform follow = null, float delay = 0f, float fitTo = 0f, bool loop = false,
            float pitchJitter = 0.04f, int maxInstances = 4, int priority = 128, bool ignorePause = false, float minInterval = 0.03f)
        {
            var sfx = Get();
            if (sfx == null || string.IsNullOrEmpty(key)) return default;
            var clip = Pick(key, out string mixKey);
            if (clip == null) return default;

            float now = Time.unscaledTime;
            if (minInterval > 0f && LastPlay.TryGetValue(key, out float last) && now - last < minInterval) return default;
            LastPlay[key] = now;

            int index = sfx.Acquire(mixKey, maxInstances, priority);
            if (index < 0) return default;
            var v = sfx.voices[index];
            var s = v.src;
            s.Stop();

            pitch = Mathf.Clamp(pitch * (1f + Random.Range(-pitchJitter, pitchJitter)), 0.1f, 3f);
            float startAt = 0f;
            if (fitTo > 0f)
            {
                float playable = clip.length / pitch;
                if (fitTo < playable) startAt = clip.length - fitTo * pitch;
                else delay += fitTo - playable;
            }

            s.clip = clip;
            s.loop = loop;
            s.pitch = pitch;
            s.spatialBlend = Mathf.Clamp01(spatial);
            s.minDistance = Mathf.Max(1f, range * 0.12f);
            s.maxDistance = Mathf.Max(s.minDistance + 1f, range);
            s.priority = Mathf.Clamp(priority, 0, 256);
            s.ignoreListenerPause = ignorePause || key.StartsWith("ui/");
            s.reverbZoneMix = IsDry(mixKey) ? 0f : 1f;
            s.transform.position = follow != null ? follow.position : position;

            v.key = mixKey;
            v.isVoice = mixKey.StartsWith("voice/");
            v.id = nextId++;
            v.active = true;
            v.volume = Mathf.Max(0f, volume) * MixOf(mixKey);
            v.fade = 1f;
            v.fadeSpeed = 0f;
            v.stopping = false;
            v.follow = follow;
            v.hasFollow = follow != null;
            v.priority = priority;
            v.startAt = Mathf.Clamp(startAt, 0f, Mathf.Max(0f, clip.length - 0.02f));
            v.startTime = now + Mathf.Max(0f, delay);
            v.waiting = delay > 0f;
            s.volume = v.volume * Volume * (v.isVoice ? 1f : VoiceLines.Duck);
            if (!v.waiting) Begin(v);
            return new SfxHandle { voice = index, id = v.id };
        }

        /// <summary>Som sem posição (do próprio jogador, da UI, ambiente).</summary>
        public static SfxHandle Play2D(string key, float volume = 1f, float pitch = 1f, float delay = 0f, float fitTo = 0f,
            bool loop = false, float pitchJitter = 0.03f, int maxInstances = 3, int priority = 64, bool ignorePause = false, float minInterval = 0.03f)
            => Play(key, Vector3.zero, volume, pitch, 10f, 0f, null, delay, fitTo, loop, pitchJitter, maxInstances, priority, ignorePause, minInterval);

        /// <summary>Para um som (com fade curto). Seguro com handle vazio ou de um som que já acabou.</summary>
        public static void Stop(SfxHandle h, float fade = 0.08f)
        {
            if (instance == null || !h.IsValid) return;
            var v = instance.voices[h.voice];
            if (!v.active || v.id != h.id) return;
            if (fade <= 0f || v.waiting) { v.src.Stop(); Release(v); return; }
            v.stopping = true;
            v.fadeSpeed = 1f / fade;
        }

        /// <summary>Muda o volume (antes do Mix) e o pitch de um som tocando. Ex.: o coração bate mais forte e rápido com menos vida.</summary>
        public static void Set(SfxHandle h, float volume, float pitch)
        {
            if (instance == null || !h.IsValid) return;
            var v = instance.voices[h.voice];
            if (!v.active || v.id != h.id) return;
            v.volume = Mathf.Max(0f, volume) * MixOf(v.key);
            v.src.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
        }

        public static bool IsPlaying(SfxHandle h)
        {
            if (instance == null || !h.IsValid) return false;
            var v = instance.voices[h.voice];
            return v.active && v.id == h.id && !v.stopping;
        }

        /// <summary>Loop 3D preso a um objeto, que some junto com ele (fogo dos braseiros, motor do foguete).</summary>
        public static AudioSource Attach(GameObject target, string key, float volume = 1f, float range = 20f, bool randomStart = true)
        {
            var sfx = Get();
            if (sfx == null || target == null) return null;
            var clip = Pick(key, out string mixKey);
            if (clip == null) return null;
            var s = target.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = Mathf.Max(1f, range * 0.12f);
            s.maxDistance = Mathf.Max(s.minDistance + 1f, range);
            s.priority = 160;
            float vol = Mathf.Max(0f, volume) * MixOf(mixKey);
            s.volume = vol * Volume;
            s.Play();
            if (randomStart) s.time = Random.Range(0f, clip.length * 0.9f);
            sfx.attached.Add(s);
            sfx.attachedVolume.Add(vol);
            return s;
        }

        // =====================================================================
        // Pool
        // =====================================================================

        static void Begin(Voice v)
        {
            v.waiting = false;
            v.src.Play();
            if (v.startAt > 0f) v.src.time = v.startAt;
        }

        static void Release(Voice v)
        {
            v.active = false;
            v.waiting = false;
            v.stopping = false;
            v.follow = null;
            v.hasFollow = false;
        }

        /// <summary>Escolhe uma voz: respeita o limite do mesmo som, depois usa uma livre, depois rouba a menos importante.</summary>
        int Acquire(string key, int maxInstances, int priority)
        {
            if (maxInstances > 0)
            {
                int count = 0, oldest = -1;
                float oldestT = float.MaxValue;
                for (int i = 0; i < VoiceCount; i++)
                {
                    var v = voices[i];
                    if (!v.active || v.key != key) continue;
                    count++;
                    if (v.startTime < oldestT) { oldestT = v.startTime; oldest = i; }
                }
                if (count >= maxInstances) return oldest;
            }

            int steal = -1, stealPri = -1;
            float stealT = float.MaxValue;
            for (int i = 0; i < VoiceCount; i++)
            {
                var v = voices[i];
                if (!v.active) return i;
                if (v.src.loop) continue;   // loops (slide, ambiente) não são roubados
                if (v.priority > stealPri || (v.priority == stealPri && v.startTime < stealT))
                {
                    stealPri = v.priority;
                    stealT = v.startTime;
                    steal = i;
                }
            }
            return steal >= 0 && stealPri >= priority ? steal : -1;
        }

        void Update()
        {
            bool paused = TimeController.Paused;
            if (AudioListener.pause != paused) AudioListener.pause = paused;

            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime, master = Volume, duck = VoiceLines.Duck;
            for (int i = 0; i < VoiceCount; i++)
            {
                var v = voices[i];
                if (!v.active) continue;
                var s = v.src;
                if (v.waiting)
                {
                    if (now < v.startTime) continue;
                    Begin(v);
                }
                else if (!s.isPlaying && !(paused && !s.ignoreListenerPause))
                {
                    Release(v);
                    continue;
                }
                if (v.stopping)
                {
                    v.fade = Mathf.MoveTowards(v.fade, 0f, v.fadeSpeed * dt);
                    if (v.fade <= 0f) { s.Stop(); Release(v); continue; }
                }
                s.volume = v.volume * v.fade * master * (v.isVoice ? 1f : duck);
            }

            for (int i = attached.Count - 1; i >= 0; i--)
            {
                if (attached[i] == null) { attached.RemoveAt(i); attachedVolume.RemoveAt(i); continue; }
                attached[i].volume = attachedVolume[i] * master * duck;
            }
        }

        void LateUpdate()
        {
            for (int i = 0; i < VoiceCount; i++)
            {
                var v = voices[i];
                if (!v.active || !v.hasFollow) continue;
                if (v.follow != null) v.src.transform.position = v.follow.position;
                else if (v.src.loop) { v.src.Stop(); Release(v); }
                else v.hasFollow = false;   // o objeto sumiu: o som termina onde estava
            }
        }

        // =====================================================================
        // Clipes
        // =====================================================================

        static float MixOf(string key) => Mix.TryGetValue(key, out float m) ? m : 1f;

        /// <summary>Sons sem o eco da arena (AudioReverbZone): UI, ambiente e falas (já têm eco próprio) e o que soa "dentro da cabeça".</summary>
        static bool IsDry(string key) => key.StartsWith("ui/") || key.StartsWith("ambience/") || key.StartsWith("voice/") || key == "player/heartbeat_loop";

        static AudioClip Pick(string key, out string mixKey)
        {
            mixKey = Variation.Replace(key, "");
            if (Missing.Contains(key)) return null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (Groups.TryGetValue(key, out var group) && group.Length > 0 && group[0] != null) return Choose(key, group);
                if (Exact.TryGetValue(key, out var clip) && clip != null) return clip;
                if (attempt == 0) LoadFolder(key);
            }
            Missing.Add(key);
            Debug.LogWarning("[WRATH] som não encontrado: Resources/" + Folder + key + "(_01, _02...)");
            return null;
        }

        /// <summary>Carrega a pasta da categoria e agrupa as variações (nome sem o _NN do fim).</summary>
        static void LoadFolder(string key)
        {
            int slash = key.LastIndexOf('/');
            if (slash <= 0) return;
            string folder = key.Substring(0, slash);
            var temp = new Dictionary<string, List<AudioClip>>();
            foreach (var c in Resources.LoadAll<AudioClip>(Folder + folder))
            {
                string full = folder + "/" + c.name;
                Exact[full] = c;
                string group = Variation.Replace(full, "");
                if (!temp.TryGetValue(group, out var list)) temp[group] = list = new List<AudioClip>();
                list.Add(c);
            }
            foreach (var kv in temp)
            {
                kv.Value.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                Groups[kv.Key] = kv.Value.ToArray();
            }
        }

        static AudioClip Choose(string key, AudioClip[] group)
        {
            if (group.Length == 1) return group[0];
            int i;
            if (LastPick.TryGetValue(key, out int last))
            {
                i = Random.Range(0, group.Length - 1);   // nunca a mesma da última vez
                if (i >= last) i++;
            }
            else i = Random.Range(0, group.Length);
            LastPick[key] = i;
            return group[i];
        }
    }
}
