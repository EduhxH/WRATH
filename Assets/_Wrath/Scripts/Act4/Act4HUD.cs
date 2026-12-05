using UnityEngine;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.UI;

namespace Wrath.Act4
{
    /// <summary>
    /// HUD do Ato 4 em tinta e papel (só preto e branco), por cima do WrathHUD (que fica só com a mira):
    ///  • EXPLOSÃO DE QUADRINHO no meio da tela para os avisos: HOLD SHIFT! (corredor e braço), DON'T LET GO! (soltou),
    ///    JUMP! (a mão do varrimento chegando), MOVE! (dentro da sombra do golpe), !! (o Colosso preparando).
    ///  • Tecla SHIFT — GRAB embaixo da mira quando há pelo ao alcance.
    ///  • QTE: tecla SPACE com o anel encolhendo (a janela), vinheta preta do foco; MISSED ao errar.
    ///  • Barra do cravar (MASH RMB!): enche com os cliques, treme nos trancos do Colosso.
    ///  • Avisos (Pop), dica de controle (Hint), fade da tela e o branco da morte (AbyssKillZone.Fade01).
    /// Canvas com sortingOrder 90: abaixo do título grande e da pausa do WrathHUD (100).
    /// </summary>
    public class Act4HUD : MonoBehaviour
    {
        public static readonly Color Ink = new Color(0.03f, 0.03f, 0.035f);
        public static readonly Color Paper = new Color(0.97f, 0.96f, 0.94f);
        static readonly Color MashGold = new Color(1f, 0.8f, 0.3f);

        Canvas canvas;
        CanvasGroup gameplayGroup, popGroup, hintGroup, burstGroup, grabGroup, qteGroup, mashGroup;
        Text popText, burstText, qteMissText;
        GothicPlaque hintPlaque;
        static readonly Color SealCore = new Color(0.09f, 0.03f, 0.035f);
        Image fade, deathFade, vignette, burstFill, qteRing, qteFlash, mashFill, mashFrame;
        RectTransform burstRoot, qteRoot, qteKey, mashRoot;
        float popUntil, popDuration = 1f, hintUntil;
        Color fadeFrom, fadeTo;
        float fadeT = 1f, fadeTime = 1f;
        string burstShown = "";
        float burstPopT, qteFlashT = -1f, missT = -1f, mashPulse, lastPressSeen, mashDoneT = -1f;

        ColossusClimb climb;
        HoldToSurvive hold;
        ColossusBossController boss;
        SwordImpaleQTE qte;
        AbyssKillZone kill;

        static Sprite ringSprite, burstSprite, keycapSprite, vignetteSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ringSprite = burstSprite = keycapSprite = vignetteSprite = null;

        /// <summary>Avisos de jogo (explosões, tecla, QTE, barra): escondidos nas cenas e no fim.</summary>
        public bool ShowGameplay { get; set; } = true;
        public float FadeAlpha => fade != null ? fade.color.a : 0f;

        public static Act4HUD Create(ColossusClimb c, HoldToSurvive h, ColossusBossController b, SwordImpaleQTE q, AbyssKillZone k)
        {
            var go = new GameObject("[Act4HUD]");
            var hud = go.AddComponent<Act4HUD>();
            hud.climb = c;
            hud.hold = h;
            hud.boss = b;
            hud.qte = q;
            hud.kill = k;
            hud.Build();
            if (q != null)
            {
                q.LeapStarted += hud.OnLeap;
                q.LeapMissed += hud.OnMiss;
                q.Completed += hud.OnMashDone;
            }
            return hud;
        }

        void OnDestroy()
        {
            if (qte != null)
            {
                qte.LeapStarted -= OnLeap;
                qte.LeapMissed -= OnMiss;
                qte.Completed -= OnMashDone;
            }
        }

        // =====================================================================
        // Montagem
        // =====================================================================

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)transform;

            vignette = UIKit.Image(root, "FocusVignette", new Color(0f, 0f, 0f, 0f), UIKit.Stretch("FocusVignette", root, -40f), VignetteSprite);

            var gameplay = UIKit.Stretch("Gameplay", root);
            gameplayGroup = gameplay.gameObject.AddComponent<CanvasGroup>();

