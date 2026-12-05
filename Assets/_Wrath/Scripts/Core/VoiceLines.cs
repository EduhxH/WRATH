using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Wrath.UI;

namespace Wrath.Core
{
    /// <summary>
    /// Falas gravadas do guia (a luz do Ato 1) e do Anjo (Atos 3 e 4): VoiceLines.Say("guide_wake").
    /// Toca Resources/Audio/voice/&lt;chave&gt; em 2D (o eco já está no arquivo) e mostra a legenda: no WrathHUD quando ele
    /// existe, senão numa legenda própria (o Ato 3 não tem WrathHUD). Uma fala nova corta a anterior; com
    /// interrupt = false ela só toca se ninguém estiver falando. cooldown = segundos mínimos até repetir a mesma chave.
    /// Os arquivos e o texto vêm de ArtSource/voice/make_voice_lines.py (as vozes são do ElevenLabs).
    /// </summary>
    public static class VoiceLines
    {
        public const string Guide = "THE LIGHT";
        public const string Angel = "THE FIRST FALLEN";   // o mesmo nome da barra do chefe no Ato 2 e do Ato 4

        /// <summary>chave → (quem fala, legenda, segundos até o fim da última palavra; o resto do arquivo é eco/trovão).</summary>
        static readonly Dictionary<string, (string who, string text, float words)> Lines = new Dictionary<string, (string, string, float)>
        {
            // Ato 1-2: a luz-guia
            { "guide_wake", (Guide, "Wake, pilgrim. You were not made to sleep here. Follow my light.", 5.5f) },
            { "guide_fallen", (Guide, "There it is. A fallen one. Strike it down. Heaven is watching.", 5.3f) },
            // Ato 3: a perseguição
            { "angel_run_pilgrim", (Angel, "You cut my wings... in the house of the Lord. Now... run. RUN... PILGRIM! Run... and SEE... where your master... LEADS you!", 15.1f) },
            { "angel_hear_heart", (Angel, "I can hear your heart, pilgrim.", 3.4f) },
            { "angel_every_road", (Angel, "Every road you take... he paved for you.", 4.4f) },
            { "angel_closer", (Angel, "Closer. Always closer.", 3.2f) },
            { "angel_kneel", (Angel, "KNEEL!", 1.3f) },
            { "angel_up_is_down", (Angel, "Up is down for you now. You lost the way to Heaven... long ago.", 6.4f) },
            { "angel_rest", (Angel, "Rest. The deceiver will not have you tonight.", 3.4f) },
            { "angel_go_then", (Angel, "Go, then. I will wait for you... where the sky ends.", 5.5f) },
            // Ato 4: o Colosso
            { "angel_look_at_me", (Angel, "Look at me, pilgrim. This is what you were sent to kill.", 4.1f) },
            { "angel_sky_now", (Angel, "I am the sky now. Climb... if your faith can carry you.", 6.1f) },
            { "angel_off_me", (Angel, "OFF ME, VERMIN!", 1.7f) },
            { "angel_cling", (Angel, "You cling to me... like sin.", 3.0f) },
            { "angel_laughing", (Angel, "Can you not hear him laughing? Below you. Always below you.", 6.7f) },
            { "angel_blind", (Angel, "You blind me with my own light?!", 3.3f) },
            { "angel_nine", (Angel, "Nine of us... and still you do not see... whose hand holds the blade.", 5.7f) },
        };

        /// <summary>Enquanto alguém fala, todo o resto (música, efeitos, ambiente dos Atos 3 e 4) cai para este nível.</summary>
        public const float DuckLevel = 0.2f;   // cerca de -14 dB
        const float DuckAttack = 0.15f, DuckRelease = 0.9f, DuckHold = 0.5f;   // segundos

        static SfxHandle current;
        static float busyUntil, duckUntil, duck = 1f;
        static int duckFrame = -1;
        static readonly Dictionary<string, float> lastSaid = new Dictionary<string, float>();
        static readonly Dictionary<string, int> rotation = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            current = default;
            busyUntil = 0f;
            duckUntil = 0f;
            duck = 1f;
            duckFrame = -1;
            lastSaid.Clear();
            rotation.Clear();
        }

        /// <summary>Alguém está falando (até ~o fim das palavras; o eco pode continuar).</summary>
        public static bool Busy => Time.unscaledTime < busyUntil;

        /// <summary>
        /// Multiplicador de volume para tudo que não é fala: 1 normal, DuckLevel enquanto alguém fala (desce em DuckAttack s,
        /// volta em DuckRelease s depois das palavras + DuckHold, então o começo do eco ainda fica limpo).
        /// </summary>
        public static float Duck
        {
            get
            {
                if (duckFrame != Time.frameCount)
                {
                    duckFrame = Time.frameCount;
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                    bool talking = Time.unscaledTime < duckUntil;
                    duck = Mathf.MoveTowards(duck, talking ? DuckLevel : 1f, dt * (1f - DuckLevel) / (talking ? DuckAttack : DuckRelease));
                }
                return duck;
            }
        }

