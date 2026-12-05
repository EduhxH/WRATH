using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Wrath.Core;

namespace Wrath.UI
{
    /// <summary>
    /// Tela de morte (estrutura de RPG antigo, tudo próprio do WRATH):
    /// 1. a tela corta para o preto, o mundo congela e os sons do jogo param;
    /// 2. a alma aparece no meio: uma brasa em pixel art que pulsa como um coração e solta faíscas;
    /// 3. ela treme, racha e estilhaça em lascas que caem; uma brasinha teimosa volta a brilhar no lugar;
    /// 4. falas (DeathLines) são digitadas letra a letra, com um blip de voz por letra; termina no lema;
    /// 5. RISE AGAIN (as lascas voltam, a brasa reacende num clarão e o nível recomeça pelo Restart do diretor)
    ///    ou TITLE SCREEN (ReturnToMenu).
    /// A música "Embers" (DeathSynth) toca do corte até o fim. R recomeça e Esc vai ao título a qualquer momento
    /// (o diretor da cena trata essas teclas, como antes). Enter / Espaço / clique / A adiantam as falas.
    /// Canvas próprio com sortingOrder 150: cobre a HUD (100) e as HUDs dos atos (90), fica sob os menus (200).
    /// </summary>
    public class DeathScreen : MonoBehaviour
    {
        const float ArtScale = 6f;
        static readonly Color EmberCore = new Color(1f, 0.5f, 0.2f);

        enum Soul { Hidden, Alive, Trembling, Cracked, Remnant, Reforming }

        Canvas canvas;
        RectTransform root;
        Image black, flash, glow, soul, cursor;
        RectTransform soulRt, glowRt, cursorRt;
        Text line, hint;
        readonly Text[] options = new Text[2];
        CanvasGroup promptGroup;
        AudioSource musicSrc, sfxSrc, voiceSrc;

        struct Bit { public RectTransform rt; public Image img; public Vector2 vel; public float spin, life, max; }
        readonly List<Bit> shards = new List<Bit>();
        readonly List<Bit> sparks = new List<Bit>();

        IGameFlow flow;
        DeathContext ctx;
        Soul state = Soul.Hidden;
        float stateT, sparkTimer, playStart;
        int lastBeat;
        bool running, prompting, leaving;
        int selected, consumedFrame = -1;
        float musicLevel, musicTarget, lastBlip, promptAlpha, lineAlpha = 1f;
        Vector2 lastMouse;

        static Sprite emberSprite, crackedSprite, cursorSprite;
        static Sprite[] shardSprites;
        static int sessionDeaths;

        public bool Running => running;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            emberSprite = crackedSprite = cursorSprite = null;
            shardSprites = null;
            sessionDeaths = 0;
        }

        public static DeathScreen Create()
        {
            DeathSynth.Prewarm();   // a música fica pronta numa thread enquanto se joga
            var go = new GameObject("[WrathDeath]");
            var d = go.AddComponent<DeathScreen>();
            d.Build();
            return d;
        }

