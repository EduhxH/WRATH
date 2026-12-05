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
        public const string Angel = "THE SERAPH";

        static readonly Dictionary<string, (string who, string text)> Lines = new Dictionary<string, (string, string)>
        {
            // Ato 1-2: a luz-guia
            { "guide_wake", (Guide, "Wake, pilgrim. You are not made to sleep here. Follow my light. Stay close. The dark here is hungry. This way, pilgrim. There, the relics of the faithful. Take them. They were left for you. Good. Feel how the blade answers you. It knows what you must do. Now the well. Do not be afraid of the water. It only shows the truth. Breathe, pilgrim, and go down.") },
            { "guide_fallen", (Guide, "There it is. A fallen one. Strike it down. Heaven is watching.") },
            // Ato 3: a perseguição
            { "angel_run_pilgrim", (Angel, "You cut my wings... in the house of the Lord. Now... run. RUN... PILGRIM! Run... and SEE... where your master... LEADS you!") },
            { "angel_hear_heart", (Angel, "I can hear your heart, pilgrim.") },
            { "angel_every_road", (Angel, "Every road you take... he paved for you.") },
            { "angel_closer", (Angel, "Closer. Always closer.") },
            { "angel_kneel", (Angel, "KNEEL!") },
            { "angel_up_is_down", (Angel, "Up is down for you now. You lost the way to Heaven... long ago.") },
            { "angel_rest", (Angel, "Rest. The deceiver will not have you tonight.") },
            { "angel_go_then", (Angel, "Go, then. I will wait for you... where the sky ends.") },
            // Ato 4: o Colosso
            { "angel_look_at_me", (Angel, "Look at me, pilgrim. This is what you were sent to kill.") },
            { "angel_sky_now", (Angel, "I am the sky now. Climb... if your faith can carry you.") },
            { "angel_off_me", (Angel, "OFF ME, VERMIN!") },
            { "angel_cling", (Angel, "You cling to me... like sin. That light was older than your world!") },
            { "angel_laughing", (Angel, "Can you not hear him laughing? Below you. Always below you.") },
            { "angel_blind", (Angel, "You blind me with my own light?!") },
            { "angel_nine", (Angel, "Nine of us... and still you do not see... whose hand holds the blade.") },
        };

        /// <summary>
        /// Legenda sincronizada: (fim da última palavra, frases com o segundo em que começam dentro do arquivo).
        /// Gerado dos tempos por palavra em ArtSource/voice/takes/*.words.json (o corte do make_voice_lines.py começa
        /// 0,12 s antes da primeira palavra). Se mudar um texto ou um corte, gere de novo.
        /// </summary>
        static readonly Dictionary<string, (float end, (float t, string text)[] cues)> Timing = new Dictionary<string, (float, (float, string)[])>
        {
            { "guide_wake", (32.90f, new[] { (0.00f, "Wake, pilgrim."), (1.88f, "You are not made to sleep here."), (4.34f, "Follow my light."), (6.22f, "Stay close."), (7.62f, "The dark here is hungry."), (10.26f, "This way, pilgrim."), (12.72f, "There, the relics of the faithful."), (15.64f, "Take them."), (16.60f, "They were left for you."), (18.66f, "Good."), (19.52f, "Feel how the blade answers you."), (21.94f, "It knows what you must do."), (24.38f, "Now the well."), (25.62f, "Do not be afraid of the water."), (28.02f, "It only shows the truth."), (30.62f, "Breathe, pilgrim, and go down.") }) },
            { "guide_fallen", (4.94f, new[] { (0.16f, "There it is."), (1.34f, "A fallen one."), (2.86f, "Strike it down."), (4.06f, "Heaven is watching.") }) },
            { "angel_run_pilgrim", (14.72f, new[] { (0.00f, "You cut my wings..."), (1.78f, "in the house of the Lord."), (5.20f, "Now... run."), (8.06f, "RUN..."), (9.68f, "PILGRIM!"), (10.94f, "Run... and SEE..."), (12.24f, "where your master..."), (13.60f, "LEADS you!") }) },
            { "angel_hear_heart", (2.96f, new[] { (0.00f, "I can hear your heart, pilgrim.") }) },
            { "angel_every_road", (4.14f, new[] { (0.08f, "Every road you take..."), (2.32f, "he paved for you.") }) },
            { "angel_closer", (2.88f, new[] { (0.10f, "Closer."), (1.46f, "Always closer.") }) },
            { "angel_kneel", (0.70f, new[] { (0.14f, "KNEEL!") }) },
            { "angel_up_is_down", (6.12f, new[] { (0.14f, "Up is down for you now."), (3.10f, "You lost the way to Heaven..."), (4.88f, "long ago.") }) },
            { "angel_rest", (2.94f, new[] { (0.16f, "Rest."), (1.10f, "The deceiver will not have you tonight.") }) },
            { "angel_go_then", (5.04f, new[] { (0.16f, "Go, then."), (1.62f, "I will wait for you..."), (3.64f, "where the sky ends.") }) },
            { "angel_look_at_me", (3.78f, new[] { (0.08f, "Look at me, pilgrim."), (1.80f, "This is what you were sent to kill.") }) },
            { "angel_sky_now", (5.84f, new[] { (0.16f, "I am the sky now."), (2.68f, "Climb... if your faith can carry you.") }) },
            { "angel_off_me", (1.28f, new[] { (0.16f, "OFF ME, VERMIN!") }) },
            { "angel_cling", (6.02f, new[] { (0.10f, "You cling to me..."), (1.50f, "like sin."), (3.56f, "That light was older than your world!") }) },
            { "angel_laughing", (6.40f, new[] { (0.12f, "Can you not hear him laughing?"), (2.74f, "Below you."), (4.40f, "Always below you.") }) },
            { "angel_blind", (2.98f, new[] { (0.16f, "You blind me with my own light?!") }) },
            { "angel_nine", (5.22f, new[] { (0.08f, "Nine of us..."), (1.54f, "and still you do not see..."), (3.24f, "whose hand holds the blade.") }) },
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
        public static bool Busy => Time.time < busyUntil;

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
                    bool talking = Time.time < duckUntil;
                    duck = Mathf.MoveTowards(duck, talking ? DuckLevel : 1f, dt * (1f - DuckLevel) / (talking ? DuckAttack : DuckRelease));
                }
                return duck;
            }
        }

        /// <summary>Toca a fala. Devolve a duração das palavras (0 se não tocou). speaker troca o nome na legenda.</summary>
        public static float Say(string key, bool interrupt = true, float cooldown = 0f, string speaker = null)
        {
            if (!Lines.TryGetValue(key, out var line)) { Debug.LogWarning("[WRATH] fala desconhecida: " + key); return 0f; }
            float now = Time.time;
            if (!interrupt && Busy) return 0f;
            if (cooldown > 0f && lastSaid.TryGetValue(key, out float last) && now - last < cooldown) return 0f;
            var clip = Resources.Load<AudioClip>(Sfx.Folder + "voice/" + key);
            if (clip == null) { Debug.LogWarning("[WRATH] arquivo da fala não encontrado: Resources/Audio/voice/" + key); return 0f; }

            Sfx.Stop(current, 0.15f);
            current = Sfx.Play2D("voice/" + key, 1f, 1f, pitchJitter: 0f, maxInstances: 1, priority: 0, minInterval: 0f);
            float words = Mathf.Max(1.5f, clip.length * (key.StartsWith("guide") ? 0.82f : 0.65f));   // o resto é eco
            busyUntil = now + words;
            duckUntil = now + words + DuckHold;
            lastSaid[key] = now;
            string who = speaker ?? line.who;
            if (Timing.TryGetValue(key, out var timing)) VoiceCueRunner.Play(who, timing.end, timing.cues);
            else ShowSubtitle(who, line.text, words + 1.2f);
            return words;
        }

        /// <summary>Uma das falas, em rodízio (não repete a última). cooldown vale para o grupo.</summary>
        public static float SayOneOf(bool interrupt, float cooldown, params string[] keys) => SayOneOf(null, interrupt, cooldown, keys);

        /// <summary>SayOneOf com outro nome na legenda.</summary>
        public static float SayOneOf(string speaker, bool interrupt, float cooldown, params string[] keys)
        {
            if (keys.Length == 0) return 0f;
            string group = string.Join("|", keys);
            float now = Time.time;
            if (cooldown > 0f && lastSaid.TryGetValue(group, out float last) && now - last < cooldown) return 0f;
            if (!interrupt && Busy) return 0f;
            rotation.TryGetValue(group, out int i);
            float d = Say(keys[i % keys.Length], interrupt, 0f, speaker);
            if (d > 0f) { rotation[group] = i + 1; lastSaid[group] = now; }
            return d;
        }

        internal static void ShowSubtitle(string who, string text, float seconds)
        {
            if (WrathHUD.Instance != null) GameEvents.RaiseSubtitle(who, text, seconds);
            else VoiceSubtitles.Show(who, text, seconds);
        }

        /// <summary>Corta a fala atual (morte, troca de cena).</summary>
        public static void Silence()
        {
            VoiceCueRunner.Stop();
            Sfx.Stop(current, 0.3f);
            busyUntil = 0f;
            duckUntil = 0f;
        }
    }

    /// <summary>Troca a legenda frase a frase, no tempo da gravação (relógio sem escala: a câmera lenta não atrasa a voz).</summary>
    public class VoiceCueRunner : MonoBehaviour
    {
        static VoiceCueRunner instance;
        string who;
        float startedAt, end;
        (float t, string text)[] cues;
        int next;

        public static void Play(string who, float end, (float t, string text)[] cues)
        {
            if (instance == null)
            {
                var go = new GameObject("[VoiceCues]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<VoiceCueRunner>();
            }
            instance.who = who;
            instance.end = end;
            instance.cues = cues;
            instance.next = 0;
            instance.startedAt = Time.unscaledTime;
            instance.enabled = true;
            instance.Update();
        }

        public static void Stop()
        {
            if (instance == null || !instance.enabled) return;
            instance.enabled = false;
            VoiceLines.ShowSubtitle(instance.who, "", 0f);
        }

        void Update()
        {
            if (cues == null || next >= cues.Length) { enabled = false; return; }
            float t = Time.unscaledTime - startedAt;
            while (next < cues.Length && t >= cues[next].t)
            {
                // fica até a próxima frase começar; a última fica até o fim da fala + 1 s
                float until = next + 1 < cues.Length ? cues[next + 1].t : end + 1f;
                VoiceLines.ShowSubtitle(who, cues[next].text, until - t + 0.05f);
                next++;
            }
        }

        void OnDestroy() { if (instance == this) instance = null; }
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
            var sub = UIKit.Rect("Subtitles", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 225f), new Vector2(1500f, 110f));   // acima das placas de dica e da barra do chefe
            group = sub.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            speaker = UIKit.Text(UIKit.Rect("Speaker", sub, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 30f)),
                "", 22, TextAnchor.MiddleCenter, UIKit.Blood, false);
            line = UIKit.Text(UIKit.Rect("Line", sub, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(0f, 60f)),
                "", 32, TextAnchor.MiddleCenter, Color.white, false);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            return this;
        }

        void Update() => group.alpha = Mathf.MoveTowards(group.alpha, Time.unscaledTime < until ? 1f : 0f, Time.unscaledDeltaTime * 3f);

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
