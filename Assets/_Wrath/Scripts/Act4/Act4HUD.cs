using UnityEngine;
using UnityEngine.UI;
using Wrath.UI;

namespace Wrath.Act4
{
    /// <summary>
    /// HUD do Ato 4, por cima do WrathHUD (que continua com a vida e a barra do chefe):
    ///  • ANEL DE ESTAMINA (canto inferior direito, como em Shadow of the Colossus): aparece agarrado ou gastando,
    ///    dourado → vermelho perto do fim, pisca exausto, some cheio e solto. Treme durante o tremor do Colosso.
    ///  • Arco de CARGA em volta da mira (estocada) e o brilho de FOCO da bússola de luz no meio da tela.
    ///  • Avisos rápidos (Pop), dica de controle (Hint) e o fade da tela (branco no começo, branco/preto no fim).
    /// Canvas com sortingOrder 90: o fade fica embaixo do título grande e da tela de morte do WrathHUD (100).
    /// </summary>
    public class Act4HUD : MonoBehaviour
    {
        public static readonly Color Gold = new Color(0.98f, 0.84f, 0.52f);
        public static readonly Color Cyan = new Color(0.55f, 0.95f, 1f);
        static readonly Color RingBack = new Color(0.06f, 0.05f, 0.05f, 0.55f);
        static readonly Color Low = new Color(1f, 0.28f, 0.18f);

        Canvas canvas;
        CanvasGroup ringGroup, popGroup, hintGroup, gameplayGroup;
        RectTransform ringRoot;
        Image ringFill, ringBack, ringFlash, chargeFill, chargeBack, focusGlow, focusDiamond;
        Text popText, hintText;
        Image fade;
        float popUntil, popDuration = 1f, hintUntil, lastStamina = -1f, ringFlashT;
        bool refilling;
        Color fadeFrom, fadeTo;
        float fadeT = 1f, fadeTime = 1f;

        ColossusClimbAndStamina climb;
        SotCSwordController sword;
        ColossusBossController boss;

        static Sprite ringSprite, thinRingSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ringSprite = thinRingSprite = null;

        /// <summary>Anel, carga e foco (escondidos nas cenas e no fim).</summary>
        public bool ShowGameplay { get; set; } = true;
        public float FadeAlpha => fade != null ? fade.color.a : 0f;

        public static Act4HUD Create(ColossusClimbAndStamina c, SotCSwordController s, ColossusBossController b)
        {
            var go = new GameObject("[Act4HUD]");
            var hud = go.AddComponent<Act4HUD>();
            hud.climb = c;
            hud.sword = s;
            hud.boss = b;
            hud.Build();
            return hud;
        }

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

            var gameplay = UIKit.Stretch("Gameplay", root);
            gameplayGroup = gameplay.gameObject.AddComponent<CanvasGroup>();

            // anel de estamina
            ringRoot = UIKit.Rect("StaminaRing", gameplay, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-150f, 190f), new Vector2(132f, 132f));
            ringGroup = ringRoot.gameObject.AddComponent<CanvasGroup>();
            ringGroup.alpha = 0f;
            ringBack = UIKit.Image(ringRoot, "Back", RingBack, UIKit.Stretch("Back", ringRoot), RingSprite);
            ringFill = UIKit.Image(ringRoot, "Fill", Gold, UIKit.Stretch("Fill", ringRoot), RingSprite);
            Radial(ringFill);
            ringFlash = UIKit.Image(ringRoot, "Flash", new Color(1f, 1f, 1f, 0f), UIKit.Stretch("Flash", ringRoot, -14f), UIKit.GlowSprite);

            // mira: carga da estocada e foco da bússola
            var center = UIKit.Rect("Reticle", gameplay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            focusGlow = UIKit.Image(center, "FocusGlow", new Color(1f, 0.85f, 0.5f, 0f), UIKit.Stretch("FocusGlow", center, -60f), UIKit.GlowSprite);
            focusDiamond = UIKit.Image(center, "FocusDiamond", new Color(1f, 0.9f, 0.6f, 0f),
                UIKit.Rect("FocusDiamond", center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f)), UIKit.DiamondSprite);
            chargeBack = UIKit.Image(center, "ChargeBack", new Color(0f, 0f, 0f, 0f), UIKit.Stretch("ChargeBack", center), ThinRingSprite);
            chargeFill = UIKit.Image(center, "Charge", new Color(1f, 0.9f, 0.6f, 0f), UIKit.Stretch("Charge", center), ThinRingSprite);
            Radial(chargeFill);

            // avisos no meio
            var pop = UIKit.Rect("Pop", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(1200f, 90f));
            popGroup = pop.gameObject.AddComponent<CanvasGroup>();
            popGroup.alpha = 0f;
            popText = UIKit.Text(pop, "", 54, TextAnchor.MiddleCenter, Gold);

            var hint = UIKit.Rect("Hint", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(1400f, 50f));
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintText = UIKit.Text(hint, "", 26, TextAnchor.MiddleCenter, UIKit.Bone, false);

