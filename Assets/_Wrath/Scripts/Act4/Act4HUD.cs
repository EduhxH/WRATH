using UnityEngine;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.UI;

namespace Wrath.Act4
{
    /// <summary>
    /// HUD do Ato 4, por cima do WrathHUD (que fica só com a mira), na mesma linguagem do resto da interface:
    ///  • AVISO no meio da tela numa placa inclinada (preta; vermelha quando é urgente), com a tecla desenhada:
    ///    HOLD [SHIFT] (corredor e braço), DON'T LET GO! (soltou), JUMP! (a mão do varrimento chegando),
    ///    MOVE! (dentro da sombra do golpe), !! (o Colosso preparando).
    ///  • [SHIFT] GRAB embaixo da mira quando há pelo ao alcance.
    ///  • QTE: a tecla do pulo dentro do anel que encolhe (a janela), vinheta preta do foco; MISSED ao errar.
    ///  • Barra do cravar (MASH [M2]): barra inclinada dourada que enche com os cliques e treme nos trancos do Colosso.
    ///  • Avisos (Pop, numa pincelada), dica de controle (Hint), fade da tela e o branco da morte (AbyssKillZone.Fade01).
    /// As teclas acompanham o aparelho em uso (teclado ou gamepad).
    /// Canvas com sortingOrder 90: abaixo do título grande e da pausa do WrathHUD (100).
    /// </summary>
    public class Act4HUD : MonoBehaviour
    {
        static readonly Color MashGold = new Color(0.98f, 0.74f, 0.27f);
        /// <summary>Lugar dos avisos urgentes (abaixo da mira) e altura da barra do cravar (acima da dica e das legendas).</summary>
        static readonly Vector2 AlertAt = new Vector2(0f, -165f);
        const float MashY = 380f;
        bool burstOn, mashOn, crosshairShown = true;
        static readonly Color AlertInk = new Color(0.02f, 0.02f, 0.025f, 0.9f);

        Canvas canvas;
        CanvasGroup uiGroup, gameplayGroup, hintGroup, burstGroup, grabGroup, qteGroup, mashGroup;
        Text qteMissText;
        InkPop pop;
        HintPlate hintPlate;
        KeyLine burstLine;
        Image fade, deathFade, vignette, burstPlate, burstAccent, qteRing, qteFlash;
        RectTransform burstRoot, qteRoot, qteKey, mashRoot;
        SlantBar mashBar;
        float hintUntil;
        Color fadeFrom, fadeTo;
        float fadeT = 1f, fadeTime = 1f;
        string burstShown = "";
        float burstPopT, qteFlashT = -1f, missT = -1f, mashPulse, lastPressSeen, mashDoneT = -1f;

        ColossusClimb climb;
        HoldToSurvive hold;
        ColossusBossController boss;
        SwordImpaleQTE qte;
        AbyssKillZone kill;

        static Sprite ringSprite, vignetteSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ringSprite = vignetteSprite = null;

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

            // tudo menos os fades: some por baixo dos menus
            var ui = UIKit.Stretch("UI", root);
            uiGroup = ui.gameObject.AddComponent<CanvasGroup>();
            uiGroup.blocksRaycasts = false;
            var gameplay = UIKit.Stretch("Gameplay", ui);
            gameplayGroup = gameplay.gameObject.AddComponent<CanvasGroup>();