        // =====================================================================
        // Construção
        // =====================================================================

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)transform;

            black = UIKit.Image(root, "Black", Color.black);
            black.raycastTarget = true;   // o clique não passa para o jogo
            var center = UIKit.Rect("Center", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), Vector2.zero);

            glow = UIKit.Image(center, "Glow", new Color(1f, 0.3f, 0.1f, 0f), UIKit.Rect("Glow", center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 420f)), UIKit.SoftDot);
            glowRt = glow.rectTransform;

            for (int i = 0; i < 40; i++)
            {
                var s = UIKit.Image(center, "Spark", new Color(1f, 0.5f, 0.2f, 0f), UIKit.Rect("Spark", center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f)));
                sparks.Add(new Bit { rt = s.rectTransform, img = s });
            }

            soul = UIKit.Image(center, "Soul", Color.white, UIKit.Rect("Soul", center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(15f * ArtScale, 19f * ArtScale)), EmberSprite);
            soulRt = soul.rectTransform;

            for (int i = 0; i < 10; i++)
            {
                var sp = ShardSprites[i % ShardSprites.Length];
                var s = UIKit.Image(center, "Shard", new Color(1f, 1f, 1f, 0f), UIKit.Rect("Shard", center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sp.rect.width * ArtScale, sp.rect.height * ArtScale)), sp);
                shards.Add(new Bit { rt = s.rectTransform, img = s });
            }

            line = UIKit.Text(UIKit.Rect("Line", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1320f, 200f)),
                "", 40, TextAnchor.UpperCenter, UIKit.Bone, false, true);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.lineSpacing = 1.15f;
            var la = line.GetComponent<AnimatedText>();
            la.reveal = false;

            var prompt = UIKit.Rect("Prompt", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(800f, 200f));
            promptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
            promptGroup.alpha = 0f;
            string[] labels = { "RISE AGAIN", "TITLE SCREEN" };
            for (int i = 0; i < 2; i++)
            {
                options[i] = UIKit.Text(UIKit.Rect("Option" + i, prompt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -i * 68f), new Vector2(600f, 60f)),
                    labels[i], 40, TextAnchor.MiddleCenter, UIKit.Bone, true, true);
                options[i].GetComponent<AnimatedText>().reveal = false;
            }
            cursor = UIKit.Image(prompt, "Cursor", Color.white, UIKit.Rect("Cursor", prompt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f * 3f, 13f * 3f)), CursorSprite);
            cursorRt = cursor.rectTransform;
            hint = UIKit.Text(UIKit.Rect("Hint", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(1200f, 30f)),
                "R  RISE AGAIN        ESC  TITLE SCREEN        ENTER  SKIP", 18, TextAnchor.MiddleCenter, UIKit.Faint, false);

            flash = UIKit.Image(root, "Flash", new Color(1f, 0.92f, 0.8f, 0f));

            musicSrc = NewSource(true);
            sfxSrc = NewSource(false);
            voiceSrc = NewSource(false);
            canvas.enabled = false;
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;   // o resto do jogo fica pausado atrás do preto
            s.reverbZoneMix = 0f;
            s.priority = 0;
            return s;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>Começa a sequência (o diretor chama depois da câmera lenta da morte).</summary>
        public void Play(DeathContext context, IGameFlow gameFlow)
        {
            if (running) return;
            ctx = context;
            flow = gameFlow;
            running = true;
            leaving = false;
            prompting = false;
            selected = 0;
            sessionDeaths++;
            canvas.enabled = true;
            black.color = Color.black;
            flash.color = new Color(1f, 0.92f, 0.8f, 0f);
            line.text = "";
            promptGroup.alpha = 0f;
            promptAlpha = 0f;
            hint.color = new Color(UIKit.Faint.r, UIKit.Faint.g, UIKit.Faint.b, 0f);
            SetSoul(Soul.Hidden);
            playStart = Time.unscaledTime;

            // o mundo congela atrás do preto (o Sfx pausa os sons do jogo junto com o TimeController)
            TimeController.Paused = true;
            AudioListener.pause = true;
            musicLevel = 0f;
            musicTarget = 0f;
            StopAllCoroutines();
            StartCoroutine(Sequence());
        }

        /// <summary>Esconde e solta o jogo (não é usado pelo fluxo normal: Restart/ReturnToMenu recarregam a cena).</summary>
        public void Hide()
        {
            StopAllCoroutines();
            running = false;
            canvas.enabled = false;
            musicSrc.Stop();
            TimeController.Paused = false;
            AudioListener.pause = false;
        }

        void OnDestroy()
        {
            if (running) AudioListener.pause = false;
        }

        // =====================================================================
        // Sequência
        // =====================================================================

        IEnumerator Sequence()
        {
            // o som da equipe para a tela de morte; sem o arquivo, o corte sintetizado
            if (!Wrath.Core.Sfx.Play2D("ui/ui_death_screen", pitchJitter: 0f, priority: 0).IsValid) PlaySfx(DeathSfx.Cut, 0.9f);
            yield return Wait(0.75f, false);

            // a alma aparece e pulsa
            SetSoul(Soul.Alive);
            musicTarget = 1f;
            yield return Wait(2.1f, true);
            SetSoul(Soul.Trembling);
            yield return Wait(0.9f, true);

            // racha
            SetSoul(Soul.Cracked);
            PlaySfx(DeathSfx.Crack, 1f);
            yield return Wait(0.85f, true);

            // estilhaça
            Shatter();
            PlaySfx(DeathSfx.Shatter, 1f);
            yield return Wait(1.3f, true);

            // a brasinha teimosa volta a brilhar
            SetSoul(Soul.Remnant);
            yield return Wait(0.7f, true);

            // falas
            hint.color = UIKit.Faint;
            var lines = DeathLines.Pick(ctx, sessionDeaths <= 1);
            foreach (var l in lines)
            {
                yield return Type(l, 30f, 1f, false);
                yield return Wait(1.8f, true);
                yield return FadeLine();
            }
            yield return Type(DeathLines.Motto, 9f, 0.78f, true);
            yield return Wait(1.4f, true);
            yield return FadeLine();

            // escolha
            prompting = true;
            selected = 0;
            lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            hint.text = "R  RISE AGAIN        ESC  TITLE SCREEN";
        }

        /// <summary>Espera em tempo real; skippable = Enter/Espaço/clique/A encerra antes.</summary>
        IEnumerator Wait(float seconds, bool skippable)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                if (skippable && TakeConfirm()) yield break;
                yield return null;
            }
        }

        /// <summary>Digita a fala letra a letra (as que faltam ficam invisíveis: o texto não "anda" enquanto cresce).</summary>
        IEnumerator Type(string text, float cps, float pitch, bool shaky)
        {
            lineAlpha = 1f;
            line.color = UIKit.Bone;
            var anim = line.GetComponent<AnimatedText>();
            anim.jitter = shaky ? 1.6f : 0f;
            anim.flicker = shaky ? 0.15f : 0f;
            line.fontSize = shaky ? 54 : 40;
            for (int i = 1; i <= text.Length; i++)
            {
                line.text = i < text.Length ? text.Substring(0, i) + "<color=#00000000>" + text.Substring(i) + "</color>" : text;
                char c = text[i - 1];
                if (char.IsLetterOrDigit(c)) Blip(pitch);
                float wait = 1f / cps;
                if (c == '.' || c == '!' || c == '?') wait += shaky ? 0.35f : 0.28f;
                else if (c == ',') wait += 0.14f;
                float end = Time.unscaledTime + wait;
                bool skip = false;
                while (Time.unscaledTime < end)
                {
                    if (TakeConfirm()) { skip = true; break; }
                    yield return null;
                }
                if (skip) { line.text = text; break; }
            }
        }

        IEnumerator FadeLine()
        {
            while (lineAlpha > 0f)
            {
                lineAlpha = Mathf.MoveTowards(lineAlpha, 0f, Time.unscaledDeltaTime * 3f);
                line.color = new Color(UIKit.Bone.r, UIKit.Bone.g, UIKit.Bone.b, lineAlpha);
                yield return null;
            }
            line.text = "";
        }

        void Choose(int option)
        {
            if (leaving) return;
            leaving = true;
            prompting = false;
            PlaySfx(DeathSfx.Confirm, 0.8f);
            StopAllCoroutines();
            StartCoroutine(option == 0 ? RiseAgain() : GiveIn());
        }

        /// <summary>RISE AGAIN: as lascas voltam, a brasa reacende inteira, clarão e o nível recomeça.</summary>
        IEnumerator RiseAgain()
        {
            PlaySfx(DeathSfx.Reform, 1f);
            SetSoul(Soul.Reforming);
            for (int i = 0; i < shards.Count; i++)
            {
                var b = shards[i];
                float ang = Random.Range(0f, Mathf.PI * 2f);
                b.rt.anchoredPosition = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(500f, 800f);
                b.vel = Vector2.zero;
                b.spin = Random.Range(-720f, 720f);
                b.max = b.life = 1.15f;
                shards[i] = b;
            }
            float t = 0f;
            while (t < 1.15f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 1.15f);
                promptGroup.alpha = 1f - Mathf.Clamp01(k * 4f);
                hint.color = new Color(UIKit.Faint.r, UIKit.Faint.g, UIKit.Faint.b, UIKit.Faint.a * (1f - k));
                musicTarget = 1f - k;
                float f = Mathf.Clamp01((k - 0.55f) / 0.45f);
                flash.color = new Color(1f, 0.92f, 0.8f, f * f);
                yield return null;
            }
            flash.color = new Color(1f, 0.92f, 0.8f, 1f);
            yield return Wait(0.15f, false);
            if (flow != null) flow.Restart();
        }

        /// <summary>TITLE SCREEN: some tudo em silêncio e volta ao título.</summary>
        IEnumerator GiveIn()
        {
            float t = 0f;
            while (t < 0.7f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.7f);
                promptGroup.alpha = 1f - k;
                hint.color = new Color(UIKit.Faint.r, UIKit.Faint.g, UIKit.Faint.b, UIKit.Faint.a * (1f - k));
                musicTarget = 0f;
                soul.color = new Color(1f, 1f, 1f, soul.color.a * (1f - k));
                yield return null;
            }
            if (flow != null) flow.ReturnToMenu();
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (!running) return;
            float dt = Time.unscaledDeltaTime;
            UpdateSoul(dt);
            UpdateBits(dt);
            UpdateAudio(dt);
            UpdatePrompt(dt);
        }

        void SetSoul(Soul s)
        {
            state = s;
            stateT = 0f;
            lastBeat = -1;
            soul.enabled = s != Soul.Hidden;
            soul.sprite = s == Soul.Cracked ? CrackedSprite : EmberSprite;
            if (s == Soul.Hidden) glow.color = new Color(1f, 0.3f, 0.1f, 0f);
        }

        void UpdateSoul(float dt)
        {
            stateT += dt;
            float t = Time.unscaledTime;
            float flick = Mathf.PerlinNoise(t * 7f, 0.3f);
            float scale = 1f, alpha = 1f, glowA = 0f, glowSize = 420f, jitter = 0f, rate = 0f;
            Color tint = Color.white;
            switch (state)
            {
                case Soul.Hidden:
                    glow.color = new Color(1f, 0.32f, 0.1f, Mathf.MoveTowards(glow.color.a, 0f, dt * 0.7f));
                    return;
                case Soul.Alive:
                case Soul.Trembling:
                {
                    bool trem = state == Soul.Trembling;
                    float period = trem ? 0.5f : 0.95f;
                    int b = Mathf.FloorToInt(stateT / period);
                    if (b != lastBeat) { lastBeat = b; PlaySfx(DeathSfx.Beat, trem ? 0.55f : 0.42f); }
                    float ph = (stateT % period) / period;
                    float beat = Mathf.Exp(-ph * 9f);
                    float appear = state == Soul.Alive ? Mathf.Clamp01(stateT / 0.3f) : 1f;
                    float e = 1f - (1f - appear) * (1f - appear) * (1f - appear);
                    scale = Mathf.Lerp(1.7f, 1f, e) * (1f + 0.1f * beat);
                    alpha = e;
                    tint = Color.Lerp(Color.white, new Color(1f, 0.95f, 0.9f), e);
                    glowA = (0.45f + 0.25f * beat + 0.12f * flick) * e;
                    jitter = trem ? 2f + 7f * Mathf.Clamp01(stateT / 0.9f) : 0f;
                    rate = 9f;
                    break;
                }
                case Soul.Cracked:
                {
                    float punch = Mathf.Exp(-stateT * 8f);
                    scale = 1f + 0.15f * punch;
                    tint = Color.Lerp(new Color(0.85f, 0.8f, 0.78f), Color.white, punch);
                    glowA = 0.25f + 0.4f * punch;
                    jitter = 5f * (1f - Mathf.Clamp01(stateT / 0.85f)) + 1.5f;
                    rate = 4f;
                    break;
                }
                case Soul.Remnant:
                {
                    float appear = Mathf.Clamp01(stateT / 0.6f);
                    scale = 0.3f + 0.03f * Mathf.Sin(t * 3f);
                    alpha = appear * (0.45f + 0.3f * flick);
                    glowA = appear * (0.18f + 0.1f * flick);
                    glowSize = 200f;
                    rate = 2f;
                    break;
                }
                case Soul.Reforming:
                {
                    float k = Mathf.Clamp01(stateT / 1.1f);
                    float e = k * k * (3f - 2f * k);
                    scale = Mathf.Lerp(0.3f, 1.25f, e);
                    tint = Color.Lerp(Color.white, new Color(1f, 1f, 0.92f), e);
                    glowA = 0.3f + 0.7f * e;
                    glowSize = Mathf.Lerp(200f, 1400f, e * e);
                    jitter = 3f * e;
                    rate = 30f;
                    break;
                }
            }
            soulRt.localScale = Vector3.one * scale;
            soulRt.anchoredPosition = jitter > 0f ? new Vector2(Random.Range(-jitter, jitter), Random.Range(-jitter, jitter)) : Vector2.zero;
            soul.color = new Color(tint.r, tint.g, tint.b, alpha);
            glow.color = new Color(1f, 0.32f, 0.1f, Mathf.Clamp01(glowA));
            glowRt.sizeDelta = Vector2.one * glowSize;

            // faíscas subindo da brasa
            if (rate > 0f)
            {
                sparkTimer -= dt * rate;
                while (sparkTimer <= 0f)
                {
                    sparkTimer += 1f;
                    float w = 15f * ArtScale * 0.35f * scale;
                    Spark(new Vector2(Random.Range(-w, w), 30f * scale), new Vector2(Random.Range(-30f, 30f), Random.Range(90f, 200f)), Random.Range(0.7f, 1.4f));
                }
            }
        }

        void Spark(Vector2 pos, Vector2 vel, float life)
        {
            for (int i = 0; i < sparks.Count; i++)
            {
                if (sparks[i].life > 0f) continue;
                var s = sparks[i];
                s.rt.anchoredPosition = pos;
                s.vel = vel;
                s.max = s.life = life;
                s.spin = Random.Range(0.5f, 1.2f);   // tamanho
                s.rt.localScale = Vector3.one * s.spin;
                sparks[i] = s;
                return;
            }
        }

        void Shatter()
        {
            SetSoul(Soul.Hidden);
            glow.color = new Color(1f, 0.32f, 0.1f, 0.6f);
            for (int i = 0; i < shards.Count; i++)
            {
                var b = shards[i];
                float ang = (i / (float)shards.Count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                b.rt.anchoredPosition = new Vector2(Random.Range(-20f, 20f), Random.Range(-20f, 30f));
                b.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.8f + 0.5f) * Random.Range(260f, 520f);
                b.spin = Random.Range(-540f, 540f);
                b.max = b.life = Random.Range(1.3f, 1.9f);
                b.img.color = Color.white;
                shards[i] = b;
            }
            for (int i = 0; i < 16; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Spark(Vector2.zero, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(150f, 420f), Random.Range(0.5f, 1f));
            }
        }

        void UpdateBits(float dt)
        {
            bool reform = state == Soul.Reforming;
            for (int i = 0; i < shards.Count; i++)
            {
                var b = shards[i];
                if (b.life <= 0f) { if (b.img.color.a > 0f) b.img.color = new Color(1f, 1f, 1f, 0f); continue; }
                b.life -= dt;
                if (reform)
                {
                    // voltam para o centro acelerando
                    float k = 1f - Mathf.Clamp01(b.life / b.max);
                    b.rt.anchoredPosition = Vector2.Lerp(b.rt.anchoredPosition, Vector2.zero, Mathf.Clamp01(dt * (2f + 14f * k * k)));
                    b.img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 3f) * (1f - Mathf.Clamp01((k - 0.85f) / 0.15f)));
                }
                else
                {
                    b.vel.y -= 1400f * dt;
                    b.rt.anchoredPosition += b.vel * dt;
                    b.img.color = new Color(1f, 0.92f, 0.88f, Mathf.Clamp01(b.life / (b.max * 0.5f)));
                }
                b.rt.localRotation = Quaternion.Euler(0f, 0f, b.rt.localEulerAngles.z + b.spin * dt);
                shards[i] = b;
            }
            for (int i = 0; i < sparks.Count; i++)
            {
                var s = sparks[i];
                if (s.life <= 0f) { if (s.img.color.a > 0f) s.img.color = new Color(1f, 0.5f, 0.2f, 0f); continue; }
                s.life -= dt;
                s.vel *= 1f - dt * 0.8f;
                s.vel.y += 40f * dt;
                s.rt.anchoredPosition += s.vel * dt;
                float k = Mathf.Clamp01(s.life / s.max);
                s.img.color = Color.Lerp(new Color(0.8f, 0.08f, 0.04f, 0f), new Color(1f, 0.75f, 0.35f, 1f), k);
                sparks[i] = s;
            }
        }

        void UpdateAudio(float dt)
        {
            if (musicSrc.clip == null && musicTarget > 0f)
            {
                var clip = DeathSynth.MusicClip;   // null enquanto a thread não terminou
                if (clip != null)
                {
                    musicSrc.clip = clip;
                    musicSrc.Play();
                }
            }
            musicLevel = Mathf.MoveTowards(musicLevel, musicTarget, dt / (musicTarget > musicLevel ? 3f : 0.6f));
            var gs = GameSettings.Current;
            musicSrc.volume = musicLevel * Mathf.Clamp01(gs.musicVolume) * 0.9f;
            float fx = Mathf.Clamp01(gs.sfxVolume);
            sfxSrc.volume = fx;
            voiceSrc.volume = fx * 0.6f;
        }

        void UpdatePrompt(float dt)
        {
            promptAlpha = Mathf.MoveTowards(promptAlpha, prompting ? 1f : promptAlpha, dt * 2.5f);
            if (prompting) promptGroup.alpha = promptAlpha;
            if (!prompting) return;

            // navegação: setas / W S / D-pad / analógico; mouse por cima escolhe
            int move = 0;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) move = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) move = 1;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                if (g.dpad.up.wasPressedThisFrame || g.leftStick.up.wasPressedThisFrame) move = -1;
                if (g.dpad.down.wasPressedThisFrame || g.leftStick.down.wasPressedThisFrame) move = 1;
            }
            if (move != 0) Select(Mathf.Clamp(selected + move, 0, options.Length - 1));

            int hover = -1;
            var m = Mouse.current;
            if (m != null)
            {
                Vector2 mp = m.position.ReadValue();
                for (int i = 0; i < options.Length; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(options[i].rectTransform, mp, null)) hover = i;
                if (hover >= 0 && (mp - lastMouse).sqrMagnitude > 1f) Select(hover);
                lastMouse = mp;
                if (m.leftButton.wasPressedThisFrame && hover >= 0) { Choose(hover); return; }
            }
            if (consumedFrame != Time.frameCount && ((k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame))
                || (g != null && g.buttonSouth.wasPressedThisFrame)))
            {
                Choose(selected);
                return;
            }

            // visual: a opção escolhida acende e a brasinha marca a linha
            float t = Time.unscaledTime;
            for (int i = 0; i < options.Length; i++)
            {
                bool on = i == selected;
                options[i].color = on ? Color.Lerp(UIKit.Bone, Color.white, 0.6f + 0.4f * Mathf.Sin(t * 4f)) : UIKit.Ash;
                var a = options[i].GetComponent<AnimatedText>();
                a.tracking = Mathf.MoveTowards(a.tracking, on ? 6f : 0f, dt * 30f);
            }
            var opt = options[selected];
            float half = opt.preferredWidth * 0.5f + options[selected].GetComponent<AnimatedText>().tracking * 4.5f;
            cursorRt.anchoredPosition = new Vector2(-half - 44f + Mathf.Sin(t * 5f) * 4f, opt.rectTransform.anchoredPosition.y - 30f);
            cursor.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * Mathf.PerlinNoise(t * 8f, 1f));
        }

        void Select(int i)
        {
            if (i == selected) return;
            selected = i;
            PlaySfx(DeathSfx.Tick, 0.5f);
        }

        /// <summary>Enter / Espaço / clique / A neste frame (só depois de um instante: tecla segurada do jogo não conta).</summary>
        bool TakeConfirm()
        {
            // um toque vale uma vez: a espera seguinte começa no mesmo frame e leria a mesma tecla de novo
            if (Time.unscaledTime - playStart < 0.8f || consumedFrame == Time.frameCount) return false;
            if (!ConfirmPressed()) return false;
            consumedFrame = Time.frameCount;
            return true;
        }

        static bool ConfirmPressed()
        {
            var k = Keyboard.current;
            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) return true;
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) return true;
            var g = Gamepad.current;
            return g != null && g.buttonSouth.wasPressedThisFrame;
        }

        void PlaySfx(DeathSfx s, float volume)
        {
            var clip = DeathSynth.Get(s);
            if (clip != null) sfxSrc.PlayOneShot(clip, volume);
        }

        void Blip(float pitch)
        {
            float now = Time.unscaledTime;
            if (now - lastBlip < 0.03f) return;
            lastBlip = now;
            var clip = DeathSynth.Voice(Random.Range(0, DeathSynth.VoiceCount));
            if (clip == null) return;
            voiceSrc.pitch = pitch * Random.Range(0.96f, 1.04f);
            voiceSrc.PlayOneShot(clip, 0.8f);
        }

        // =====================================================================
        // Pixel art da alma (gerada por código)
        // =====================================================================

        /// <summary>Brasa em forma de chama: losango embaixo, ponta de fogo em cima, faixas do vermelho ao branco.</summary>
        static bool EmberInside(int x, int y)
        {
            float cx = 7f;
            float dx = Mathf.Abs(x - cx);
            if (y < 0 || y > 18) return false;
            if (y <= 8) return dx / 6.5f + Mathf.Abs(y - 8f) / 8.5f <= 1f;      // corpo (losango)
            float k = (y - 8f) / 10.5f;                                         // ponta de fogo, puxando para a direita
            float w = 6.5f * Mathf.Pow(1f - k, 1.25f);
            float lean = k * k * 1.8f;
            return Mathf.Abs(x - cx - lean) <= w;
        }

        static Sprite BuildEmber(bool cracked, bool small)
        {
            const int W = 15, H = 19;
            var c = new PixelCanvas(W, H);
            var depth = new int[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!EmberInside(x, y)) continue;
                    int d = 1;
                    for (int r = 1; r <= 4; r++)
                    {
                        bool all = true;
                        for (int oy = -r; oy <= r && all; oy++)
                            for (int ox = -r; ox <= r && all; ox++)
                                if (Mathf.Abs(ox) + Mathf.Abs(oy) <= r && !EmberInside(x + ox, y + oy)) all = false;
                        if (all) d = r + 1; else break;
                    }
                    depth[y * W + x] = d;
                    Color col = d <= 1 ? new Color(0.5f, 0.04f, 0.03f) : d == 2 ? new Color(0.86f, 0.13f, 0.06f) : d == 3 ? new Color(1f, 0.45f, 0.14f) : new Color(1f, 0.82f, 0.45f);
                    c.Set(x, y, col);
                }
            // reflexo no alto do corpo e núcleo quase branco
            c.Set(4, 9, new Color(1f, 0.75f, 0.55f));
            c.Set(5, 10, new Color(1f, 0.75f, 0.55f));
            c.Set(7, 6, new Color(1f, 0.96f, 0.82f));
            c.Set(7, 7, new Color(1f, 0.96f, 0.82f));
            if (cracked)
            {
                // rachadura em zigue-zague de cima a baixo (com dois galhos); a borda à direita brilha
                var crack = new HashSet<int>();
                int[,] path = { { 8, 17 }, { 7, 14 }, { 8, 12 }, { 6, 9 }, { 8, 6 }, { 6, 3 }, { 7, 1 } };
                for (int i = 0; i + 1 < path.GetLength(0); i++) CrackLine(crack, path[i, 0], path[i, 1], path[i + 1, 0], path[i + 1, 1]);
                CrackLine(crack, 6, 9, 4, 11);
                CrackLine(crack, 8, 6, 10, 5);
                foreach (int p in crack)
                {
                    int x = p % W, y = p / W;
                    if (!EmberInside(x, y)) continue;
                    c.Set(x, y, new Color(0.08f, 0.01f, 0.01f));
                    if (EmberInside(x + 1, y) && !crack.Contains(y * W + x + 1)) c.Set(x + 1, y, new Color(1f, 0.93f, 0.72f));
                }
            }
            c.Outline(new Color(0.07f, 0.01f, 0.01f));
            var tex = c.ToTexture(cracked ? "WRATH_SoulCracked" : small ? "WRATH_SoulCursor" : "WRATH_Soul");
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Linha de pixels (Bresenham) guardada como índice y * 15 + x.</summary>
        static void CrackLine(HashSet<int> set, int x0, int y0, int x1, int y1)
        {
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                set.Add(y0 * 15 + x0);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        static Sprite EmberSprite => emberSprite != null ? emberSprite : (emberSprite = BuildEmber(false, false));
        static Sprite CrackedSprite => crackedSprite != null ? crackedSprite : (crackedSprite = BuildEmber(true, false));
        static Sprite CursorSprite => cursorSprite != null ? cursorSprite : (cursorSprite = BuildEmber(false, true));

        /// <summary>Lascas da brasa: triângulos e losangos pequenos com borda escura.</summary>
        static Sprite[] ShardSprites
        {
            get
            {
                if (shardSprites != null) return shardSprites;
                var rng = new System.Random(31);
                shardSprites = new Sprite[5];
                for (int s = 0; s < shardSprites.Length; s++)
                {
                    int w = 4 + rng.Next(3), h = 4 + rng.Next(3);
                    var c = new PixelCanvas(w + 2, h + 2);
                    int kind = s % 3;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            bool inside = kind == 0 ? x <= y * w / (float)h          // triângulo
                                : kind == 1 ? Mathf.Abs(x - w * 0.5f) / (w * 0.5f) + Mathf.Abs(y - h * 0.5f) / (h * 0.5f) <= 1.1f   // losango
                                : x + y < w;                                          // canto
                            if (!inside) continue;
                            float v = (float)rng.NextDouble();
                            Color col = v < 0.35f ? new Color(0.86f, 0.13f, 0.06f) : v < 0.8f ? new Color(1f, 0.45f, 0.14f) : new Color(1f, 0.82f, 0.45f);
                            c.Set(x + 1, y + 1, col);
                        }
                    c.Outline(new Color(0.07f, 0.01f, 0.01f));
                    var tex = c.ToTexture("WRATH_SoulShard" + s);
                    shardSprites[s] = Sprite.Create(tex, new Rect(0, 0, w + 2, h + 2), new Vector2(0.5f, 0.5f), 100f);
                }
                return shardSprites;
            }
        }
    }
}