            fade = UIKit.Image(root, "Fade", new Color(1f, 1f, 1f, 0f));
        }

        static void Radial(Image img)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = false;
            img.fillAmount = 1f;
        }

        public void Pop(string text, Color color, float duration = 0.9f)
        {
            popText.text = text;
            popText.color = color;
            popUntil = Time.unscaledTime + duration;
            popDuration = duration;
            popGroup.alpha = 1f;
            popText.rectTransform.localScale = Vector3.one * 1.25f;
        }

        public void Hint(string text, float duration)
        {
            hintText.text = text;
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

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            gameplayGroup.alpha = Mathf.MoveTowards(gameplayGroup.alpha, ShowGameplay ? 1f : 0f, dt * 3f);
            UpdateRing(dt);
            UpdateReticle();

            float left = popUntil - Time.unscaledTime;
            popGroup.alpha = left > 0f ? Mathf.Clamp01(left / Mathf.Min(0.3f, popDuration)) : 0f;
            popText.rectTransform.localScale = Vector3.Lerp(popText.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-14f * dt));
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, Time.unscaledTime < hintUntil ? 1f : 0f, dt * 2.5f);

            if (fadeT < 1f)
            {
                fadeT = Mathf.Min(1f, fadeT + dt / fadeTime);
                fade.color = Color.Lerp(fadeFrom, fadeTo, fadeT);
            }
        }

        void UpdateRing(float dt)
        {
            if (climb == null) { ringGroup.alpha = 0f; return; }
            float f = climb.StaminaFraction;
            bool spending = lastStamina >= 0f && climb.Stamina < lastStamina - 0.001f;
            bool show = climb.IsGripping || spending || f < 0.995f || climb.Exhausted;
            lastStamina = climb.Stamina;
            ringGroup.alpha = Mathf.MoveTowards(ringGroup.alpha, show ? 1f : 0f, dt * (show ? 6f : 1.2f));
            ringFill.fillAmount = f;

            float t = Time.unscaledTime;
            Color c = Color.Lerp(Low, Gold, Mathf.InverseLerp(0.12f, 0.45f, f));
            if (climb.Exhausted) c = Color.Lerp(Low, new Color(0.35f, 0.08f, 0.06f), 0.5f + 0.5f * Mathf.Sin(t * 16f));
            else if (f < 0.25f) c = Color.Lerp(c, Color.white, 0.35f * (0.5f + 0.5f * Mathf.Sin(t * 12f)));
            ringFill.color = c;
            ringBack.color = climb.ShakeActive ? new Color(0.2f, 0.05f, 0.04f, 0.65f) : RingBack;

            // gasto rápido (tremor) ou fim: o anel treme
            float jitter = climb.IsGripping && climb.ShakeActive ? 4f : 0f;
            ringRoot.anchoredPosition = new Vector2(-150f, 190f) + (jitter > 0f ? Random.insideUnitCircle * jitter : Vector2.zero);
            float s = climb.IsGripping ? 1f : 0.86f;
            ringRoot.localScale = Vector3.Lerp(ringRoot.localScale, Vector3.one * s, 1f - Mathf.Exp(-10f * dt));

            // encheu de novo: um brilho
            if (f < 0.98f) refilling = true;
            else if (refilling && f >= 0.999f)
            {
                refilling = false;
                ringFlashT = 0.0001f;
            }
            if (ringFlashT > 0f)
            {
                ringFlashT += dt;
                float k = Mathf.Clamp01(ringFlashT / 0.5f);
                ringFlash.color = new Color(1f, 0.92f, 0.7f, 0.5f * (1f - k));
                if (k >= 1f) ringFlashT = 0f;
            }
        }

        void UpdateReticle()
        {
            if (sword == null) return;
            float charge = sword.Charge01;
            float chargeAlpha = sword.Charging ? 0.9f : 0f;
            chargeFill.fillAmount = charge;
            Color cc = charge >= 1f ? Color.Lerp(Gold, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 20f)) : Gold;
            chargeFill.color = new Color(cc.r, cc.g, cc.b, chargeAlpha);
            chargeBack.color = new Color(0f, 0f, 0f, chargeAlpha * 0.35f);
            float jitter = sword.Charging ? charge * charge * 2.5f : 0f;
            chargeFill.rectTransform.anchoredPosition = jitter > 0f ? Random.insideUnitCircle * jitter : Vector2.zero;

            float focus = sword.Focus * sword.RaiseAmount;
            Color tint = sword.Kind == SotCSwordController.CompassKind.Eyes ? new Color(1f, 0.95f, 0.85f) : new Color(1f, 0.85f, 0.5f);
            focusGlow.color = new Color(tint.r, tint.g, tint.b, 0.45f * focus * focus);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 9f);
            focusDiamond.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(focus * 1.4f - 0.3f) * pulse);
            focusDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (1f - focus) * 45f);
        }

        // =====================================================================
        // Sprites de anel (gerados uma vez)
        // =====================================================================

        static Sprite RingSprite => ringSprite != null ? ringSprite : (ringSprite = MakeRing(128, 0.74f, "WRATH_Act4Ring"));
        static Sprite ThinRingSprite => thinRingSprite != null ? thinRingSprite : (thinRingSprite = MakeRing(96, 0.86f, "WRATH_Act4ThinRing"));

        static Sprite MakeRing(int size, float inner, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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
    }
}