            // aviso: placa inclinada com o texto e a tecla (a largura acompanha o conteúdo)
            // avisos urgentes: logo abaixo da mira (o cartão de título e os avisos curtos ficam acima dela)
            burstRoot = UIKit.Rect("Alert", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), AlertAt, new Vector2(520f, 104f));
            burstRoot.gameObject.AddComponent<Canvas>();   // treme todo frame: só ela é remontada
            burstGroup = burstRoot.gameObject.AddComponent<CanvasGroup>();
            burstGroup.alpha = 0f;
            burstPlate = HudKit.Plate(burstRoot, "Plate", UIKit.Stretch("Plate", burstRoot), AlertInk, HudKit.Slant, burstRoot);
            HudKit.Plate(burstRoot, "Rim", UIKit.Rect("Rim", burstRoot, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f)),
                new Color(1f, 1f, 1f, 0.5f), HudKit.Slant, burstRoot);
            burstAccent = HudKit.Plate(burstRoot, "Accent", UIKit.Rect("Accent", burstRoot, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(14f, 0f)),
                UIKit.Red, HudKit.Slant, burstRoot);
            burstLine = KeyLine.Create(UIKit.Stretch("Line", burstRoot), "", 72, Color.white, Face.Display);

            // agarrar (embaixo da mira)
            var grab = UIKit.Rect("GrabPrompt", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(400f, 52f));
            grabGroup = grab.gameObject.AddComponent<CanvasGroup>();
            grabGroup.alpha = 0f;
            KeyLine.Create(grab, "[SHIFT|RB]  GRAB", 32, Color.white);

            // QTE: anel encolhendo em volta da tecla do pulo
            qteRoot = UIKit.Rect("QTE", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(420f, 420f));
            qteGroup = qteRoot.gameObject.AddComponent<CanvasGroup>();
            qteGroup.alpha = 0f;
            // alvo parado (o anel que encolhe chega nele quando a janela acaba)
            UIKit.Image(qteRoot, "Target", new Color(1f, 1f, 1f, 0.35f), UIKit.Stretch("Target", qteRoot, 60f), RingSprite);
            qteRing = UIKit.Image(qteRoot, "Ring", Color.white, UIKit.Stretch("Ring", qteRoot, 60f), RingSprite);
            qteKey = UIKit.Rect("Key", qteRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 84f));
            HudWidgets.KeyCap(qteKey, "SPACE", 50, "A");
            qteFlash = UIKit.Image(qteRoot, "Flash", new Color(1f, 1f, 1f, 0f), UIKit.Stretch("Flash", qteRoot, 20f), RingSprite);
            var miss = UIKit.Rect("Missed", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(900f, 150f));
            qteMissText = UIKit.Label(miss, "MISSED", 120, TextAnchor.MiddleCenter, UIKit.Red, Face.Display, 6f, false);
            var ms = qteMissText.gameObject.AddComponent<Shadow>();
            ms.effectColor = new Color(0f, 0f, 0f, 0.85f);
            ms.effectDistance = new Vector2(5f, -5f);
            qteMissText.color = new Color(1f, 1f, 1f, 0f);

            // barra do cravar
            mashRoot = UIKit.Rect("Mash", gameplay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, MashY), new Vector2(760f, 140f));
            mashRoot.gameObject.AddComponent<Canvas>();
            mashGroup = mashRoot.gameObject.AddComponent<CanvasGroup>();
            mashGroup.alpha = 0f;
            KeyLine.Create(UIKit.Rect("Title", mashRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 76f)),
                "MASH  [M2|LT]", 64, Color.white, Face.Display);
            mashBar = SlantBar.Create(UIKit.Rect("Bar", mashRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(0f, 6f), new Vector2(760f, 42f)),
                MashGold, HudKit.Slant, 10, new Color(1f, 1f, 1f, 0.7f), 5f);
            mashBar.Snap(0f);

            // avisos e dica
            // avisos numa pincelada, no lugar do cartão de título (esperam o cartão sair)
            pop = InkPop.Create(UIKit.Rect("Pop", ui, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1400f, 120f)), 60);

            var hint = UIKit.Rect("Hint", ui, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 244f), new Vector2(1600f, 70f));
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintPlate = HintPlate.Create(hint, 26);

            fade = UIKit.Image(root, "Fade", new Color(1f, 1f, 1f, 0f));
            deathFade = UIKit.Image(root, "DeathFade", new Color(1f, 1f, 1f, 0f));
        }

        // =====================================================================
        // API
        // =====================================================================

        public void Pop(string text, float duration = 1.2f) => pop.Show(text, Color.white, duration);

        public void Hint(string text, float duration)
        {
            hintPlate.SetText(text);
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
            uiGroup.alpha = Mathf.MoveTowards(uiGroup.alpha, WrathMenu.Covering ? 0f : 1f, dt * 10f);
            gameplayGroup.alpha = Mathf.MoveTowards(gameplayGroup.alpha, ShowGameplay ? 1f : 0f, dt * 3f);

            UpdateBurst(dt, now);
            UpdateGrab(dt);
            UpdateQte(dt, now);
            UpdateMash(dt, now);

            // durante o QTE inteiro (anel, salto, cravar) a dica de escalada some: o anel e a barra dizem o que fazer
            bool qteBusy = qte != null && qte.Busy;
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, now < hintUntil && !mashOn && !qteBusy ? 1f : 0f, dt * (qteBusy ? 10f : 2.5f));
            // aviso urgente ou QTE na tela: o cartão de título se recolhe (não disputam o meio da tela);
            // sob o branco/preto dos fades, a HUD de jogo do WrathHUD some junto
            var whud = WrathHUD.Instance;
            if (whud != null)
            {
                if ((burstOn || qteBusy) && ShowGameplay) whud.DismissBigMessage();
                whud.Cover = Mathf.Max(fade.color.a, deathFade.color.a);
                // a mira some no QTE e no cravar (a câmera é do roteiro; a tecla e a barra dizem o que fazer)
                bool cross = !qteBusy;
                if (cross != crosshairShown && ShowGameplay)
                {
                    crosshairShown = cross;
                    whud.SetCrosshairVisible(cross);
                }
            }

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
            Vector2 at = AlertAt;
            bool qteUp = qte != null && (qte.Current == SwordImpaleQTE.Stage.Window || qte.Current == SwordImpaleQTE.Stage.Lead);

            if (kill != null && kill.Respawning) text = null;
            else if (qteUp || mashOn) text = null;
            else if (hold != null && hold.Current == HoldToSurvive.Phase.Warning)
            {
                text = "HOLD  [SHIFT|RB]";
                scale = 0.75f + 0.35f * AbyssKit.EaseOutBack(hold.Warning01);
                shake = 3f + 6f * hold.Warning01;
            }
            else if (hold != null && hold.MustHold)
            {
                if (hold.Holding)
                {
                    text = "HOLD ON!";
                    scale = 0.62f;
                    shake = 5f;
                }
                else
                {
                    text = "DON'T LET GO!";
                    inverted = true;
                    scale = 0.95f + 0.2f * hold.Slip01;
                    shake = 10f + 14f * hold.Slip01;
                }
            }
            else if (boss != null && boss.InversionWarning01 > 0f)
            {
                text = "HOLD  [SHIFT|RB]";
                float w = boss.InversionWarning01;
                scale = 0.75f + 0.35f * AbyssKit.EaseOutBack(w);
                shake = 3f + 6f * w;
            }
            else if (boss != null && boss.ArmMustHold)
            {
                bool held = WrathInput.GrabHeld;
                text = held ? "HOLD ON!" : "DON'T LET GO!";
                inverted = !held;
                scale = held ? 0.62f : 1f;
                shake = held ? 6f : 16f;
            }
            // a 0,47 s da mão: o pulo (13,5 m/s, gravidade 42) fica acima da faixa que derruba de 0,07 s a 0,57 s
            // depois de apertar, e a mão leva 0,2 s para passar; vale pular de 0,37 s a 0,07 s antes dela chegar.
            // Com o aviso aqui, quem pula na hora (0,1 s) ou até 0,4 s depois passa; a 0,55 s, pular rápido demais
            // fazia o jogador já estar caindo quando a mão passava.
            else if (boss != null && boss.SweepEta >= 0f && boss.SweepEta <= 0.47f)
            {
                text = "JUMP!";
                scale = 1.05f;
                shake = 8f;
            }
            else if (boss != null && boss.SlamDanger)
            {
                text = "MOVE!";
                inverted = true;
                scale = 0.95f;
                shake = 9f;
            }
            else if (boss != null && boss.Attack != ColossusBossController.AttackKind.None && boss.Telegraph > 0.05f && boss.Telegraph < 1f)
            {
                text = "!!";
                scale = 0.5f + 0.15f * boss.Telegraph;
                shake = 2f + 4f * boss.Telegraph;
            }

            bool show = text != null;
            burstOn = show;
            burstGroup.alpha = Mathf.MoveTowards(burstGroup.alpha, show ? 1f : 0f, dt * (show ? 14f : 5f));
            if (!show) return;
            if (text != burstShown)
            {
                burstShown = text;
                burstLine.Set(text);
                burstPopT = 0f;
            }
            burstPopT += dt;
            // a placa acompanha a largura do conteúdo (texto + tecla)
            burstRoot.sizeDelta = new Vector2(Mathf.Max(200f, burstLine.Width + 120f), burstRoot.sizeDelta.y);
            float pop = 1f + 0.35f * Mathf.Exp(-burstPopT * 9f) * Mathf.Cos(burstPopT * 30f);
            burstRoot.localScale = Vector3.one * (scale * pop);
            burstRoot.anchoredPosition = at + (shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero);
            burstRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 11f) * (shake * 0.2f));
            burstPlate.color = inverted ? new Color(0.8f, 0.07f, 0.08f, 0.95f) : AlertInk;
            burstAccent.color = inverted ? Color.white : UIKit.Red;
        }

        void UpdateGrab(float dt)
        {
            bool show = climb != null && climb.GrabAvailable && !climb.IsGripping && !climb.Suspended
                        && (hold == null || !hold.Running) && (qte == null || !qte.Busy) && !burstOn;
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
                qteRing.color = Color.Lerp(UIKit.Red, Color.white, Mathf.Clamp01(w * 3f));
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
                qteMissText.color = new Color(UIKit.Red.r, UIKit.Red.g, UIKit.Red.b, a);
                qteMissText.rectTransform.anchoredPosition = Random.insideUnitCircle * (10f * Mathf.Exp(-missT * 3f));
                qteMissText.rectTransform.localScale = Vector3.one * (1f + 0.5f * Mathf.Exp(-missT * 10f));
                if (a <= 0f) missT = -1f;
            }
        }

        void UpdateMash(float dt, float now)
        {
            bool show = qte != null && (qte.Current == SwordImpaleQTE.Stage.Mash || qte.Current == SwordImpaleQTE.Stage.Impale);
            mashOn = show;
            if (mashDoneT >= 0f)
            {
                mashDoneT += dt;
                show = mashDoneT < 0.9f;
            }
            mashGroup.alpha = Mathf.MoveTowards(mashGroup.alpha, show ? 1f : 0f, dt * (show ? 6f : 3f));
            if (qte == null || mashGroup.alpha <= 0f) return;
            float m = mashDoneT >= 0f ? 1f : qte.Mash01;
            mashBar.Value = m;
            if (qte.LastPress > lastPressSeen)
            {
                lastPressSeen = qte.LastPress;
                mashPulse = 1f;
                mashBar.Flash(0.45f);
            }
            mashPulse = Mathf.MoveTowards(mashPulse, 0f, dt * 6f);
            float struggle = Mathf.Clamp01(1f - (now - qte.LastStruggle) / 0.45f);
            mashRoot.localScale = Vector3.one * (1f + 0.06f * mashPulse + 0.04f * struggle);
            mashRoot.anchoredPosition = new Vector2(0f, MashY) + Random.insideUnitCircle * (3f * mashPulse + 18f * struggle);
            // tranco: a barra pisca vermelha; cheia: pisca branca
            bool flashRed = struggle > 0.5f && Mathf.Sin(now * 60f) > 0f;
            mashBar.FillColor = mashDoneT >= 0f && Mathf.Sin(now * 40f) > 0f ? Color.white : flashRed ? UIKit.Red : MashGold;
            mashBar.Danger = struggle;
        }

        // =====================================================================
        // Sprites (gerados uma vez)
        // =====================================================================

        static Sprite RingSprite => ringSprite != null ? ringSprite : (ringSprite = MakeRing(192, 0.8f, "WRATH_Act4Ring"));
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