            // explosão de quadrinho (avisos)
            // selo de ferro com espinhos (estilo gótico da HUD): miolo escuro, ou carmesim quando é urgente
            burstRoot = UIKit.Rect("Burst", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(360f, 360f));
            burstGroup = burstRoot.gameObject.AddComponent<CanvasGroup>();
            burstGroup.alpha = 0f;
            burstFill = UIKit.Image(burstRoot, "Core", SealCore, UIKit.Stretch("Core", burstRoot, 92f), GothicArt.Disc);
            UIKit.Image(burstRoot, "Seal", Color.white, UIKit.Stretch("Seal", burstRoot), GothicArt.Seal);
            var bt = UIKit.Rect("Text", burstRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(380f, 200f));
            burstText = UIKit.Text(bt, "", 60, TextAnchor.MiddleCenter, UIKit.Bone, true);
            burstText.lineSpacing = 0.85f;

            // tecla de agarrar (embaixo da mira)
            var grab = UIKit.Rect("GrabPrompt", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(330f, 64f));
            grabGroup = grab.gameObject.AddComponent<CanvasGroup>();
            grabGroup.alpha = 0f;
            var key = UIKit.Rect("Key", grab, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(140f, 60f));
            GothicUI.KeyCap(key, "SHIFT", 30);
            var grabLabel = UIKit.Rect("Action", grab, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(158f, 0f), new Vector2(180f, 60f));
            UIKit.Text(grabLabel, "GRAB", 34, TextAnchor.MiddleLeft, UIKit.Bone, false);
            Thicken(grabLabel.GetComponent<Text>());