        /// <summary>Toca a fala. Devolve a duração das palavras (0 se não tocou). speaker troca o nome na legenda.</summary>
        public static float Say(string key, bool interrupt = true, float cooldown = 0f, string speaker = null)
        {
            if (!Lines.TryGetValue(key, out var line)) { Debug.LogWarning("[WRATH] fala desconhecida: " + key); return 0f; }
            float now = Time.unscaledTime;   // tempo real: a câmera lenta não deixa a voz mais lenta
            if (!interrupt && Busy) return 0f;
            if (cooldown > 0f && lastSaid.TryGetValue(key, out float last) && now - last < cooldown) return 0f;
            var clip = Resources.Load<AudioClip>(Sfx.Folder + "voice/" + key);
            if (clip == null) { Debug.LogWarning("[WRATH] arquivo da fala não encontrado: Resources/Audio/voice/" + key); return 0f; }

            Sfx.Stop(current, 0.15f);
            current = Sfx.Play2D("voice/" + key, 1f, 1f, pitchJitter: 0f, maxInstances: 1, priority: 0, minInterval: 0f);
            float words = Mathf.Min(line.words, clip.length);
            busyUntil = now + words;
            duckUntil = now + words + DuckHold;
            lastSaid[key] = now;
            float shown = words + 1.2f;   // a legenda fica até 1,2 s depois da última palavra
            string who = speaker ?? line.who;
            if (WrathHUD.Instance != null) GameEvents.RaiseSubtitle(who, line.text, shown);
            else VoiceSubtitles.Show(who, line.text, shown);
            return words;
        }

        /// <summary>
        /// Língua dos anjos (Ato 2): frases gravadas numa língua inventada, com a mesma voz e o mesmo tratamento do Anjo.
        /// A legenda é a que o chamador passa (as letras gregas do Glossolalia). "tongue_calm" escolhe uma das calmas
        /// em rodízio; as outras chaves são uma frase só. Devolve 0 se o arquivo não existe (o chamador usa o som antigo).
        /// </summary>
        public static float SayTongue(string key, string speaker, string subtitle)
        {
            if (key == "tongue_calm")
            {
                rotation.TryGetValue(key, out int i);
                rotation[key] = i + 1;
                key = i % 2 == 0 ? "tongue_calm_01" : "tongue_calm_02";
            }
            if (!TongueWords.TryGetValue(key, out float wordsEnd)) return 0f;
            var clip = Resources.Load<AudioClip>(Sfx.Folder + "voice/" + key);
            if (clip == null) return 0f;
            float now = Time.unscaledTime;
            Sfx.Stop(current, 0.15f);
            current = Sfx.Play2D("voice/" + key, 1f, 1f, pitchJitter: 0f, maxInstances: 1, priority: 0, minInterval: 0f);
            float words = Mathf.Min(wordsEnd, clip.length);
            busyUntil = now + words;
            duckUntil = now + words + DuckHold;
            if (WrathHUD.Instance != null) GameEvents.RaiseSubtitle(speaker, subtitle, words + 1.2f);
            else VoiceSubtitles.Show(speaker, subtitle, words + 1.2f);
            return words;
        }

        /// <summary>Segundos até o fim da última palavra de cada frase da língua dos anjos (medidos na gravação).</summary>
        static readonly Dictionary<string, float> TongueWords = new Dictionary<string, float>
        {
            { "tongue_calm_01", 6.6f },
            { "tongue_calm_02", 4.4f },
            { "tongue_rage_01", 4.3f },
            { "tongue_rage_02", 3.8f },
            { "tongue_judgement", 4.4f },
            { "tongue_summon", 3.8f },
        };

        /// <summary>Uma das falas, em rodízio (não repete a última). cooldown vale para o grupo.</summary>
        public static float SayOneOf(bool interrupt, float cooldown, params string[] keys) => SayOneOf(null, interrupt, cooldown, keys);

        /// <summary>SayOneOf com outro nome na legenda.</summary>
        public static float SayOneOf(string speaker, bool interrupt, float cooldown, params string[] keys)
        {
            if (keys.Length == 0) return 0f;
            string group = string.Join("|", keys);
            float now = Time.unscaledTime;
            if (cooldown > 0f && lastSaid.TryGetValue(group, out float last) && now - last < cooldown) return 0f;
            if (!interrupt && Busy) return 0f;
            rotation.TryGetValue(group, out int i);
            float d = Say(keys[i % keys.Length], interrupt, 0f, speaker);
            if (d > 0f) { rotation[group] = i + 1; lastSaid[group] = now; }
            return d;
        }

        /// <summary>Corta a fala atual (morte, troca de cena).</summary>
        public static void Silence()
        {
            Sfx.Stop(current, 0.3f);
            busyUntil = 0f;
            duckUntil = 0f;
        }
    }

    /// <summary>Legenda das falas quando a cena não tem WrathHUD (Ato 3).</summary>
    public class VoiceSubtitles : MonoBehaviour
    {
        static VoiceSubtitles instance;
        Text speaker, line;
        CanvasGroup group;
        float until;

        public static void Show(string who, string text, float seconds)
        {
            if (!GameSettings.Current.subtitles) return;
            if (instance == null) instance = new GameObject("[VoiceSubtitles]").AddComponent<VoiceSubtitles>().Build();
            instance.speaker.text = who;
            instance.speaker.color = who == VoiceLines.Guide ? new Color(1f, 0.85f, 0.55f) : UIKit.Blood;
            instance.line.text = text;
            instance.until = Time.unscaledTime + seconds;
        }

        VoiceSubtitles Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)transform;
            var sub = UIKit.Rect("Subtitles", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1500f, 110f));
            group = sub.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            speaker = UIKit.Text(UIKit.Rect("Speaker", sub, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 30f)),
                "", 22, TextAnchor.MiddleCenter, UIKit.Blood, false);
            line = UIKit.Text(UIKit.Rect("Line", sub, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(0f, 80f)),
                "", 32, TextAnchor.UpperCenter, Color.white, false);   // até 2 linhas, logo abaixo do nome
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            return this;
        }

        void Update() => group.alpha = Mathf.MoveTowards(group.alpha, Time.unscaledTime < until ? 1f : 0f, Time.unscaledDeltaTime * 3f);

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