            // QTE: anel encolhendo em volta da tecla SPACE
            qteRoot = UIKit.Rect("QTE", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(420f, 420f));
            qteGroup = qteRoot.gameObject.AddComponent<CanvasGroup>();
            qteGroup.alpha = 0f;
            // alvo parado (o anel que encolhe chega nele quando a janela acaba)
            UIKit.Image(qteRoot, "Target", new Color(0.45f, 0.4f, 0.4f, 0.85f), UIKit.Stretch("Target", qteRoot, 60f), GothicArt.Ring);
            qteRing = UIKit.Image(qteRoot, "Ring", Color.white, UIKit.Stretch("Ring", qteRoot, 60f), GothicArt.Ring);
            qteKey = UIKit.Rect("Key", qteRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250f, 92f));
            GothicUI.KeyCap(qteKey, "SPACE", 50);
            qteFlash = UIKit.Image(qteRoot, "Flash", new Color(1f, 1f, 1f, 0f), UIKit.Stretch("Flash", qteRoot, 20f), RingSprite);
            var miss = UIKit.Rect("Missed", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(900f, 140f));
            qteMissText = UIKit.Text(miss, "MISSED!", 96, TextAnchor.MiddleCenter, UIKit.Crimson, false);
            Thicken(qteMissText);
            qteMissText.color = new Color(1f, 1f, 1f, 0f);

            // barra do cravar
            mashRoot = UIKit.Rect("Mash", gameplay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(760f, 150f));
            mashGroup = mashRoot.gameObject.AddComponent<CanvasGroup>();
            mashGroup.alpha = 0f;
            var title = UIKit.Rect("Title", mashRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(60f, 0f), new Vector2(520f, 70f));
            Thicken(UIKit.Text(title, "MASH", 58, TextAnchor.MiddleLeft, UIKit.Bone, false));
            var rmb = UIKit.Rect("Key", mashRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(40f, -2f), new Vector2(120f, 64f));
            GothicUI.KeyCap(rmb, "RMB", 34);
            var frame = UIKit.Rect("Frame", mashRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 62f));
            // o tubo de metal com o vidro dourado (mesmo estilo das barras da HUD)
            mashFrame = UIKit.Image(frame, "Back", Color.white, UIKit.Stretch("Back", frame), GothicArt.Rail, true);
            UIKit.Image(frame, "Blade", Color.white, UIKit.Rect("Blade", frame, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-14f, 0f), new Vector2(110f, 60f)), GothicArt.Blade);
            var fillArea = UIKit.Stretch("FillArea", frame);
            fillArea.offsetMin = new Vector2(18f, 13f);
            fillArea.offsetMax = new Vector2(-18f, -13f);
            UIKit.Image(fillArea, "Slot", Color.white, null, GothicArt.CellSlot, true);
            var fill = UIKit.Rect("Fill", fillArea, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            mashFill = UIKit.Image(fill, "Glass", MashGold, fill, GothicArt.CellFill);

            // avisos e dica
            var pop = UIKit.Rect("Pop", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400f, 100f));
            popGroup = pop.gameObject.AddComponent<CanvasGroup>();
            popGroup.alpha = 0f;
            popText = UIKit.Text(pop, "", 58, TextAnchor.MiddleCenter, UIKit.Bone, true, true);
            Thicken(popText);
            UIKit.TitleIn(popText.GetComponent<AnimatedText>()).revealDuration = 0.4f;

            // dica de controle numa placa de metal (acima da barra do chefe)
            var hint = UIKit.Rect("Hint", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(1600f, 52f));
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintPlaque = GothicPlaque.Create(hint, 26, UIKit.Bone);

            fade = UIKit.Image(root, "Fade", new Color(1f, 1f, 1f, 0f));
            deathFade = UIKit.Image(root, "DeathFade", new Color(1f, 1f, 1f, 0f));
        }

        /// <summary>Contorno preto grosso (quatro lados) para letra branca em cima do papel branco.</summary>
        static Text Thicken(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 1f);
            o.effectDistance = new Vector2(-3f, 3f);
            var o2 = t.gameObject.AddComponent<Outline>();
            o2.effectColor = new Color(0f, 0f, 0f, 1f);
            o2.effectDistance = new Vector2(3f, 3f);
            return t;
        }

        // =====================================================================
        // API
        // =====================================================================

        public void Pop(string text, float duration = 1.2f)
        {
            popText.text = text;
            popUntil = Time.unscaledTime + duration;
            popDuration = duration;
            popGroup.alpha = 1f;
            popText.rectTransform.localScale = Vector3.one * 1.3f;
            popText.GetComponent<AnimatedText>().Restart();
        }

        public void Hint(string text, float duration)
        {
            hintPlaque.SetText(text);
            hintUntil = Time.unscaledTime + duration;
        }

        public void ClearHint() => hintUntil = 0f;

        public void FadeTo(float alpha, float seconds)
        {
            fadeFrom = fade.color;
            fadeTo = new Color(fade.color.r, fade.color.g, fade.color.b, Mathf.Clamp01(alpha));
            fadeTime = Mathf.Max(0.01f, seconds);
            fadeT = 0f;
        }

        /// <summary>Igual, trocando a cor (transparente: troca na hora; visível: a cor também faz a transição).</summary>
        public void FadeTo(float alpha, float seconds, Color color)
        {
            if (fade.color.a < 0.01f) fade.color = new Color(color.r, color.g, color.b, 0f);
            fadeFrom = fade.color;
            fadeTo = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
            fadeTime = Mathf.Max(0.01f, seconds);
            fadeT = 0f;
        }

        void OnLeap() => qteFlashT = 0f;

        void OnMiss() => missT = 0f;

        void OnMashDone() => mashDoneT = 0f;

        // =====================================================================
        // Quadro
        // =====================================================================

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            gameplayGroup.alpha = Mathf.MoveTowards(gameplayGroup.alpha, ShowGameplay ? 1f : 0f, dt * 3f);

            UpdateBurst(dt, now);
            UpdateGrab(dt);
            UpdateQte(dt, now);
            UpdateMash(dt, now);

            float left = popUntil - now;
            popGroup.alpha = left > 0f ? Mathf.Clamp01(left / Mathf.Min(0.3f, popDuration)) : 0f;
            popText.rectTransform.localScale = Vector3.Lerp(popText.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-14f * dt));
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, now < hintUntil ? 1f : 0f, dt * 2.5f);

            if (fadeT < 1f)
            {
                fadeT = Mathf.Min(1f, fadeT + dt / fadeTime);
                fade.color = Color.Lerp(fadeFrom, fadeTo, fadeT);
            }
            float death = kill != null ? kill.Fade01 : 0f;
            deathFade.color = new Color(1f, 1f, 1f, death);
        }

        /// <summary>Escolhe o aviso da vez (o mais urgente) e anima a explosão.</summary>
        void UpdateBurst(float dt, float now)
        {
            string text = null;
            bool inverted = false;
            float scale = 1f, shake = 0f;
            Vector2 at = new Vector2(0f, 190f);
            bool qteUp = qte != null && (qte.Current == SwordImpaleQTE.Stage.Window || qte.Current == SwordImpaleQTE.Stage.Lead);

            if (kill != null && kill.Respawning) text = null;
            else if (qteUp) text = null;
            else if (hold != null && hold.Current == HoldToSurvive.Phase.Warning)
            {
                text = "HOLD\nSHIFT!";
                scale = 0.75f + 0.35f * AbyssKit.EaseOutBack(hold.Warning01);
                shake = 3f + 6f * hold.Warning01;
                at = new Vector2(0f, 150f);
            }
            else if (hold != null && hold.MustHold)
            {
                if (hold.Holding)
                {
                    text = "HOLD ON!";
                    scale = 0.62f;
                    shake = 5f;
                    at = new Vector2(0f, 330f);
                }
                else
                {
                    text = "DON'T\nLET GO!";
                    inverted = true;
                    scale = 0.95f + 0.2f * hold.Slip01;
                    shake = 10f + 14f * hold.Slip01;
                    at = new Vector2(0f, 150f);
                }
            }
            else if (boss != null && boss.InversionWarning01 > 0f)
            {
                text = "HOLD\nSHIFT!";
                float w = boss.InversionWarning01;
                scale = 0.75f + 0.35f * AbyssKit.EaseOutBack(w);
                shake = 3f + 6f * w;
                at = new Vector2(0f, 150f);
            }
            else if (boss != null && boss.ArmMustHold)
            {
                bool held = WrathInput.GrabHeld;
                text = held ? "HOLD ON!" : "DON'T\nLET GO!";
                inverted = !held;
                scale = held ? 0.62f : 1f;
                shake = held ? 6f : 16f;
                at = held ? new Vector2(0f, 330f) : new Vector2(0f, 150f);
            }
            else if (boss != null && boss.SweepEta >= 0f && boss.SweepEta <= 0.55f)
            {
                text = "JUMP!";
                scale = 1.05f;
                shake = 8f;
                at = new Vector2(0f, 120f);
            }
            else if (boss != null && boss.SlamDanger)
            {
                text = "MOVE!";
                inverted = true;
                scale = 0.95f;
                shake = 9f;
                at = new Vector2(0f, 150f);
            }
            else if (boss != null && boss.Attack != ColossusBossController.AttackKind.None && boss.Telegraph > 0.05f && boss.Telegraph < 1f)
            {
                text = "!!";
                scale = 0.5f + 0.15f * boss.Telegraph;
                shake = 2f + 4f * boss.Telegraph;
                at = new Vector2(0f, 330f);
            }

            bool show = text != null;
            burstGroup.alpha = Mathf.MoveTowards(burstGroup.alpha, show ? 1f : 0f, dt * (show ? 14f : 5f));
            if (!show) return;
            if (text != burstShown)
            {
                burstShown = text;
                burstText.text = text;
                burstPopT = 0f;
            }
            burstPopT += dt;
            float pop = 1f + 0.35f * Mathf.Exp(-burstPopT * 9f) * Mathf.Cos(burstPopT * 30f);
            burstRoot.localScale = Vector3.one * (scale * pop);
            burstRoot.anchoredPosition = at + (shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero);
            burstRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 11f) * (shake * 0.25f));
            burstFill.color = inverted ? new Color(0.75f, 0.06f, 0.05f) : SealCore;
            burstText.color = inverted ? Color.white : UIKit.Bone;
            burstText.fontSize = UIKit.Size(text.Length > 6 ? 48 : 64);
        }

        void UpdateGrab(float dt)
        {
            bool show = climb != null && climb.GrabAvailable && !climb.IsGripping && !climb.Suspended
                        && (hold == null || !hold.Running) && (qte == null || !qte.Busy);
            grabGroup.alpha = Mathf.MoveTowards(grabGroup.alpha, show ? 1f : 0f, dt * (show ? 8f : 4f));
        }

        void UpdateQte(float dt, float now)
        {
            bool window = qte != null && qte.Current == SwordImpaleQTE.Stage.Window;
            float focus = 0f;
            if (qte != null)
            {
                if (qte.Current == SwordImpaleQTE.Stage.Lead) focus = qte.Focus01;
                else if (window) focus = 1f;
                else if (qte.Current == SwordImpaleQTE.Stage.Leap) focus = 0.6f;
            }
            vignette.color = new Color(0f, 0f, 0f, Mathf.MoveTowards(vignette.color.a, 0.75f * focus, dt * 3f));

            qteGroup.alpha = Mathf.MoveTowards(qteGroup.alpha, window || qteFlashT >= 0f ? 1f : 0f, dt * (window ? 12f : 4f));
            if (window)
            {
                float w = qte.Window01;
                float ringScale = Mathf.Lerp(1f, 1.8f, w);
                qteRing.rectTransform.localScale = Vector3.one * ringScale;
                // o anel escurece no fim da janela
                qteRing.color = Color.Lerp(UIKit.Crimson, Color.white, Mathf.Clamp01(w * 3f));
                float beat = 1f + 0.07f * Mathf.Sin(now * 18f);
                qteKey.localScale = Vector3.one * beat;
                qteKey.anchoredPosition = w < 0.3f ? Random.insideUnitCircle * 4f : Vector2.zero;
            }
            if (qteFlashT >= 0f)
            {
                qteFlashT += dt;
                float k = Mathf.Clamp01(qteFlashT / 0.45f);
                qteFlash.color = new Color(1f, 1f, 1f, 1f - k);
                qteFlash.rectTransform.localScale = Vector3.one * (1f + 1.4f * k);
                qteKey.localScale = Vector3.one * (1f + 0.4f * k);
                if (k >= 1f)
                {
                    qteFlashT = -1f;
                    qteFlash.color = new Color(1f, 1f, 1f, 0f);
                }
            }
            if (missT >= 0f)
            {
                missT += dt;
                float a = missT < 1.1f ? 1f : Mathf.Clamp01(1f - (missT - 1.1f) / 0.4f);
                qteMissText.color = new Color(UIKit.Crimson.r, UIKit.Crimson.g, UIKit.Crimson.b, a);
                qteMissText.rectTransform.anchoredPosition = Random.insideUnitCircle * (10f * Mathf.Exp(-missT * 3f));
                qteMissText.rectTransform.localScale = Vector3.one * (1f + 0.5f * Mathf.Exp(-missT * 10f));
                if (a <= 0f) missT = -1f;
            }
        }

        void UpdateMash(float dt, float now)
        {
            bool show = qte != null && (qte.Current == SwordImpaleQTE.Stage.Mash || qte.Current == SwordImpaleQTE.Stage.Impale);
            if (mashDoneT >= 0f)
            {
                mashDoneT += dt;
                show = mashDoneT < 0.9f;
            }
            mashGroup.alpha = Mathf.MoveTowards(mashGroup.alpha, show ? 1f : 0f, dt * (show ? 6f : 3f));
            if (qte == null || mashGroup.alpha <= 0f) return;
            float m = mashDoneT >= 0f ? 1f : qte.Mash01;
            var fr = mashFill.rectTransform;
            fr.anchorMax = new Vector2(Mathf.Lerp(fr.anchorMax.x, m, 1f - Mathf.Exp(-20f * dt)), 1f);
            fr.sizeDelta = Vector2.zero;
            if (qte.LastPress > lastPressSeen)
            {
                lastPressSeen = qte.LastPress;
                mashPulse = 1f;
            }
            mashPulse = Mathf.MoveTowards(mashPulse, 0f, dt * 6f);
            float struggle = Mathf.Clamp01(1f - (now - qte.LastStruggle) / 0.45f);
            mashRoot.localScale = Vector3.one * (1f + 0.06f * mashPulse + 0.04f * struggle);
            mashRoot.anchoredPosition = new Vector2(0f, 250f) + Random.insideUnitCircle * (3f * mashPulse + 18f * struggle);
            // tranco: a barra pisca invertida; cheia: pisca branco
            bool flashInk = struggle > 0.5f && Mathf.Sin(now * 60f) > 0f;
            mashFrame.color = flashInk ? new Color(1f, 0.45f, 0.4f) : Color.white;
            mashFill.color = mashDoneT >= 0f && Mathf.Sin(now * 40f) > 0f ? Color.white : flashInk ? UIKit.Crimson : MashGold;
        }

        // =====================================================================
        // Sprites (gerados uma vez)
        // =====================================================================

        static Sprite RingSprite => ringSprite != null ? ringSprite : (ringSprite = MakeRing(192, 0.8f, "WRATH_Act4Ring"));
        static Sprite BurstSprite => burstSprite != null ? burstSprite : (burstSprite = MakeBurst(256, 15, "WRATH_Act4Burst"));
        static Sprite KeycapSprite => keycapSprite != null ? keycapSprite : (keycapSprite = MakeKeycap(64, 16f, 5f, "WRATH_Act4Keycap"));
        static Sprite VignetteSprite => vignetteSprite != null ? vignetteSprite : (vignetteSprite = MakeVignette(128, "WRATH_Act4Vignette"));

        static Texture2D NewTex(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        static Sprite MakeRing(int size, float inner, string name)
        {
            var tex = NewTex(size, size, name);
            var px = new Color[size * size];
            float half = size * 0.5f;
            float aa = 1.5f / half;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((r - inner) / aa + 0.5f) * Mathf.Clamp01((0.98f - r) / aa + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Explosão de quadrinho: estrela de 'spikes' pontas irregulares, miolo branco e contorno preto grosso.
        /// Tingida pelo Image: branco = como desenhada; preto = vira mancha de tinta inteira (aviso invertido).
        /// </summary>
        static Sprite MakeBurst(int size, int spikes, string name)
        {
            var tex = NewTex(size, size, name);
            var px = new Color[size * size];
            var outer = new float[spikes];
            var inner = new float[spikes];
            var phase = new float[spikes];
            for (int i = 0; i < spikes; i++)
            {
                outer[i] = 0.84f + 0.14f * AbyssKit.Hash(i, 71);
                inner[i] = 0.6f + 0.08f * AbyssKit.Hash(i, 13);
                phase[i] = (AbyssKit.Hash(i, 29) - 0.5f) * 0.35f;
            }
            float half = size * 0.5f;
            float aa = 1.6f / half;
            const float Line = 0.075f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a01 = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) % 1f;
                    float f = a01 * spikes;
                    int i = Mathf.FloorToInt(f) % spikes;
                    int j = (i + 1) % spikes;
                    float t = f - Mathf.Floor(f);
                    // ponta no meio do setor (com um desvio), vales nas bordas
                    float tip = 0.5f + phase[i];
                    float valleyA = (inner[i] + inner[(i + spikes - 1) % spikes]) * 0.5f;
                    float valleyB = (inner[i] + inner[j]) * 0.5f;
                    float edge = t < tip ? Mathf.Lerp(valleyA, outer[i], t / tip) : Mathf.Lerp(outer[i], valleyB, (t - tip) / (1f - tip));
                    float d = edge - r;
                    float alpha = Mathf.Clamp01(d / aa + 0.5f);
                    float ink = Mathf.Clamp01((Line - d) / aa + 0.5f);
                    Color c = Color.Lerp(Color.white, Color.black, ink);
                    c.a = alpha;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Tecla: retângulo arredondado branco com contorno preto (fatiado: estica sem deformar os cantos).</summary>
        static Sprite MakeKeycap(int size, float radius, float line, string name)
        {
            var tex = NewTex(size, size, name);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - 1f - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - 1f - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - outside);
                    float ink = Mathf.Clamp01(outside + line + 0.5f);
                    // sombra de baixo (degrau da tecla): mais tinta embaixo
                    if (y < line * 2f + 2f) ink = Mathf.Max(ink, Mathf.Clamp01(1f - (y - 1f) / (line * 2f)));
                    Color c = Color.Lerp(Color.white, Color.black, ink);
                    c.a = alpha;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            float b = radius + line + 2f;
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeVignette(int size, string name)
        {
            var tex = NewTex(size, size, name);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.15f, r));
                    px[y * size + x] = new Color(0f, 0f, 0f, a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
